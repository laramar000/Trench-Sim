// Aim view check for the web page: node tools/web/aim-check.mjs <publish-dir>
// With a model choosing a target, the aim button shows; the backquote key (or the button) puts the camera over the shooter's
// shoulder, looking at the target, with a cross-hair on it; the arrow keys change target; Esc (or the button again) gives the
// old camera back and the shot is still waiting to be sent.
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
const port = Number(process.env.PORT ?? 5192);
const vite = spawn(path.join(web, 'node_modules/.bin/vite'), ['--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
vite.on('exit', (code) => { if (code && !vite.killed) { console.error(`Vite did not start: is port ${port} taken?`); process.exit(1); } });
let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };
try {
  for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise(r => setTimeout(r, 500)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 1280, height: 720 } });
  const problems = [];
  page.on('pageerror', e => problems.push(e.message));
  await page.goto(`http://localhost:${port}/?scenario=ranged&seed=7&bot=40`);
  await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
  await page.evaluate(() => { const s = document.getElementById('anim'); s.value = 'off'; s.dispatchEvent(new Event('change')); });
  const staged = await page.evaluate(async () => {
    const t = window.trenches; let v = t.view;
    for (let i = 0; i < 60; i++) {
      if (v.activation) {
        const id = /\((\w+)\)/.exec(v.activation)?.[1];
        const m = v.scene.models.find((x) => x.id === id);
        if (m) {
          v = await t.act({ a: 'click', x: m.x, y: m.y, shift: false });
          v = await t.act({ a: 'key', k: 's', shift: false });
          if (v.isTarget && v.targets.some((x) => !x.refusal)) return { ok: true, legal: v.targets.filter((x) => !x.refusal).length, selected: v.selected };
          v = await t.act({ a: 'key', k: 'Escape', shift: false });
        }
      }
      await t.host.GameBot(1); v = await t.act({ a: 'hover', x: 1, y: 1 });
    }
    return { ok: false };
  });
  check('a model choosing a target is found', staged.ok, JSON.stringify(staged));
  if (staged.ok) {
    const state = () => page.evaluate(() => { const b = window.trenches.board; return { aiming: b.aiming, target: b.aimTarget, cam: b.camera.position.toArray(), look: b.controls.target.toArray(), btn: getComputedStyle(document.getElementById('aimbtn')).display, hud: getComputedStyle(document.getElementById('aimhud')).display, hudText: document.getElementById('aimhud').textContent, reticle: (() => { const r = document.getElementById('reticle'); return !!r && getComputedStyle(r).display !== 'none'; })(), mode: window.trenches.view.mode }; });
    const dist = (a, b) => Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2]);
    const before = await state();
    check('the Aim view button shows while a target is being chosen', before.btn === 'block' && !before.aiming, JSON.stringify(before));
    await page.keyboard.press('`'); await page.waitForTimeout(900);
    const inAim = await state();
    check('the backquote key puts the camera over the shoulder', inAim.aiming && !!inAim.target && dist(inAim.cam, before.cam) > 3, JSON.stringify({ target: inAim.target, moved: dist(inAim.cam, before.cam) }));
    check('the line of the camera is level with the models, not looking down', inAim.cam[1] < 4 && Math.abs(inAim.look[1] - inAim.cam[1]) < 2.5, JSON.stringify([inAim.cam, inAim.look]));
    check('a cross-hair shows on the target and the aim words are up', inAim.reticle && inAim.hud === 'block' && /Aim view/.test(inAim.hudText), inAim.hudText);
    if (staged.legal > 1) {
      await page.keyboard.press('ArrowRight'); await page.waitForTimeout(900);
      const next = await state();
      check('an arrow key changes the target', next.aiming && next.target !== inAim.target, `${inAim.target} -> ${next.target}`);
    }
    await page.keyboard.press('Escape'); await page.waitForTimeout(900);
    const out = await state();
    check('Esc gives the old camera back and keeps the shot waiting', !out.aiming && dist(out.cam, before.cam) < 0.2 && out.mode === before.mode && !out.reticle, JSON.stringify({ back: dist(out.cam, before.cam), mode: out.mode }));
    await page.click('#aimbtn'); await page.waitForTimeout(900);
    const again = await state();
    check('the button opens it again', again.aiming, JSON.stringify(again.target));
    await page.click('#aimbtn'); await page.waitForTimeout(900);
    const closed = await state();
    check('and closes it', !closed.aiming && dist(closed.cam, before.cam) < 0.2);
    await page.keyboard.press('`'); await page.waitForTimeout(700);
    await page.evaluate(async () => { await window.trenches.act({ a: 'right' }); });
    await page.waitForTimeout(500);
    const cancelled = await state();
    check('cancelling the shot leaves the aim view', !cancelled.aiming && cancelled.btn === 'none', JSON.stringify([cancelled.aiming, cancelled.btn, cancelled.mode]));
  }
  check('no script errors', problems.length === 0, JSON.stringify(problems.slice(0, 3)));
  await browser.close();
} finally { vite.kill(); }
console.log(failures === 0 ? 'ALL PASS' : `${failures} FAILED`);
process.exit(failures === 0 ? 0 : 1);
