// Release check: node tools/web/release-check.mjs [release-dir]
// Serves the release folder from a sub-folder of a plain static server (the way a real host would), opens the page in a
// browser and checks it loads the engine, the rules content and the art from there, shows a table and plays a command.
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const web = path.resolve(here, '../../web');
const release = path.resolve(process.argv[2] ?? path.join(web, 'release'));
const require = createRequire(import.meta.url);
let playwright;
try { playwright = require('playwright'); } catch { playwright = require(path.join(execFileSync('npm', ['root', '-g']).toString().trim(), 'playwright')); }
const site = fs.mkdtempSync(path.join(os.tmpdir(), 'trench-site-'));
fs.mkdirSync(path.join(site, 'games'));
fs.symlinkSync(release, path.join(site, 'games/trenches'), 'dir');
const port = 5197;
const server = spawn('node', [path.join(web, 'scripts/serve.mjs'), site, String(port)], { stdio: 'ignore' });
let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };
try {
  for (let i = 0; i < 40; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise(r => setTimeout(r, 250)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 1000, height: 700 } });
  const problems = [], missing = [];
  page.on('pageerror', e => problems.push(e.message));
  page.on('console', m => { if (m.type() === 'error') problems.push(m.text()); });
  page.on('response', r => { if (r.status() >= 400) missing.push(`${r.status()} ${r.url()}`); });
  const t0 = Date.now();
  await page.goto(`http://localhost:${port}/games/trenches/?scenario=melee&seed=7&bot=30`);
  await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
  check('the page loads from a sub-folder', true, `${((Date.now() - t0) / 1000).toFixed(1)} s`);
  const view = await page.evaluate(async () => {
    const t = window.trenches;
    const before = t.view.scene.models.length;
    await t.host.GameBot(2);
    const v = await t.act({ a: 'hover', x: 1, y: 1 });
    return { models: before, after: v.scene.models.length, figures: t.board.animator.units.size };
  });
  check('a table with models is drawn', view.models > 0 && view.figures > 0, JSON.stringify(view));
  check('nothing is missing (no 4xx)', missing.length === 0, missing.slice(0, 3).join(' | '));
  check('no script errors', problems.length === 0, problems.slice(0, 3).join(' | '));
  await browser.close();
} finally { server.kill(); fs.rmSync(site, { recursive: true, force: true }); }
console.log(failures ? `FAILED ${failures}` : 'ALL PASS');
process.exit(failures ? 1 : 0);
