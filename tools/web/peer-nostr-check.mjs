// Signed Nostr signalling: node tools/web/peer-nostr-check.mjs [publish-dir]
// Without a publish dir, only the relay round trip. With one, two pages forced onto Nostr.
import { schnorr } from '../../web/node_modules/@noble/curves/secp256k1.js';
import { sha256 } from '../../web/node_modules/@noble/hashes/sha2.js';
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const hex = (bytes) => [...bytes].map((b) => b.toString(16).padStart(2, '0')).join('');
const bytes = (h) => Uint8Array.from(h.match(/../g).map((x) => parseInt(x, 16)));
const RELAYS = ['wss://relay.damus.io', 'wss://nos.lol', 'wss://relay.primal.net'];

function sign(kind, tags, content) {
  const secret = schnorr.utils.randomSecretKey();
  const pubkey = hex(schnorr.getPublicKey(secret));
  const created_at = Math.floor(Date.now() / 1000);
  const id = hex(sha256(new TextEncoder().encode(JSON.stringify([0, pubkey, created_at, kind, tags, content]))));
  return { id, pubkey, created_at, kind, tags, content, sig: hex(schnorr.sign(bytes(id), secret)), secret };
}

let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };

async function relayRoundTrip() {
  const room = `trenches-CHK${Math.random().toString(36).slice(2, 8).toUpperCase()}`;
  const event = sign(25050, [['t', room], ['r', 'host']], JSON.stringify({ t: 'hello' }));
  let accepted = 0, heard = 0;
  await Promise.all(RELAYS.map((url) => new Promise((resolve) => {
    const ws = new WebSocket(url);
    const done = () => { try { ws.close(); } catch { /* */ } resolve(); };
    const timer = setTimeout(done, 8000);
    ws.onopen = () => {
      ws.send(JSON.stringify(['REQ', 'chk', { kinds: [25050], '#t': [room], since: event.created_at - 5 }]));
      ws.send(JSON.stringify(['EVENT', { id: event.id, pubkey: event.pubkey, created_at: event.created_at, kind: event.kind, tags: event.tags, content: event.content, sig: event.sig }]));
    };
    ws.onmessage = (e) => {
      const data = JSON.parse(String(e.data));
      if (data[0] === 'AUTH' && typeof data[1] === 'string') {
        const auth = sign(22242, [['relay', url], ['challenge', data[1]]], '');
        // AUTH must use the same key as... relays accept any signed AUTH.
        ws.send(JSON.stringify(['AUTH', { id: auth.id, pubkey: auth.pubkey, created_at: auth.created_at, kind: auth.kind, tags: auth.tags, content: auth.content, sig: auth.sig }]));
      }
      if (data[0] === 'OK' && data[1] === event.id) {
        if (data[2]) accepted++;
        else console.log(`relay refused ${url}: ${data[3] ?? ''}`);
      }
      if (data[0] === 'EVENT' && data[2]?.id === event.id) { heard++; clearTimeout(timer); done(); }
    };
    ws.onerror = () => { clearTimeout(timer); done(); };
  })));
  check('a signed event is accepted by a public relay', accepted > 0, `accepted ${accepted}`);
  check('a signed event comes back from a public relay', heard > 0, `heard ${heard}`);
}

async function pages(publish) {
  const here = path.dirname(fileURLToPath(import.meta.url));
  const web = path.resolve(here, '../../web');
  const require = createRequire(import.meta.url);
  let playwright;
  try { playwright = require('playwright'); } catch { playwright = require(path.join(execFileSync('npm', ['root', '-g']).toString().trim(), 'playwright')); }
  execFileSync('node', ['scripts/prepare.mjs', publish], { cwd: web, stdio: 'inherit' });
  const port = Number(process.env.PORT ?? 5195);
  const vite = spawn(path.join(web, 'node_modules/.bin/vite'), ['--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
  vite.on('exit', (code) => { if (code && !vite.killed) { console.error(`Vite did not start: is port ${port} taken?`); process.exit(1); } });
  try {
    for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise(r => setTimeout(r, 500)); } }
    const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
    const open = async (name) => {
      const page = await (await browser.newContext({ viewport: { width: 1000, height: 700 } })).newPage();
      await page.addInitScript(() => { window.requestAnimationFrame = (f) => setTimeout(() => f(performance.now()), 500); });
      const problems = [];
      page.on('pageerror', (e) => problems.push(`${name}: ${e.message}`));
      await page.goto(`http://localhost:${port}/?signal=nostr`);
      await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
      await page.click('[data-do=go-play]');
      await page.click('[data-do=against][data-id=online]');
      return { page, problems };
    };
    const a = await open('host'), b = await open('guest');
    await a.page.selectOption('[data-field=game]', 'melee');
    await a.page.click('[data-do=host]');
    await a.page.waitForSelector('[data-id=online-waiting]', { timeout: 60000 });
    const code = (await a.page.textContent('[data-id=online-waiting]')).replace(/^.*:\s*/, '').trim();
    check('Nostr host shows a code', /^[A-Z0-9]{4,12}$/.test(code), code);
    await b.page.fill('[data-field=code]', code);
    await b.page.click('[data-do=join]');
    await a.page.waitForFunction(() => !document.getElementById('menu') || document.getElementById('menu').style.display === 'none', null, { timeout: 90000 });
    await b.page.waitForFunction(() => !document.getElementById('menu') || document.getElementById('menu').style.display === 'none', null, { timeout: 90000 });
    check('both pages enter the match over Nostr', true);
    check('no page errors', a.problems.length + b.problems.length === 0, [...a.problems, ...b.problems].join(' | '));
    await browser.close();
  } catch (e) {
    check('Nostr peer match', false, e instanceof Error ? e.message : String(e));
  } finally {
    vite.kill();
  }
}

await relayRoundTrip();
if (process.argv[2]) await pages(path.resolve(process.argv[2]));
console.log(failures === 0 ? 'peer nostr: PASS' : `peer nostr: ${failures} FAIL`);
process.exit(failures === 0 ? 0 : 1);
