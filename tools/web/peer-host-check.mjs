// A player-hosted match whose host is lost: node tools/web/peer-host-check.mjs <publish-dir>
// The host's page reloads, closes, loses its network, or is opened twice; the guest waits, comes back by itself, or leaves.
import { check, finish, player, services, sleep, withPages } from './peer-lib.mjs';

await withPages(process.argv[2], 5198, async (browser, base) => {
  const hub = await services(), blockA = [];
  const a = await player(browser, base, 'host', { hub, block: blockA }), b = await player(browser, base, 'guest', { hub });
  const code = await a.host();
  await b.join(code);
  check('both pages enter the match', await a.inMatch() && await b.inMatch());

  const until = async (ms, test) => { const began = Date.now(); while (Date.now() - began < ms) { if (await test().catch(() => false)) return Math.round((Date.now() - began) / 1000); await sleep(250); } return null; };
  const together = () => until(90000, async () => { const s = [await a.status(), await b.status()]; return s.every((x) => x.connection === 'Connected' && !x.away); });
  const apart = () => until(30000, async () => (await b.status()).connection !== 'Connected');
  const panel = (p) => p.page.evaluate(() => { const e = document.getElementById('link'); return e.style.display === 'none' ? '' : e.innerText.trim(); });
  const state = (p) => p.page.evaluate(async () => { const v = JSON.parse(await window.trenches.host.PlayAct('{"a":"poll"}')); return { seat: v.seat, log: v.log.map((l) => `${l.seq} ${l.text}`).join('\n') }; });
  const plays = async () => { for (let i = 0; i < 20; i++) { const s = await b.step(); if (s) return s.fresh; await a.step(); await sleep(300); } return false; };
  const back = async (what, was) => {
    const s = await together(), now = [await state(a), await state(b)];
    check(`${what}: the two are together again with no click`, s !== null, `${s} s`);
    check(`${what}: the same seats and events`, now[0].seat === was[0].seat && now[1].seat === was[1].seat && now[0].log.startsWith(was[0].log) && now[0].log === now[1].log);
    check(`${what}: the match goes on`, await plays());
    await sleep(1500);
    check(`${what}: nothing is left on the guest's screen`, await panel(b) === '', await panel(b));
  };
  const both = async () => [await state(a), await state(b)];
  check('the guest plays', await plays());

  // What the guest is told is kept first, so a host killed at any moment comes back with it.
  await a.page.evaluate(() => {
    const put = window.realPut = IDBObjectStore.prototype.put;
    IDBObjectStore.prototype.put = function (...x) { const r = put.apply(this, x), t = Date.now(); const hold = () => { if (Date.now() - t < 800) this.get('x').onsuccess = hold; }; hold(); return r; };
  });
  let slow = null;
  for (let i = 0; i < 20 && !slow; i++) { slow = await b.step(); if (!slow) { await a.step(); await sleep(1200); } }
  await a.page.evaluate(() => { IDBObjectStore.prototype.put = window.realPut; });
  check('the guest hears of a move only once the host has kept it', slow?.fresh && slow.ms >= 750, JSON.stringify(slow));
  await sleep(1500);

  let was = await both();
  await a.page.reload();
  check('reload: the host is back in the match with no click', await a.inMatch(60000));
  await back('reload', was);

  was = await both();
  await a.page.close();
  check('close: the guest is told within seconds', await apart() !== null && (await sleep(1500), (await panel(b)) !== ''));
  const said = await panel(b);
  check('close: one short line and the way to the main menu', said.split('\n').filter((l) => l.trim()).length === 2 && said.split('\n')[0].length < 60 && /Main menu/i.test(said), JSON.stringify(said));
  await sleep(Number(process.env.AWAY ?? 40) * 1000);
  check('close: the guest is still trying', (await b.status()).connection === 'Reconnecting', JSON.stringify(await b.status()));
  await a.open();
  check('close: a new page goes on with the match by itself', await a.inMatch(60000));
  check('close: the same code', (await a.status()).code === code);
  await back('close', was);

  // A second tab must not host the same match beside the first.
  const first = a.page;
  await a.open();
  await sleep(3000);
  check('a second tab stays in the menu', !(await a.inMatch(3000)));
  const twice = await a.note();
  check('a second tab is told the match is open in another', /another tab/.test(twice), twice);
  await a.page.close();
  a.page = first;
  await sleep(1000);
  check('the first tab still plays', (await b.status()).connection === 'Connected' && await plays());

  // The network goes: no introduction, no connection, both pages still open.
  was = await both();
  blockA.push('peerjs', 'nostr');
  hub.drop(blockA);
  await a.page.evaluate(() => window.links.forEach((l) => l.close()));
  check('network: the guest is told', await apart() !== null);
  await sleep(20000);
  check('network: the host is told too', (await a.status()).away, JSON.stringify(await a.status()));
  blockA.length = 0;
  await a.page.evaluate(() => window.dispatchEvent(new Event('online')));
  await back('network', was);

  // The guest gives up, then thinks better of it.
  was = await both();
  await a.page.close();
  await apart();
  await b.page.click('#link [data-a*=mainmenu], #link button:has-text("Main menu")');
  check('the guest leaves for the main menu', await until(5000, () => b.page.isVisible('[data-do=go-play]')) !== null);
  await a.open();
  await a.inMatch(60000);
  await b.page.click('[data-do=go-play]'); await b.page.click('[data-do=against][data-id=online]');
  await b.page.click('[data-do=rejoin-saved]');
  check('and comes back to it later', await b.inMatch(60000) && await together() !== null, await b.note(100));
  await back('left', was);

  // A host who leaves for the main menu is not pulled back in on the next visit, but can still go back.
  await a.page.click('#menubtn').catch(() => {});
  await a.page.evaluate(() => { const go = document.querySelector('[data-go=leave]'); go.click(); document.querySelector('[data-go=leave]')?.click(); });
  check('the host leaves for the main menu', await until(8000, () => a.page.isVisible('[data-do=go-play]')) !== null);
  await a.reload();
  await a.page.click('[data-do=rejoin-saved]');
  check('the host who left stays in the menu until they rejoin', await a.inMatch(60000), await a.note(100));
  await back('host left', was);
  check('no page errors', a.problems.length + b.problems.length === 0, [...a.problems, ...b.problems].join(' | '));
});
finish('peer host');
