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

  // 1b. The bar is small; while a move is chosen it leaves the model and goes faint to the bottom edge; a point the rules
  // refuse is said in red at the top centre (and nowhere else), and nothing floating there takes a click.
  const small = await page.evaluate(async () => {
    const t = window.trenches, q = (id) => document.getElementById(id), pause = (ms) => new Promise((r) => setTimeout(r, ms));
    const at = (el) => { const r = el.getBoundingClientRect(); return { x: r.x, y: r.y, w: r.width, h: r.height }; };
    const height = q('bar').querySelector('.row')?.getBoundingClientRect().height ?? 0;
    let move;
    for (let i = 0; i < 40 && !move; i++) {
      move = t.view.bar.items.find((b) => b.enabled && b.kind === 'Start' && /^(Move|Dash)/.test(b.label));
      if (move) break;
      const begin = t.view.bar.items.find((b) => b.enabled && b.kind === 'Activate');
      if (begin) { await t.act({ a: 'bar', i: begin.index }); continue; }
      const end = t.view.bar.items.find((b) => b.enabled && b.kind === 'EndActivation');
      if (end) { await t.act({ a: 'bar', i: end.index }); continue; }   // (one that has moved already: on to the next)
      await t.act({ a: 'cancel' });
      const mine = t.view.scene.models.find((m) => m.eligible && m.yours && m.id !== t.view.selected);
      if (mine) await t.act({ a: 'select', m: mine.id }); else await t.host.GameBot(1), await t.act({ a: 'hover', x: 1, y: 1 });
    }
    if (!move) return { height, mode: null, state: [t.view.mode, t.view.selected, t.view.pending, t.view.panel, t.view.bar.items.map((b) => `${b.kind}:${b.label}:${b.enabled}`), t.view.scene.models.map((m) => `${m.id}${m.eligible ? 'e' : ''}${m.yours ? 'y' : ''}`)] };
    await t.act({ a: 'bar', i: move.index });
    await t.act({ a: 'hover', x: 0.5, y: 0.5 }); await pause(200);
    const err = q('errline'), r = err.getBoundingClientRect();
    const out = { height, mode: t.view.mode, docked: q('bar').classList.contains('docked'), bar: at(q('bar')), hovered: err.textContent, shown: err.classList.contains('on'), top: r.y, centre: r.x + r.width / 2, through: document.elementFromPoint(r.x + r.width / 2, r.y + r.height / 2)?.id !== 'errline', elsewhere: !!q('info').querySelector('.bad') };
    await pause(4200); out.faded = !err.classList.contains('on');
    await t.act({ a: 'click', x: 0.5, y: 0.5, shift: false }); out.clicked = err.classList.contains('on') ? err.textContent : '';
    await t.act({ a: 'cancel' });
    return out;
  });
  check('the action bar is small', small.height > 0 && small.height <= 56, `${small.height} px`);
  if (small.mode) {
    check('choosing a move takes the bar to the bottom edge', small.docked && small.bar.y + small.bar.h > 700 - 40, JSON.stringify(small.bar));
    check('a refused point is said at the top centre, fades, and is said again on a click', small.shown && small.hovered.length > 5 && !/p\. \d|Not sent/.test(small.hovered) && small.top < 90 && Math.abs(small.centre - 500) < 3 && small.through && !small.elsewhere && small.faded && small.clicked.length > 5, JSON.stringify(small));
  } else check('a model could choose a move', false, JSON.stringify(small.state));

  // 1c. Each new roll is said over its model with its dice, in every animation speed, and fades away.
  const rolls = await page.evaluate(async () => {
    const t = window.trenches, sel = document.getElementById('anim'), pause = (ms) => new Promise((r) => setTimeout(r, ms)), out = {};
    for (const speed of ['off', 'fast', 'full']) {
      sel.value = speed; sel.dispatchEvent(new Event('change'));
      await t.act({ a: 'new' });
      let seen = null, moved = false;
      for (let i = 0; i < 150 && !seen; i++) {
        await t.host.GameBot(1);
        await t.act({ a: 'hover', x: 1, y: 1 });
        const made = t.view.anim?.rolls?.filter((r) => r.model) ?? [];
        if (!made.length) continue;
        await pause(made[0].at * t.board.animator.timeScale * 1000 + 250);
        // An earlier roll of the same model may still be fading: look for this one by its dice.
        const faces = made[0].faces.map(Math.abs).join();
        const el = [...document.querySelectorAll('.roll')].find((e) => e.dataset.model === made[0].model && [...e.querySelectorAll('.pip')].map((d) => d.dataset.face).join() === faces);
        if (!el) { seen = { missing: made[0] }; break; }
        const b = el.getBoundingClientRect(), head = t.board.headOf(made[0].model);
        seen = { word: el.querySelector('span').textContent, dice: [...el.querySelectorAll('.pip')].map((d) => Number(d.dataset.face)), want: made[0].faces.map(Math.abs), tone: el.className, through: getComputedStyle(el.parentElement).pointerEvents === 'none', over: !head || b.y < head.y + 1 };
      }
      out[speed] = seen;
    }
    await pause(4200);
    out.left = document.querySelectorAll('.roll').length;
    return out;
  });
  for (const speed of ['off', 'fast', 'full']) {
    const r = rolls[speed];
    check(`a roll shows over its model with its dice (${speed})`, !!r && !r.missing && r.word.length > 1 && r.dice.join() === r.want.join() && /good|bad|warn|plain/.test(r.tone) && r.through && r.over, JSON.stringify(r));
  }
  check('the rolls fade away', rolls.left === 0, `${rolls.left} left`);

  // 1d. Markers beside the name of every model that has them, and nothing on the rest.
  const marks = await page.evaluate(async () => {
    const t = window.trenches; document.getElementById('anim').value = 'off'; document.getElementById('anim').dispatchEvent(new Event('change'));
    await t.act({ a: 'new' });
    // Until somebody is bleeding (a match that ends first is followed by another).
    for (let i = 0; i < 900 && !t.view.scene.models.some((m) => m.bloodMarkers); i++) {
      if (t.view.ended) await t.act({ a: 'new' }); else { await t.host.GameBot(1); await t.act({ a: 'hover', x: 1, y: 1 }); }
    }
    await new Promise((r) => setTimeout(r, 500));
    const want = t.view.scene.models.map((m) => `${m.id.toUpperCase()}:${m.bloodMarkers || ''}/${m.blessingMarkers || ''}`).sort();
    const got = [...document.querySelectorAll('.tag.unit')].map((e) => `${e.firstChild.textContent.split(' ')[0]}:${e.querySelector('.mk.blood')?.textContent ?? ''}/${e.querySelector('.mk.blessing')?.textContent ?? ''}`).sort();
    return { some: t.view.scene.models.some((m) => m.bloodMarkers), want, got };
  });
  check('each model shows its own markers', marks.some && JSON.stringify(marks.want) === JSON.stringify(marks.got), JSON.stringify(marks).slice(0, 300));
  await page.evaluate(async () => { const sel = document.getElementById('anim'); sel.value = 'full'; sel.dispatchEvent(new Event('change')); await window.trenches.act({ a: 'new' }); });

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

  // 3. Full is slower than Fast: the same match (same seed, same bot) takes about 30% longer to play out.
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
  check('Full plays at 2.6 times the plan, Fast at the old Full pace', times.full.scale === 2.6 && times.fast.scale === 2, JSON.stringify(times));
  check('Full takes about 30% longer than Fast', times.full.total > times.fast.total * 1.15 && times.full.total < times.fast.total * 1.6, `total full ${times.full.total.toFixed(1)} s, fast ${times.fast.total.toFixed(1)} s; longest update ${times.full.longest.toFixed(1)} s / ${times.fast.longest.toFixed(1)} s`);

  // 3b. The match screen's furniture: three corner icons, the connection icon, the unit card, one overlay at a time, Esc order.
  await page.evaluate(async () => { const sel = document.getElementById('anim'); sel.value = 'fast'; sel.dispatchEvent(new Event('change')); await window.trenches.act({ a: 'new' }); });
  await page.waitForTimeout(800);
  const furniture = await page.evaluate(async () => {
    const q = (id) => document.getElementById(id), shown = (id) => getComputedStyle(q(id)).display !== 'none';
    const pause = (ms) => new Promise((r) => setTimeout(r, ms));
    const icons = ['ic-scenario', 'logbtn', 'menubtn'].map((id) => !!q(id) && shown(id));
    const out = { icons: icons.every(Boolean), order: [...q('icons').children].map((b) => b.id).join(',') };
    out.logClosed = !shown('log');
    q('logbtn').click(); await pause(100); out.logOpen = shown('log');
    q('menubtn').click(); await pause(100); out.menuReplacesLog = shown('menupanel') && !shown('log');
    q('menubody').querySelector('[data-go=keys]').click(); await pause(100); out.keysReplaceMenu = shown('keysheet') && !shown('menupanel');
    out.keySheetText = q('keysbody').textContent;
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' })); await pause(100); out.escClosesKeys = !shown('keysheet');
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'g' })); await pause(150); out.gOpensScenario = shown('scenariocard') && /SCORING/.test(q('scenariobody').textContent); out.scenarioClean = !/obj-|trench-|tower-|PROVISIONAL|\(U\d|Not built/.test(q('scenariobody').textContent);
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' })); await pause(100);
    window.dispatchEvent(new KeyboardEvent('keydown', { key: '?' })); await pause(100); out.questionOpensKeys = shown('keysheet');
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' })); await pause(100);
    q('menubtn').click(); await pause(100); out.menuLeaves = !!q('tomenu') && !q('menubody').querySelector('[data-go=scenario], [data-go=rules]');
    // An open drawer lies over the action bar, never under it.
    out.overBar = Number(getComputedStyle(q('menupanel')).zIndex) > Number(getComputedStyle(q('bar')).zIndex) && Number(getComputedStyle(q('log')).zIndex) > Number(getComputedStyle(q('bar')).zIndex);
    out.choices = window.trenches.view.hints.filter((h) => !h.onTable).length === q('menubody').querySelectorAll('[data-a]').length;
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' })); await pause(100); out.escClosesMenu = !shown('menupanel');
    { const t = window.trenches, m = t.view.scene.models[0]; if (!t.view.selected && m) { await t.act({ a: 'select', m: m.id }); await pause(100); } }
    out.tabClosedAtFirst = !shown('card') && q('unittab').getAttribute('aria-expanded') === 'false';
    q('unittab').click(); await pause(100); out.tabOpens = shown('card') && q('unittab').getAttribute('aria-expanded') === 'true';
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'u' })); await pause(100); out.uCloses = !shown('card');
    out.noSignal = !shown('signal'); out.bars = !!q('signal').querySelector('.bar'); out.signalTitle = q('signal').title;
    q('signal').click(); await pause(100); out.signalCard = shown('signalcard') && /Server:/.test(q('signalcard').textContent);
    q('signal').click(); await pause(100);
    return out;
  });
  check('three corner icons: scenario, log, menu', furniture.icons && furniture.order === 'ic-scenario,logbtn,menubtn', furniture.order);
  check('the log is closed at first and the Menu takes its place', furniture.logClosed && furniture.logOpen && furniture.menuReplacesLog);
  check('the key sheet replaces the Menu, names every group, and Esc closes it', furniture.keysReplaceMenu && /Camera/i.test(furniture.keySheetText) && /Window/i.test(furniture.keySheetText) && furniture.escClosesKeys);
  check('G opens the scenario card and ? the key sheet', furniture.gOpensScenario && furniture.questionOpensKeys);
  check('the scenario card has no names or notes of ours', furniture.scenarioClean);
  check('the Menu holds Leave the match and any choice the table does not offer; it lies over the action bar; Esc closes it', furniture.menuLeaves && furniture.choices && furniture.overBar && furniture.escClosesMenu);
  check('the rest of the unit card is closed at first, a click or U opens and closes it', furniture.tabClosedAtFirst && furniture.tabOpens && furniture.uCloses);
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
  // A model that acts is brought under the camera, even after the player has panned away.
  const followed = await page.evaluate(async () => {
    const t = window.trenches;
    t.board.pan(10, 0);
    const away = t.board.looking();
    let look = away, near = null;
    for (let i = 0; i < 16 && Math.hypot(look.x - away.x, look.y - away.y) < 1; i++) {
      await t.host.GameBot(1);
      await t.act({ a: 'hover', x: 1, y: 1 });
      const t0 = performance.now();
      while (t.board.animator.moving && performance.now() - t0 < 8000) await new Promise((r) => setTimeout(r, 50));
      await new Promise((r) => setTimeout(r, 80));
      look = t.board.looking();
    }
    near = t.view.scene.models.map((m) => ({ id: m.id, d: Math.hypot(m.x - look.x, m.y - look.y), active: m.active })).sort((a, b) => a.d - b.d)[0];
    return { away, look, near, moved: Math.hypot(look.x - away.x, look.y - away.y) };
  });
  check('an action brings the camera to the model that acted', followed.moved > 1 && !!followed.near && followed.near.d < 2.5, JSON.stringify(followed));
  check('the arrow keys pan the view', Math.hypot(panned.tx - before.tx, panned.tz - before.tz) > 3 && Math.abs(panned.d - before.d) < 0.01, JSON.stringify([before, panned]));
  const spot = await page.evaluate(async () => {
    const t = window.trenches; const onScreen = (x) => { const q = t.board.project(x.x, x.standing, x.y); return q && q.x > 80 && q.x < innerWidth - 80 && q.y > 100 && q.y < innerHeight - 100; };
    const m = t.view.scene.models.find((x) => x.standing === 0 && onScreen(x)) ?? t.view.scene.models.find(onScreen) ?? t.view.scene.models[0];
    const p = t.board.project(m.x, m.standing, m.y); return { id: m.id, x: p.x, y: p.y, mx: m.x, my: m.y, mh: m.standing + 0.6 };
  });
  await page.evaluate(async () => { await window.trenches.act({ a: 'cancel' }); });
  // Both presses are sent at once and dated 0.12 s apart, as a hand makes them: page.mouse waits for a busy page between the two, and on a slow
  // machine that is longer than a double-click may take (Board counts from when a press was made).
  const hand = await page.context().newCDPSession(page);
  const dblclick = async (x, y) => { await page.mouse.move(x, y); const now = Date.now() / 1000; await Promise.all([1, 1, 2, 2].map((clickCount, i) => hand.send('Input.dispatchMouseEvent', { type: i % 2 ? 'mouseReleased' : 'mousePressed', x, y, button: 'left', clickCount, timestamp: now + i * 0.06 }))); };
  // The view is read once it has changed (or after 15 s without), not after a fixed time: a busy page answers late.
  const changed = async (test, arg) => { await page.waitForFunction(test, arg, { timeout: 15000 }).catch(() => {}); await page.waitForTimeout(400); };
  // The action bar stands beside a model and a decision card in the middle: a press on them would not be one on the table (as in phone-check).
  const aside = await page.addStyleTag({ content: 'body > :not(#view) { display: none !important; }' });
  await dblclick(spot.x, spot.y); await changed(([x, y]) => { const t = window.trenches.board.controls.target; return Math.hypot(t.x - x, t.z - y) < 0.3; }, [spot.mx, spot.my]);
  const centred = await cam();
  // The model is picked at 0.6 inches above its ground (Board.pointAt), so that is the point to click on a second time.
  const modeBefore = await page.evaluate(async () => { await window.trenches.act({ a: 'cancel' }); return window.trenches.view.mode; });
  const again = await page.evaluate(([x, h, y]) => { const p = window.trenches.board.project(x, h, y); return [p.x, p.y]; }, [spot.mx, spot.mh, spot.my]);
  const under = await page.evaluate(([x, y]) => { const e = document.elementFromPoint(x, y); return e?.id || e?.className || e?.tagName; }, again);
  await dblclick(again[0], again[1]); await changed((d) => { const b = window.trenches.board; return b.camera.position.distanceTo(b.controls.target) < d * 0.9; }, centred.d);
  const zoomed = await cam();
  check('a double-click centres on the model, and a second on it zooms in', Math.hypot(centred.tx - spot.mx, centred.tz - spot.my) < 1.5 && zoomed.d < centred.d * 0.9, JSON.stringify([spot, centred, zoomed, modeBefore, under]));
  // A double-click on bare ground shows the whole table again.
  const bare = await page.evaluate(() => { const b = window.trenches.board, s = window.trenches.view.scene; for (let y = 150; y < innerHeight - 150; y += 10) for (let x = 150; x < innerWidth - 150; x += 10) { if (document.elementFromPoint(x, y)?.id !== 'view') continue; const p = b.pointAt(x, y); if (p && !p.model && p.x > 0 && p.y > 0 && p.x < s.width && p.y < s.depth && !s.terrain.some((t) => t.objective && p.x >= t.area.x0 - 1 && p.x <= t.area.x1 + 1 && p.y >= t.area.y0 - 1 && p.y <= t.area.y1 + 1)) return [x, y]; } return null; });
  if (bare) { await dblclick(...bare); await changed((d) => { const b = window.trenches.board; return b.camera.position.distanceTo(b.controls.target) > d * 1.3; }, zoomed.d); }
  const whole = await cam();
  await aside.evaluate((e) => e.remove());
  check('a double-click on bare ground shows the whole table', !!bare && whole.d > zoomed.d * 1.3, JSON.stringify([bare, zoomed.d, whole.d]));
  const rules = await page.evaluate(async () => {
    const q = (id) => document.getElementById(id), shown = (id) => getComputedStyle(q(id)).display !== 'none', pause = (ms) => new Promise((r) => setTimeout(r, ms));
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'F1' })); await pause(150);
    const hidden = !shown('rulesgaps'); document.body.classList.add('dev');   // the rules in this build are a developer's
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'F1' })); await pause(150);
    document.body.classList.remove('dev');
    const opened = hidden && shown('rulesgaps') && /Rules in this build/.test(q('rulesbody').textContent);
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
  check('F1 opens the rules in this build for a developer only, Esc closes it', rules.opened);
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
        const waitUntil = performance.now() + 8000;
        while (getComputedStyle(e).display === 'none' && performance.now() < waitUntil) await new Promise((q) => setTimeout(q, 80));
        endBox = { shown: getComputedStyle(e).display !== 'none', top: e.getBoundingClientRect().top < 120, full: e.getBoundingClientRect().width < innerWidth * 0.8, headline: !!r && e.textContent.includes(r.headline), rematch: /Rematch/.test(e.textContent), details: /Details ▸/.test(e.textContent), closed: !/Final hash/.test(e.textContent), menu: /Main menu/.test(e.textContent), vp: !r?.score || (e.querySelector('.score')?.textContent.trim() === r.score && !/\bVP\b/.test(e.querySelector('.score')?.textContent ?? '')) };
        e.querySelector('button[data-a*=details]')?.click(); await new Promise((q) => setTimeout(q, 100));
        endBox.opens = /Final hash/.test(e.textContent) && /Event list/.test(e.textContent);
        endBox.oneHash = !!r?.hash && e.textContent.split(r.hash).length === 2;
      }
      lastEnded = t.view.ended;
      if (ends > 0 && !t.view.ended) break;
    }
    box.checked = false; box.dispatchEvent(new Event('change'));
    return { states: seen.size, ends, endedNow: t.view.ended, endBox };
  });
  check('auto-play keeps the match going', auto.states > 5, JSON.stringify(auto));
  check('the end of a match is a compact top-centre box with the result, Rematch and a closed Details tab that opens', !!auto.endBox && auto.endBox.shown && auto.endBox.top && auto.endBox.full && auto.endBox.headline && auto.endBox.rematch && auto.endBox.menu && auto.endBox.vp && auto.endBox.details && auto.endBox.closed && auto.endBox.opens && auto.endBox.oneHash, JSON.stringify(auto.endBox));
  check('auto-play starts a new match when one ends', auto.ends > 0 && !auto.endedNow, JSON.stringify(auto));
  check('no script or shader errors', problems.length === 0, problems.join(' | ').slice(0, 300));
  await browser.close();
} finally { vite.kill(); }
console.log(failures ? 'FAILURES' : 'ALL PASS');
process.exit(failures ? 1 : 0);
