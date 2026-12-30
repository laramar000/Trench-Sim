// Terrain check (docs/rendering.md, Terrain kit): node tools/web/terrain-check.mjs [--shots <dir>] [--only <name,...>] [--classic] [--close] [--sky rain|snow|fog]
// Draws every map of content/maps and a few made-up layouts through the page's own board (no rules engine needed) and
// checks the dressing: nothing outside a piece's footprint or over its height, the same layout always the same, different
// layouts different, no script errors. Prints draw calls and triangles. web/public must be filled (scripts/prepare.mjs).
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url)), root = path.resolve(here, '../..'), web = path.join(root, 'web');
const args = process.argv.slice(2), flag = (n) => args.includes(n), value = (n) => (flag(n) ? args[args.indexOf(n) + 1] : null);
const shots = value('--shots'), only = value('--only')?.split(','), port = Number(value('--port') ?? 5233), high = !flag('--classic'), sky = value('--sky') ?? 'clear';
const require = createRequire(import.meta.url);
let playwright;
try { playwright = require('playwright'); } catch { playwright = require(path.join(execFileSync('npm', ['root', '-g']).toString().trim(), 'playwright')); }

const rect = ([x0, y0, x1, y1]) => ({ x0, y0, x1, y1, width: x1 - x0, depth: y1 - y0, centreX: (x0 + x1) / 2, centreY: (y0 + y1) / 2 });
const HEIGHT = { low: 0.25, cover: 0.75, wall: 3 };
/** A map file as the engine's board description gives it to the page (Client.Core BoardScene). */
function scene(map) {
  const n = (a) => a.map(Number);
  return {
    width: Number(map.width), depth: Number(map.height),
    zones: (map.zones ?? []).map((z, i) => ({ id: z.id, area: rect(n(z.rect)), label: z.id, seatLetter: 'AB'[i], short: `ZONE ${'AB'[i]}` })),
    terrain: map.terrain.map((t) => {
      const parts = (t.parts ?? t.rects ?? [t.rect]).map((r) => rect(n(r)));
      const area = rect([Math.min(...parts.map((p) => p.x0)), Math.min(...parts.map((p) => p.y0)), Math.max(...parts.map((p) => p.x1)), Math.max(...parts.map((p) => p.y1))]);
      const side = (at) => (at[0] <= area.x0 ? 'West' : at[0] >= area.x1 ? 'East' : at[1] <= area.y0 ? 'North' : 'South');
      const platform = t.surface === 'high' && !t.climb;
      const words = [{ low: 'Low', cover: 'Cover', wall: platform ? 'Platform' : 'Wall' }[t.profile], ...(t.kind ?? [])];
      return {
        id: t.id, area, profile: t.profile, height: t.depth ? 0 : t.climb ? Number(t.climb.height) : HEIGHT[t.profile], platform, objective: (map.objectives ?? []).includes(t.id),
        label: words.join(', '), parts, depth: Number(t.depth ?? 0), smoke: !!t.smoke, controller: null, trench: !!t.depth, tower: !!t.climb,
        ladders: (t.climb?.ladders ?? []).map((l) => ({ id: l.id, at: { x: Number(l.at[0]), y: Number(l.at[1]) }, side: side(n(l.at)) })),
      };
    }),
    models: [], fallen: [], mines: [], craters: [], gasClouds: [], caches: [], relics: [], samples: [], dragon: null, shrines: [], links: [],
  };
}

/** A made-up table: pieces of every class at half-inch sizes, one to a cell of a loose grid. */
function made(seed, size = 48, cell = 8) {
  let s = seed * 7919 + 13;
  const roll = () => { s = (s * 48271) % 2147483647; return s / 2147483647; }, half = (lo, hi) => Math.round((lo + roll() * (hi - lo)) * 2) / 2;
  const kinds = ['wall', 'cover', 'low', 'difficult', 'trench', 'tower', 'platform', 'smoke', 'wall', 'cover', 'difficult', 'cover'];
  const terrain = [];
  let k = Math.floor(roll() * kinds.length);
  for (let i = 0; i < size / cell; i++) for (let j = 0; j < size / cell; j++) {
    const kind = kinds[k++ % kinds.length], thin = kind === 'wall' && roll() < 0.5;
    let w = half(1.5, cell - 2), d = half(1.5, cell - 2);
    if (thin) { if (roll() < 0.5) w = half(0.5, 1.5); else d = half(0.5, 1.5); }
    if (kind === 'tower') { w = half(2, 4); d = half(2, 4); }
    const x = i * cell + half(0.5, cell - w - 0.5), y = j * cell + half(0.5, cell - d - 0.5), id = `${kind}-${i}${j}`, t = { id, rect: [x, y, x + w, y + d], profile: kind };
    if (kind === 'low' || kind === 'difficult') Object.assign(t, { profile: 'low', kind: kind === 'difficult' ? ['difficult'] : [] });
    if (kind === 'trench') Object.assign(t, { profile: 'low', depth: 1 });
    if (kind === 'smoke') Object.assign(t, { profile: 'low', smoke: true });
    if (kind === 'platform') Object.assign(t, { profile: roll() < 0.5 ? 'cover' : 'wall', surface: 'high' });
    if (kind === 'tower') Object.assign(t, { profile: 'wall', climb: { height: [2, 3, 4, 6][Math.floor(roll() * 4)], ladders: [{ id: `${id}-w`, at: [x, y + d / 2] }, { id: `${id}-e`, at: [x + w, y + d / 2] }] } });
    terrain.push(t);
  }
  return { id: `made-${seed}`, width: size, height: size, zones: [], objectives: [], terrain };
}

const extra = value('--maps');   // a folder of generated battlefields to draw as well
const tables = [
  ...(extra ? fs.readdirSync(extra).filter((f) => f.endsWith('.json')).map((f) => JSON.parse(fs.readFileSync(path.join(extra, f), 'utf8'))) : []),
  ...fs.readdirSync(path.join(root, 'content/maps')).filter((f) => f.endsWith('.json')).map((f) => JSON.parse(fs.readFileSync(path.join(root, 'content/maps', f), 'utf8'))),
  ...[1, 2, 3, 4, 5, 6].map((n) => made(n)),
].filter((m) => !only || only.some((o) => (o.endsWith('*') ? m.id.startsWith(o.slice(0, -1)) : m.id === o)));

let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };
const vite = spawn('npx', ['vite', '--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore', detached: true });
let browser;
try {
  for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise((r) => setTimeout(r, 500)); } }
  browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 1366, height: 768 } });
  const problems = [];
  page.on('pageerror', (e) => problems.push(e.message));
  page.on('console', (m) => { if (['error', 'warning'].includes(m.type()) && !/GPU stall|ReadPixels|vite/i.test(m.text())) problems.push(m.text()); });
  await page.route('**/terrain-table.html', (r) => r.fulfill({ contentType: 'text/html', body: '<!doctype html><style>body{margin:0}.tag{display:none}</style><canvas id="view"></canvas>' }));
  await page.goto(`http://localhost:${port}/terrain-table.html`);
  await page.evaluate(async ([high, sky]) => {
    const { Board } = await import('/src/board.ts');
    const board = window.board = new Board(document.getElementById('view'), location.origin + '/');
    board.weather.enabled = sky !== 'clear';
    board.forced = sky;
    if (board.high !== high) await board.setGraphics(high);
    await board.load();
    board.renderer.setAnimationLoop(null);
    window.dressReport = null;
    if (board.kit) { const { dressReport } = await import('/src/build.ts'); window.dressReport = (s) => dressReport(board.kit, s, sky); }
    window.frames = (n) => { for (let i = 0; i < n; i++) { board.controls.update(); board.draw(); } };
  }, [high, sky]);
  await page.waitForTimeout(1500);
  const seen = new Map();
  for (const map of tables) {
    const s = scene(map);
    const found = await page.evaluate(async (s) => {
      const b = window.board, t0 = performance.now();
      await b.show(s);
      const built = performance.now() - t0;
      b.resetView(s);
      const r = b.renderer;
      window.frames(2);
      r.info.autoReset = false; r.info.reset();
      window.frames(1);   // counted without the sun's shadow pass
      const out = { built, calls: r.info.render.calls, triangles: r.info.render.triangles };
      const dress = window.dressReport?.(s), again = window.dressReport?.(s);
      return { ...out, dress, same: dress?.sum === again?.sum };
    }, s);
    console.log(`${map.id.padEnd(28)} ${String(found.calls).padStart(4)} calls ${String(found.triangles).padStart(8)} triangles, built in ${found.built.toFixed(0)} ms${found.dress ? `, ${found.dress.theme}, ${new Set(found.dress.pieces.map((p) => p.set)).size} sets for ${found.dress.pieces.length} pieces` : ''}`);
    if (flag('--sets') && found.dress) for (const p of found.dress.pieces) console.log(`   ${p.id.padEnd(22)} ${p.set.padEnd(22)} ${String(p.triangles).padStart(6)} triangles, drawn in ${p.squashed.toFixed(2)}`);
    seen.set(map.id, found);
    if (shots) {
      fs.mkdirSync(shots, { recursive: true });
      const views = [['', null]];
      if (flag('--close')) views.push(['-close', [0.28, 0.72, 13]], ['-close2', [0.72, 0.3, 13]]);
      if (flag('--turn')) views.push(['-north', 'north'], ['-far', 'far'], ['-side', 'side']);
      for (const [name, look] of views) {
        await page.evaluate(([s, look]) => {
          const b = window.board;
          b.resetView(s);
          if (Array.isArray(look)) { b.controls.target.set(look[0] * s.width, 0, look[1] * s.depth); b.camera.position.set(look[0] * s.width, look[2] * 0.62, look[1] * s.depth + look[2]); }
          if (look === 'far') { b.camera.position.set(s.width * 0.5, 7, s.depth + 9); b.controls.target.set(s.width * 0.5, 3, s.depth * 0.2); }
          if (look === 'side') { b.camera.position.set(-6, 8, s.depth * 0.7); b.controls.target.set(s.width * 0.8, 1, s.depth * 0.2); }
          if (look === 'north') b.turn(2);
          if (look === 'east') b.turn(1);
          window.frames(b.high ? 10 : 1);
        }, [s, look]);
        fs.writeFileSync(path.join(shots, `${map.id}${name}.png`), await page.screenshot());
      }
    }
  }
  const pieces = [...seen].flatMap(([map, f]) => (f.dress?.pieces ?? []).map((p) => ({ ...p, map })));
  const say = (list, what) => list.slice(0, 6).map((p) => `${p.map}/${p.id} (${p.set}) ${what(p).toFixed(3)}`).join(', ');
  const out = pieces.filter((p) => p.out > 0.12), over = pieces.filter((p) => p.over > 0.01), empty = pieces.filter((p) => p.triangles < 12);
  check('every piece is dressed inside its footprint', out.length === 0, say(out, (p) => p.out));
  check('and under its height', over.length === 0, say(over, (p) => p.over));
  check('and is not empty', pieces.length > 0 && empty.length === 0, say(empty, (p) => p.triangles));
  check('the same layout is always dressed the same', [...seen.values()].every((f) => f.same));
  check('different layouts are dressed differently', new Set([...seen.values()].map((f) => f.dress?.sum)).size === new Set(tables.map((m) => JSON.stringify([m.width, m.height, m.terrain]))).size);
  const used = new Map();
  for (const p of pieces) used.set(p.set, (used.get(p.set) ?? 0) + 1);
  console.log(`${used.size} sets used: ${[...used].sort((a, b) => b[1] - a[1]).map(([n, k]) => `${n} ${k}`).join(', ')}`);
  console.log(`themes: ${[...seen].map(([m, f]) => `${m} ${f.dress?.theme}`).join(', ')}`);
  check('no script or shader errors', problems.length === 0, problems.slice(0, 3).join(' | '));
} finally {
  await browser?.close();
  try { process.kill(-vite.pid); } catch { /* gone */ }
}
console.log(failures === 0 ? 'terrain check: PASS' : `terrain check: ${failures} FAIL`);
process.exit(failures === 0 ? 0 : 1);
