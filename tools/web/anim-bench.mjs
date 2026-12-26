// The animation bench (docs/animation-suite.md): every staged motion of web/dev/scenes.ts, on any figure, frame by frame.
//   node tools/web/anim-bench.mjs sheet   <out-dir> [--figures a,b|all] [--motions walk,shoot|all] [--frames 8] [--view 60] [--wide 1.7] [--cell 230] [--tag x] [--props no: without what it climbs]
//   node tools/web/anim-bench.mjs snap [--figures ..] [--motions ..]             the worst jump of a joint between two frames
//   node tools/web/anim-bench.mjs measure [--figures ..] [--motions ..]          slide, tears and sinking feet, in numbers
//   node tools/web/anim-bench.mjs audit   [--figures ..] [--motions ..]          seams, feet that hover or sink, twinned hands, all in step
//   node tools/web/anim-bench.mjs record  <file.json> [--figures ..] [--motions ..]   every bone of every frame
//   node tools/web/anim-bench.mjs compare <file.json> [--within 0.002]            the same again, against that recording
//   node tools/web/anim-bench.mjs kit     --pairs <file> [--motions ..]           arms sunk in the body, and what it carries that cannot be seen or floats
//   node tools/web/anim-bench.mjs clear   --pairs <file> [--motions ..] [--perched yes]   inches between the head and what is held (or perched)
//   node tools/web/anim-bench.mjs cost    [--figures ..] [--motions ..]           milliseconds a posed figure costs a frame
// --arms sniper-rifle+trench-club gives the figure that kit instead of its file's weapon (web/src/anim/loadout.ts).
// sheet writes one contact sheet a motion (a row a figure). web/public must be filled (web/scripts/prepare.mjs); the falls need its host.
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const web = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../web');
const require = createRequire(import.meta.url);
let playwright;
try { playwright = require('playwright'); } catch { playwright = require(path.join(execFileSync('npm', ['root', '-g']).toString().trim(), 'playwright')); }
const [mode, ...rest] = process.argv.slice(2), options = {}, plain = [];
for (let i = 0; i < rest.length; i++) if (rest[i].startsWith('--')) options[rest[i].slice(2)] = rest[++i]; else plain.push(rest[i]);
const catalog = JSON.parse(fs.readFileSync(path.join(web, '../client/assets/catalog.json'), 'utf8')).entries;
const files = new Map();
for (const e of Object.values(catalog)) if (e.file) files.set(path.basename(e.file, '.glb'), e);
// One of each kind: a rifle, a pistol and sword, a shield, a great hammer, heavy armour, a robe, a caster who floats, four legs, claws, the largest.
const SAMPLE = 'rifleman,combat-medic,shield,shock-trooper,mechanized-heavy-infantry,trench-cleric,bombard-witch,assault-beast,night-commando,reliquary-walker'.split(',');
const figures = options.figures === 'all' ? [...files.keys()] : options.figures?.split(',') ?? SAMPLE;
const port = Number(options.port ?? 5261);
const vite = spawn(path.join(web, 'node_modules/.bin/vite'), ['--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
vite.on('exit', (code) => { if (code && !vite.killed) { console.error(`Vite did not start: is port ${port} taken?`); process.exit(1); } });
let failures = 0;
try {
  for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise((r) => setTimeout(r, 500)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 400, height: 300 } });
  page.on('pageerror', (e) => { console.error('page error:', e.message); failures++; });
  page.on('console', (m) => { if (m.type() === 'error') console.error('console:', m.text()); });
  await page.goto(`http://localhost:${port}/dev/bench.html`);
  await page.waitForFunction(() => window.bench);
  await page.evaluate(() => window.bench.host());
  const all = await page.evaluate(() => window.bench.scenes);
  const motions = !options.motions || options.motions === 'all' ? all : options.motions.split(',');
  // --pairs <file>: a line each, a figure and its kit (none: its usual one; 'none': nothing; 'file': what its own file has it hold); --views 0,90,180: each of them seen from every side.
  const pairs = options.pairs ? fs.readFileSync(options.pairs === '/dev/stdin' ? 0 : options.pairs, 'utf8').trim().split('\n').map((l) => { const [f, arms = ''] = l.trim().split(/\s+/); return [f, arms]; }) : figures.map((f) => [f, options.arms ?? '']);
  const load = (name, arms = options.arms ?? '') => { const e = files.get(name); if (!e) throw new Error(`No figure called ${name}.`); return page.evaluate(([f, h, a]) => window.bench.load(f, h, a), [e.file, e.height, arms === 'none' ? [] : arms ? arms.split('+') : undefined]); };
  if (mode === 'sheet') {
    const out = path.resolve(plain[0] ?? 'sheets'); fs.mkdirSync(out, { recursive: true });
    const views = options.views?.split(',').map(Number) ?? [Number(options.view ?? 60)], o = { frames: Number(options.frames ?? 8), view: Number(options.view ?? 60), cell: Number(options.cell ?? 230), wide: Number(options.wide ?? 1.7), from: Number(options.from ?? 0), to: Number(options.to ?? 1), pitch: Number(options.pitch ?? 12), follow: options.follow !== 'no', props: options.props !== 'no' };
    const rows = new Map(motions.map((m) => [m, []]));
    for (const [f, arms] of pairs) { await load(f, arms); for (const m of motions) for (const view of views) rows.get(m).push([`${f} ${arms}`, await page.evaluate(([m, o]) => { window.bench.sheet(m, o); return window.bench.png(); }, [m, { ...o, view }])]); }
    for (const [m, list] of rows) {
      const png = await page.evaluate(async ([list, m]) => {
        const pictures = await Promise.all(list.map(async ([name, url]) => { const i = new Image(); i.src = url; await i.decode(); return [name, i]; }));
        const c = document.createElement('canvas'); c.width = Math.max(...pictures.map(([, i]) => i.width)); c.height = pictures.reduce((a, [, i]) => a + i.height, 0);
        const g = c.getContext('2d'); let y = 0; g.font = '15px sans-serif';
        for (const [name, i] of pictures) { g.drawImage(i, 0, y); g.fillStyle = '#000'; g.fillText(`${m} · ${name}`, 5, y + 17); g.fillStyle = '#ff6'; g.fillText(`${m} · ${name}`, 4, y + 16); y += i.height; }
        return c.toDataURL('image/png');
      }, [list, m]);
      const file = path.join(out, `${options.tag ? `${options.tag}-` : ''}${m}.png`);
      fs.writeFileSync(file, Buffer.from(png.split(',')[1], 'base64')); console.log(file);
    }
  } else if (mode === 'snap') {
    for (const [f, arms] of pairs) { await load(f, arms); for (const m of motions) { const r = await page.evaluate((m) => window.bench.snap(m), m); console.log(`${m.padEnd(13)} ${`${f} ${arms ?? ''}`.trim().padEnd(26)} ${r.by.toFixed(2)}" ${r.bone} at ${r.at.toFixed(2)}`); } }
  } else if (mode === 'measure') {
    for (const f of figures) { await load(f); for (const m of motions) { const r = await page.evaluate((m) => window.bench.measure(m), m); console.log(`${f.padEnd(26)} ${m.padEnd(13)} ${r.down ? `slide ${r.slide.toFixed(3)} worst ${r.worst.toFixed(3)}"` : 'slide: no sole down '} sink ${r.sink.toFixed(3)}" torn ${String(r.torn).padStart(3)} pull ${r.pull.toFixed(2)}" ${r.where}`); } }
  } else if (mode === 'audit') {
    // Marked where it is likely a fault; a two-handed weapon twins the hands by right, and one that floats plants no foot.
    for (const f of figures) { await load(f); for (const m of motions) {
      const r = await page.evaluate((m) => window.bench.audit(m), m), marks = [r.seam > 0.1 && 'SEAM', Math.abs(r.hover) > 0.05 && 'HOVER', r.below > 0.08 && 'BELOW', r.twin > 0.95 && 'TWIN', r.spread < 2 && 'LOCKSTEP'].filter(Boolean);
      console.log(`${f.padEnd(26)} ${m.padEnd(13)} seam ${r.seam.toFixed(2)}" ${r.planted ? `hover ${r.hover.toFixed(3)}" of ${String(r.planted).padStart(3)}` : 'no foot planted   '} below ${r.below.toFixed(2)}" twin ${r.twin === null ? '  - ' : r.twin.toFixed(2)} spread ${String(r.spread).padStart(3)} steps ${r.steps.toFixed(1)}/s ${marks.join(' ')}`);
    } }
  } else if (mode === 'record') {
    const all = {};
    for (const f of figures) { await load(f); all[f] = {}; for (const m of motions) all[f][m] = await page.evaluate((m) => window.bench.record(m), m); console.log(f); }
    fs.writeFileSync(plain[0], JSON.stringify(all));
  } else if (mode === 'compare') {
    const was = JSON.parse(fs.readFileSync(plain[0], 'utf8')), within = Number(options.within ?? 0.002);
    for (const f of options.figures ? figures : Object.keys(was)) {
      await load(f);
      for (const m of options.motions ? motions : Object.keys(was[f])) {
        const a = was[f][m], b = await page.evaluate((m) => window.bench.record(m), m);
        let worst = 0, at = -1;
        // Seven numbers a bone: its place, and its turn (which is the same turn with every sign changed).
        for (let i = 0; i < Math.max(a.length, b.length); i += 7) {
          const n = (x, k) => x[i + k] ?? 99, far = (sign) => Math.max(...[3, 4, 5, 6].map((k) => Math.abs(n(a, k) - sign * n(b, k))));
          const d = Math.max(Math.abs(n(a, 0) - n(b, 0)), Math.abs(n(a, 1) - n(b, 1)), Math.abs(n(a, 2) - n(b, 2)), Math.min(far(1), far(-1)));
          if (d > worst) { worst = d; at = i; }
        }
        const ok = worst <= within; if (!ok) failures++;
        if (!ok || options.all) console.log(`${ok ? 'same' : 'DIFFERS'} ${f} ${m} by ${worst.toFixed(4)} at ${(at / a.length).toFixed(2)} of it`);
      }
    }
    console.log(failures ? `${failures} motions differ` : `every motion is the same within ${within}`);
  } else if (mode === 'cost') {
    for (const f of figures) { await load(f); console.log(f.padEnd(26), (await page.evaluate((ms) => ms.map((m) => `${m} ${window.bench.cost(m).toFixed(3)}`), motions)).join('  ')); }
  } else if (mode === 'clear') {
    for (const [f, arms] of pairs) { await load(f, arms); for (const m of motions) { const r = await page.evaluate(([m, p]) => window.bench.clear(m, p), [m, !!options.perched]); if (r) console.log(`${f} ${arms} ${m} ${r.rest.toFixed(3)} at rest, ${r.least.toFixed(3)} at ${r.at.toFixed(2)}`); } }
  } else if (mode === 'kit') {
    // Marked: an arm or a thing it carries of which no view shows enough, a thing that hangs off the body, a second hand off its weapon.
    let faults = 0;
    for (const [f, arms] of pairs) { try { await load(f, arms); } catch (e) { console.log(`${f} ${arms}: ${e.message}`); continue; } for (const m of options.motions ? motions : ['']) {
      const list = await page.evaluate((m) => window.bench.kit(m), m), names = await page.evaluate(() => window.bench.unit.holds?.load.holds.map((h) => [...h.held.filter(Boolean), ...h.belt, ...h.back].join(' ')) ?? []);
      const bad = (s) => (/arm/.test(s.part) ? s.share < 0.85 || (s.off ?? 0) > 45 : s.share < 0.55 || s.size < 2 || (s.off ?? 0) > 9);
      const said = list.filter((s) => options.all || bad(s)); faults += said.length;
      if (said.length) console.log(`${f} ${arms ?? ''} ${m} [${names.join(' | ')}] ${said.map((s) => `${s.part} ${Math.round(s.share * 100)}% of ${s.size.toFixed(1)}${s.off === null ? '' : ` off ${s.off.toFixed(0)}`}${m ? ` @${s.at.toFixed(2)}` : ''}`).join(', ')}`);
    } }
    console.log(`${faults} to look at`);
  } else { console.error('sheet, measure, audit, snap, record, compare or cost'); failures++; }
  await browser.close();
} finally { vite.kill(); }
process.exit(failures ? 1 : 0);
