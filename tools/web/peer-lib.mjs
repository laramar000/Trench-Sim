// Shared by the player-hosting checks: the page on Vite, browsers, and stand-ins for the public services that introduce
// two pages (PeerJS's cloud and Nostr relays), so a check needs no network and can read and break what they carry.
// PORT sets the port; WEB another web/ folder.
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const web = path.resolve(process.env.WEB ?? path.join(path.dirname(fileURLToPath(import.meta.url)), '../../web'));
const require = createRequire(import.meta.url);
export const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

let failures = 0;
export const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };
export const finish = (name) => { console.log(failures === 0 ? `${name}: PASS` : `${name}: ${failures} FAIL`); process.exit(failures === 0 ? 0 : 1); };

export async function withPages(publish, defaultPort, work) {
  let playwright;
  try { playwright = require('playwright'); } catch { playwright = require(path.join(execFileSync('npm', ['root', '-g']).toString().trim(), 'playwright')); }
  if (!publish) throw new Error('Give the publish folder.');
  execFileSync('node', ['scripts/prepare.mjs', path.resolve(publish)], { cwd: web, stdio: 'inherit' });
  const port = Number(process.env.PORT ?? defaultPort), base = `http://localhost:${port}/`;
  const vite = spawn(path.join(web, 'node_modules/.bin/vite'), ['--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
  vite.on('exit', (code) => { if (code && !vite.killed) { console.error(`Vite did not start: is port ${port} taken?`); process.exit(1); } });
  let browser;
  try {
    for (let i = 0; i < 60; i++) { try { await fetch(base); break; } catch { await sleep(500); } }
    browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
    await work(browser, base);
  } catch (e) {
    check('the check ran to its end', false, e instanceof Error ? e.message : String(e));
  } finally {
    await browser?.close();
    vite.kill();
  }
}

// The public services. text holds everything they were given; block (a list of 'peerjs', 'nostr') cuts a page off from some.
export async function services() {
  const noble = (file) => import(pathToFileURL(path.join(web, 'node_modules/@noble', file)).href);
  const { schnorr } = await noble('curves/secp256k1.js'), { sha256 } = await noble('hashes/sha2.js'), { hexToBytes, bytesToHex } = await noble('hashes/utils.js');
  const names = new Map(), subs = new Set(), open = new Set();
  // block is read at each connection: cut off a page in play by filling its list, then drop() what it has open.
  const hub = { names, text: [], unsigned: 0, drop(block) { for (const o of open) if (o.block === block) o.ws.close(); }, async attach(ctx, block = []) {
    await ctx.routeWebSocket(/0\.peerjs\.com/, (ws) => {
      if (block.includes('peerjs')) { ws.close(); return; }
      const id = new URL(ws.url()).searchParams.get('id'), mine = { ws, block };
      open.add(mine);
      hub.text.push(ws.url());
      if (names.has(id)) { ws.send(JSON.stringify({ type: 'ID-TAKEN', payload: { msg: 'ID is taken' } })); ws.close(); return; }
      names.set(id, ws);
      ws.send(JSON.stringify({ type: 'OPEN' }));
      ws.onMessage((m) => {
        const d = JSON.parse(m);
        if (d.type === 'HEARTBEAT') return;
        hub.text.push(String(m));
        names.get(d.dst)?.send(JSON.stringify({ ...d, src: id }));
      });
      // The real service keeps a name for a while after its page is gone.
      ws.onClose(() => { open.delete(mine); setTimeout(() => { if (names.get(id) === ws) names.delete(id); }, 5000); });
    });
    await ctx.routeWebSocket(/damus|nos\.lol|primal/, (ws) => {
      if (block.includes('nostr')) { ws.close(); return; }
      const sub = { url: ws.url(), ws, block, id: '', tag: '' };
      open.add(sub);
      ws.onClose(() => { subs.delete(sub); open.delete(sub); });
      ws.onMessage((m) => {
        hub.text.push(String(m));
        const [what, a, b] = JSON.parse(m);
        if (what === 'REQ') { sub.id = a; sub.tag = b['#t'][0]; subs.add(sub); return; }
        if (what !== 'EVENT') return;
        const id = sha256(new TextEncoder().encode(JSON.stringify([0, a.pubkey, a.created_at, a.kind, a.tags, a.content])));
        if (bytesToHex(id) !== a.id || !schnorr.verify(hexToBytes(a.sig), id, hexToBytes(a.pubkey))) { hub.unsigned++; return; }
        for (const s of subs) if (s.url === sub.url && a.tags.some((t) => t[0] === 't' && t[1] === s.tag)) s.ws.send(JSON.stringify(['EVENT', s.id, a]));
      });
    });
  } };
  return hub;
}

// A player's page on the Online screen. window.links holds its data channels, window.got what came in on them.
export async function player(browser, base, name, { hub, block, query = '', init } = {}) {
  const ctx = await browser.newContext({ viewport: { width: 1000, height: 700 } });
  await hub?.attach(ctx, block);
  let page;
  const p = { ctx, name, problems: [], get page() { return page; }, set page(other) { page = other; } };
  // A new tab of this player's browser, with what the browser keeps; the one before stays as it is.
  p.open = async () => {
    page = await ctx.newPage();
    await page.addInitScript(() => {
      window.requestAnimationFrame = (f) => setTimeout(() => f(performance.now()), 500);
      window.links = []; window.got = [];
      const keep = (ch) => { window.links.push(ch); ch.addEventListener('message', (e) => window.got.push(String(e.data))); };
      const Real = RTCPeerConnection;
      window.RTCPeerConnection = class extends Real {
        constructor(c) { super(c); this.addEventListener('datachannel', (e) => keep(e.channel)); }
        createDataChannel(...a) { const ch = super.createDataChannel(...a); keep(ch); return ch; }
      };
    });
    if (init) await page.addInitScript(init);
    page.on('pageerror', (e) => p.problems.push(`${name}: ${e.message}`));
    await page.goto(base + query);
    await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
  };
  p.online = async () => {
    await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
    await page.click('[data-do=go-play]');
    await page.click('[data-do=against][data-id=online]');
  };
  p.host = async () => {
    await page.selectOption('[data-field=game]', 'melee');
    await page.click('[data-do=host]');
    await page.waitForSelector('[data-id=online-waiting]', { timeout: 60000 });
    return (await page.textContent('[data-id=online-waiting]')).replace(/^.*:\s*/, '').trim();
  };
  p.join = async (code) => { await page.fill('[data-field=code]', code); await page.click('[data-do=join]'); };
  // One step by this page's player (a decision, a model deployed, or a model that takes no action); null when it is not their move.
  p.step = () => page.evaluate(async () => {
    const t = window.trenches, v = t.view, was = v.log.length;
    if (!v.yourMove) return null;
    const hint = v.hints.find((h) => h.decision);
    const began = performance.now();
    if (hint) await t.act({ a: 'hint', i: hint.index });
    else if (v.phase !== 'Deployment') {
      const m = v.scene.models.find((x) => x.yours && x.eligible);
      if (m) await t.act({ a: 'click', x: m.x, y: m.y });
      const pass = t.view.bar.items.find((i) => i.label === 'Take no action');
      if (pass) await t.act({ a: 'bar', i: pass.index });
    }
    else {
      if (v.mode !== 'Place') await t.act({ a: 'key', k: 'l' });
      const zone = t.view.scene.zones.find((z) => z.seatLetter === v.seat).area, n = v.scene.models.length;
      await t.act({ a: 'click', x: zone.x0 + zone.width / 2, y: 8 + 3 * n });
    }
    return { fresh: t.view.log.length > was, ms: Math.round(performance.now() - began) };
  });
  p.reload = async () => { await page.reload(); await p.online(); };
  p.inMatch = (ms = 90000) => page.waitForFunction(() => document.getElementById('menu').style.display === 'none', null, { timeout: ms }).then(() => true, () => false);
  // The words under the join box, once there is an answer to the last click.
  p.note = async (ms = 60000) => {
    await page.waitForFunction(() => { const t = document.querySelector('[data-id=online-note]')?.textContent ?? ''; return t && !/…$/.test(t); }, null, { timeout: ms }).catch(() => {});
    return (await page.textContent('[data-id=online-note]').catch(() => '')) ?? '';
  };
  p.status = () => page.evaluate(() => JSON.parse(window.trenches.host.OnlineStatus() || '{}'));
  p.kept = () => page.evaluate(() => { const s = window.trenches.host.PeerSnapshot(''); const k = s.startsWith('{') ? JSON.parse(s) : {}; return { seed: k.seed, rolls: k.rolls, journal: k.journal?.length ?? 0 }; });
  await p.open();
  await p.online();
  return p;
}
