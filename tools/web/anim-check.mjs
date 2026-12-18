// Animation check (docs/web.md, P5): node tools/web/anim-check.mjs <publish-dir> [scenario]
// The bot plays commands one at a time; each reply's beats must play (models glide, turn, fall, effects appear), a click
// must finish playback at once, and when it is over every model is exactly where the server has it.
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
const port = 5198;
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
  await page.goto(`http://localhost:${port}/?scenario=${scenario}&seed=7&bot=30`);
  await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
  await page.waitForTimeout(500);

  // The bot plays; each step's reply carries the new events' beats.
  const run = await page.evaluate(async () => {
    const t = window.trenches, sleep = (ms) => new Promise(r => setTimeout(r, ms));
    const seen = { steps: 0, withBeats: 0, kinds: {}, glideSamples: 0, glided: 0, tilted: 0, effects: 0, maxBusy: 0 };
    for (let step = 0; step < 60; step++) {
      await t.host.GameBot(1);
      const before = t.board.animator.stats.scheduled;
      await t.act({ a: 'hover', x: 1, y: 1 });
      seen.steps++;
      const scheduled = t.board.animator.stats.scheduled - before;
      if (scheduled > 0) seen.withBeats++;
      const models = t.view.scene.models.map(m => m.id);
      const start = performance.now();
      while (t.board.animator.busy && performance.now() - start < 4000) {
        seen.maxBusy = Math.max(seen.maxBusy, performance.now() - start);
        for (const m of t.view.scene.models) {
          const pose = t.board.poseOf(m.id);
          if (!pose) continue;
          seen.glideSamples++;
          if (Math.hypot(pose.x - m.x, pose.z - m.y) > 0.3) seen.glided++;
          if (pose.tilt > 0.1 && pose.tilt < 0.9) seen.tilted++;
        }
        if (t.board.animator.fx.children.length > 0) seen.effects++;
        await sleep(40);
      }
      void models;
    }
    seen.stats = { ...t.board.animator.stats };
    return seen;
  });
  console.log(JSON.stringify(run));
  check('new events bring beats', run.withBeats > 0, `${run.withBeats} of ${run.steps} replies`);
  check('models glide before they arrive', run.glided > 0, `${run.glided} samples away from the server's place`);
  check('effects are drawn while playing', run.effects > 0, `${run.effects} frames`);
  check('every beat that started finished', run.stats.finished >= run.stats.started, `${run.stats.started} started, ${run.stats.finished} finished`);

  check('figures walk their moves', run.stats.walks > 0, `${run.stats.walks} walk poses`);
  const limp = await page.evaluate(() => {
    const t = window.trenches, a = t.board.animator;
    const u = [...a.units.values()].find((x) => x.rig);
    if (!u) return { rigged: 0 };
    u.group.updateWorldMatrix(true, true);
    const joints = u.rig.standingWorld();
    const t0 = performance.now();
    const text = t.host.RagdollFall(u.id, joints, u.standing + 0.06, 0, 0, -0.6, u.tall, 0.65, true);
    const ms = performance.now() - t0;
    const frames = text && !text.startsWith('ERROR') ? JSON.parse(text) : null;
    return { rigged: [...a.units.values()].filter((x) => x.rig).length, ms, count: frames ? frames.length / 45 : 0, text: frames ? '' : text };
  });
  console.log(JSON.stringify(limp));
  check('figures have skeletons', limp.rigged > 0, `${limp.rigged}`);
  check('the engine works out a fall', limp.count > 1, `${limp.count} frames in ${Math.round(limp.ms)} ms ${limp.text}`);

  // At rest, every model is exactly where the server has it.
  await page.waitForFunction(() => !window.trenches.board.animator.busy, null, { timeout: 8000 });
  await page.waitForFunction(() => window.trenches.board.animator.fx.children.length === 0, null, { timeout: 3000 }).catch(() => {});
  await page.waitForTimeout(200);
  const rest = await page.evaluate(() => {
    const t = window.trenches; let worst = 0;
    for (const m of t.view.scene.models) { const p = t.board.poseOf(m.id); if (p) worst = Math.max(worst, Math.hypot(p.x - m.x, p.z - m.y)); }
    return { worst, busy: t.board.animator.busy, effects: t.board.animator.fx.children.length };
  });
  check('at rest every model is where the server has it', rest.worst < 0.001 && !rest.busy, `worst ${rest.worst.toFixed(4)}"`);
  check('no effects are left behind', rest.effects === 0, `${rest.effects}`);

  // A click finishes playback at once.
  const cut = await page.evaluate(async () => {
    const t = window.trenches;
    for (let i = 0; i < 30 && !t.board.animator.busy; i++) { await t.host.GameBot(1); await t.act({ a: 'hover', x: 1, y: 1 }); }
    const was = t.board.animator.busy;
    await t.act({ a: 'right' });
    return { was, now: t.board.animator.busy };
  });
  check('a command finishes playback at once', cut.was && !cut.now, JSON.stringify(cut));

  // Off plays nothing: no beats that take time.
  await page.selectOption('#anim', 'off');
  const off = await page.evaluate(async () => {
    const t = window.trenches; let longest = 0;
    for (let i = 0; i < 12; i++) { await t.host.GameBot(1); const r = await t.act({ a: 'hover', x: 1, y: 1 }); void r; longest = Math.max(longest, t.board.animator.busy ? 1 : 0); }
    return longest;
  });
  check('Off does not hold the board', off === 0, `${off}`);
  check('no script or shader errors', problems.length === 0, problems.slice(0, 3).join(' | '));
  await browser.close();
} finally { vite.kill(); }
console.log(failures ? `FAILED ${failures}` : 'ALL PASS');
process.exit(failures ? 1 : 0);
