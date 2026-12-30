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
const port = Number(process.env.PORT ?? 5198);
const vite = spawn(path.join(web, 'node_modules/.bin/vite'), ['--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
vite.on('exit', (code) => { if (code && !vite.killed) { console.error(`Vite did not start: is port ${port} taken?`); process.exit(1); } });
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
    const seen = { steps: 0, withBeats: 0, acts: {}, glideSamples: 0, glided: 0, tilted: 0, effects: 0, maxBusy: 0 };
    const a = t.board.animator, schedule = a.schedule;
    a.schedule = (anim) => { for (const b of anim?.beats ?? []) { const what = [b.kind, b.act, b.weapon].filter(Boolean).join(' '); if (b.act || b.weapon) seen.acts[what] = (seen.acts[what] ?? 0) + 1; } schedule.call(a, anim); };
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
    delete a.schedule;
    seen.stats = { ...t.board.animator.stats };
    return seen;
  });
  console.log(JSON.stringify(run));
  check('new events bring beats', run.withBeats > 0, `${run.withBeats} of ${run.steps} replies`);
  check('beats say what a model does and with what', Object.keys(run.acts).some((a) => /^Glide (Move|Dash|Charge)/.test(a)) && Object.keys(run.acts).some((a) => /^MuzzleFlash [A-Z]/.test(a)) && !Object.keys(run.acts).some((a) => /^Glide \w+ \w/.test(a)), Object.keys(run.acts).join(', '));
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
  await page.evaluate(() => { const s = document.getElementById('anim'); s.value = 'off'; s.dispatchEvent(new Event('change')); });
  const off = await page.evaluate(async () => {
    const t = window.trenches; let longest = 0;
    for (let i = 0; i < 12; i++) { await t.host.GameBot(1); const r = await t.act({ a: 'hover', x: 1, y: 1 }); void r; longest = Math.max(longest, t.board.animator.busy ? 1 : 0); }
    return longest;
  });
  check('Off does not hold the board', off === 0, `${off}`);
  // A shot's gun effects, on a made-up clock: flash and light at the muzzle, a streak that flies (wide on a miss), a kick that
  // leaves the firer where it stands, smoke and a spent case that outlive the flash; all gone once it is over.
  const gun = await page.evaluate(async () => {
    const t = window.trenches, a = t.board.animator, ms = t.view.scene.models;
    a.finish();
    // (One with a gun in its hands: the others throw a stone, and have no such shot to show.)
    const armed = (m) => a.units.get(m.id)?.rig?.mover.gun && m.status === 'standing', mine = ms.filter((m) => m.seat === 'one'), shooter = mine.find(armed) ?? ms.find(armed) ?? mine[0], target = ms.find((m) => m.seat !== shooter.seat);
    let clock = 500; a.now = () => clock; a.timeScale = 1;
    const base = { path: null, charging: null, from: null, at: null, size: 1, other: target.id, weapon: 'Rifle' };
    const run = (hit) => {
      a.finish(); clock += 10;
      a.schedule({ skip: false, length: 0.8, beats: [
        { ...base, hit, kind: 'MuzzleFlash', start: 0, seconds: 0.16, model: shooter.id },
        { ...base, hit, kind: 'Tracer', start: 0.03, seconds: 0.3, model: shooter.id },
        { ...base, hit, kind: 'Recoil', start: 0, seconds: 0.4, model: shooter.id },
      ] });
      const out = {}; const t0 = clock;
      clock = t0 + 0.04; a.frame(); out.flash = a.fx.children.length; out.light = a.glow.intensity; out.kickLean = a.units.get(shooter.id).pivot.rotation.x;
      const isStreak = (c) => c.type === 'Mesh' && c.geometry.type === 'CylinderGeometry' && c.geometry.parameters.radiusTop === 0.022;
      const streaks = a.fx.children.filter(isStreak);
      out.streak = streaks.length === 1 && streaks[0].visible;
      clock = t0 + 0.2; a.frame(); const s2 = a.fx.children.find(isStreak);
      out.end = s2 ? s2.position.toArray() : null;
      out.stayed = Math.hypot(a.units.get(shooter.id).group.position.x - shooter.x, a.units.get(shooter.id).group.position.z - shooter.y);
      clock = t0 + 0.30; a.frame(); out.smoke = a.fx.children.length;
      clock = t0 + 5; a.frame(); a.frame(); out.after = a.fx.children.length; out.lightAfter = a.glow.intensity;
      return out;
    };
    const who = () => { const v = a.units.get(shooter.id), g = v?.rig?.mover; return `${shooter.type} ${shooter.status}, gun ${g?.gun}, sends ${g?.fling}; of ${mine.map((m) => `${m.type} ${m.status} ${a.units.get(m.id)?.rig?.mover.gun}`).join(', ')}`; };
    return { who: who(), hit: run(true), miss: run(false), target: { x: target.x, y: target.y } };
  });
  check('a shot flashes at the muzzle with a light and a streak', gun.hit.flash >= 2 && gun.hit.light > 1 && gun.hit.streak, `${gun.who} ${JSON.stringify(gun.hit)}`);
  check('the firer kicks back but stays where it stands', gun.hit.kickLean < -0.05 && gun.hit.stayed < 0.001, `lean ${gun.hit.kickLean?.toFixed(3)} moved ${gun.hit.stayed}`);
  check('smoke and a case outlive the flash', gun.hit.smoke >= 2, `${gun.hit.smoke} effects at 0.3 s`);
  check('every gun effect and the light are gone afterwards', gun.hit.after === 0 && gun.hit.lightAfter === 0 && gun.miss.after === 0, JSON.stringify([gun.hit.after, gun.hit.lightAfter, gun.miss.after]));
  check('no script or shader errors', problems.length === 0, problems.slice(0, 3).join(' | '));
  await browser.close();
} finally { vite.kill(); }
console.log(failures ? `FAILED ${failures}` : 'ALL PASS');
process.exit(failures ? 1 : 0);
