// Roster matches for the web page: node tools/web/roster-matches-check.mjs <publish-dir>
// A legal roster is built in the page's engine for each of the six factions, then twelve hot-seat matches between
// different factions are played to the end by the setup bot. Each must start, end and raise no script errors.
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
const here = path.dirname(fileURLToPath(import.meta.url));
const require = createRequire(import.meta.url);
let playwright;
try { playwright = require('playwright'); } catch { playwright = require(path.join(execFileSync('npm', ['root', '-g']).toString().trim(), 'playwright')); }
const web = path.resolve(here, '../../web'), publish = path.resolve(process.argv[2] ?? '');
execFileSync('node', ['scripts/prepare.mjs', publish], { cwd: web, stdio: 'inherit' });
let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };
const port = Number(process.env.PORT ?? 5193);
const vite = spawn(path.join(web, 'node_modules/.bin/vite'), ['--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
vite.on('exit', (code) => { if (code && !vite.killed) { console.error(`Vite did not start: is port ${port} taken?`); process.exit(1); } });
try {
  for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise(r => setTimeout(r, 500)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 1000, height: 640 } });
  const errs = []; page.on('pageerror', e => errs.push(e.message)); page.on('console', m => { if (m.type() === 'error') errs.push(m.text().slice(0, 200)); });
  await page.addInitScript(() => localStorage.setItem('trenches.guide', '1'));   // the first-visit guide: menu-check covers it
  await page.goto(`http://localhost:${port}/`);
  await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
  const result = await page.evaluate(async () => {
    const h = window.trenches.host;
    const act = (o) => h.RosterAct(JSON.stringify(o));
    const view = () => JSON.parse(h.RosterView());
    const rosters = {};
    for (const f of view().factions) {
      act({ a: 'faction', id: f.id }); act({ a: 'variant', id: '' }); act({ a: 'name', text: `T ${f.id}` });
      let v = view();
      const cands = v.entries.filter((e) => !/required/.test(e.limit)).sort((a, b) => parseInt(a.cost) - parseInt(b.cost));
      for (const cheap of cands) {
        act({ a: 'clear' }); act({ a: 'faction', id: f.id }); act({ a: 'name', text: `T ${f.id}` });
        for (const e of view().entries.filter((e) => /required/.test(e.limit))) act({ a: 'add', id: e.id });
        let best = null;
        for (let i = 0; i < 8; i++) {
          act({ a: 'add', id: cheap.id });
          const t = view().total, ducats = parseInt(t);
          if (/ legal/.test(t) && !/problem/.test(t) && ducats >= 150) { best = t; break; }
        }
        if (best) break;
      }
      v = view();
      rosters[f.id] = { text: h.RosterText(), total: v.total, check: h.RosterCheck ? String(h.RosterCheck(h.RosterText())).slice(0, 100) : '' };
    }
    return rosters;
  });
  for (const [f, r] of Object.entries(result)) check(`a legal ${f} roster`, / legal/.test(r.total) && !/problem/.test(r.total) && /^ok/.test(r.check), r.total);
  const ids = Object.keys(result);
  const pairs = [];
  for (let i = 0; i < ids.length; i++) { pairs.push([ids[i], ids[(i + 1) % ids.length]]); pairs.push([ids[i], ids[(i + 3) % ids.length]]); }
  for (const [a, b] of pairs) {
    const r = await page.evaluate(async ([ta, tb, scen]) => {
      const h = window.trenches.host;
      const started = await h.GameStartWith(scen, 11, '', ta, tb, false);
      if (started !== 'ok') return { started: String(started).slice(0, 200) };
      const sent = await h.GameBot(400);
      const v = JSON.parse(h.PlayView());
      return { sent, note: h.GameBotNote().slice(0, 140), turn: v.turn, ended: v.ended, models: v.scene?.models?.length };
    }, [result[a].text, result[b].text, 'ranged']);
    check(`${a} v ${b} played to the end`, r.ended === true && r.sent > 20, JSON.stringify(r));
  }
  check('no script errors', errs.length === 0, JSON.stringify(errs.slice(0, 4)));
  await browser.close();
} finally { vite.kill(); }
console.log(failures === 0 ? 'ALL PASS' : `${failures} FAILED`);
process.exit(failures === 0 ? 0 : 1);
