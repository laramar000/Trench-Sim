// Page check for the web client (docs/web.md, P2): node tools/web/page-check.mjs <publish-dir> [scenario]
// Fills web/public from the publish output, serves the page with Vite, opens it in Chromium (Playwright) and checks that the
// board came up: the engine loaded, every model has its figure, no script or shader errors, the canvas is not blank.
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const web = path.resolve(here, '../../web');
const publish = path.resolve(process.argv[2] ?? '');
const scenario = process.argv[3] ?? 'ranged';
const require = createRequire(import.meta.url);
let playwright;
try { playwright = require('playwright'); } catch { playwright = require(path.join(execFileSync('npm', ['root', '-g']).toString().trim(), 'playwright')); }

execFileSync('node', ['scripts/prepare.mjs', publish], { cwd: web, stdio: 'inherit' });
const port = 5199;
const vite = spawn('npx', ['vite', '--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };
try {
  for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise(r => setTimeout(r, 500)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 1280, height: 800 } });
  const problems = [];
  page.on('pageerror', e => problems.push(e.message));
  page.on('console', m => { if (m.type() === 'error') problems.push(m.text()); });
  await page.goto(`http://localhost:${port}/?scenario=${scenario}`);
  let started = true;
  try { await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 }); } catch { started = false; }
  check('the page starts the engine and draws a board', started, started ? '' : await page.textContent('#status'));
  if (started) {
    await page.waitForTimeout(1500);
    const stats = await page.evaluate(() => ({ ...window.trenches.board.stats }));
    check('every model has its figure', stats.models > 0 && stats.figures >= stats.models && stats.plain === 0, JSON.stringify(stats));
    const shot = await page.screenshot();
    const png = await page.evaluate(async (b64) => {
      const img = new Image(); img.src = 'data:image/png;base64,' + b64; await img.decode();
      const c = document.createElement('canvas'); c.width = img.width; c.height = img.height; const g = c.getContext('2d'); g.drawImage(img, 0, 0);
      const d = g.getImageData(0, 0, c.width, c.height).data; const seen = new Set();
      for (let i = 0; i < d.length; i += 4 * 97) seen.add((d[i] >> 4) * 256 + (d[i + 1] >> 4) * 16 + (d[i + 2] >> 4));
      return seen.size;
    }, shot.toString('base64'));
    check('the picture is not blank', png > 40, `${png} distinct colours`);
  }
  const real = problems.filter(p => !/GPU stall|ReadPixels|vite/i.test(p));
  check('no script or shader errors', real.length === 0, real.slice(0, 3).join(' | '));
  await browser.close();
} finally {
  vite.kill();
}
console.log(failures === 0 ? 'page check: PASS' : `page check: ${failures} FAIL`);
process.exit(failures === 0 ? 0 : 1);
