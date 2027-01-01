// Guest takeover of a player-hosted match: node tools/web/peer-takeover-check.mjs <publish-dir>
// The host disappears, the guest takes over from its kept copy, the match goes on, and the old host comes back as the guest.
import { check, finish, player, services, sleep, withPages } from './peer-lib.mjs';

await withPages(process.argv[2], 5199, async (browser, base) => {
  const hub = await services();
  const a = await player(browser, base, 'host', { hub, query: '?takeover=8' });
  const b = await player(browser, base, 'guest', { hub, query: '?takeover=8' });
  const code = await a.host();
  await b.join(code);
  check('both pages enter the match', await a.inMatch() && await b.inMatch());

  const until = async (ms, test) => { const began = Date.now(); while (Date.now() - began < ms) { if (await test().catch(() => false)) return true; await sleep(250); } return false; };
  const panel = (p) => p.page.evaluate(() => { const e = document.getElementById('link'); return e.style.display === 'none' ? '' : e.innerText.trim(); });
  const state = (p) => p.page.evaluate(async () => { const v = JSON.parse(await window.trenches.host.PlayAct('{"a":"poll"}')); return { seat: v.seat, log: v.log.map((l) => `${l.seq} ${l.text}`).join('\n') }; });
  const plays = async (first, second) => { for (let i = 0; i < 24; i++) { const s = await first.step(); if (s) return s.fresh; await second.step(); await sleep(300); } return false; };
  const kept = (p) => p.page.evaluate(() => new Promise((resolve) => {
    const req = indexedDB.open('trenches-peer');
    req.onsuccess = () => {
      const db = req.result, tx = db.transaction('matches', 'readonly'), get = tx.objectStore('matches').getAll();
      get.onsuccess = () => { const s = get.result[0]; resolve(s ? { seed: s.seed, rolls: s.rolls, journal: (s.journal ?? '').length, gen: s.gen ?? 0 } : null); };
      get.onerror = () => resolve(null);
    };
    req.onerror = () => resolve(null);
  }));

  check('the guest plays', await plays(b, a));
  await sleep(1500);
  const guestCopy = await kept(b);
  check('the guest keeps a copy of the match', !!guestCopy && guestCopy.journal > 0 && guestCopy.seed > 0, JSON.stringify(guestCopy));
  const was = [await state(a), await state(b)];

  await a.page.close();
  check('the guest is told the host is away', await until(20000, async () => (await panel(b)).length > 0));
  check('take over is not offered at once', !/Take over/.test(await panel(b)), await panel(b));
  check('take over is offered after the wait', await until(20000, async () => /Take over/.test(await panel(b))), await panel(b));

  await b.page.click('#link button:has-text("Take over")');
  check('the guest comes back as the host', await b.inMatch(60000), await b.note(100));
  check('the new host is connected as the host', await until(30000, async () => { const s = await b.status(); return s.started && s.connection === 'Connected'; }), JSON.stringify(await b.status()));
  const afterTake = await kept(b);
  check('takeover keeps the same dice seed and rolls', afterTake?.seed === guestCopy.seed && afterTake?.rolls === guestCopy.rolls && afterTake?.gen === 1, JSON.stringify([guestCopy, afterTake]));
  check('the match waits for the other seat', /away|waits/i.test((await b.status()).away ?? ''), JSON.stringify(await b.status()));
  const mid = await state(b);
  check('the log is still the same match', mid.log.length >= was[1].log.length, `${was[1].log.length} then ${mid.log.length}`);

  await a.open();
  if (!(await a.inMatch(20000))) {
    await a.online();
    await a.page.click('[data-do=rejoin-saved]');
  }
  check('the old host comes back as the guest', await a.inMatch(60000), await a.note(100));
  check('the two are together again', await until(60000, async () => {
    const s = [await a.status(), await b.status()];
    return s.every((x) => x.connection === 'Connected' && !x.away);
  }), JSON.stringify([await a.status(), await b.status()]));
  const now = [await state(a), await state(b)];
  check('both seats see the same events', now[0].log === now[1].log && now[0].seat !== now[1].seat, JSON.stringify(now.map((x) => x.seat)));
  check('the match goes on after the old host returns', await plays(a, b) || await plays(b, a));
  check('no page errors', a.problems.length + b.problems.length === 0, [...a.problems, ...b.problems].join(' | '));
  await a.ctx.close(); await b.ctx.close();
});
finish('peer takeover');
