// Page features check: node tools/web/setup-check.mjs <publish-dir> [picture-folder]
// Placing the terrain in turns with real clicks (U199), and the tables with hills, banks and the Dragon (U196-U198): they draw and the bots play on them.
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const web = path.resolve(here, '../../web');
const publish = path.resolve(process.argv[2] ?? '');
const pictures = process.argv[3];
const require = createRequire(import.meta.url);
let playwright;
try { playwright = require('playwright'); } catch { playwright = require(path.join(execFileSync('npm', ['root', '-g']).toString().trim(), 'playwright')); }
execFileSync('node', ['scripts/prepare.mjs', publish], { cwd: web, stdio: 'inherit' });
const port = Number(process.env.PORT ?? 5188);
const vite = spawn(path.join(web, 'node_modules/.bin/vite'), ['--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
vite.on('exit', (code) => { if (code && !vite.killed) { console.error(`Vite did not start: is port ${port} taken?`); process.exit(1); } });
let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };
try {
  for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise(r => setTimeout(r, 500)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 1000, height: 700 } });
  const problems = [];
  page.on('pageerror', e => problems.push(e.message));
  page.on('console', m => { if (m.type() === 'error') problems.push(m.text()); });
  const open = async (query) => {
    await page.goto(`http://localhost:${port}/?seed=7&${query}`);
    await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 180000 });
    await page.waitForTimeout(800);
  };
  const shot = async (name) => { if (pictures) await page.screenshot({ path: path.join(pictures, `${name}.png`) }); };

  await open('scenario=ranged&map=place-crossfire');
  const start = await page.evaluate(() => ({ pieces: window.trenches.view.placing?.pieces.map((p) => p.name), terrain: window.trenches.view.scene.terrain.length }));
  check('the first player is asked for a piece', start.pieces?.length === 3 && start.terrain === 5, JSON.stringify(start));
  await page.click('#mines button:has-text("Wall 6")');
  await page.click('#mines button:has-text("Turn")');
  const spot = await page.evaluate(() => { const b = window.trenches.board, p = b.project(26.5, 0, 18); return p; });
  await page.mouse.move(spot.x - 3, spot.y); await page.mouse.move(spot.x, spot.y);
  await page.waitForFunction(() => window.trenches.view.placing?.ghost, null, { timeout: 20000 });
  const ghost = await page.evaluate(() => window.trenches.view.placing);
  check('the piece shows under the pointer, turned', !ghost.ghostRefusal && ghost.ghost.x1 - ghost.ghost.x0 === 1 && ghost.ghost.y1 - ghost.ghost.y0 === 6, JSON.stringify(ghost.ghost));
  await shot('placing');
  await page.mouse.click(spot.x, spot.y);
  await page.waitForFunction(() => window.trenches.view.scene.terrain.length === 6, null, { timeout: 30000 });
  check('a click sets it down', true);
  await page.waitForFunction(() => window.trenches.view.placing, null, { timeout: 30000 });
  await page.click('#mines button:has-text("No more")');
  await page.waitForFunction(() => window.trenches.view.placing, null, { timeout: 30000 });
  await page.waitForTimeout(500);
  await page.click('#mines button:has-text("No more")');
  await page.waitForFunction(() => !window.trenches.view.placing && window.trenches.view.phase === 'Deployment', null, { timeout: 30000 });
  check('both stop and the match goes on', true, await page.evaluate(() => window.trenches.view.pending));

  for (const [name, query] of [['placed by bots', 'scenario=ranged&map=place-crossfire&bot=60'], ['high hills', 'scenario=melee&map=high-hills&bot=60'],
    ['armoured train', 'scenario=ranged-armoured-train&bot=60'], ['dragon hunt', 'scenario=melee-dragon-hunt&bot=60']]) {
    await open(query);
    const v = await page.evaluate(() => ({ models: window.trenches.view.scene.models.length, placing: !!window.trenches.view.placing, phase: window.trenches.view.phase }));
    check(`${name}: the table draws and the bots play on it`, v.models > 0 && !v.placing, JSON.stringify(v));
    await shot(name.replace(/ /g, '-'));
  }
  check('no script or shader errors', problems.length === 0, problems.slice(0, 3).join(' | '));
  await browser.close();
} finally { vite.kill(); }
process.exit(failures ? 1 : 0);
