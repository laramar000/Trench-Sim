// Menu check for the web client (docs/web.md, P4): node tools/web/menu-check.mjs <publish-dir>
// Opens the page with no ?scenario=, so the main menu shows. Settings and its notice, the developer screen, Play with the practice warbands, then the roster
// builder (faction, recruits, kit, save, reload after a page reload), and a hot-seat match played with two saved rosters.
import { spawn, execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const web = path.resolve(here, '../../web');
const publish = path.resolve(process.argv[2] ?? '');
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
  const page = await browser.newPage({ viewport: { width: 1280, height: 800 } });
  const problems = [];
  page.on('pageerror', e => problems.push(e.message));
  page.on('console', m => { if (m.type() === 'error') problems.push(m.text()); });
  await page.goto(`http://localhost:${port}/`);
  await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
  const on = (s) => page.locator(`#menu [data-screen="${s}"]`).count();
  // (A click on Start returns once the table is built, which is slow with software drawing.)
  const click = async (sel) => { await page.click(sel, { timeout: /start/.test(sel) ? 60000 : 8000 }); await page.waitForTimeout(150); };

  check('nothing stands before the main menu on a first visit', (await on('home')) === 1 && (await page.locator('#guide, body > .dialog:visible').count()) === 0);
  check('the main menu holds Play, Campaign, Rosters and Settings', (await page.locator('#menu .menuitems button').allTextContents()).join('|') === 'Play|Campaign|Rosters|Settings' && (await page.locator('#menu button').count()) === 4);
  await click('[data-do=go-settings]');
  check('Settings holds text size, interface scale, high contrast and sound, and Back returns', (await page.locator('#menu #homesettings #textsize, #menu #homesettings #uiscale, #menu #homesettings #contrastbox, #menu #homesettings #soundbox').count()) === 4);
  check('Settings ends with the fan project notice and the licences', /unofficial.*not affiliated/.test(await page.textContent('#menu .notice')) && !(await page.isVisible('#measure')));
  const licences = await page.evaluate(async () => (await fetch(document.querySelector('#menu .notice a').href)).text());
  check('the licences name three.js, .NET and every font', ['three.js authors', '.NET Foundation', 'Pirata', 'Germania', 'Barlow', 'League Gothic', 'SIL OPEN FONT LICENSE'].every((w) => licences.includes(w)), `${licences.length} characters`);
  await click('[data-do=go-home]');
  check('Back returns to the main menu', (await on('home')) === 1);
  await page.goto(`http://localhost:${port}/?dev`);
  await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
  await click('[data-do=go-developer]');
  check('the developer screen (?dev) lists every scenario, the server and the saved seat, and Back returns', (await page.locator('#menu [data-do=dev-start]').count()) >= 10 && (await page.locator('#menu [data-id=dev-server]').count()) === 1 && (await page.locator('#menu [data-id=dev-seat]').count()) === 1, String(await page.locator('#menu [data-do=dev-start]').count()));
  await click('[data-do=go-home]');
  await click('[data-do=go-settings]');
  check('the graphics cost measure is there for a developer', await page.isVisible('#measure'));
  await click('[data-do=go-home]');
  await page.goto(`http://localhost:${port}/`);
  await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });

  // Roster builder: a Principality list, a lieutenant with a rifle and armour, saved under a name.
  const build = async (name, entries, kit) => {
    if ((await on('roster')) === 1) await click('[data-do=go-home]');
    await click('[data-do=go-roster]');
    await page.fill('[data-field=name]', name);
    await page.selectOption('[data-field=faction]', 'principality');
    for (const e of entries) await click(`[data-do=add][data-id=${e}]`);
    for (const k of kit) {
      await page.evaluate(() => document.querySelectorAll('#menu details.cat').forEach((d) => { d.open = true; }));
      await click(`[data-do=kit][data-id=${k}]`);
    }
  };
  await build('Iron Line', ['lieutenant'], ['bolt-action-rifle', 'standard-armour']);
  await page.reload();
  await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
  await click('[data-do=go-roster]');
  check('an unsaved roster is still there after a reload', (await page.inputValue('[data-field=name]')) === 'Iron Line' && (await page.textContent('#menu')).includes('Lieutenant'));
  const text = await page.textContent('#menu');
  check('the builder shows the model, its kit and a total', text.includes('Lieutenant') && /ducats/.test(await page.textContent('[data-id=total]')), await page.textContent('[data-id=total]'));
  check('the check says the roster is ready for a match', (await page.textContent('[data-id=check]')).includes('ready'), (await page.textContent('[data-id=check]')).slice(0, 120));
  // Another faction cannot take the warband along: it asks before anything unsaved is lost.
  const faction = () => page.inputValue('[data-field=faction]');
  const other = await page.locator('[data-field=faction] option').evaluateAll((o) => o.map((x) => x.value).find((x) => x !== 'principality'));
  await page.selectOption('[data-field=faction]', other);
  check('another faction does not wipe the warband unasked', (await page.locator('[data-do=select]').count()) === 1 && (await faction()) === 'principality', await faction());
  if (await page.locator('[data-do=wipe]').count()) {
    await click('[data-do=wipe-no]');
    check('keeping it changes nothing', (await page.locator('[data-do=select]').count()) === 1 && (await faction()) === 'principality' && (await page.locator('[data-do=wipe]').count()) === 0);
    await page.selectOption('[data-field=faction]', other);
    await click('[data-do=wipe]');
    check('clearing it takes the other faction', (await page.locator('[data-do=select]').count()) === 0 && (await faction()) === other && (await page.locator('[data-do=wipe]').count()) === 0, await faction());
    await page.selectOption('[data-field=faction]', 'principality');
    check('an empty warband changes faction at once', (await faction()) === 'principality');
  } else check('the question can be answered', false);
  await build('Iron Line', ['lieutenant'], ['bolt-action-rifle', 'standard-armour']);
  // Mercenaries stand apart, after the list's own units, in the recruit list and in the warband, priced in Glory.
  const apart = page.locator('#menu [data-id=mercenaries]');
  check('mercenaries are listed in their own section, in Glory', (await apart.count()) === 1 && (await apart.locator('[data-do=add][data-id=observer]').count()) === 1 && (await apart.locator('[data-do=add][data-id=lieutenant]').count()) === 0 && /Glory/.test(await apart.textContent()));
  await click('[data-do=add][data-id=observer]');
  check('a hired mercenary stands in its own part of the warband', (await apart.count()) === 2 && /3 Glory/.test(await apart.nth(1).locator('.card em').textContent()) && /3 of 0 Glory/.test(await page.textContent('[data-id=total]')), await page.textContent('[data-id=total]'));
  await click('[data-do=remove][data-index="1"]');
  await click('[data-do=select][data-index="0"]');
  await click('[data-do=save]');
  check('saving says so', (await page.textContent('[data-id=roster-note]')).includes('Saved as Iron Line'));
  await click('[data-do=go-home]');
  await click('[data-do=go-roster]');
  await click('[data-do=remove][data-index="0"]');
  check('removing the model empties the warband', await page.locator('[data-do=remove]').count() === 0);
  await click('[data-do=delete]');
  check('a deleted roster leaves the list', await page.locator('[data-do=load][data-name="Iron Line"]').count() === 0);
  await build('Iron Line', ['lieutenant'], ['bolt-action-rifle', 'standard-armour']);
  await click('[data-do=save]');
  await page.fill('[data-field=name]', 'Mud Saints');
  await click('[data-do=save]');
  await page.reload();
  await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
  await click('[data-do=go-roster]');
  check('saved rosters are still there after a reload', await page.locator('[data-do=load][data-name="Iron Line"]').count() === 1 && await page.locator('[data-do=load][data-name="Mud Saints"]').count() === 1);
  await click('[data-do=load][data-name="Iron Line"]');
  check('loading brings the roster back', (await page.textContent('#menu')).includes('Loaded Iron Line') && (await page.inputValue('[data-field=name]')) === 'Iron Line');
  await page.fill('[data-field=name]', 'Not Saved');
  await click('[data-do=load][data-name="Mud Saints"]');
  check('loading over unsaved work asks first', (await page.locator('[data-do=wipe]').count()) === 1 && (await page.textContent('[data-do=wipe]')) === 'Replace the warband' && (await page.inputValue('[data-field=name]')) === 'Not Saved', JSON.stringify([await page.locator('[data-do=wipe]').allTextContents(), await page.inputValue('[data-field=name]'), await page.locator('[data-do=remove]').count()]));
  await click('[data-do=wipe-no]');
  check('keeping it leaves the unsaved warband', (await page.inputValue('[data-field=name]')) === 'Not Saved' && (await page.locator('[data-do=wipe]').count()) === 0);
  await click('[data-do=load][data-name="Mud Saints"]');
  await click('[data-do=wipe]');
  check('replacing it loads the saved one', (await page.inputValue('[data-field=name]')) === 'Mud Saints');
  await click('[data-do=load][data-name="Iron Line"]');
  check('loading over a saved warband does not ask', (await page.locator('[data-do=wipe]').count()) === 0 && (await page.inputValue('[data-field=name]')) === 'Iron Line');
  check('the builder offers export, import and clear', (await page.locator('[data-do=export]').count()) === 1 && (await page.locator('[data-do=import]').count()) === 1 && (await page.locator('[data-do=clear]').count()) === 1);
  const exported = await page.evaluate(() => window.trenches.host.RosterText());
  await page.setInputFiles('[data-import=roster]', { name: 'Iron Line.roster.json', mimeType: 'application/json', buffer: Buffer.from(exported) });
  await page.waitForFunction(() => (document.querySelector('[data-id=roster-note]')?.textContent ?? '').includes('Loaded'));
  check('import brings a roster file back', (await page.inputValue('[data-field=name]')) === 'Iron Line' && (await page.textContent('#menu')).includes('Lieutenant'));
  await click('[data-do=clear]');
  check('clear roster empties the warband', await page.locator('[data-do=remove]').count() === 0);
  await click('[data-do=load][data-name="Iron Line"]');
  await click('[data-do=go-home]');

  // The picker: a size and a game, mixed warbands only, and an older guns-only choice carries over.
  await click('[data-do=go-play]');
  await page.evaluate(() => localStorage.setItem('trenches.play', JSON.stringify({ scenario: 'ranged-2v2-towers', map: '', one: '', two: '' })));
  await click('[data-do=go-home]');
  await click('[data-do=go-play]');
  const picked = async () => [await page.inputValue('[data-field=size]'), await page.inputValue('[data-field=game]')].join();
  check('a kept guns-only choice becomes the mixed one', (await picked()) === '2,melee-towers', await picked());
  check('Play offers the computer, the same screen and online', (await page.locator('[data-do=against]').allTextContents()).join('|') === 'Computer|Same screen|Online' && await page.locator('[data-do=start-computer]').isEnabled());
  await click('[data-do=against][data-id=online]');
  check('online: a code to join, a match to host, no server address', await page.isVisible('[data-field=code]') && await page.isVisible('[data-do=join]') && await page.isVisible('[data-do=host]') && (await page.locator('[data-field=url]').count()) === 0);
  await click('[data-do=against][data-id=screen]');
  const sizes = await page.locator('[data-field=size] option').allTextContents();
  const games = await page.locator('[data-field=game] option').evaluateAll((o) => o.map((x) => x.value));
  check('four sizes and every game once, all mixed', sizes.join() === '1 v 1,2 v 2,3 v 3,4 v 4' && games.length === 13 && games.every((v) => /^melee(-[a-z][a-z-]*)?$/.test(v)), `${sizes.join()} | ${games.join()}`);
  await page.selectOption('[data-field=game]', 'melee-great-war');
  await page.selectOption('[data-field=size]', '3');
  await click('[data-do=go-home]');
  await click('[data-do=go-play]');
  check('size and game are remembered', (await picked()) === '3,melee-great-war' && (await page.evaluate(() => JSON.parse(localStorage.getItem('trenches.play')).scenario)) === 'melee-3v3-great-war', await picked());
  await click('[data-do=start]');
  await page.waitForFunction(() => document.body.classList.contains('playing') && window.trenches.view?.phase, null, { timeout: 60000 });
  const three = await page.evaluate(() => window.trenches.view.log.map(l => l.text).join(' | '));
  check('the picked size is the size played', /, 6 models/.test(three), three.slice(-160));
  await click('#menubtn');
  await click('#tomenu');
  check('leaving a match asks first', await page.evaluate(() => document.body.classList.contains('playing')));
  await click('#menubtn');
  await click('#menubtn');
  await click('#tomenu');
  check('closing the Menu takes the question back', await page.evaluate(() => document.body.classList.contains('playing')));
  await click('#tomenu');

  // Play: one seat with a roster and one without is refused in words; both with rosters starts the match.
  await click('[data-do=go-play]');
  await page.selectOption('[data-field=one]', 'Iron Line');
  check('one roster only is refused', (await page.textContent('[data-id=play-note]')).includes('both seats') && await page.locator('[data-do=start]').isDisabled());
  await page.selectOption('[data-field=two]', 'Mud Saints');
  check('two saved rosters leave no size to pick', (await page.locator('[data-field=size]').count()) === 0);
  await page.selectOption('[data-field=game]', 'melee');
  await click('[data-do=start]');
  await page.waitForFunction(() => window.trenches?.view?.scene?.models?.length !== undefined && document.body.classList.contains('playing'), null, { timeout: 60000 });
  const created = await page.evaluate(() => window.trenches.view.log.map(l => l.text).join(' | '));
  check('the match starts with the two rosters (2 models between them)', /, 2 models/.test(created), created.slice(-160));
  check('the board is drawn for the roster match', await page.evaluate(() => window.trenches.board.stats.terrain > 0));
  // Menu button returns, and the practice warbands start too.
  await click('#menubtn');
  await click('#tomenu');
  await click('#tomenu');
  check('the Menu button returns to the main menu', (await on('home')) === 1);
  await click('[data-do=go-play]');
  await page.selectOption('[data-field=one]', '');
  await page.selectOption('[data-field=two]', '');
  await click('[data-do=start]');
  await page.waitForFunction(() => document.body.classList.contains('playing') && window.trenches.view?.phase, null, { timeout: 60000 });
  check('the practice warbands start a match', (await page.evaluate(() => window.trenches.view.scene.models.length)) >= 0);
  // Closing the tab with a roster that is not saved asks first. A saved roster does not.
  await click('#menubtn');
  await click('#tomenu');
  await click('#tomenu');
  await click('[data-do=go-roster]');
  await click('[data-do=clear]');
  await page.fill('[data-field=name]', 'Unsaved Line');
  await click('[data-do=add][data-id=lieutenant]');
  let asked = '';
  page.once('dialog', async (d) => { asked = d.type(); await d.dismiss(); });
  await page.reload({ timeout: 5000 }).catch(() => {});
  check('closing the tab with an unsaved roster asks first', asked === 'beforeunload', asked);
  const accept = async (d) => { await d.accept(); };
  page.on('dialog', accept);
  await page.reload({ timeout: 120000 });
  page.off('dialog', accept);
  await page.waitForFunction(() => document.getElementById('status').classList.contains('done'), null, { timeout: 120000 });
  await click('[data-do=go-roster]');
  check('the unsaved roster is still there after that close', (await page.inputValue('[data-field=name]')) === 'Unsaved Line' && (await page.locator('[data-do=remove]').count()) === 1);
  const real = problems.filter(p => !/GPU stall|ReadPixels|vite/i.test(p));
  check('no script or shader errors', real.length === 0, real.slice(0, 3).join(' | '));
  await browser.close();
} finally {
  vite.kill();
}
console.log(failures === 0 ? 'menu check: PASS' : `menu check: ${failures} FAIL`);
process.exit(failures === 0 ? 0 : 1);
