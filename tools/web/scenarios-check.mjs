// Scenario sweep for the web page: node tools/web/scenarios-check.mjs <publish-dir> [scenario ...]
// Every scenario (ranged and melee) is opened, the setup bot fills the table, then auto-play keeps the match going for
// a while: it must load, keep playing (the combat log must keep growing) and raise no script errors. Turn and activation
// labels can stay put through a long melee activation, which is why melee-armoured-train used to fail with 4-5 "states".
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
const port = Number(process.env.PORT ?? 5197);
const out = '';
const vite = spawn(path.join(web, 'node_modules/.bin/vite'), ['--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
vite.on('exit', (code) => { if (code && !vite.killed) { console.error(`Vite did not start: is port ${port} taken?`); process.exit(1); } });
const ALL = ['ranged', 'melee', ...['trench-warfare', 'towers', 'fields-of-glory', 'great-war', 'high-ground', 'hunt-for-heroes', 'relic-hunt', 'supply-raid', 'dont-breathe', 'from-below', 'armoured-train', 'dragon-hunt'].flatMap((n) => [`ranged-${n}`, `melee-${n}`])];
const names = process.argv.length > 3 ? process.argv.slice(3) : ALL;
let failures = 0;
try {
  for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise(r => setTimeout(r, 500)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  for (const name of names) {
    const page = await browser.newPage({ viewport: { width: 1280, height: 800 } });
    const problems = [];
    page.on('pageerror', e => problems.push(e.message));
    page.on('console', m => { if (m.type() === 'error') problems.push(m.text()); });
    try {
      await page.goto(`http://localhost:${port}/?scenario=${name}&seed=5&bot=60`);
      await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
      const r = await page.evaluate(async () => {
        const t = window.trenches;
        const sel = document.getElementById('anim'); sel.value = 'off'; sel.dispatchEvent(new Event('change'));
        const box = document.getElementById('autobox'); if (!box) return { noBox: true };
        box.checked = true; box.dispatchEvent(new Event('change'));
        const seen = new Set(); let ends = 0, last = false; const t0 = performance.now();
        const logSeq = () => t.view.log?.length ? t.view.log[t.view.log.length - 1].seq : 0;
        const started = logSeq();
        while (performance.now() - t0 < 45000) {
          await new Promise(r => setTimeout(r, 400));
          seen.add(logSeq());
          if (t.view.ended && !last) ends++; last = t.view.ended;
          if (ends) break;
        }
        return { states: seen.size, logGrew: logSeq() - started, ends, turn: t.view.turn, models: t.view.scene?.models?.length, banner: document.getElementById('banner')?.textContent?.slice(0, 80) };
      });
      const ok = !r.noBox && (r.logGrew > 10 || r.ends > 0) && problems.length === 0; // dice differ run to run: a match may end early
      if (!ok) failures++;
      console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${JSON.stringify(r)} ${problems.length ? 'ERRORS ' + JSON.stringify(problems.slice(0, 3)) : ''}`);
    } catch (e) { failures++; console.log('FAIL', name, String(e).slice(0, 200), JSON.stringify(problems.slice(0, 3))); }
    await page.close();
  }
  await browser.close();
} finally { vite.kill(); }
console.log(failures === 0 ? 'ALL PASS' : `${failures} FAILED`);
process.exit(failures === 0 ? 0 : 1);
