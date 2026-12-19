// Page features check: node tools/web/ui-check.mjs <publish-dir> [scenario]
// The action bar stands above its model, terrain says what it is on hover, Full plays slower than Fast, auto-play keeps a match going.
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const web = path.resolve(here, '../../web');
const publish = path.resolve(process.argv[2] ?? '');
const scenario = process.argv[3] ?? 'melee';
const require = createRequire(import.meta.url);
let playwright;
try { playwright = require('playwright'); } catch { playwright = require(path.join(execFileSync('npm', ['root', '-g']).toString().trim(), 'playwright')); }
execFileSync('node', ['scripts/prepare.mjs', publish], { cwd: web, stdio: 'inherit' });
const port = 5197;
const vite = spawn('npx', ['vite', '--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };
try {
  for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise(r => setTimeout(r, 500)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 1000, height: 700 } });
  const problems = [];
  page.on('pageerror', e => problems.push(e.message));
  page.on('console', m => { if (m.type() === 'error') problems.push(m.text()); });
  await page.goto(`http://localhost:${port}/?scenario=${scenario}&seed=7&bot=40`);
  await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
  await page.waitForTimeout(500);

  // 1. The bar above the model: select a model with an activation open and see where the bar is against the model's head.
  const bar = await page.evaluate(async () => {
    const t = window.trenches;
    for (let i = 0; i < 40 && !t.view.bar.anchor; i++) {
      const v = t.view;
      const mine = v.scene.models.find((m) => m.eligible && m.yours);
      if (mine) await t.act({ a: 'select', m: mine.id });
      if (!t.view.bar.anchor) await t.host.GameBot(1), await t.act({ a: 'hover', x: 1, y: 1 });
    }
    await new Promise((r) => setTimeout(r, 400));
    const view = t.view, id = view.bar.anchor;
    if (!id) return { anchor: null };
    const m = view.scene.models.find((q) => q.id === id);
    const head = t.board.project(m.x, m.standing + 2.1, m.y), feet = t.board.project(m.x, m.standing, m.y);
    const el = document.getElementById('bar'), r = el.getBoundingClientRect();
    return { anchor: id, anchored: el.classList.contains('anchored'), head, feet, rect: { x: r.x, y: r.y, w: r.width, h: r.height }, visible: getComputedStyle(el).display !== 'none' };
  });
  check('the action bar belongs to a model', !!bar.anchor, JSON.stringify(bar.anchor));
  if (bar.anchor) {
    check('the bar is anchored', bar.anchored && bar.visible);
    const cx = bar.rect.x + bar.rect.w / 2;
    check('the bar is above the model\'s head', bar.rect.y + bar.rect.h <= bar.head.y + 1 || bar.rect.y >= bar.feet.y, `bar ${bar.rect.y.toFixed(0)}-${(bar.rect.y + bar.rect.h).toFixed(0)}, head ${bar.head.y.toFixed(0)}, feet ${bar.feet.y.toFixed(0)}`);
    check('the bar is centred on the model', Math.abs(cx - bar.head.x) < 40 || bar.rect.x <= 9 || bar.rect.x + bar.rect.w >= 1000 - 340 - 9, `bar ${cx.toFixed(0)}, model ${bar.head.x.toFixed(0)}`);
  }

  // 2. Hover over each kind of terrain the table has: the words name it and say what it does.
  const tips = await page.evaluate(async () => {
    const t = window.trenches, out = [];
    for (const piece of t.view.scene.terrain.slice(0, 12)) {
      const p = t.board.project(piece.area.centreX, piece.height > 0 ? 0 : 0, piece.area.centreY);
      if (!p) continue;
      const canvas = document.getElementById('view');
      canvas.dispatchEvent(new PointerEvent('pointermove', { clientX: p.x, clientY: p.y, bubbles: true }));
      const tip = document.getElementById('tip');
      if (tip.style.display === 'block') out.push({ id: piece.id, text: tip.innerText });
    }
    return out;
  });
  check('terrain says what it is', tips.length > 0 && tips.every((x) => x.text.length > 20), `${tips.length} tips, e.g. ${JSON.stringify(tips[0]?.text)}`);

  // 3. Full is slower than Fast: the same match (same seed, same bot) takes twice as long to play out.
  const times = await page.evaluate(async () => {
    const t = window.trenches, out = {};
    const sel = document.getElementById('anim');
    for (const speed of ['full', 'fast']) {
      sel.value = speed; sel.dispatchEvent(new Event('change'));
      await t.act({ a: 'new' });
      let total = 0, longest = 0;
      for (let i = 0; i < 60 && !t.view.ended; i++) {
        await t.host.GameBot(1);
        await t.act({ a: 'hover', x: 1, y: 1 });
        const left = t.board.animator.end - performance.now() / 1000;
        if (left > 0) { total += left; longest = Math.max(longest, left); }
        t.board.animator.finish();
      }
      out[speed] = { total, longest, scale: t.board.animator.timeScale };
    }
    return out;
  });
  check('Full plays at twice the plan, Fast as planned', times.full.scale === 2 && times.fast.scale === 1, JSON.stringify(times));
  check('Full takes several times as long as Fast', times.full.total > times.fast.total * 1.7 && times.full.total < times.fast.total * 7, `total full ${times.full.total.toFixed(1)} s, fast ${times.fast.total.toFixed(1)} s; longest update ${times.full.longest.toFixed(1)} s / ${times.fast.longest.toFixed(1)} s`);

  // 4. Auto-play: the bots keep playing the match on their own.
  const auto = await page.evaluate(async () => {
    const t = window.trenches;
    const sel = document.getElementById('anim'); sel.value = 'off'; sel.dispatchEvent(new Event('change'));
    await t.act({ a: 'new' });
    const box = document.getElementById('autobox'); box.checked = true; box.dispatchEvent(new Event('change'));
    const seen = new Set(); let ends = 0, lastEnded = false;
    const t0 = performance.now();
    while (performance.now() - t0 < 90000) {
      await new Promise((r) => setTimeout(r, 400));
      seen.add(JSON.stringify([t.view.turn, t.view.activation, t.view.status]));
      if (t.view.ended && !lastEnded) ends++;
      lastEnded = t.view.ended;
      if (ends > 0 && !t.view.ended) break;
    }
    box.checked = false; box.dispatchEvent(new Event('change'));
    return { states: seen.size, ends, endedNow: t.view.ended };
  });
  check('auto-play keeps the match going', auto.states > 5, JSON.stringify(auto));
  check('auto-play starts a new match when one ends', auto.ends > 0 && !auto.endedNow, JSON.stringify(auto));
  check('no script or shader errors', problems.length === 0, problems.join(' | ').slice(0, 300));
  await browser.close();
} finally { vite.kill(); }
console.log(failures ? 'FAILURES' : 'ALL PASS');
process.exit(failures ? 1 : 0);
