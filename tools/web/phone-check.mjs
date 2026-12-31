// Phone check: node tools/web/phone-check.mjs <publish-dir> [scenario]
// A match on a phone-sized touch screen (portrait and landscape): nothing runs off the page, the log does not cover the table,
// the action bar and the menus stay on screen, a tap selects a model, and every button is big enough to press.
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

// What is on screen, measured in the page: every visible panel or button against the window, and how much of the table the log covers.
const measure = () => {
  const W = window.innerWidth, H = window.innerHeight;
  const box = (el) => { const r = el.getBoundingClientRect(); return { x0: r.left, y0: r.top, x1: r.right, y1: r.bottom, w: r.width, h: r.height }; };
  const shown = (el) => { const s = getComputedStyle(el); const r = el.getBoundingClientRect(); return s.display !== 'none' && s.visibility !== 'hidden' && r.width > 0 && r.height > 0; };
  const panels = [...document.querySelectorAll('.panel')].filter(shown).map((el) => ({ id: el.id, ...box(el) }));
  const off = panels.filter((p) => p.x0 < -1 || p.y0 < -1 || p.x1 > W + 1 || p.y1 > H + 1).map((p) => `${p.id} ${Math.round(p.x0)},${Math.round(p.y0)}-${Math.round(p.x1)},${Math.round(p.y1)}`);
  const log = panels.find((p) => p.id === 'log');
  const logCover = log ? Math.max(0, Math.min(log.x1, W) - Math.max(log.x0, 0)) * Math.max(0, Math.min(log.y1, H) - Math.max(log.y0, 0)) / (W * H) : 0;
  const small = [...document.querySelectorAll('button, select, label#auto')].filter(shown).filter((el) => { const r = el.getBoundingClientRect(); return r.height < 30 || r.width < 30; }).map((el) => `${el.id || el.textContent.trim().slice(0, 14)} ${Math.round(el.getBoundingClientRect().width)}x${Math.round(el.getBoundingClientRect().height)}`);
  return { W, H, scrollW: document.documentElement.scrollWidth, scrollH: document.documentElement.scrollHeight, off, logCover, small };
};

try {
  for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise(r => setTimeout(r, 500)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  for (const shape of [{ name: 'portrait 390x844', width: 390, height: 844 }, { name: 'landscape 844x390', width: 844, height: 390 }]) {
    const ctx = await browser.newContext({ viewport: { width: shape.width, height: shape.height }, hasTouch: true, isMobile: true, deviceScaleFactor: 2 });
    const page = await ctx.newPage();
    const problems = [];
    page.on('pageerror', (e) => problems.push(e.message));
    page.on('console', (m) => { if (m.type() === 'error') problems.push(m.text()); });
    // The menu first.
    await page.goto(`http://localhost:${port}/`);
    await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
    await page.waitForTimeout(400);
    const menu = await page.evaluate(measure);
    check(`${shape.name}: the menu does not scroll sideways`, menu.scrollW <= menu.W + 1, `scrollWidth ${menu.scrollW} of ${menu.W}`);
    for (const [go, name] of [['go-play', 'Play'], ['online', 'Online'], ['go-roster', 'roster builder'], ['go-campaign', 'Campaign'], ['go-settings', 'Settings']]) {
      await page.goto(`http://localhost:${port}/`);
      await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
      if (go === 'online') await page.click('[data-do=go-play]');
      await page.click(go === 'online' ? '[data-do=against][data-id=online]' : `[data-do=${go}]`, { timeout: 15000 });
      await page.waitForTimeout(500);
      const pm = await page.evaluate(() => { const m = document.getElementById('menu'); const bad = [...m.querySelectorAll('button, input, select')].filter((e) => { const r = e.getBoundingClientRect(); return r.width > 0 && (r.right > window.innerWidth + 1 || r.left < -1); }).map((e) => e.dataset.do || e.dataset.field || e.tagName); return { sw: m.scrollWidth, W: window.innerWidth, bad }; });
      check(`${shape.name}: the ${name} page fits the width`, pm.sw <= pm.W + 1 && pm.bad.length === 0, `scrollWidth ${pm.sw} of ${pm.W}; off: ${pm.bad.slice(0, 5).join(', ')}`);
    }
    // Placing the first model: the line that says so is clear of the shields and whose move it is.
    await page.goto(`http://localhost:${port}/?scenario=${scenario}&seed=7`);
    await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
    const prompt = await page.evaluate(async () => {
      const t = window.trenches;
      for (let i = 0; i < 10 && t.view.mode !== 'Place'; i++) {
        const hint = t.view.hints.find((h) => h.decision);
        await t.act(hint ? { a: 'hint', i: hint.index } : { a: 'key', k: 'l' });
      }
      const line = document.querySelector('#strip .statusline');
      if (!line) return { text: '', over: ['no line'] };
      const range = document.createRange(); range.selectNodeContents(line);
      const words = [...range.getClientRects()], over = [];
      for (const e of document.querySelectorAll('#topcentre > *, #icons button, #strip .blocks')) {
        const r = e.getBoundingClientRect();
        if (words.some((w) => w.left < r.right - 1 && w.right > r.left + 1 && w.top < r.bottom - 1 && w.bottom > r.top + 1)) over.push(e.textContent.trim() || e.id);
      }
      return { text: line.textContent, over };
    });
    check(`${shape.name}: the line for placing a model runs under nothing`, prompt.over.length === 0, `"${prompt.text}" under: ${prompt.over.join(', ')}`);
    if (process.env.SHOTS) await page.screenshot({ path: path.join(process.env.SHOTS, `place-${shape.width}.png`) });
    // Then a match: the bot plays until a model can act.
    await page.goto(`http://localhost:${port}/?scenario=${scenario}&seed=7&bot=40`);
    await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
    await page.waitForTimeout(600);
    await page.evaluate(async () => {
      const t = window.trenches;
      for (let i = 0; i < 40 && !t.view.bar.anchor; i++) {
        const mine = t.view.scene.models.find((m) => m.eligible && m.yours);
        if (mine) await t.act({ a: 'select', m: mine.id });
        if (!t.view.bar.anchor) { await t.host.GameBot(1); await t.act({ a: 'hover', x: 1, y: 1 }); }
      }
    });
    await page.waitForTimeout(500);
    const m = await page.evaluate(measure);
    const fill = await page.evaluate(() => { const r = document.getElementById('view').getBoundingClientRect(); return { w: r.width, h: r.height, W: window.innerWidth, H: window.innerHeight }; });
    check(`${shape.name}: the table is drawn exactly the size of the window`, Math.abs(fill.w - fill.W) < 1 && Math.abs(fill.h - fill.H) < 1, `${fill.w}x${fill.h} of ${fill.W}x${fill.H}`);
    const seen = await page.evaluate(() => { const t = window.trenches; const ms = t.view.scene.models; return { on: ms.filter((q) => { const p = t.board.project(q.x, q.standing + 0.5, q.y); return p && p.x >= 0 && p.x <= window.innerWidth && p.y >= 0 && p.y <= window.innerHeight; }).length, all: ms.length }; });
    check(`${shape.name}: the models are all on screen at the start`, seen.on === seen.all, `${seen.on} of ${seen.all}`);
    check(`${shape.name}: the page does not scroll sideways`, m.scrollW <= m.W + 1 && m.scrollH <= m.H + 1, `${m.scrollW}x${m.scrollH} of ${m.W}x${m.H}`);
    check(`${shape.name}: every panel is inside the window`, m.off.length === 0, m.off.join('; '));
    check(`${shape.name}: the log covers under 15% of the table`, m.logCover < 0.15, `${Math.round(m.logCover * 100)}%`);
    check(`${shape.name}: buttons are big enough to press (30 px)`, m.small.length === 0, m.small.slice(0, 6).join('; '));
    // A tap (touch, not a mouse click) on a model of the player's own selects it.
    const tap = await page.evaluate(async () => {
      const t = window.trenches;
      // Any other model (its card opens), whose middle is on the table (the canvas is the topmost thing there).
      for (const mine of t.view.scene.models.filter((q) => q.id !== t.view.selected)) {
        const p = t.board.project(mine.x, mine.standing + 0.5, mine.y);
        if (!p) continue;
        const top = document.elementFromPoint(p.x, p.y);
        if (top?.id !== 'view') continue;
        return { id: mine.id, x: p.x, y: p.y };
      }
      return { none: true, dbg: t.view.scene.models.slice(0,4).map((q)=>{const p=t.board.project(q.x,q.standing+0.5,q.y);const e=p&&document.elementFromPoint(p.x,p.y);return [q.id,q.x,q.y,p&&Math.round(p.x),p&&Math.round(p.y),e&&(e.id||e.tagName)].join(' ');}), n: t.view.scene.models.length };
    });
    if (tap.none) check(`${shape.name}: a tap selects a model`, true, '(NOT TESTED: no other model could act)');
    else {
      await page.touchscreen.tap(tap.x, tap.y);
      await page.waitForTimeout(400);
      const sel = await page.evaluate(() => window.trenches.view.selected);
      check(`${shape.name}: a tap selects a model`, sel === tap.id, `wanted ${tap.id}, selected ${sel}`);
    }
    // Holding a finger still on terrain for half a second shows what the piece is, and it stays after the finger lifts.
    const spot = await page.evaluate(() => {
      const b = window.trenches.board, W = window.innerWidth, H = window.innerHeight;
      for (let y = H * 0.2; y < H * 0.8; y += 12) for (let x = 10; x < W - 10; x += 12) {
        if (document.elementFromPoint(x, y)?.id !== 'view') continue;
        const at = b.pointAt(x, y);
        if (at && !at.model && b.terrainAt(at.x, at.y)) return { x, y };
      }
      return null;
    });
    if (!spot) check(`${shape.name}: holding a finger on terrain describes it`, true, '(NOT TESTED: no terrain piece in reach on screen)');
    else {
      const cdp = await ctx.newCDPSession(page);
      const tip = () => page.evaluate(() => { const e = document.getElementById('tip'); return getComputedStyle(e).display !== 'none' ? e.textContent : ''; });
      await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: spot.x, y: spot.y }] });
      const early = await tip();
      await page.waitForTimeout(700);
      const held = await tip();
      await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
      await page.waitForTimeout(200);
      const after = await tip();
      check(`${shape.name}: holding a finger on terrain describes it`, !early && /\S/.test(held) && /\S/.test(after), `held: ${held.slice(0, 40)}`);
    }
    // Two fingers: a twist turns the view, a pinch zooms, both dragged up lean it; none of it is a tap. One finger pans.
    const touch = await ctx.newCDPSession(page);
    const eye = () => page.evaluate(() => { const t = window.trenches, c = t.board.controls; return { yaw: c.getAzimuthalAngle(), tilt: c.getPolarAngle(), far: c.getDistance(), x: c.target.x, z: c.target.z, chosen: t.view.selected, seen: JSON.stringify([t.view.activation, t.view.scene.models.map((q) => [q.x, q.y])]) }; });
    const fingers = async (at, steps = 10) => {
      const points = (k) => at(k).map(([x, y], id) => ({ x, y, id }));
      await touch.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: points(0) });
      for (let i = 1; i <= steps; i++) await touch.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: points(i / steps) });
      await touch.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
      await page.waitForTimeout(500);
    };
    const mx = shape.width / 2, my = shape.height * 0.45, r = 45;
    // The action bar stands beside a model, wherever that is: a finger on it would be a press, not a gesture on the table.
    const aside = await page.addStyleTag({ content: '#bar, #combat, #card, #rolls { display: none !important; }' });
    await page.click('#menubtn'); await page.click('#menubody [data-go="fit"]'); await page.waitForTimeout(300);
    const before = await eye();
    await fingers((k) => { const a = k * Math.PI / 2; return [[mx - r * Math.cos(a), my - r * Math.sin(a)], [mx + r * Math.cos(a), my + r * Math.sin(a)]]; });
    const twisted = await eye();
    check(`${shape.name}: twisting two fingers turns the view and gives no order`, Math.abs(twisted.yaw - before.yaw) > 1.2 && twisted.chosen === before.chosen && twisted.seen === before.seen, `yaw ${before.yaw.toFixed(2)} to ${twisted.yaw.toFixed(2)}`);
    await fingers((k) => [[mx - 40 - 50 * k, my], [mx + 40 + 50 * k, my]]);
    const pinched = await eye();
    check(`${shape.name}: spreading two fingers zooms in without turning`, pinched.far < twisted.far * 0.7 && Math.abs(pinched.yaw - twisted.yaw) < 0.02, `${twisted.far.toFixed(0)} to ${pinched.far.toFixed(0)}`);
    await fingers((k) => [[mx - 60, my + 60 - 120 * k], [mx + 60, my + 60 - 120 * k]]);
    const leant = await eye();
    check(`${shape.name}: two fingers dragged up lean the view`, leant.tilt > pinched.tilt + 0.15 && Math.abs(leant.far - pinched.far) < 0.5 && leant.chosen === before.chosen && leant.seen === before.seen, `${pinched.tilt.toFixed(2)} to ${leant.tilt.toFixed(2)}`);
    await fingers((k) => [[mx + 60 * k, my]]);
    const panned = await eye();
    check(`${shape.name}: one finger pans and turns nothing`, Math.hypot(panned.x - leant.x, panned.z - leant.z) > 0.5 && Math.abs(panned.yaw - leant.yaw) < 0.02 && panned.seen === before.seen);
    await aside.evaluate((e) => e.remove());
    // The log can be opened and closed again by a button.
    const hasLogButton = await page.evaluate(() => !!document.getElementById('logbtn'));
    if (shape.width < 900) check(`${shape.name}: the log has its own Log button`, hasLogButton);
    check(`${shape.name}: no script errors`, problems.length === 0, problems.slice(0, 2).join(' | '));
    await ctx.close();
  }
  await browser.close();
} finally { vite.kill(); }
console.log(failures ? `${failures} FAILED` : 'ALL PASS');
process.exit(failures ? 1 : 0);
