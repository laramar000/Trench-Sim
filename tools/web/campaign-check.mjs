// Campaign play on the web page: node tools/web/campaign-check.mjs <publish-dir> [screenshot-dir]
// Two rosters are saved, a campaign of three matches is started with real clicks, each match is played to its end by the
// setup bot, and the steps after it (promotions, exploring, the camp) are clicked through to a winner. Also: the
// campaign outlives a reload, a match left half-way is offered again, and an exported file comes back with Import.
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
const here = path.dirname(fileURLToPath(import.meta.url));
const require = createRequire(import.meta.url);
let playwright;
try { playwright = require('playwright'); } catch { playwright = require(path.join(execFileSync('npm', ['root', '-g']).toString().trim(), 'playwright')); }
const web = path.resolve(here, '../../web'), publish = path.resolve(process.argv[2] ?? ''), shots = process.argv[3] ?? '';
execFileSync('node', ['scripts/prepare.mjs', publish], { cwd: web, stdio: 'inherit' });
let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };
const port = Number(process.env.PORT ?? 5217);
const vite = spawn('node', ['node_modules/vite/bin/vite.js', '--port', String(port), '--strictPort'], { cwd: web, stdio: 'ignore' });
vite.on('exit', (code) => { if (code && !vite.killed) { console.error(`Vite did not start: is port ${port} taken?`); process.exit(1); } });
try {
  for (let i = 0; i < 60; i++) { try { await fetch(`http://localhost:${port}/`); break; } catch { await new Promise((r) => setTimeout(r, 500)); } }
  const browser = await playwright.chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 1200, height: 800 } });
  page.setDefaultTimeout(60000);
  const errs = []; page.on('pageerror', (e) => errs.push(e.message)); page.on('console', (m) => { if (m.type() === 'error') errs.push(m.text().slice(0, 300)); });
  const open = async () => {
    await page.goto(`http://localhost:${port}/`);
    await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 180000 });
  };
  const shot = async (name) => { if (shots) { fs.mkdirSync(shots, { recursive: true }); await page.waitForTimeout(2500); await page.screenshot({ path: path.join(shots, `${name}.png`), fullPage: false }); } };
  await open();

  // With no roster saved the way to make one is offered.
  await page.click('[data-do="go-campaign"]');
  await page.click('[data-c="new"]');
  check('with no saved roster the builder is offered', await page.isVisible('[data-screen="campaign"] [data-do="go-roster"]'));
  await page.evaluate(() => {
    const h = window.trenches.host, act = (o) => h.RosterAct(JSON.stringify(o));
    const saved = {};
    for (const [name, faction, models] of [
      ['Iron Line', 'principality', [['lieutenant', 'pistol', 'sword-axe'], ['yeoman', 'bolt-action-rifle'], ['yeoman', 'trench-club'], ['yeoman', 'shotgun'], ['shock-trooper', 'pistol', 'trench-club']]],
      ['Mud Saints', 'principality', [['lieutenant', 'bolt-action-rifle', 'standard-armour'], ['yeoman', 'bolt-action-rifle'], ['yeoman', 'sword-axe'], ['yeoman', 'trench-club']]]]) {
      act({ a: 'faction', id: faction }); act({ a: 'clear' }); act({ a: 'name', text: name });
      for (const [entry, ...kit] of models) { act({ a: 'add', id: entry }); for (const k of kit) act({ a: 'kit', id: k }); }
      saved[name] = h.RosterText();
    }
    localStorage.setItem('trenches.rosters', JSON.stringify(saved));
  });
  await page.reload();
  await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 180000 });
  await page.click('[data-do="go-campaign"]');
  await page.click('[data-c="new"]');
  await page.selectOption('#camp-length', '3');
  await page.click('[data-c="create"]');
  await page.waitForSelector('.cp');
  check('a campaign starts with both warbands', (await page.locator('.cp .man').count()) === 9 && await page.isEnabled('[data-c="play"]'), await page.innerText('.cp header'));
  check('the first match is limited to 700 ducats and 10 models', (await page.innerText('.cp section[data-side="0"] .force')).includes('/ 700 ducats') && (await page.innerText('.cp section[data-side="0"] .force')).includes('/ 10 models'));
  await shot('start');

  const enabled = (sel) => page.locator(`${sel}:enabled`).first();
  const ends = { promoted: 0, reroll: 0, found: 0 };
  // One side's steps, by its buttons, until it is in camp.
  const settle = async (side) => {
    const at = `.cp section[data-side="${side}"]`;
    for (let i = 0; i < 40; i++) {
      const step = await page.getAttribute(at, 'data-step');
      if (step === 'camp') return true;
      const b = (a) => enabled(`${at} .step [data-does="${a}"]`);
      if (step === 'promote') { await (await b('promote').count() ? b('promote') : b('promoted')).click(); ends.promoted++; }
      else if (step === 'explore') await b('explore').click();
      else if (step === 'reroll') { if (await b('reroll').count()) { await b('reroll').click(); ends.reroll++; } else await b('keep').click(); }
      else if (step === 'found') { ends.found++; if (await b('offer').count()) await b('offer').click(); else if (await b('pick').count()) await b('pick').click(); else await b('leave').click(); }
    }
    return false;
  };
  // Makes a side able to fight: hires when no one is left, and sits models out when over the limit.
  const ready = async (side) => {
    const at = `.cp section[data-side="${side}"]`;
    for (let i = 0; i < 12 && await page.locator(`${at} .force b`).count(); i++) {
      const why = await page.innerText(`${at} .force b`);
      if (/no one/.test(why)) { if (!await page.locator(`${at} [data-sec="${side}-hire"][open]`).count()) await page.click(`${at} [data-sec="${side}-hire"] summary`); await enabled(`${at} [data-does="hire"]`).click(); }
      else { await page.locator(`${at} .man:not(.out):not(.on) .who`).last().click(); await enabled(`${at} [data-does="bench"]`).click(); }
    }
  };
  const fight = async () => {
    await page.click('[data-c="play"]');
    await page.waitForFunction(() => !document.body.classList.contains('menu'));
  };

  // Hiring and buying in the camp before the first match.
  const purse = () => page.innerText('.cp section[data-side="0"] .purse');
  const before = await purse();
  await page.click('[data-sec="0-hire"] summary');
  await enabled('[data-side="0"] [data-does="hire"][data-id="yeoman"]').click();
  await page.click('[data-sec="shop-Melee weapons"] summary');
  await enabled('[data-does="buy"][data-id="trench-club"]').click();
  await page.fill('[data-c="rename"]', 'Old Tom');
  await page.press('[data-c="rename"]', 'Tab');
  await page.waitForFunction(() => [...document.querySelectorAll('.cp .man')].some((m) => m.textContent.includes('Old Tom') && m.textContent.includes('Trench Club')));
  check('a recruit is hired, armed and named', (await purse()) !== before, `${before} -> ${await purse()}`);
  await shot('camp');

  // A match left half-way changes nothing and is offered again.
  await page.evaluate(() => {
    window.sawGenerating = false;
    new MutationObserver(() => { if (document.querySelector('[data-id=generating]')) window.sawGenerating = true; }).observe(document.body, { childList: true, subtree: true });
  });
  await page.click('[data-c="randommap"]');
  await page.waitForSelector('[data-c="ownmap"]');
  check('a random battlefield is offered', await page.evaluate(() => window.sawGenerating) && await page.isVisible('[data-c="ownmap"]'));
  await fight();
  await page.evaluate(() => window.trenches.host.GameBot(12));
  await page.click('#menubtn');
  await page.click('#tomenu');
  if (await page.evaluate(() => document.body.classList.contains('playing'))) await page.click('#tomenu'); // it asks first while the match is on
  await page.waitForSelector('.cp [data-c="play"]:enabled');
  check('a match left half-way is offered again', await page.getAttribute('.cp', 'data-played') === '0');

  await open();
  await page.click('[data-do="go-campaign"]');
  await page.click('[data-c="load"]');
  check('the campaign outlives a reload', (await page.innerText('.cp')).includes('Old Tom') && await page.isVisible('[data-c="ownmap"]'));

  for (let match = 1; match <= 3; match++) {
    await ready(0); await ready(1);
    await fight();
    const ended = await page.evaluate(async () => { for (let i = 0; i < 20; i++) { await window.trenches.host.GameBot(200); if (JSON.parse(window.trenches.host.PlayView()).ended) return true; } return window.trenches.host.GameBotNote(); });
    check(`match ${match} is played to its end`, ended === true, String(ended));
    await page.evaluate(() => window.trenches.act({ a: 'tick', t: 0 }));
    await page.waitForSelector('#end button:has-text("Campaign")');
    const kept = await page.evaluate(() => JSON.parse(Object.values(JSON.parse(localStorage.getItem('trenches.campaigns')))[0]).played);
    check(`match ${match} is counted and kept as it ends`, kept === match, `played ${kept}`);
    await page.click('#end button:has-text("Campaign")');
    await page.waitForSelector(`.cp[data-played="${match}"]`);
    if (match === 1) await shot('aftermath');
    if (match < 3) {
      check(`both sides reach the camp after match ${match}`, await settle(0) && await settle(1), JSON.stringify(ends));
      // Any skill owed is learned.
      for (let i = 0; i < 20 && await page.locator('.cp .learn button').count(); i++) await page.locator('.cp .learn button').first().click();
      if (match === 2) await shot('late');
    }
  }
  const winner = await page.innerText('[data-id="winner"]');
  check('the campaign ends with a winner', /wins the campaign|draw/.test(winner), `${winner} ${await page.innerText('[data-id="score"]')}`);
  check('its three matches are listed', (await page.locator('.cp .played li').count()) === 3);
  await shot('end');

  // Out as a file and back in.
  const [download] = await Promise.all([page.waitForEvent('download'), page.click('.cp [data-c="export"]')]);
  const file = path.join(process.env.TMPDIR ?? '/tmp', `campaign-check-${port}.json`);
  await download.saveAs(file);
  await page.click('.cp .back');
  await page.setInputFiles('[data-c="import"]', file);
  await page.waitForSelector('.cp [data-id="winner"]');
  await page.click('.cp .back');
  check('an exported campaign imports beside the first', (await page.locator('[data-c="load"]').count()) === 2, download.suggestedFilename());
  fs.writeFileSync(file, '{"format":"nonsense"}');
  await page.setInputFiles('[data-c="import"]', file);
  await page.waitForFunction(() => document.querySelector('[data-id="campaign-note"]').textContent.length > 0);
  check('a wrong file is refused in words', (await page.locator('[data-c="load"]').count()) === 2, await page.innerText('[data-id="campaign-note"]'));
  fs.rmSync(file);
  await page.locator('[data-c="delete"]').first().click();
  await page.locator('[data-c="delete"]').first().click();
  check('deleting asks once more', (await page.locator('[data-c="load"]').count()) === 1);

  // A phone: the two warbands one above the other, nothing wider than the screen.
  await page.setViewportSize({ width: 390, height: 780 });
  await page.click('[data-c="load"]');
  await page.waitForSelector('.cp');
  check('it fits a phone', await page.evaluate(() => document.getElementById('menu').scrollWidth <= window.innerWidth));
  await shot('phone');
  check('no script errors', errs.length === 0, JSON.stringify(errs.slice(0, 4)));
  await browser.close();
} finally { vite.kill(); }
console.log(failures === 0 ? 'ALL PASS' : `${failures} FAILED`);
process.exit(failures === 0 ? 0 : 1);
