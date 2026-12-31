// Random battlefield check (docs/maps.md): node tools/web/random-map-check.mjs <publish-dir>
// Every scenario's button makes a map that is drawn from above; rolling again gives another; a hot-seat match and an online
// match (a real server, two pages, one closed and rejoined) are played on exactly the map that was shown.
// Needs a built server: dotnet build src/Match.Server -c Release.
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
const shots = process.argv[3];
const require = createRequire(import.meta.url);
let playwright;
try { playwright = require('playwright'); } catch { playwright = require(path.join(execFileSync('npm', ['root', '-g']).toString().trim(), 'playwright')); }
execFileSync('node', ['scripts/prepare.mjs', publish], { cwd: web, stdio: 'inherit' });
const dll = fs.readdirSync(path.join(root, 'src/Match.Server/bin/Release')).map((d) => path.join(root, 'src/Match.Server/bin/Release', d, 'Match.Server.dll')).find((p) => fs.existsSync(p));
if (!dll) throw new Error('Build the server first: dotnet build src/Match.Server -c Release');
const data = fs.mkdtempSync(path.join(os.tmpdir(), 'trench-server-'));
const serverPort = 5187, pagePort = 5188;
const server = spawn('dotnet', [dll, '--port', String(serverPort), '--data', data], { stdio: 'ignore' });
const vite = spawn(path.join(web, 'node_modules/.bin/vite'), ['--port', String(pagePort), '--strictPort'], { cwd: web, stdio: 'ignore' });
vite.on('exit', (code) => { if (code && !vite.killed) { console.error(`Vite did not start: is port ${pagePort} taken?`); process.exit(1); } });
let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };
try {
  for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${pagePort}/`); break; } catch { await new Promise(r => setTimeout(r, 500)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const problems = [];
  const open = async (name) => {
    const page = await (await browser.newContext({ viewport: { width: 1000, height: 760 } })).newPage();
    // Two live tables drawn in software starve each other; this check is not about the drawing.
    await page.addInitScript(() => { window.requestAnimationFrame = (f) => setTimeout(() => f(performance.now()), 500); });
    page.on('pageerror', e => problems.push(`${name}: ${e.message}`));
    page.on('console', m => { if (m.type() === 'error') problems.push(`${name}: ${m.text()}`); });
    await ready(page, () => page.goto(`http://localhost:${pagePort}/?dev`));
    return page;
  };
  const ready = async (page, load) => { await load(); await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 }); };
  const chosen = (p) => p.evaluate(() => ({ map: document.getElementById('mapview')?.dataset.map ?? null, name: document.getElementById('mapview')?.getAttribute('aria-label'), rects: document.querySelectorAll('#mapview rect').length, drawn: document.getElementById('mapview')?.innerHTML }));
  const rolled = async (p) => {
    await p.evaluate(() => {
      window.sawGenerating = false;
      new MutationObserver(() => { if (document.querySelector('[data-id=generating]')) window.sawGenerating = true; }).observe(document.body, { childList: true, subtree: true });
    });
    await p.click('[data-do=random-map]');
    await p.waitForFunction(() => /^generated-/.test(document.getElementById('mapview')?.dataset.map ?? '') && !document.querySelector('[data-id=generating]'), null, { timeout: 30000 });
    return p.evaluate(() => window.sawGenerating);
  };
  const playing = (p) => p.waitForFunction(() => document.body.classList.contains('playing') && window.trenches.view?.scene, null, { timeout: 60000 });
  // Whether the match's table is the one drawn from above: every rectangle the same.
  const same = (p, scenario, map) => p.evaluate(([s, m]) => {
    const text = (rects) => rects.map((r) => r.map((n) => n.toFixed(2)).join()).sort().join(' ');
    const shown = text(JSON.parse(window.trenches.host.MapPreview(s, m)).pieces.flatMap((x) => x.rects));
    return shown.length > 0 && shown === text(window.trenches.view.scene.terrain.flatMap((t) => (t.parts?.length ? t.parts : [t.area]).map((r) => [r.x0, r.y0, r.x1, r.y1])));
  }, [scenario, map]);

  const a = await open('one');
  await a.click('[data-do=go-play]');
  const own = await chosen(a);
  check('the scenario\'s own map is shown from above', own.map === '' && own.rects > 5, String(own.name));
  check('one obvious button', (await a.textContent('[data-do=random-map]')) === 'Random battlefield');
  const scenarios = await a.evaluate(() => [...document.querySelectorAll('[data-field=game] option')].map((o) => o.value)); // every size shares its game's maps
  const slow = [];
  for (const scenario of scenarios) {
    await a.selectOption('[data-field=game]', scenario);
    const t0 = Date.now();
    const said = await rolled(a);
    const one = await chosen(a);
    slow.push(Date.now() - t0);
    await rolled(a);
    const two = await chosen(a);
    check(`${scenario}: a random battlefield, and another when rolled again`, said && /^generated-.*-v\d+-\d+$/.test(one.map) && one.rects > 10 && one.map !== two.map && one.drawn !== two.drawn, `${one.map} ${one.name} | ${two.name}`);
  }
  console.log(`one roll: at most ${Math.max(...slow)} ms`);
  await a.selectOption('[data-field=map]', '');
  check('the scenario\'s own map can be picked again', (await chosen(a)).map === '');

  // Hot-seat, on the map shown; the choice survives a reload.
  await a.selectOption('[data-field=game]', 'melee-trench-warfare');
  await rolled(a);
  const shown = await chosen(a);
  await ready(a, () => a.reload());
  await a.click('[data-do=go-play]');
  check('the map is still chosen after a reload', (await chosen(a)).map === shown.map, shown.map);
  if (shots) await a.screenshot({ path: path.join(shots, 'random-play.png') });
  await a.click('[data-do=against][data-id=screen]');
  await a.click('[data-do=start]');
  await playing(a);
  check('the hot-seat match is on the map that was shown', await same(a, 'melee-trench-warfare', shown.map), shown.map);
  if (shots) { await a.waitForTimeout(3000); await a.screenshot({ path: path.join(shots, 'random-match.png') }); }
  await a.evaluate(() => { for (let i = 0; i < 2 && document.body.classList.contains('playing'); i++) document.getElementById('tomenu').click(); });

  // Online: the host rolls, both see the same table, and so does the guest after closing the page and rejoining.
  const b = await open('two');
  await a.click('[data-do=go-play]');
  await a.click('[data-do=against][data-id=online]');
  await a.selectOption('[data-field=game]', 'melee');
  await rolled(a);
  const hosted = await chosen(a);
  await a.fill('[data-field=url]', `ws://localhost:${serverPort}/match`);
  if (shots) await a.screenshot({ path: path.join(shots, 'random-online.png') });
  await a.click('[data-do=host]');
  await a.waitForSelector('[data-id=online-waiting]', { timeout: 30000 });
  check('the map cannot be rolled while the code is out', (await a.locator('[data-do=random-map]:enabled, select[data-field]:enabled, [data-do=against]:enabled').count()) === 0);
  const code = (await a.textContent('[data-id=online-waiting]')).replace(/^.*:\s*/, '').trim();
  const toConnect = async () => { await b.click('[data-do=go-play]'); await b.click('[data-do=against][data-id=online]'); };
  await toConnect();
  await b.fill('[data-field=url]', `ws://localhost:${serverPort}/match`);
  await b.fill('[data-field=code]', code);
  await b.click('[data-do=join]');
  await Promise.all([playing(a), playing(b)]);
  const whole = (p) => p.evaluate(() => JSON.stringify(window.trenches.view.scene.terrain));
  const [ta, tb] = [await whole(a), await whole(b)];
  check('both players have the same table', ta === tb && await same(a, 'melee', hosted.map), hosted.map);
  await ready(b, () => b.reload());
  await toConnect();
  await b.click('[data-do=rejoin-saved]');
  await playing(b);
  check('the rejoined player has the same table', await whole(b) === ta);
  const real = problems.filter(p => !/GPU stall|ReadPixels|vite/i.test(p));
  check('no script errors', real.length === 0, real.slice(0, 3).join(' | '));
  await browser.close();
} finally { vite.kill(); server.kill(); fs.rmSync(data, { recursive: true, force: true }); }
console.log(failures ? `FAILED ${failures}` : 'ALL PASS');
process.exit(failures ? 1 : 0);
