// Draws the page's interface art in Chromium and writes it to web/src/skin/img (docs/art-pipeline.md, "Interface art"):
//   node tools/art/ui/bake.mjs [figure.png] [names...]
// The figure is our heavy infantry lit from below (figure.js); without a picture it is drawn from the page's models (needs web/public
// filled: web/scripts/prepare.mjs). Names: only those pictures.
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url)), web = path.resolve(here, '../../../web'), out = path.join(web, 'src/skin/img');
const require = createRequire(import.meta.url);
let playwright;
try { playwright = require('playwright'); } catch { playwright = require(path.join(execFileSync('npm', ['root', '-g']).toString().trim(), 'playwright')); }
const args = process.argv.slice(2), given = args[0]?.endsWith('.png') ? args.shift() : null;
const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
let figure = given && `data:image/png;base64,${fs.readFileSync(given).toString('base64')}`;
if (!figure) {
  const port = Number(process.env.PORT ?? 5246), vite = spawn(path.join(web, 'node_modules/.bin/vite'), ['--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
  try {
    for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise((r) => setTimeout(r, 500)); } }
    const page = await browser.newPage();
    await page.goto(`http://localhost:${port}/licences.txt`);
    await page.addScriptTag({ content: fs.readFileSync(path.join(here, 'figure.js'), 'utf8') });
    figure = await page.evaluate(() => window.figure('Mechanized Heavy Infantry', ['machine-gun'], 1100));
  } finally { vite.kill(); }
}
const page = await browser.newPage();
page.on('pageerror', (e) => console.error(e.message));
const font = fs.readFileSync(path.join(web, 'src/skin/fonts/PirataOne.woff2')).toString('base64');
await page.setContent(`<style>@font-face{font-family:Pi;src:url(data:font/woff2;base64,${font})}</style><p style="font-family:Pi">Trenches</p>`);
await page.evaluate(() => document.fonts.load('20px Pi'));
await page.addScriptTag({ content: ['materials.js', 'shapes.js', 'poster.js', 'grim.js', 'bake.js'].map((f) => fs.readFileSync(path.join(here, f), 'utf8')).join('\n') + '\nwindow.BAKE = BAKE;' });
fs.mkdirSync(out, { recursive: true });
for (const [name, phone] of await page.evaluate(() => Object.entries(BAKE).map(([n, b]) => [n, b[1] > 0]))) {
  if (args.length && !args.includes(name)) continue;
  for (const small of phone ? [false, true] : [false]) {
    const data = await page.evaluate(([n, s, f]) => window.bake(n, s, f), [name, small, figure]);
    const file = path.join(out, `${name}${small ? '-phone' : ''}.webp`), bytes = Buffer.from(data.split(',')[1], 'base64');
    fs.writeFileSync(file, bytes);
    console.log(`${path.basename(file)} ${(bytes.length / 1024).toFixed(0)} KB`);
  }
}
await browser.close();
