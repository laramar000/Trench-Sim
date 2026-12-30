// Two pages, copy-and-paste introduction: node tools/web/peer-paste-check.mjs <publish-dir>
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const web = path.resolve(here, '../../web');
const publish = path.resolve(process.argv[2] ?? '');
const require = createRequire(import.meta.url);
let playwright;
try { playwright = require('playwright'); } catch { playwright = require(path.join(execFileSync('npm', ['root', '-g']).toString().trim(), 'playwright')); }
execFileSync('node', ['scripts/prepare.mjs', publish], { cwd: web, stdio: 'inherit' });
const port = Number(process.env.PORT ?? 5196);
const vite = spawn(path.join(web, 'node_modules/.bin/vite'), ['--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
vite.on('exit', (code) => { if (code && !vite.killed) { console.error(`Vite did not start: is port ${port} taken?`); process.exit(1); } });
let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };
try {
  for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise(r => setTimeout(r, 500)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const open = async (name) => {
    const page = await (await browser.newContext({ viewport: { width: 1000, height: 700 } })).newPage();
    await page.addInitScript(() => { window.requestAnimationFrame = (f) => setTimeout(() => f(performance.now()), 500); });
    const problems = [];
    page.on('pageerror', (e) => problems.push(`${name}: ${e.message}`));
    await page.goto(`http://localhost:${port}/`);
    await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
    await page.click('[data-do=go-play]');
    await page.click('[data-do=against][data-id=online]');
    return { page, problems };
  };
  const a = await open('host'), b = await open('guest');
  await a.page.selectOption('[data-field=game]', 'melee');
  await a.page.click('[data-do=host-paste]');
  await a.page.waitForSelector('[data-id=paste-blob]', { timeout: 60000 });
  const offer = await a.page.inputValue('[data-id=paste-blob]');
  check('host paste shows an offer', offer.length > 40, `${offer.length} chars`);
  await b.page.fill('[data-field=paste]', offer);
  await b.page.click('[data-do=join-paste]');
  await b.page.waitForSelector('[data-id=paste-blob]', { timeout: 60000 });
  const answer = await b.page.inputValue('[data-id=paste-blob]');
  check('guest paste shows a reply', answer.length > 40 && answer !== offer, `${answer.length} chars`);
  await a.page.fill('[data-field=paste]', answer);
  await a.page.click('[data-do=paste-reply]');
  await a.page.waitForFunction(() => !document.getElementById('menu') || document.getElementById('menu').style.display === 'none', null, { timeout: 90000 });
  await b.page.waitForFunction(() => !document.getElementById('menu') || document.getElementById('menu').style.display === 'none', null, { timeout: 90000 });
  check('both pages enter the match by copy and paste', true);
  check('no page errors', a.problems.length + b.problems.length === 0, [...a.problems, ...b.problems].join(' | '));
  await browser.close();
} catch (e) {
  check('paste match', false, e instanceof Error ? e.message : String(e));
} finally {
  vite.kill();
}
console.log(failures === 0 ? 'peer paste: PASS' : `peer paste: ${failures} FAIL`);
process.exit(failures === 0 ? 0 : 1);
