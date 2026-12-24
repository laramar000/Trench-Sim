// Computer player check: node tools/web/computer-check.mjs <publish-dir> [picture-folder] [port]
// "Play against the computer" on the Play page: the player keeps Seat One, the computer moves on its own at a pace one can
// follow, and matches of several scenarios play to the end. The plain bot stands in for the player. Says how long the
// computer thinks in WebAssembly.
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const web = path.resolve(here, '../../web');
const publish = path.resolve(process.argv[2] ?? '');
const pictures = process.argv[3];
const require = createRequire(import.meta.url);
let playwright;
try { playwright = require('playwright'); } catch { playwright = require(path.join(execFileSync('npm', ['root', '-g']).toString().trim(), 'playwright')); }
execFileSync('node', ['scripts/prepare.mjs', publish], { cwd: web, stdio: 'inherit' });
const port = Number(process.argv[4] ?? 5231);
const vite = spawn(path.join(web, 'node_modules/.bin/vite'), ['--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
vite.on('exit', (code) => { if (code && !vite.killed) { console.error(`Vite did not start: is port ${port} taken?`); process.exit(1); } });
let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };
try {
  for (let i = 0; i < 120; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise(r => setTimeout(r, 500)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 1000, height: 700 } });
  await page.addInitScript(() => { try { localStorage.setItem('trenches.guide', '1'); } catch { /* none */ } });
  const problems = [];
  page.on('pageerror', e => problems.push(e.message));
  page.on('console', m => { if (m.type() === 'error') problems.push(m.text()); });
  await page.goto(`http://localhost:${port}/?seed=5`);
  await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 240000 });
  await page.click('[data-do=go-play]');
  if (pictures) await page.screenshot({ path: path.join(pictures, 'play-page.png') });
  await page.selectOption('[data-field=scenario]', 'melee');
  await page.click('[data-do=start-computer]');
  await page.waitForFunction(() => document.body.classList.contains('playing') && window.trenches.view?.phase, null, { timeout: 120000 });
  const seat = await page.evaluate(() => window.trenches.view.seat);
  // The player's turns are taken by the plain bot; the computer's come from the page by themselves.
  const seen = await page.evaluate(async () => {
    const t = window.trenches, at = [], seats = new Set();
    let last = t.view.log.at(-1)?.seq ?? -1;
    const end = performance.now() + 150000;
    while (performance.now() < end && at.length < 14 && !t.view.ended) {
      seats.add(t.view.seat);
      const seq = t.view.log.at(-1)?.seq ?? -1;
      if (t.view.yourMove) { await t.host.GameBot(1); await t.act({ a: 'poll' }); last = t.view.log.at(-1)?.seq ?? -1; }
      else if (seq > last) { at.push(Math.round(performance.now())); last = seq; }
      await new Promise(r => setTimeout(r, 20));
    }
    return { at, seats: [...seats], phase: t.view.phase };
  });
  const gaps = seen.at.slice(1).map((v, i) => v - seen.at[i]);
  check('the computer moves on its own', seen.at.length >= 10, `${seen.at.length} moves, ${seen.phase}`);
  check('at a pace one can follow', gaps.every(g => g >= 600), `shortest ${Math.min(...gaps)} ms`);
  check('the player stays in their own seat', seen.seats.length === 1 && seen.seats[0] === seat, seen.seats.join());
  await page.evaluate(() => window.trenches.act({ a: 'switch' }));
  check('there is no switching to the computer', (await page.evaluate(() => window.trenches.view.seat)) === seat && await page.locator('[data-go=switch]').count() === 0);
  if (pictures) await page.screenshot({ path: path.join(pictures, 'match.png') });

  // Whole matches, without the page between: the computer's thinking time and that nothing gets stuck.
  // A fresh page with no match on it, so its own timer does not play the same games.
  await page.goto(`http://localhost:${port}/`);
  await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 240000 });
  // Real rosters too: the dearest legal one of these factions that five or six models make.
  const rosters = await page.evaluate(() => {
    const h = window.trenches.host, act = (o) => h.RosterAct(JSON.stringify(o)), view = () => JSON.parse(h.RosterView()), made = {};
    for (const id of ['court', 'heretics']) {
      let most = 0;
      act({ a: 'faction', id });
      for (const pick of view().entries.filter((e) => !/required/.test(e.limit))) {
        act({ a: 'clear' }); act({ a: 'faction', id }); act({ a: 'name', text: id });
        for (const e of view().entries.filter((e) => /required/.test(e.limit))) act({ a: 'add', id: e.id });
        for (let i = 0; i < 5; i++) {
          act({ a: 'add', id: pick.id });
          const total = view().total, cost = parseInt(total);
          if (/ legal/.test(total) && !/problem/.test(total) && cost > most && /^ok/.test(h.RosterCheck(h.RosterText(), id))) { most = cost; made[id] = h.RosterText(); }
        }
      }
    }
    return made;
  });
  check('two real rosters', !!rosters.court && !!rosters.heretics);
  for (const [scenario, one, two] of [['ranged'], ['melee-trench-warfare'], ['melee-dont-breathe'], ['ranged-hunt-for-heroes'], ['melee-high-ground'],
    ['melee-great-war', 'heretics', 'court'], ['ranged', 'court', 'heretics']]) {
    const r = await page.evaluate(async ([name, one, two]) => {
      const h = window.trenches.host, times = [];
      const started = await h.GameStartWith(name, 5, '', one, two, true);
      if (started !== 'ok') return { started };
      const deadline = performance.now() + 240000;
      while (performance.now() < deadline) {
        const t0 = performance.now(), answer = await h.GameComputer();
        if (answer === 'sent') { times.push(performance.now() - t0); continue; }
        if (answer !== 'wait') return { stuck: answer };
        if (await h.GameBot(1) === 0) break;
      }
      const v = JSON.parse(h.PlayView());
      times.sort((a, b) => a - b);
      return { ended: v.ended, result: v.result?.headline, moves: times.length, median: Math.round(times[times.length >> 1]), slow: Math.round(times[Math.floor(times.length * 0.95)]), longest: Math.round(times.at(-1)) };
    }, [scenario, rosters[one] ?? '', rosters[two] ?? '']);
    check(`${scenario} ${one ? `${one} v ${two} ` : ''}plays to the end`, r.ended === true, JSON.stringify(r));
  }
  check('no script or shader errors', problems.length === 0, problems.slice(0, 3).join(' | '));
  await browser.close();
} finally {
  vite.kill();
}
console.log(failures === 0 ? 'computer check: PASS' : `computer check: ${failures} FAIL`);
process.exit(failures === 0 ? 0 : 1);
