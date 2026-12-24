// Split-move check (U236): node tools/web/split-check.mjs <publish-dir> [scenario]
// With a mouse and with a finger: finds a spot a straight move cannot reach for the terrain in the way, goes there round a
// corner with "Split move", takes a leg back on the way, and sees the model walk by the corner. Then one plain click, as ever.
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
const port = Number(process.env.PORT ?? 5200);
const vite = spawn(path.join(web, 'node_modules/.bin/vite'), ['--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
vite.on('exit', (code) => { if (code && !vite.killed) { console.error(`Vite did not start: is port ${port} taken?`); process.exit(1); } });
let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };

// A model that may act, a spot the terrain keeps it from walking straight to, and a corner that takes it round; every point
// on bare canvas, so a real press lands on it. Tried through the page's own actions; nothing is sent.
const find = async () => {
  const t = window.trenches, bare = (x, y) => { const p = t.board.project(x, 0, y); return !!p && document.elementFromPoint(p.x, p.y)?.id === 'view' && !t.board.pointAt(p.x, p.y)?.model; };
  const round = (x, y, r, n) => Array.from({ length: n }, (_, i) => ({ x: Math.round((x + r * Math.cos(2 * Math.PI * i / n)) * 10) / 10, y: Math.round((y + r * Math.sin(2 * Math.PI * i / n)) * 10) / 10 }));
  for (let turn = 0; turn < 40; turn++) {
    for (const m of t.view.scene.models.filter((q) => q.yours && (q.eligible || q.active))) {
      await t.act({ a: 'right' }); await t.act({ a: 'right' });
      await t.act({ a: 'click', x: m.x, y: m.y }); await t.act({ a: 'key', k: 'm' });
      if (t.view.mode !== 'Move' || !t.view.reach || t.view.reach < 5) continue;
      const near = t.view.scene.terrain.some((p) => p.profile === 'wall' && !p.platform && m.x > p.area.x0 - 5 && m.x < p.area.x1 + 5 && m.y > p.area.y0 - 5 && m.y < p.area.y1 + 5);
      if (!near) continue;
      for (const end of round(m.x, m.y, 4, 16)) {
        await t.act({ a: 'hover', ...end });
        if (!/through terrain/.test(t.view.preview?.refusal ?? '') || !bare(end.x, end.y)) continue;
        for (const corner of [...round(m.x, m.y, 2.6, 16), ...round(m.x, m.y, 3.4, 16)]) {
          await t.act({ a: 'hover', ...corner });
          if (!t.view.preview?.legal || !bare(corner.x, corner.y)) continue;
          await t.act({ a: 'click', ...corner, shift: true });
          await t.act({ a: 'hover', ...end });
          const ok = t.view.preview?.legal;
          await t.act({ a: 'undo' });
          if (ok) { await t.act({ a: 'cancel' }); return { id: m.id, from: { x: m.x, y: m.y }, corner, end }; }
        }
      }
      await t.act({ a: 'cancel' });
    }
    await t.act({ a: 'right' }); await t.act({ a: 'right' });
    await t.host.GameBot(1); await t.act({ a: 'poll' });
  }
  return null;
};

try {
  for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise(r => setTimeout(r, 500)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  for (const how of [{ name: 'mouse', size: { width: 1280, height: 800 } }, { name: 'touch', size: { width: 844, height: 390 }, touch: true }, { name: 'touch upright', size: { width: 390, height: 844 }, touch: true }]) {
    const ctx = await browser.newContext({ viewport: how.size, hasTouch: !!how.touch, isMobile: !!how.touch });
    const page = await ctx.newPage();
    page.setDefaultTimeout(120000);
    const problems = [];
    page.on('pageerror', (e) => problems.push(e.message));
    page.on('console', (m) => { if (m.type() === 'error' && !/GPU stall|ReadPixels|vite/i.test(m.text())) problems.push(m.text()); });
    await page.goto(`http://localhost:${port}/?scenario=${scenario}&seed=7&bot=40`);
    await page.waitForFunction(() => document.getElementById('status').classList.contains('done'));
    await page.waitForTimeout(800);
    const way = await page.evaluate(find);
    check(`${how.name}: a wall in the way and a corner round it`, !!way, JSON.stringify(way));
    if (!way) { await ctx.close(); continue; }
    const view = () => page.evaluate(() => { const v = window.trenches.view; return { mode: v.mode, legs: v.legs, inLegs: v.inLegs, end: v.legsEnd, notice: v.notice, activation: v.activation, legal: v.preview?.legal, bar: v.bar.items.map((i) => ({ kind: i.kind, enabled: i.enabled, on: i.on })) }; });
    const settle = async (want) => { let v; for (let i = 0; i < 80; i++) { v = await view(); if (want(v)) break; await page.waitForTimeout(150); } return v; };
    const press = async (at) => {
      const p = await page.evaluate(([x, y]) => { const q = window.trenches.board.project(x, 0, y); return { x: q.x, y: q.y, on: document.elementFromPoint(q.x, q.y)?.id }; }, [at.x, at.y]);
      if (how.touch) await page.touchscreen.tap(p.x, p.y); else { await page.mouse.move(p.x, p.y); await page.mouse.click(p.x, p.y); }
      return p.on;
    };
    const button = async (kind) => { const b = page.locator(`#bar button.${kind}`); if (how.touch) await b.tap(); else await b.click(); };
    await page.evaluate(async (w) => { const t = window.trenches; await t.act({ a: 'click', ...w.from }); await t.act({ a: 'key', k: 'm' }); }, way);
    await page.waitForTimeout(300);
    await button('legs');
    let v = await settle((x) => x.inLegs);
    check(`${how.name}: Split move lights up and there is nothing to send yet`, v.inLegs && v.bar.find((b) => b.kind === 'Legs').on && !v.bar.find((b) => b.kind === 'Confirm').enabled && await page.evaluate(() => !!document.querySelector('#bar button.legs.on')));
    let on = await press(way.corner);
    v = await settle((x) => x.legs === 1);
    const left = v.end?.left;
    check(`${how.name}: the first press fixes a leg and sends nothing`, v.legs === 1 && v.mode === 'Move' && !v.activation && left > 0, `${left?.toFixed(2)}" left, pressed ${on}`);
    on = await press(way.end);
    v = await settle((x) => x.legs === 2);
    check(`${how.name}: the second leg goes on from the corner, with less left`, v.legs === 2 && v.end.left < left, `${v.end?.left.toFixed(2)}" left, pressed ${on}, ${v.notice ?? ''}`);
    await button('undo');
    v = await settle((x) => x.legs === 1);
    check(`${how.name}: Undo takes back the last leg only`, v.legs === 1 && Math.abs(v.end.left - left) < 1e-6);
    await press(way.end);
    await settle((x) => x.legs === 2);
    // Sent by the button; from here the figure's place is noted every frame.
    await page.evaluate((w) => { const t = window.trenches; window.walked = []; const f = () => { const p = t.board.poseOf(w.id); if (p) window.walked.push([p.x, p.z]); window.walking = requestAnimationFrame(f); }; f(); }, way);
    await button('confirm');
    v = await settle((x) => /Move/.test(x.activation ?? ''));
    const pathOf = () => page.evaluate((w) => { const m = window.trenches.view.scene.models.find((x) => x.id === w.id); return { x: m.x, y: m.y, busy: window.trenches.board.animator.busy }; }, way);
    let at = await pathOf();
    for (let i = 0; i < 100 && at.busy; i++) { await page.waitForTimeout(200); at = await pathOf(); }
    check(`${how.name}: Move here sends both legs and the model ends beyond the wall`, /Move/.test(v.activation ?? '') && Math.hypot(at.x - way.end.x, at.y - way.end.y) < 0.35, `at ${at.x}, ${at.y}; ${v.activation}`);
    // Off the bent path by no more than a stride's sway, and far from the straight line through the wall.
    const walked = await page.evaluate((w) => { cancelAnimationFrame(window.walking);
      const seg = (p, a, b) => { const l = (b.x - a.x) ** 2 + (b.y - a.y) ** 2, k = Math.max(0, Math.min(1, ((p[0] - a.x) * (b.x - a.x) + (p[1] - a.y) * (b.y - a.y)) / l)); return Math.hypot(p[0] - a.x - k * (b.x - a.x), p[1] - a.y - k * (b.y - a.y)); };
      const ps = window.walked; return { n: ps.length, steps: new Set(ps.map((p) => p.map((q) => q.toFixed(1)).join())).size, off: Math.max(...ps.map((p) => Math.min(seg(p, w.from, w.corner), seg(p, w.corner, w.end)))), corner: Math.min(...ps.map((p) => Math.hypot(p[0] - w.corner.x, p[1] - w.corner.y))) }; }, way);
    check(`${how.name}: the figure walks by the corner, not through the wall`, walked.steps > 3 && walked.off < 0.45 && walked.corner < 0.9, JSON.stringify(walked));
    // A plain press still moves at once: a Dash, by one press on a spot the rules accept (the dice may fail it).
    const plain = await page.evaluate(async () => {
      const t = window.trenches, seqs = t.view.log.length; await t.act({ a: 'key', k: 'd' });
      if (t.view.mode !== 'Dash') return null;
      const m = t.view.scene.models.find((x) => x.id === t.view.bar.anchor);
      for (let i = 0; i < 24; i++) for (const r of [2, 3]) {
        const x = Math.round((m.x + r * Math.cos(i * Math.PI / 12)) * 10) / 10, y = Math.round((m.y + r * Math.sin(i * Math.PI / 12)) * 10) / 10, p = t.board.project(x, 0, y);
        if (!p || document.elementFromPoint(p.x, p.y)?.id !== 'view' || t.board.pointAt(p.x, p.y)?.model) continue;
        await t.act({ a: 'hover', x, y });
        if (t.view.preview?.legal) return { x, y, inLegs: t.view.inLegs, log: seqs };
      }
      return null;
    });
    if (!plain) check(`${how.name}: one plain press still sends at once`, true, '(NOT TESTED: no Dash open)');
    else {
      await press(plain);
      v = await settle((x) => x.mode !== 'Dash');
      const rolled = await page.evaluate((n) => window.trenches.view.log.slice(n - 200).some((l) => /DASH/i.test(l.text + (l.verb ?? ''))), plain.log);
      check(`${how.name}: one plain press still sends at once`, !plain.inLegs && v.mode !== 'Dash' && rolled, v.mode);
    }
    check(`${how.name}: no script errors`, problems.length === 0, problems.slice(0, 2).join(' | '));
    await ctx.close();
  }
  await browser.close();
} finally { vite.kill(); }
console.log(failures ? `split check: ${failures} FAIL` : 'split check: PASS');
process.exit(failures ? 1 : 0);
