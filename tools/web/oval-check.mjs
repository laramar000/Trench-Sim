// Oval bases on the web page (U235): node tools/web/oval-check.mjs <publish-dir> [screenshot.png]
// A match between a roster with Plague Hounds and one with a Pit Locust: the scene carries each oval base's outline, the
// page draws it the way the rules say it points, a click on its nose picks the model, a move's preview shows the base as it
// will lie, and the base lies so after the move.
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
const here = path.dirname(fileURLToPath(import.meta.url));
const require = createRequire(import.meta.url);
let playwright;
try { playwright = require('playwright'); } catch { playwright = require(path.join(execFileSync('npm', ['root', '-g']).toString().trim(), 'playwright')); }
const web = path.resolve(here, '../../web'), publish = path.resolve(process.argv[2] ?? ''), shot = process.argv[3];
execFileSync('node', ['scripts/prepare.mjs', publish], { cwd: web, stdio: 'inherit' });
let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };
const port = 5186;   // its own, so another check never answers for it
const vite = spawn('node', ['node_modules/vite/bin/vite.js', '--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
try {
  for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise(r => setTimeout(r, 500)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 1280, height: 800 } });
  const errs = []; page.on('pageerror', e => errs.push(e.message)); page.on('console', m => { if (m.type() === 'error') errs.push(m.text().slice(0, 200)); });
  await page.addInitScript(() => localStorage.setItem('trenches.guide', '1'));
  await page.goto(`http://localhost:${port}/?scenario=ranged&seed=5`);
  await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
  const started = await page.evaluate(async () => {
    const h = window.trenches.host, act = (o) => h.RosterAct(JSON.stringify(o)), view = () => JSON.parse(h.RosterView());
    const roster = (faction, unit, count, other) => {
      act({ a: 'faction', id: faction }); act({ a: 'variant', id: '' }); act({ a: 'clear' }); act({ a: 'faction', id: faction }); act({ a: 'name', text: `T ${faction}` });
      for (const e of view().entries.filter((e) => /required/.test(e.limit))) act({ a: 'add', id: e.id });
      for (let i = 0; i < count; i++) act({ a: 'add', id: unit });
      if (other) act({ a: 'add', id: other });
      return { text: h.RosterText(), total: view().total };
    };
    const one = roster('cult', 'plague-hound', 3, 'plague-thrall'), two = roster('court', 'pit-locust', 1);
    const start = h.GameStartWith.bind(h);
    h.GameStartWith = (scenario, seed, map) => start(scenario, 11, map, one.text, two.text, false);
    await window.trenches.act({ a: 'new' });
    return { one: one.total, two: two.total, title: window.trenches.view.phase };
  });
  console.log(JSON.stringify(started));
  const view = () => page.evaluate(() => window.trenches.view);
  const refresh = () => page.evaluate(() => window.trenches.act({ a: 'poll' }));
  // The setup bot plays a few commands at a time until an oval model is up to act.
  const ready = () => page.evaluate(async () => {
    for (let i = 0; i < 400; i++) {
      const v = window.trenches.view, m = v.scene?.models.find((x) => x.active && x.oval && x.status === 'standing');
      if (m && !v.ended) return m.id;
      if (await window.trenches.host.GameBot(1) < 0) return null;
      await window.trenches.act({ a: 'poll' });
    }
    return null;
  });
  const id = await ready();
  let v = await view();
  const ovals = v.scene.models.filter((m) => m.oval);
  check('the scene carries the oval bases', ovals.length >= 2, ovals.map((m) => `${m.name} ${m.oval.cap.toFixed(2)} ${Math.hypot(m.oval.x, m.oval.y).toFixed(2)}`).join(', '));
  check('round bases stay round', v.scene.models.some((m) => !m.oval));
  check('an oval model is up to act', !!id, id ?? '');
  await page.waitForTimeout(1500);
  const lies = (m) => page.evaluate((id) => { const u = window.trenches.board.units.get(id); return u?.base?.rotation.y ?? null; }, m);
  const same = (a, b) => Math.abs(Math.sin(a - b)) < 0.02;
  for (const m of ovals) check(`${m.name} ${m.id} lies as the rules say`, same(await lies(m.id) ?? 9, Math.atan2(m.oval.x, m.oval.y)));
  if (id) {
    const m = v.scene.models.find((x) => x.id === id);
    await page.evaluate(([x, y]) => window.trenches.board.centreAt(x, y), [m.x, m.y]);
    for (let i = 0; i < 6; i++) await page.mouse.wheel(0, -300);
    await page.waitForTimeout(800);
    const screenOf = (x, y, h) => page.evaluate(([x, y, h]) => { const c = window.trenches.board.camera, p = c.position.clone().set(x, h, y).project(c), w = document.getElementById('view').clientWidth; return { x: (p.x + 1) / 2 * w, y: (1 - p.y) / 2 * innerHeight }; }, [x, y, h]);
    const at = (dx, dy) => screenOf(m.x + dx, m.y + dy, m.standing + 0.6).then((s) => page.evaluate(([x, y]) => window.trenches.board.pointAt(x, y)?.model ?? null, [s.x, s.y]));
    const l = Math.hypot(m.oval.x, m.oval.y), ux = m.oval.x / l, uy = m.oval.y / l;
    check('a click on its nose picks it', await at(ux * 1.15, uy * 1.15) === id);
    check('a click as far off its side does not', await at(-uy * 1.15, ux * 1.15) !== id);
    // A move a little to one side: the preview shows the base along the path, and it lies so afterwards.
    const button = (v.bar.items ?? []).find((b) => /move/i.test(`${b.kind} ${b.label}`) && b.enabled);
    if (button) await page.evaluate((b) => window.trenches.act({ a: 'bar', i: b }), button.index);
    v = await view();
    console.log(JSON.stringify({ mode: v.mode, bar: v.bar.items?.map((b) => `${b.kind}:${b.label}:${b.enabled}`) }));
    let shown = null;
    for (const [dx, dy] of [[1.6, 2], [1.6, -2], [-1.6, 2], [-1.6, -2], [0, 2], [0, -2], [1, 0.8], [-1, 0.8], [1, -0.8], [-1, -0.8]]) {
      v = await page.evaluate(([x, y]) => window.trenches.act({ a: 'hover', x, y }), [m.x + dx, m.y + dy]);
      if (v.preview?.legal && v.preview.oval) { shown = v.preview; break; }
    }
    check('a move preview shows the base as it will lie', !!shown?.oval, JSON.stringify(shown?.oval ?? v.preview?.refusal ?? v.mode));
    await page.waitForTimeout(600);
    if (shot) await page.screenshot({ path: shot });
    if (shown) {
      const end = shown.path[shown.path.length - 1];
      await page.evaluate(([x, y]) => window.trenches.act({ a: 'click', x, y, shift: false }), [end.x, end.y]);
      v = await view();
      if (Math.hypot(v.scene.models.find((x) => x.id === id).x - end.x, v.scene.models.find((x) => x.id === id).y - end.y) > 0.05) v = await page.evaluate(() => window.trenches.act({ a: 'confirm' }));
      await page.waitForTimeout(6000);
      const now = v.scene.models.find((x) => x.id === id);
      check('after the move it lies as shown', !!now?.oval && Math.hypot(now.oval.x - shown.oval.x, now.oval.y - shown.oval.y) < 0.001 && same(await lies(id) ?? 9, Math.atan2(now.oval.x, now.oval.y)), JSON.stringify([now?.oval, shown.oval]));
    }
  }
  await refresh();
  check('no script errors', errs.length === 0, JSON.stringify(errs.slice(0, 4)));
  await browser.close();
} finally { vite.kill(); }
console.log(failures === 0 ? 'ALL PASS' : `${failures} FAILED`);
process.exit(failures === 0 ? 0 : 1);
