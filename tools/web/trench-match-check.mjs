// Trenches in a real match (docs/rendering.md, Trenches): PORT=5611 node tools/web/trench-match-check.mjs <publish-dir> [--maps a,b] [--shots <dir>] [--want in,out,...] [--figures]
// Plays matches on the page with the real engine until every kind of move a trench brings has been made (in, out, along, round a
// corner, right across, up on a fire step, a charge over the edge, into a section others stand in), each sent as a player would. The clock is made up (60 pictures a
// second whatever this machine draws), and in every picture each joint of who moves is measured: no snap, nobody in the air or in the earth, and at the end
// where the server has it. --shots writes strips of pictures and a video (slow: as fast as they could be drawn).
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const web = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../web');
const args = process.argv.slice(2), value = (n) => (args.includes(n) ? args[args.indexOf(n) + 1] : null), publish = path.resolve(args[0] ?? '');
const maps = (value('--maps') ?? 'generated-trench-warfare-v3-21,trench-warfare').split(','), shots = value('--shots'), port = Number(process.env.PORT ?? 5241);
const ALL = ['in', 'out', 'along', 'corner', 'across', 'step', 'charge', 'crowd'], only = value('--want')?.split(',') ?? ALL;
const require = createRequire(import.meta.url);
let playwright;
try { playwright = require('playwright'); } catch { playwright = require(path.join(execFileSync('npm', ['root', '-g']).toString().trim(), 'playwright')); }
execFileSync('node', ['scripts/prepare.mjs', publish], { cwd: web, stdio: 'inherit' });
if (shots) fs.mkdirSync(shots, { recursive: true });
const vite = spawn(path.join(web, 'node_modules/.bin/vite'), ['--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
vite.on('exit', (code) => { if (code && !vite.killed) { console.error(`Vite did not start: is port ${port} taken?`); process.exit(1); } });
let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };

// In the page: finds a move of one of the kinds still wanted for someone who may act now, through the page's own actions and the engine's own verdict; null when
// there is none (the bots then play one command on). And makes it, measuring.
const install = () => {
  const t = window.trenches, a = t.board.animator, H = window.trenchCheck = {};
  let clock = 1000; a.now = () => clock;
  const drawn = t.board.onFrame.bind(t.board);
  t.board.onFrame = () => { drawn(); H.each?.(); clock += 1 / 60; };
  const dug = () => t.view.scene.terrain.filter((p) => p.depth > 0).flatMap((p) => p.parts.map((r) => ({ ...r, depth: p.depth, step: !!p.fireStep })));
  const inside = (r, x, y, by = 0) => x > r.x0 - by && x < r.x1 + by && y > r.y0 - by && y < r.y1 + by;
  const level = H.level = (x, y) => { const at = dug().filter((r) => inside(r, x, y)); return at.length ? -Math.max(...at.map((r) => r.depth)) : 0; };
  const touch = (a, b) => Math.min(a.x1, b.x1) - Math.max(a.x0, b.x0) > -0.01 && Math.min(a.y1, b.y1) - Math.max(a.y0, b.y0) > -0.01;
  /** The sections round a place that hang together with it. */
  const section = (x, y) => { const all = dug(), on = all.filter((r) => inside(r, x, y)); for (const r of on) for (const q of all) if (!on.includes(q) && touch(r, q)) on.push(q); return on; };
  const deep = (x, y) => level(x, y) < -0.9;
  const along = (p, q, n = 30) => Array.from({ length: n + 1 }, (_, i) => level(p.x + (q.x - p.x) * i / n, p.y + (q.y - p.y) * i / n));
  const ring = (at, r, n) => Array.from({ length: n }, (_, i) => ({ x: +(at.x + r * Math.cos(2 * Math.PI * i / n)).toFixed(1), y: +(at.y + r * Math.sin(2 * Math.PI * i / n)).toFixed(1) }));
  /** What a straight move from p to q would be. */
  const kindOf = (p, q, others) => {
    const hs = along(p, q), from = hs[0], to = hs[hs.length - 1], low = Math.min(...hs), far = Math.hypot(q.x - p.x, q.y - p.y), out = [];
    if (dug().some((r) => r.step && inside(r, q.x, q.y, -0.3)) && from < -0.9 && hs.every((h) => h < 0)) out.push('step');
    if (from === 0 && to === 0 && low < -0.9 && far > 3.5) out.push('across');
    if (from === 0 && deep(q.x, q.y)) out.push('in');
    if (from < -0.9 && to === 0) out.push('out');
    if (hs.every((h) => h < -0.9) && far > 2.8) out.push('along');
    if (deep(q.x, q.y)) { const s = section(q.x, q.y); if (others.filter((o) => s.some((r) => inside(r, o.x, o.y)) && Math.hypot(o.x - q.x, o.y - q.y) < 3.6).length >= 2) out.push('crowd'); }
    return out;
  };
  // (Asked of the engine itself, for a search is hundreds of questions and the page draws each answer.)
  let view = null;
  const ask = async (q) => { view = JSON.parse(await t.host.PlayAct(JSON.stringify(q))); };
  H.find = async (want) => {
    await ask({ a: 'poll' });
    const s = t.view.scene ?? t.view.scene, able = s.models.filter((m) => m.yours && (m.eligible || m.active) && m.status === 'standing');
    for (const m of able.sort((p, q) => Number(q.active) - Number(p.active))) {
      const others = s.models.filter((o) => o !== m), start = async (key) => { await ask({ a: 'right' }); await ask({ a: 'right' }); await ask({ a: 'click', x: m.x, y: m.y }); await ask({ a: 'key', k: key }); };
      if (want.includes('charge')) for (const o of others.filter((o) => o.seat !== m.seat && o.status !== 'out' && Math.hypot(o.x - m.x, o.y - m.y) < 12 && Math.abs(o.standing - m.standing) > 0.9)) {
        await start('c'); await ask({ a: 'key', k: '2' }); await ask({ a: 'click', x: o.x, y: o.y }); await ask({ a: 'hover', x: o.x, y: o.y });
        if (view.mode === 'Charge' && view.preview?.legal) return { kind: 'charge', id: m.id, type: m.type, from: { x: m.x, y: m.y }, end: { x: o.x, y: o.y } };
        await ask({ a: 'cancel' });
      }
      const ways = [];
      for (const r of [5.8, 5, 4, 3, 2.2]) for (const q of ring(m, r, 36)) { if (q.x < 0.7 || q.y < 0.7 || q.x > s.width - 0.7 || q.y > s.depth - 0.7) continue; for (const k of kindOf(m, q, others)) if (want.includes(k)) ways.push({ kind: k, end: q }); }
      if (want.includes('corner') && deep(m.x, m.y)) for (const r of [2, 3]) for (const c of ring(m, r, 24)) if (along(m, c).every((h) => h < -0.9)) for (const q of ring(c, 2.4, 24)) if (along(c, q).every((h) => h < -0.9) && along(m, q).some((h) => h === 0)) ways.push({ kind: 'corner', corner: c, end: q });
      const rank = (w) => want.indexOf(w.kind);
      ways.sort((p, q) => rank(p) - rank(q));
      if (!ways.length) continue;
      await start('m');
      const tried = {};
      for (const w of view.mode === 'Move' ? ways : []) {
        if ((tried[w.kind] = (tried[w.kind] ?? 0) + 1) > 24) continue;
        if (w.corner) await ask({ a: 'click', ...w.corner, shift: true });
        await ask({ a: 'hover', ...w.end });
        if (view.preview?.legal) return { ...w, id: m.id, type: m.type, from: { x: m.x, y: m.y } };
        if (w.corner) await ask({ a: 'undo' });
      }
      await ask({ a: 'cancel' });
    }
    await ask({ a: 'right' }); await ask({ a: 'right' });
    return null;
  };
  H.play = async (w, frames) => {
    const b = t.board, start = w.from, mid = { x: (w.from.x + w.end.x) / 2, y: (w.from.y + w.end.y) / 2 }, span = Math.max(3.4, Math.hypot(w.end.x - w.from.x, w.end.y - w.from.y) + 0.8);
    b.controls.target.set(mid.x, -0.3, mid.y);
    // From the side of the way, so that the edge is seen in profile.
    const dx = w.end.x - w.from.x, dy = w.end.y - w.from.y, l = Math.hypot(dx, dy) || 1, s = dx < 0 ? -1 : 1;
    b.camera.position.set(mid.x + (-dy / l * s * 0.85 + 0.2) * span, span * 0.85, mid.y + (dx / l * s * 0.85 + 0.2) * span);
    const rows = [], pictures = [];
    let planned = null;
    const was = a.schedule.bind(a);
    a.schedule = (n) => { if (n && !planned) planned = n; was(n); };
    const { J } = await import('/src/rig.ts');
    H.each = () => {
      if (!planned || rows.length > 900) return;
      const busy = a.busy;
      const u = b.units.get(w.id);
      if (!u?.rig) return;
      const j = u.rig.jointsNow(), at = (n) => [j[n * 3], j[n * 3 + 1], j[n * 3 + 2]];
      rows.push({ t: clock, busy, base: u.group.position.toArray(), lying: u.lying, joints: Object.fromEntries(['Hips', 'Neck', 'HeadTop', 'HandL', 'HandR', 'KneeL', 'KneeR', 'FootL', 'FootR'].map((n) => [n, at(J[n])])) });
      if (frames && busy && rows.length % 3 === 0) { b.draw(); const c = document.createElement('canvas'), v = document.getElementById('view'); c.width = 480; c.height = Math.round(480 * v.height / v.width); c.getContext('2d').drawImage(v, 0, 0, c.width, c.height); pictures.push(c.toDataURL('image/jpeg', 0.85)); }
    };
    await t.act({ a: 'click', x: w.end.x, y: w.end.y });
    if (!planned) await t.act({ a: 'confirm' });
    const until = performance.now() + 300000;
    while (performance.now() < until && (!planned || a.busy || rows.length < 5)) await new Promise((r) => requestAnimationFrame(r));
    for (let i = 0; i < 90; i++) await new Promise((r) => requestAnimationFrame(r));
    H.each = null; a.schedule = was;
    if (!planned) return { sent: false, note: t.view.notice ?? t.view.feedback };
    const m = t.view.scene.models.find((x) => x.id === w.id), g = planned.beats.find((q) => q.kind === 'Glide' && q.model === w.id);
    const u = b.units.get(w.id), tall = u?.tall ?? 1.5;
    // Earth: no joint under the ground where it stands on none of the trench's floors; lowest: how far a foot is off what is under it, away from any edge.
    const edges = dug(), nearEdge = (x, y, by) => edges.some((r) => Math.abs(level(x + by, y) - level(x - by, y)) > 0.2 || Math.abs(level(x, y + by) - level(x, y - by)) > 0.2);
    /** How far a point in the earth is from the nearest air. */
    const into = (x, y, z) => { const up = level(x, z) - y; if (up <= 0) return 0; for (let r = 0.04; r < up; r += 0.04) for (let i = 0; i < 16; i++) if (level(x + r * Math.cos(i * Math.PI / 8), z + r * Math.sin(i * Math.PI / 8)) < y) return r; return up; };
    let snap = { by: 0 }, sunk = { by: 0 }, air = 0, longest = 0;
    rows.forEach((r, i) => {
      for (const [n, [x, y, z]] of Object.entries(r.joints)) {
        const p = rows[i - 1]?.joints[n];
        if (p) { const by = Math.hypot(x - p[0], y - p[1], z - p[2]); if (by > snap.by) snap = { by, n, i }; }
        const under = into(x, y, z);
        if (under > sunk.by) sunk = { by: under, n, i };
      }
      const feet = ['FootL', 'FootR'].map((n) => r.joints[n][1] - level(r.joints[n][0], r.joints[n][2])), [hx, , hz] = r.joints.Hips;
      if (Math.min(...feet) > 0.12 * tall + 0.12 && !nearEdge(hx, hz, 0.75)) longest = Math.max(longest, ++air); else air = 0;
    });
    const last = rows[rows.length - 1];
    const strays = Math.max(...rows.map((r) => Math.hypot(r.joints.Hips[0] - r.base[0], r.joints.Hips[2] - r.base[2])));
    return { sent: true, seconds: g?.seconds ?? 0, heights: g?.heights?.map((h) => [+h.x.toFixed(1), h.y]) ?? null, rows: rows.length, playing: rows.filter((r) => r.busy).length, snap, sunk, strays, air: longest / 60, tall, data: rows.map((r) => ({ ...r, ground: Object.fromEntries(Object.entries(r.joints).map(([n, [x, , z]]) => [n, level(x, z)])) })),
      gait: u?.rig?.mover.build.b.gait ?? 'walk', end: m && last ? Math.hypot(last.base[0] - m.x, last.base[2] - m.y) + Math.abs(last.base[1] - m.standing) : null, status: m?.status ?? 'gone', pictures, beats: planned.beats.map((q) => q.kind + (q.model === w.id ? '' : '*')).join(' '), left: start };
  };
};

try {
  for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise((r) => setTimeout(r, 500)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const done = {}, size = { width: 720, height: 480 };
  for (const map of maps) {
    const steps = map.includes('-v3-'), kind = /trench-warfare|dust|broken-line/.test(map) ? '-trench-warfare' : '';
    const want = only.filter((k) => steps || (k !== 'step' && k !== 'corner')), got = {};   // (the presets are single straight trenches)
    for (let seed = 5; seed < 7 && want.some((k) => !got[k]); seed++) {
      const ctx = await browser.newContext({ viewport: size, ...(shots && { recordVideo: { dir: shots, size } }) }), page = await ctx.newPage(), problems = [];
      page.setDefaultTimeout(180000);
      page.on('pageerror', (e) => problems.push(e.message));
      await page.addInitScript(() => { localStorage.setItem('trenches.graphics', 'high'); localStorage.setItem('trenches.weather', 'off'); localStorage.setItem('trenches.guide', '1'); });
      await page.goto(`http://localhost:${port}/?scenario=${seed % 2 ? 'ranged' : 'melee'}${kind}&map=${map === 'trench-warfare' ? '' : map}&seed=${seed}`);
      await page.waitForFunction(() => document.getElementById('status').classList.contains('done') && window.trenches?.view?.scene);
      await page.evaluate(install);
      const began = Date.now(), spent = { find: 0, play: 0, bot: 0 };
      for (let turn = 0; turn < 170 && want.some((k) => !got[k]); turn++) {
        let at = Date.now(); const lap = (k) => { spent[k] += Date.now() - at; at = Date.now(); };
        const w = await page.evaluate((left) => window.trenches.view.ended ? { over: true } : window.trenchCheck.find(left), want.filter((k) => !got[k]));
        lap('find');
        if (w?.over) break;
        if (w) {
          const r = await page.evaluate(([w, f]) => window.trenchCheck.play(w, f), [w, !!shots]);
          const name = `${map} ${seed}: ${w.kind} (${w.type})`;
          if (!r.sent) { console.log(`     ${name} not sent: ${r.note}`); }
          else {
            // (One that came to rest on the very line, or a charge that fell short of it, was no crossing: another is looked for.)
            if (r.heights || ['along', 'corner', 'crowd'].includes(w.kind)) { got[w.kind] = true; done[w.kind] = (done[w.kind] ?? 0) + 1; }
            const hurt = /Fall|Casualty|Wound|Blast/.test(r.beats), say = `${(r.seconds * 2).toFixed(2)} s, snap ${r.snap.by.toFixed(2)}" ${r.snap.n} at ${r.snap.i}/${r.rows}, in the earth ${r.sunk.by.toFixed(2)}" ${r.sunk.n ?? ''} at ${r.sunk.i ?? '-'}, from its base ${r.strays.toFixed(2)}", in the air ${r.air.toFixed(2)} s, off its place ${r.end?.toFixed(3)}" ${r.status} [${r.beats}] ${JSON.stringify(r.heights)}`;
            check(name, (hurt || r.snap.by < 0.36 * Math.max(1, r.tall / 1.55)) && (hurt || r.sunk.by < 0.2) && r.strays < 1.2 && (r.gait === 'float' || hurt || r.air < 0.2) && (r.end === null || r.end < 0.02), say);
            if (shots) fs.writeFileSync(path.join(shots, `${map}-${w.kind}.json`), JSON.stringify({ ...r, pictures: undefined, way: w }));
            if (shots) r.pictures.forEach((q, i) => fs.writeFileSync(path.join(shots, `${map}-${w.kind}-${String(i).padStart(3, '0')}.jpg`), Buffer.from(q.split(',')[1], 'base64')));
          }
        }
        lap('play');
        await page.evaluate(async () => { const t = window.trenches; await t.host.GameBot(1); await t.act({ a: 'poll' }); t.board.animator.finish(); });
        lap('bot');
      }
      check(`${map} ${seed}: no script errors`, problems.length === 0, problems.slice(0, 3).join(' | '));
      if (args.includes('--times')) console.log(`     ${Math.round((Date.now() - began) / 1000)} s: ${JSON.stringify(spent)}`);
      await ctx.close();
    }
    console.log(`     ${map}: ${want.filter((k) => got[k]).join(', ')}${want.some((k) => !got[k]) ? `; never came up: ${want.filter((k) => !got[k]).join(', ')}` : ''}`);
  }
  check('every kind of move was made', only.every((k) => done[k]), only.filter((k) => !done[k]).join(', '));
  await browser.close();
} finally { vite.kill(); }
console.log(failures === 0 ? 'trench match check: PASS' : `trench match check: ${failures} FAIL`);
process.exit(failures === 0 ? 0 : 1);
