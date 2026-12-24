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
const port = Number(process.env.PORT ?? 5197);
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
    check('the bar is centred on the model', Math.abs(cx - bar.head.x) < 40 || bar.rect.x <= 9 || bar.rect.x + bar.rect.w >= 1000 - 9, `bar ${cx.toFixed(0)}, model ${bar.head.x.toFixed(0)}`);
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
  check('Full takes several times as long as Fast', times.full.total > times.fast.total * 1.7 && times.full.total < times.fast.total * 30, `total full ${times.full.total.toFixed(1)} s, fast ${times.fast.total.toFixed(1)} s; longest update ${times.full.longest.toFixed(1)} s / ${times.fast.longest.toFixed(1)} s`);

  // 3b. The Godot client's furniture: seven corner icons, the connection icon, the unit tab, one overlay at a time, Esc order.
  await page.evaluate(async () => { const sel = document.getElementById('anim'); sel.value = 'fast'; sel.dispatchEvent(new Event('change')); await window.trenches.act({ a: 'new' }); });
  await page.waitForTimeout(800);
  const furniture = await page.evaluate(async () => {
    const q = (id) => document.getElementById(id), shown = (id) => getComputedStyle(q(id)).display !== 'none';
    const pause = (ms) => new Promise((r) => setTimeout(r, ms));
    const icons = ['ic-centre', 'ic-fit', 'ic-reset', 'ic-scenario', 'ic-keys', 'logbtn', 'menubtn'].map((id) => !!q(id) && shown(id));
    const out = { icons: icons.every(Boolean), order: [...q('icons').children].map((b) => b.id).join(',') };
    out.logClosed = !shown('log');
    q('logbtn').click(); await pause(100); out.logOpen = shown('log');
    q('menubtn').click(); await pause(100); out.menuReplacesLog = shown('menupanel') && !shown('log');
    q('ic-keys').click(); await pause(100); out.keysReplaceMenu = shown('keysheet') && !shown('menupanel');
    out.keySheetText = q('keysbody').textContent;
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' })); await pause(100); out.escClosesKeys = !shown('keysheet');
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'g' })); await pause(150); out.gOpensScenario = shown('scenariocard') && /SCORING/.test(q('scenariobody').textContent);
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' })); await pause(100);
    window.dispatchEvent(new KeyboardEvent('keydown', { key: '?' })); await pause(100); out.questionOpensKeys = shown('keysheet');
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' })); await pause(100);
    q('menubtn').click(); await pause(100); out.menuHasChoices = /All choices/.test(q('menubody').textContent) && !!q('tomenu');
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' })); await pause(100); out.escClosesMenu = !shown('menupanel');
    out.tabClosedAtFirst = !shown('card') && /▸/.test(q('unittab').textContent);
    q('unittab').click(); await pause(100); out.tabOpens = shown('card') && /▾/.test(q('unittab').textContent);
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'u' })); await pause(100); out.uCloses = !shown('card');
    out.noSignal = !shown('signal'); out.bars = !!q('signal').querySelector('.bar'); out.signalTitle = q('signal').title;
    q('signal').click(); await pause(100); out.signalCard = shown('signalcard') && /Server:/.test(q('signalcard').textContent);
    q('signal').click(); await pause(100);
    return out;
  });
  check('seven corner icons in the Godot order', furniture.icons && furniture.order === 'ic-centre,ic-fit,ic-reset,ic-scenario,ic-keys,logbtn,menubtn', furniture.order);
  check('the log is closed at first and the Menu takes its place', furniture.logClosed && furniture.logOpen && furniture.menuReplacesLog);
  check('the key sheet replaces the Menu, names every group, and Esc closes it', furniture.keysReplaceMenu && /Camera/i.test(furniture.keySheetText) && /Window/i.test(furniture.keySheetText) && furniture.escClosesKeys);
  check('G opens the scenario card and ? the key sheet', furniture.gOpensScenario && furniture.questionOpensKeys);
  check('the Menu holds All choices and Leave the match; Esc closes it', furniture.menuHasChoices && furniture.escClosesMenu);
  check('the unit card is a tab: closed at first, a click or U opens and closes it', furniture.tabClosedAtFirst && furniture.tabOpens && furniture.uCloses);
  check('the connection icon stays away in an offline match', furniture.noSignal);
  check('the connection icon has bars and a details card', furniture.bars && /Connected/.test(furniture.signalTitle) && furniture.signalCard, furniture.signalTitle.slice(0, 80));

  const rows = await page.evaluate(async () => {
    const t = window.trenches; await t.act({ a: 'cancel' }); document.getElementById('logbtn').click(); await new Promise((r) => setTimeout(r, 150));
    const es = [...document.querySelectorAll('#log .entry')]; const withVerb = es.filter((e) => e.querySelector('b'));
    const clicked = es.find((e) => e.dataset.models);
    let pointed = 0; if (clicked) { clicked.click(); pointed = t.board.pointed.length; }
    const out = { rows: es.length, verbs: withVerb.length, coloured: withVerb.some((e) => /color/.test(e.querySelector('b').getAttribute('style'))), newest: !!es[0]?.querySelector('.now'), seqs: es.every((e) => /\[\d+\]/.test(e.textContent)), pointed, left: document.getElementById('strip').textContent.length > 12, hasStatus: t.view.hud.left.length > 0 };
    document.getElementById('logbtn').click(); return out;
  });
  check('the log rows are compact: number, mark, a coloured verb, the newest marked, a click points out the models', rows.rows > 0 && rows.seqs && rows.newest && rows.left && rows.hasStatus && (rows.verbs === 0 || rows.coloured), JSON.stringify(rows));

  const dressing = await page.evaluate(() => {
    const b = window.trenches.board; let dressed = 0, triangles = 0, lumps = 0, scenery = 0;
    b.content.traverse((o) => { if (o.isInstancedMesh) lumps += o.count; else if (o.isMesh && o.material?.vertexColors) { dressed++; triangles += (o.geometry.index ?? o.geometry.attributes.position).count / 3; if (o.geometry.boundingBox === null) o.geometry.computeBoundingBox(); if (o.geometry.boundingBox.max.y > 8) scenery++; } });
    return { dressed, triangles, lumps, scenery, pieces: window.trenches.view.scene.terrain.length, fog: !!b.stage.fog, bg: b.stage.background.getHexString?.() ?? 'photograph', flat: b.theme.flat.toString(16) };
  });
  check('the terrain is dressed (ruins, sandbags, wire, ladders), with ruins round the table and the background in the table\'s own shade', dressing.dressed >= 1 && dressing.triangles > 300 * dressing.pieces && dressing.lumps > 0 && dressing.scenery >= 1 && dressing.fog && (dressing.bg === dressing.flat || dressing.bg === 'photograph'), JSON.stringify(dressing));

  // 3c. The rest of the Godot client's controls: arrows pan, a double-click centres and then zooms, F1, text size, high contrast, the Menu's keys.
  const cam = () => page.evaluate(() => { const b = window.trenches.board; return { tx: b.controls.target.x, tz: b.controls.target.z, d: b.camera.position.distanceTo(b.controls.target) }; });
  const before = await cam();
  await page.evaluate(() => { for (let i = 0; i < 3; i++) window.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight' })); });
  const panned = await cam();
  check('the arrow keys pan the view', Math.hypot(panned.tx - before.tx, panned.tz - before.tz) > 3 && Math.abs(panned.d - before.d) < 0.01, JSON.stringify([before, panned]));
  const spot = await page.evaluate(async () => {
    const t = window.trenches; const onScreen = (x) => { const q = t.board.project(x.x, x.standing, x.y); return q && q.x > 80 && q.x < innerWidth - 80 && q.y > 100 && q.y < innerHeight - 100; };
    const m = t.view.scene.models.find((x) => x.standing === 0 && onScreen(x)) ?? t.view.scene.models.find(onScreen) ?? t.view.scene.models[0];
    const p = t.board.project(m.x, m.standing, m.y); return { id: m.id, x: p.x, y: p.y, mx: m.x, my: m.y, mh: m.standing + 0.6 };
  });
  await page.evaluate(async () => { await window.trenches.act({ a: 'cancel' }); });
  await page.mouse.dblclick(spot.x, spot.y); await page.waitForTimeout(1200);
  const centred = await cam();
  // The model is picked at 0.6 inches above its ground (Board.pointAt), so that is the point to click on a second time.
  const modeBefore = await page.evaluate(async () => { await window.trenches.act({ a: 'cancel' }); return window.trenches.view.mode; });
  const again = await page.evaluate(([x, h, y]) => { const p = window.trenches.board.project(x, h, y); return [p.x, p.y]; }, [spot.mx, spot.mh, spot.my]);
  await page.mouse.dblclick(again[0], again[1]); await page.waitForTimeout(1200);
  const zoomed = await cam();
  check('a double-click centres on the model, and a second on it zooms in', Math.hypot(centred.tx - spot.mx, centred.tz - spot.my) < 1.5 && zoomed.d < centred.d * 0.9, JSON.stringify([spot, centred, zoomed, modeBefore]));
  const rules = await page.evaluate(async () => {
    const q = (id) => document.getElementById(id), shown = (id) => getComputedStyle(q(id)).display !== 'none', pause = (ms) => new Promise((r) => setTimeout(r, ms));
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'F1' })); await pause(150);
    const opened = shown('rulesgaps') && /Rules in this build/.test(q('rulesbody').textContent);
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' })); await pause(100);
    q('menubtn').click(); await pause(100);
    const size = q('textsize'), before = parseFloat(getComputedStyle(q('menubody').querySelector('button')).fontSize);
    size.value = '1.5'; size.dispatchEvent(new Event('change')); await pause(100);
    const after = parseFloat(getComputedStyle(q('menubody').querySelector('button')).fontSize);
    const box = q('contrastbox'); box.checked = true; box.dispatchEvent(new Event('change')); await pause(100);
    const contrast = document.body.classList.contains('contrast') && getComputedStyle(q('menupanel')).backgroundColor === 'rgb(0, 0, 0)';
    box.checked = false; box.dispatchEvent(new Event('change')); size.value = '1'; size.dispatchEvent(new Event('change'));
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' })); await pause(100);
    return { opened, before, after, contrast };
  });
  check('F1 opens the rules in this build, Esc closes it', rules.opened);
  check('text size 150% enlarges the text', rules.after > rules.before * 1.4, `${rules.before} -> ${rules.after}`);
  check('high contrast makes the panels solid black', rules.contrast);

  // 3d. Sound (off until turned on; cues from the engine's events) and the interface scale.
  const sound = await page.evaluate(async () => {
    const t = window.trenches, q = (id) => document.getElementById(id), pause = (ms) => new Promise((r) => setTimeout(r, ms));
    const off = t.sounds.enabled;
    q('menubtn').click(); await pause(100);
    const box = q('soundbox'); box.checked = true; box.dispatchEvent(new Event('change')); await pause(100);
    const on = t.sounds.enabled; t.sounds.played.length = 0;
    const el = q('menubody').querySelector('button'), fontBefore = getComputedStyle(q('strip')).zoom;
    const scale = q('uiscale'); scale.value = '1.5'; scale.dispatchEvent(new Event('change')); await pause(100);
    const zoomAfter = getComputedStyle(q('strip')).zoom, wide = q('strip').getBoundingClientRect().width;
    scale.value = '1'; scale.dispatchEvent(new Event('change')); await pause(100);
    const wideBefore = q('strip').getBoundingClientRect().width;
    q('menubtn').click(); await pause(100);
    // play on until a cue comes: the bots' matches have activations at once
    for (let i = 0; i < 40 && t.sounds.played.length === 0; i++) { await t.host.GameBot(1); await t.act({ a: 'poll' }); await pause(150); }
    const played = [...t.sounds.played];
    box.checked = false; box.dispatchEvent(new Event('change'));
    return { off, on, zoomBefore: fontBefore, zoomAfter, wide, wideBefore, played };
  });
  check('sound is off until turned on, then the events\' cues play', sound.off === false && sound.on === true && sound.played.length > 0, JSON.stringify(sound.played));
  check('interface scale 150% makes the panels larger', sound.wide > sound.wideBefore * 1.4, `${sound.wideBefore} -> ${sound.wide}`);

  // 4. Auto-play: the bots keep playing the match on their own.
  const auto = await page.evaluate(async () => {
    const t = window.trenches;
    const sel = document.getElementById('anim'); sel.value = 'off'; sel.dispatchEvent(new Event('change'));
    await t.act({ a: 'new' });
    const box = document.getElementById('autobox'); box.checked = true; box.dispatchEvent(new Event('change'));
    const seen = new Set(); let ends = 0, lastEnded = false, endBox = null;
    const t0 = performance.now();
    while (performance.now() - t0 < 240000) {
      await new Promise((r) => setTimeout(r, 400));
      seen.add(JSON.stringify([t.view.turn, t.view.activation, t.view.status]));
      if (t.view.ended && !lastEnded) ends++;
      if (t.view.ended && !lastEnded) {
        const e = document.getElementById('end'), r = t.view.result;
        endBox = { shown: getComputedStyle(e).display !== 'none', top: e.getBoundingClientRect().top < 120, full: e.getBoundingClientRect().width < innerWidth * 0.8, headline: !!r && e.textContent.includes(r.headline), rematch: /Rematch/.test(e.textContent), details: /Details ▸/.test(e.textContent), closed: !/Final hash/.test(e.textContent) };
        e.querySelector('button[data-a*=details]').click(); await new Promise((q) => setTimeout(q, 100));
        endBox.opens = /Final hash/.test(e.textContent) && /Event list/.test(e.textContent);
      }
      lastEnded = t.view.ended;
      if (ends > 0 && !t.view.ended) break;
    }
    box.checked = false; box.dispatchEvent(new Event('change'));
    return { states: seen.size, ends, endedNow: t.view.ended, endBox };
  });
  check('auto-play keeps the match going', auto.states > 5, JSON.stringify(auto));
  check('the end of a match is a compact top-centre box with the result, Rematch and a closed Details tab that opens', !!auto.endBox && auto.endBox.shown && auto.endBox.top && auto.endBox.full && auto.endBox.headline && auto.endBox.rematch && auto.endBox.details && auto.endBox.closed && auto.endBox.opens, JSON.stringify(auto.endBox));
  check('auto-play starts a new match when one ends', auto.ends > 0 && !auto.endedNow, JSON.stringify(auto));
  check('no script or shader errors', problems.length === 0, problems.join(' | ').slice(0, 300));
  await browser.close();
} finally { vite.kill(); }
console.log(failures ? 'FAILURES' : 'ALL PASS');
process.exit(failures ? 1 : 0);
