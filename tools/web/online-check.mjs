// Online check (docs/web.md, P8): node tools/web/online-check.mjs <publish-dir>
// Starts a real match server, opens two pages (two players), one hosts and one joins by the code, and checks that each
// sees the other's moves through the server. Needs a built server: dotnet build src/Match.Server -c Release.
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '../..');
const web = path.join(root, 'web');
const publish = path.resolve(process.argv[2] ?? '');
const require = createRequire(import.meta.url);
let playwright;
try { playwright = require('playwright'); } catch { playwright = require(path.join(execFileSync('npm', ['root', '-g']).toString().trim(), 'playwright')); }
execFileSync('node', ['scripts/prepare.mjs', publish], { cwd: web, stdio: 'inherit' });

const dll = fs.readdirSync(path.join(root, 'src/Match.Server/bin/Release')).map((d) => path.join(root, 'src/Match.Server/bin/Release', d, 'Match.Server.dll')).find((p) => fs.existsSync(p));
if (!dll) throw new Error('Build the server first: dotnet build src/Match.Server -c Release');
const data = fs.mkdtempSync(path.join(os.tmpdir(), 'trench-server-'));
const serverPort = 5191, pagePort = 5192;
const server = spawn('dotnet', [dll, '--port', String(serverPort), '--data', data], { stdio: 'ignore' });
const vite = spawn('npx', ['vite', '--port', String(pagePort), '--strictPort'], { cwd: web, stdio: 'ignore' });
let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };
try {
  for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${pagePort}/`); break; } catch { await new Promise(r => setTimeout(r, 500)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const problems = [];
  const open = async (name) => {
    const page = await (await browser.newContext({ viewport: { width: 1000, height: 700 } })).newPage();
    page.on('pageerror', e => problems.push(`${name}: ${e.message}`));
    page.on('console', m => { if (m.type() === 'error' && !/ws:\/\/localhost:1\//.test(m.text())) problems.push(`${name}: ${m.text()}`); });
    await page.goto(`http://localhost:${pagePort}/`);
    await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
    await page.click('[data-do=go-online]');
    await page.fill('[data-field=url]', `ws://localhost:${serverPort}/match`);
    return page;
  };
  const a = await open('host'), b = await open('guest');
  // Problems are said in words, and the page stays usable.
  await b.fill('[data-field=code]', 'NOSUCHCODE');
  await b.click('[data-do=join]');
  await b.waitForFunction(() => /./.test(document.querySelector('[data-id=online-note]')?.textContent ?? '') && !/Joining/.test(document.querySelector('[data-id=online-note]').textContent), null, { timeout: 30000 });
  check('a wrong code is refused in words', /\S/.test(await b.textContent('[data-id=online-note]')), await b.textContent('[data-id=online-note]'));
  await b.fill('[data-field=url]', 'ws://localhost:1/match');
  await b.fill('[data-field=code]', 'ABCD');
  await b.click('[data-do=join]');
  await b.waitForFunction(() => /Could not reach/.test(document.querySelector('[data-id=online-note]')?.textContent ?? ''), null, { timeout: 30000 });
  check('an unreachable server is said in words', true);
  await b.fill('[data-field=url]', `ws://localhost:${serverPort}/match`);
  await a.selectOption('[data-field=scenario]', 'melee');
  await a.click('[data-do=host]');
  await a.waitForSelector('[data-id=online-waiting]', { timeout: 30000 });
  const code = (await a.textContent('[data-id=online-waiting]')).replace(/^.*:\s*/, '').trim();
  check('hosting shows a code', /^[A-Z0-9]{4,12}$/.test(code), code);
  await b.fill('[data-field=code]', code);
  await b.click('[data-do=join]');
  const playing = (p) => p.waitForFunction(() => document.body.classList.contains('playing') && window.trenches.view?.scene, null, { timeout: 60000 });
  await Promise.all([playing(a), playing(b)]);
  const seats = await Promise.all([a, b].map((p) => p.evaluate(() => ({ seat: window.trenches.view.seat, models: window.trenches.view.scene.models.length, connected: window.trenches.view.connected }))));
  check('both players are in the match', seats.every((s) => s.connected) && seats[0].seat !== seats[1].seat, JSON.stringify(seats));
  check('both see the same table', seats[0].models === seats[1].models, `${seats[0].models}`);

  // Each player acts when it is their move (a decision, then placing models by table position); the other player must
  // see every model that is placed, through the server.
  const players = [a, b];
  let placed = 0;
  for (let round = 0; round < 40 && placed < 6; round++) {
    const views = await Promise.all(players.map((p) => p.evaluate(() => window.trenches.view)));
    const i = views.findIndex((v) => v.yourMove && !v.ended);
    if (i < 0) { await a.waitForTimeout(400); continue; }
    const v = views[i], mover = players[i];
    const decision = v.hints.findIndex((h) => h.decision);
    if (decision >= 0) { await mover.evaluate((n) => window.trenches.act({ a: 'hint', i: n }), decision); continue; }
    if (v.mode !== 'Place') { await mover.evaluate(() => window.trenches.act({ a: 'bar', i: 0 })); continue; }
    const zone = v.scene.zones.find((z) => z.seatLetter === v.seat).area;
    const n = v.scene.models.filter((m) => m.seat === (v.seat === 'A' ? 'one' : 'two')).length;
    const x = zone.x0 + zone.width / 2, y = 18 + 3 * (n % 2 ? 1 : -1) * Math.ceil(n / 2);
    await mover.evaluate(([x, y]) => window.trenches.act({ a: 'hover', x, y }), [x, y]);
    const after = await mover.evaluate(([x, y]) => window.trenches.act({ a: 'click', x, y }), [x, y]);
    if (after.scene.models.length > v.scene.models.length) {
      placed++;
      const other = players[1 - i];
      let seen = false;
      for (let k = 0; k < 20 && !seen; k++) { seen = (await other.evaluate(() => window.trenches.view.scene.models.length)) >= after.scene.models.length; if (!seen) await other.waitForTimeout(250); }
      if (!seen) { check('the other player sees each placed model', false, `after ${placed}`); break; }
    }
  }
  check('models are placed by both players and each reaches the other', placed >= 6, `${placed} placed`);
  const gone = await a.evaluate(() => { document.getElementById('tomenu').click(); return true; });
  void gone;
  check('no script errors', problems.length === 0, problems.slice(0, 3).join(' | '));
  await browser.close();
} finally { vite.kill(); server.kill(); fs.rmSync(data, { recursive: true, force: true }); }
console.log(failures ? `FAILED ${failures}` : 'ALL PASS');
process.exit(failures ? 1 : 0);
