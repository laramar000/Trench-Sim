// Page check for the web client (docs/web.md, P2): node tools/web/page-check.mjs <publish-dir> [scenario]
// Fills web/public from the publish output, serves the page with Vite, opens it in Chromium (Playwright) and checks that the
// board came up: the engine loaded, every model has its figure, no script or shader errors, the canvas is not blank.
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
const port = Number(process.env.PORT ?? 5199);
const vite = spawn(path.join(web, 'node_modules/.bin/vite'), ['--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
vite.on('exit', (code) => { if (code && !vite.killed) { console.error(`Vite did not start: is port ${port} taken?`); process.exit(1); } });
let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };
try {
  for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise(r => setTimeout(r, 500)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 1280, height: 800 } });
  const problems = [];
  page.on('pageerror', e => problems.push(e.message));
  page.on('console', m => { if (m.type() === 'error') problems.push(m.text()); });
  await page.goto(`http://localhost:${port}/?scenario=${scenario}`);
  let started = true;
  try { await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 }); } catch { started = false; }
  check('the page starts the engine and draws a board', started, started ? '' : await page.textContent('#status'));
  if (started) {
    await page.waitForTimeout(1500);
    const shot = await page.screenshot();
    const png = await page.evaluate(async (b64) => {
      const img = new Image(); img.src = 'data:image/png;base64,' + b64; await img.decode();
      const c = document.createElement('canvas'); c.width = img.width; c.height = img.height; const g = c.getContext('2d'); g.drawImage(img, 0, 0);
      const d = g.getImageData(0, 0, c.width, c.height).data; const seen = new Set();
      for (let i = 0; i < d.length; i += 4 * 97) seen.add((d[i] >> 4) * 256 + (d[i + 1] >> 4) * 16 + (d[i + 2] >> 4));
      return seen.size;
    }, shot.toString('base64'));
    check('the picture is not blank', png > 40, `${png} distinct colours`);
  }
  if (started) {
    // Real mouse play (P3): take a zone, place every model by clicking, choose a unit, move it by clicking.
    const view = () => page.evaluate(() => window.trenches.view);
    const screenOf = (x, y, h = 0) => page.evaluate(([x, y, h]) => {
      const t = window.trenches; const v = t.board.camera.position.clone(); v.set(x, h, y).project(t.board.camera);
      const w = document.getElementById('view').clientWidth;
      return { x: (v.x + 1) / 2 * w, y: (1 - v.y) / 2 * innerHeight };
    }, [x, y, h]);
    let v = await view();
    check('the match opens on a decision card', /YOUR CHOICE/.test(v.decisionTitle ?? ''), v.decisionTitle);
    await page.click('#decision button'); await page.waitForTimeout(300);
    check('with no unit selected there is no unit card', !(await page.evaluate(() => window.trenches.view.selected)) && await page.isHidden('#unitcard'));
    let placed = 0;
    for (let guard = 0; guard < 40; guard++) {
      v = await view();
      if (v.ended || !/Deployment/.test(v.phase)) break;
      if (v.hints.some(h => h.decision)) { await page.click('#decision button'); await page.waitForTimeout(250); continue; }
      if (v.mines) { await page.click('#mines button'); await page.waitForTimeout(250); await page.click('#mines button:has-text("Send")'); await page.waitForTimeout(400); continue; }
      if (!v.yourMove) { await page.waitForTimeout(200); continue; }
      if (v.mode !== 'Place') { await page.click('#bar button'); await page.waitForTimeout(250); continue; }
      const zone = v.scene.zones.find(z => z.seatLetter === v.seat).area;
      const n = v.scene.models.filter(m => m.seat === (v.seat === 'A' ? 'one' : 'two')).length;
      const s = await screenOf(zone.x0 + zone.width / 2, 18 + 3 * (n % 2 ? 1 : -1) * Math.ceil(n / 2));
      await page.mouse.move(s.x, s.y); await page.waitForTimeout(700);
      await page.mouse.click(s.x, s.y);
      let w = await view();
      for (let i = 0; i < 60 && w.scene.models.length <= v.scene.models.length; i++) { await page.waitForTimeout(250); w = await view(); }   // software drawing on a busy machine is slow
      if (w.scene.models.length > v.scene.models.length) placed++; else break;
    }
    check('every model is placed by clicking the table', placed >= 6, `${placed} placed`);
    await page.waitForTimeout(1200);
    const stats = await page.evaluate(() => ({ ...window.trenches.board.stats }));
    check('every model has its figure', stats.models > 0 && stats.figures >= stats.models && stats.plain === 0, JSON.stringify(stats));
    v = await view();
    check('deployment ends and the activation phase opens', !/Deployment/.test(v.phase), v.phase);
    for (let g = 0; g < 6 && v.hints.some(h => h.decision); g++) { await page.click('#decision button'); await page.waitForTimeout(300); v = await view(); }
    const mine = v.scene.models.find(m => m.yours && m.eligible);
    if (mine) {
      // A click on a name tag is a click on the model, even when the tag sits over the figure.
      // The old check also required the tag centre to miss the model, which failed whenever every tag sat over its own figure.
      let tag = null;
      for (let i = 0; i < 20 && !tag; i++) {
        tag = await page.evaluate(() => {
          const t = window.trenches, tags = [...document.querySelectorAll('.tag.unit')].map((e) => ({ id: e.textContent.trim().split(/\s/)[0], r: e.getBoundingClientRect() })).filter((q) => q.r.width > 0);
          for (const m of t.view.scene.models.filter((q) => q.yours && q.eligible)) {
            const own = tags.find((q) => q.id === m.id.toUpperCase());
            if (!own) continue;
            const x = own.r.left + own.r.width / 2, y = own.r.top + own.r.height / 2;
            if (tags.some((q) => q !== own && x >= q.r.left && x <= q.r.right && y >= q.r.top && y <= q.r.bottom)) continue;
            const el = document.elementFromPoint(x, y);
            if (el && el.id !== 'view' && !el.classList.contains('tag')) continue;
            return { id: m.id, x, y };
          }
          return null;
        });
        if (!tag) await page.waitForTimeout(150);
      }
      if (!tag) check('a click on a name tag selects its model', false, 'no tag stands clear to click');
      else {
        await page.mouse.click(tag.x, tag.y); await page.waitForTimeout(400);
        check('a click on a name tag selects its model', (await view()).selected === tag.id, `wanted ${tag.id}, selected ${(await view()).selected}`);
        await page.mouse.click(tag.x, tag.y); await page.waitForTimeout(600);
        check('and a second click keeps it', (await view()).selected === tag.id, `${(await view()).selected}`);
      }
      const s = await screenOf(mine.x, mine.y, 0.5); await page.mouse.click(s.x, s.y); await page.waitForTimeout(300);
      v = await view();
      check('clicking a model chooses it and the unit card names it', v.selected === mine.id && !/No unit/.test(v.panel.tab) && (await page.evaluate(() => document.querySelector('#unittab .name').textContent)) === v.panel.tab.split(' · ').slice(0, 2).join('') && (await page.locator('#unittab .stats b').count()) === 3, v.panel.tab);
      await page.click('#unittab'); await page.waitForTimeout(150);
      check('a click on the unit card opens the rest of it, and again closes it', (await page.evaluate(() => document.getElementById('card').style.display)) === 'block' && (await (async () => { await page.click('#unittab'); await page.waitForTimeout(150); return page.evaluate(() => document.getElementById('card').style.display); })()) === 'none');
      await page.keyboard.press('m'); await page.waitForTimeout(300);
      const t = await screenOf(mine.x + (mine.x < 18 ? 3 : -3), mine.y); await page.mouse.move(t.x, t.y); await page.waitForTimeout(250);
      v = await view();
      check('the Move preview shows a legal path', v.mode === 'Move' && v.preview && v.preview.legal, JSON.stringify(v.preview && v.preview.legal));
      // The view orbits on a right drag (and the choice stays); a right click that does not drag cancels; F squares it again.
      const angle = () => page.evaluate(() => { const b = window.trenches.board, c = b.controls; return { yaw: c.getAzimuthalAngle(), tilt: c.getPolarAngle(), max: c.maxPolarAngle, up: b.camera.position.y, floor: c.target.y }; });
      const rightDrag = async (dx, dy) => { await page.mouse.move(700, 400); await page.mouse.down({ button: 'right' }); await page.mouse.move(700 + dx, 400 + dy, { steps: 8 }); await page.mouse.up({ button: 'right' }); await page.evaluate(() => window.trenches.board.settle()); await page.waitForTimeout(300); };
      const start = await angle();
      await rightDrag(400, 0);
      const turned = await angle();
      v = await view();
      check('a right drag orbits the view and keeps the choice', Math.abs(Math.sin((turned.yaw - start.yaw) / 2)) > 0.7 && v.mode === 'Move', `yaw ${start.yaw.toFixed(2)} to ${turned.yaw.toFixed(2)}, mode ${v.mode}`);
      await rightDrag(0, -700);
      const low = await angle();
      check('leant as far as it goes, the view stays above the ground', low.tilt <= low.max + 1e-3 && low.up > 1 && Math.abs(low.floor) < 1e-6, JSON.stringify(low));
      await page.mouse.click(700, 400, { button: 'right' }); await page.waitForTimeout(400);
      v = await view(); const kept = await angle();
      check('a right click without a drag cancels and does not turn the view', v.mode === 'None' && Math.abs(kept.yaw - low.yaw) < 0.02, `mode ${v.mode}`);
      await page.keyboard.press('f'); await page.waitForTimeout(300);
      const square = await angle();
      check('Fit puts the view back to its first angle', Math.abs(square.yaw) < 1e-3 && Math.abs(square.tilt - start.tilt) < 0.02, JSON.stringify(square));
      await page.keyboard.press('m'); await page.waitForTimeout(300);
      await page.mouse.move(t.x + 8, t.y); await page.mouse.move(t.x, t.y); await page.waitForTimeout(400);
      await page.mouse.click(t.x, t.y);
      for (let i = 0; i < 60; i++) { await page.waitForTimeout(250); v = await view(); if (v.activation) break; }
      check('the click sends the move and the activation starts', /Move/.test(v.activation ?? '') , v.activation);
      check('the log shows the new events with dice', (await page.evaluate(() => document.querySelectorAll('#log .die').length)) > 0);
    } else check('a unit is ready to activate', false, v.status);
  }
  const unknown = await browser.newPage({ viewport: { width: 1280, height: 800 } });
  const unknownProblems = [];
  unknown.on('pageerror', e => unknownProblems.push(e.message));
  await unknown.goto(`http://localhost:${port}/?scenario=no-such-scenario`);
  let unknownReady = true;
  try { await unknown.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 }); } catch { unknownReady = false; }
  const home = unknownReady && (await unknown.locator('#menu [data-screen="home"]').count()) === 1 && !(await unknown.evaluate(() => document.body.classList.contains('playing')));
  check('an unknown scenario name opens the first screen', home && unknownProblems.length === 0, unknownReady ? unknownProblems.join(' | ') : await unknown.textContent('#status'));
  await unknown.close();
  const real = problems.filter(p => !/GPU stall|ReadPixels|vite/i.test(p));
  check('no script or shader errors', real.length === 0, real.slice(0, 3).join(' | '));
  await browser.close();
} finally {
  vite.kill();
}
console.log(failures === 0 ? 'page check: PASS' : `page check: ${failures} FAIL`);
process.exit(failures === 0 ? 0 : 1);
