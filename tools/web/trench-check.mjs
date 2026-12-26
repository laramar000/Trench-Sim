// Trench check (docs/rendering.md, Trenches): node tools/web/trench-check.mjs [--shots <dir>] [--only <motion,...>] [--classic] [--phone] [--figures <type,...>] [--deep 1.25] [--frames 8] [--span 0,1] [--close [--left]]
// Stages a stretch of trench with a fire step on the page's own board and plays what models do there on a made-up clock:
// out, in, up on the step, along it, shots over the edge and fights across it. Checks that nobody is drawn away from the
// ground under them (no snap from one height to the next, and where the rules stand it at the end), and writes a strip of frames a motion. web/public must be filled (scripts/prepare.mjs).
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const web = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../web');
const args = process.argv.slice(2), flag = (n) => args.includes(n), value = (n) => (flag(n) ? args[args.indexOf(n) + 1] : null);
const shots = value('--shots'), only = value('--only')?.split(','), port = Number(value('--port') ?? process.env.PORT ?? 5237), types = value('--figures')?.split(',') ?? ['Sharpshooter', 'Shock Trooper'];
const require = createRequire(import.meta.url);
let playwright;
try { playwright = require('playwright'); } catch { playwright = require(path.join(execFileSync('npm', ['root', '-g']).toString().trim(), 'playwright')); }

const rect = (x0, y0, x1, y1) => ({ x0, y0, x1, y1, width: x1 - x0, depth: y1 - y0, centreX: (x0 + x1) / 2, centreY: (y0 + y1) / 2 });
const piece = (id, r, depth = 0, height = 0) => ({ id, area: rect(...r), profile: 'low', height, platform: false, objective: false, label: 'Low', parts: [rect(...r)], depth, smoke: false, ladders: [], controller: null, trench: depth > 0, tower: false });
const terrain = [piece('trench-1', [2, 12, 18, 14.5], 1), piece('trench-2', [15.5, 14.5, 18, 21], 1), piece('step-1', [10, 10, 14, 12], 0.5), piece('parapet-1', [10, 9, 14, 10], 0, 0.25)];
if (value('--deep')) for (const t of terrain) if (t.depth === 1) t.depth = Number(value('--deep'));
const pit = terrain.filter((t) => t.depth > 0);
/** How high the rules stand a model: by where its middle is. */
const level = (x, y) => { const at = pit.filter((t) => x >= t.area.x0 && x <= t.area.x1 && y >= t.area.y0 && y <= t.area.y1); return at.length ? -Math.max(...at.map((t) => t.depth)) : terrain.some((t) => t.height && x > t.area.x0 && x < t.area.x1 && y > t.area.y0 && y < t.area.y1) ? 0.25 : 0; };
const model = (id, seat, type, x, y) => ({ id, name: id, seat, seatLetter: seat === 'one' ? 'A' : 'B', x, y, radius: 0.63, highGround: false, standing: level(x, y), status: 'standing', active: false, yours: true, activated: false, eligible: false, bloodMarkers: 0, blessingMarkers: 0, infectionMarkers: 0, type, towerId: null, look: '', text: '' });
const table = (models) => ({ width: 24, depth: 24, zones: [], terrain, models, fallen: [], mines: [], craters: [], gasClouds: [], caches: [], relics: [], samples: [], dragon: null, shrines: [], links: [] });

const base = { kind: '', start: 0, seconds: 0, model: 'a', other: 'b', hit: true, path: null, charging: null, from: null, at: null, size: 2 };
/** A move as Client.Core/Choreography.cs plans it: the heights where the ground changes under the model's middle (PathHeights.cs). */
const move = (from, path, act = 'Move', charging = null) => {
  const heights = [], way = [from, ...path];
  let gone = 0;
  way.slice(1).forEach((p, i) => { const q = way[i], far = Math.hypot(p.x - q.x, p.y - q.y), n = Math.ceil(far / 0.1); for (let k = i ? 1 : 0; k <= n; k++) heights.push({ x: gone + far * k / n, y: level(q.x + (p.x - q.x) * k / n, q.y + (p.y - q.y) * k / n) }); gone += far; });
  const seconds = Math.min(1.4, Math.max(0.3, 0.13 + gone / 13)), kept = heights.filter((h, i) => i === 0 || i === heights.length - 1 || h.y !== heights[i - 1].y || h.y !== heights[i + 1].y);
  return { beats: [{ ...base, kind: 'Turn', seconds: 0.15, other: null, at: path[0] }, { ...base, kind: 'Glide', start: act === 'Charge' ? 0.15 : 0, seconds, other: charging, from, path, act, charging, heights: kept }], length: seconds + 0.2, end: path[path.length - 1] };
};
const shot = (t) => [{ ...base, kind: 'Turn', seconds: 0.15 }, { ...base, kind: 'MuzzleFlash', start: t, seconds: 0.08, weapon: 'Rifle' }, { ...base, kind: 'Recoil', start: t, seconds: 0.18, weapon: 'Rifle', size: 0 }, { ...base, kind: 'Tracer', start: t + 0.01, seconds: 0.07, weapon: 'Rifle' }, { ...base, kind: 'HitPuff', start: t + 0.08, seconds: 0.7, model: 'b', other: 'a' }];
const blow = (t) => [{ ...base, kind: 'Turn', seconds: 0.15 }, { ...base, kind: 'Lunge', start: t, seconds: 0.25 }, { ...base, kind: 'Strike', start: t + 0.12, seconds: 0.15, model: 'b', other: 'a' }, { ...base, kind: 'HitPuff', start: t + 0.12, seconds: 0.7, model: 'b', other: 'a' }, { ...base, kind: 'Flinch', start: t + 0.12, seconds: 0.2, model: 'b', other: 'a' }];
const p = (x, y) => ({ x, y }), far = p(12, 2);
const MOTIONS = {
  out: { a: p(6, 13.3), ...move(p(6, 13.3), [p(6, 9)]), b: far },
  in: { a: p(6, 9), ...move(p(6, 9), [p(6, 13.3)]), b: far },
  through: { a: p(6, 9.5), ...move(p(6, 9.5), [p(7, 17.5)]), b: far },
  step: { a: p(9, 13.3), ...move(p(9, 13.3), [p(12, 13.2), p(12, 10.8)]), b: far },
  overstep: { a: p(12, 13.3), ...move(p(12, 13.3), [p(12, 7.5)]), b: p(20, 2) },
  along: { a: p(8, 13.2), ...move(p(8, 13.2), [p(16.7, 13.2), p(16.7, 18)]), b: far },
  shootstep: { a: p(12, 10.8), b: p(12, 3), beats: shot(0.45), length: 1.3 },
  shootfloor: { a: p(6, 12.8), b: p(7, 5), beats: shot(0.45), length: 1.3 },
  shootdown: { a: p(6, 7), b: p(6, 13), beats: shot(0.45), length: 1.3 },
  meleedown: { a: p(6, 11.3), b: p(6, 12.8), beats: blow(0.4), length: 1 },
  meleeup: { a: p(6, 12.8), b: p(6, 11.3), beats: blow(0.4), length: 1 },
  chargein: (() => { const m = move(p(6, 7), [p(6, 11.4)], 'Charge', 'b'), t = m.length - 0.05; return { a: p(6, 7), b: p(6, 12.9), end: m.end, beats: [...m.beats, ...blow(t).slice(1)], length: t + 0.8 }; })(),
};

let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };
const vite = spawn(path.join(web, 'node_modules/.bin/vite'), ['--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
vite.on('exit', (code) => { if (code && !vite.killed) { console.error(`Vite did not start: is port ${port} taken?`); process.exit(1); } });
try {
  for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise((r) => setTimeout(r, 500)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 420, height: 380 }, hasTouch: flag('--phone'), isMobile: flag('--phone') }), problems = [];
  page.on('pageerror', (e) => problems.push(e.message));
  await page.route('**/trench-table.html', (r) => r.fulfill({ contentType: 'text/html', body: '<!doctype html><style>body{margin:0}.tag{display:none}</style><canvas id="view"></canvas>' }));
  await page.goto(`http://localhost:${port}/trench-table.html`);
  await page.evaluate(async (high) => {
    const { Board } = await import('/src/board.ts');
    const board = window.board = new Board(document.getElementById('view'), location.origin + '/');
    board.weather.enabled = false;
    if (board.high !== high) await board.setGraphics(high);
    await board.load();
    board.renderer.setAnimationLoop(null);
    window.clock = 100; board.animator.now = () => window.clock;
    window.picture = (n) => { for (let i = 0; i < n; i++) board.draw(); return document.getElementById('view').toDataURL('image/jpeg', 0.9); };
  }, !flag('--classic'));
  await page.waitForTimeout(1000);
  for (const type of types) for (const [name, m] of Object.entries(MOTIONS)) {
    if (only && !only.includes(name)) continue;
    const before = table([model('a', 'one', type, m.a.x, m.a.y), model('b', 'two', 'Heretic Trooper', m.b.x, m.b.y)]), end = m.end ?? m.a, after = table([model('a', 'one', type, end.x, end.y), before.models[1]]);
    const out = await page.evaluate(async ({ before, after, beats, length, frames, draw, fight, near, hand, span: [s0, s1] }) => {
      const b = window.board, a = b.animator;
      b.reset(); await b.show(before); window.clock += 5; a.frame();
      a.schedule({ skip: false, length, beats }); await b.show(after);
      const t0 = window.clock, xs = beats.flatMap((q) => q.path ?? []).concat(before.models[0], after.models[0], fight ? before.models[1] : []), cx = (Math.min(...xs.map((q) => q.x)) + Math.max(...xs.map((q) => q.x))) / 2, cz = (Math.min(...xs.map((q) => q.y)) + Math.max(...xs.map((q) => q.y))) / 2;
      const span = Math.max(4.4, ...xs.map((q) => Math.hypot(q.x - cx, q.y - cz) * 2.3));
      b.controls.target.set(cx, -0.2, cz); b.camera.position.set(cx + span * 0.95, span * 0.8, cz + span * 0.75);
      if (near) { b.controls.target.set(6, 0.1, near); b.camera.position.set(6 + 3.3 * hand, 1.5, near + 1.5); }   // along the trench, from the side
      b.controls.update();
      const track = [], pictures = [], steps = 90, unit = b.units.get('a'), foot = unit.group.position.clone();
      for (let i = 0; i <= steps; i++) {
        window.clock = t0 + length * 1.15 * i / steps; a.frame();
        unit.group.updateWorldMatrix(true, true);
        const feet = []; unit.copy.traverse((o) => { if (o.isBone && /^(foot|ankle)/i.test(o.name)) feet.push(o.getWorldPosition(foot.clone()).toArray()); });
        const g = unit.group.position, m = unit.rig?.mover, hands = m ? [0, 1].map((i) => m.pointing(i).at.toArray()) : [];
        track.push({ x: g.x, y: g.y, z: g.z, feet, hands });
        if (draw && pictures.length < frames && i >= steps * (s0 + (s1 - s0) * pictures.length / (frames - 1)) - 0.5) pictures.push(window.picture(b.high ? 6 : 1));
      }
      return { track, pictures, gait: unit.rig?.mover.build.b.gait, tall: unit.tall };
    }, { before, after, beats: m.beats, length: m.length, frames: Number(value('--frames') ?? 8), draw: !!shots, fight: /melee|charge/.test(name), near: flag('--close') ? 12 : 0, hand: flag('--left') ? -1 : 1, span: (value('--span') ?? '0,1').split(',').map(Number) });
    const t = out.track, dt = m.length * 1.15 / (t.length - 1), snap = Math.max(...t.slice(1).map((q, i) => Math.abs(q.y - t[i].y))) / dt, last = t[t.length - 1];
    const under = Math.min(...t.flatMap((q) => q.feet.map(([x, y, z]) => y - level(x, z))));
    // Out of the trench (but for one so tall that it is a stride) a hand is on its edge (z 12) and stays there while the body comes up past it.
    const on = (q) => q.hands.some(([, y, z]) => y > -0.02 && y < 0.3 && Math.abs(z - 12) < 0.4), held = t.filter(on).length / t.length;
    if (name === 'out' && out.tall < 1.6 * Math.abs(level(m.a.x, m.a.y)) && !['fours', 'float'].includes(out.gait)) check(`${name} (${type}): a hand holds the edge`, held > 0.12, `${Math.round(held * 100)}% of the time`);
    check(`${name} (${type})`, snap < 32 && Math.abs(last.y - level(end.x, end.y)) < 0.02, `moves up or down at most ${snap.toFixed(0)}" a second, ends at ${last.y.toFixed(2)}", lowest ankle over the ground there ${under.toFixed(2)}"`);
    if (shots) { fs.mkdirSync(shots, { recursive: true }); out.pictures.forEach((q, i) => fs.writeFileSync(path.join(shots, `${name}-${type.replace(/ /g, '')}-${i}.jpg`), Buffer.from(q.split(',')[1], 'base64'))); }
  }
  // A move halted half way and gone on with (a mine) is two in one update: the level half is on its own ground, and not on the height where all ends.
  // And one that got up from where it lay and goes down again somewhere else falls there. (The fall itself is made up: straight down.)
  if (!only || only.includes('again')) {
    const one = (x, y, status = 'standing') => table([{ ...model('a', 'one', types[0], x, y), status }]), first = { ...base, kind: 'Glide', seconds: 0.4, other: null, from: p(6, 9), path: [p(6, 11)], act: 'Move', heights: null }, second = { ...move(p(6, 11), [p(6, 13.3)]).beats[1], start: 0.8 };
    const [halted, strays] = await page.evaluate(async ({ before, after, beats, downA, upA, downB }) => {
      const b = window.board, a = b.animator, run = (s, each) => { for (let i = 0; i < s * 60; i++) { window.clock += 1 / 60; a.frame(); each?.(i / 60); } }, fall = (kind) => ({ skip: false, length: 0.6, beats: [{ ...beats[0], kind, seconds: 0.45, path: null, from: null, act: null }] });
      b.reset(); await b.show(before); run(0.1);
      let worst = 0; a.schedule({ skip: false, length: 1.6, beats }); await b.show(after);
      const t0 = window.clock; run(3.6, () => { if ((window.clock - t0) / a.timeScale < 0.78) worst = Math.max(worst, Math.abs(b.units.get('a').group.position.y)); });
      const was = a.simulate; a.simulate = (id, joints, ground) => { const at = joints.slice(0, 45); return [...at, ...at.map((v, i) => (i % 3 === 1 ? ground + 0.1 : v))]; };
      b.reset(); await b.show(before); run(0.1);
      a.schedule(fall('Fall')); await b.show(downA); run(3); a.schedule(fall('Rise')); await b.show(upA); run(3);
      a.schedule(fall('Fall')); await b.show(downB);
      let off = 0; run(3, () => { const u = b.units.get('a'), j = u.rig.jointsNow(); off = Math.max(off, Math.hypot(j[0] - u.group.position.x, j[2] - u.group.position.z)); });
      a.simulate = was;
      return [worst, off];
    }, { before: one(6, 9), after: one(6, 13.3), beats: [first, second], downA: one(6, 9, 'down'), upA: one(6, 9), downB: one(9, 9, 'down') });
    check('a halted move stays on its own ground', halted < 0.02, `${halted.toFixed(2)}" off it`);
    check('down again falls where it stands', strays < 1.2, `${strays.toFixed(2)}" from its base`);
  }
  check('no script errors', problems.length === 0, problems.slice(0, 3).join(' | '));
  await browser.close();
} finally { vite.kill(); }
console.log(failures === 0 ? 'trench check: PASS' : `trench check: ${failures} FAIL`);
process.exit(failures === 0 ? 0 : 1);
