// A match hosted by a player's page: node tools/web/peer-check.mjs <publish-dir> [--live]
// Two pages meet by the code, through every way there is, play, and come back after each is closed. The services that
// introduce them are stand-ins unless --live. Hostile guests: peer-attack-check.
import { check, finish, player, services, sleep, withPages } from './peer-lib.mjs';

const live = process.argv.includes('--live');
await withPages(process.argv[2], 5194, async (browser, base) => {
  const hub = live ? undefined : await services();
  const a = await player(browser, base, 'host', { hub }), b = await player(browser, base, 'guest', { hub });
  const code = await a.host();
  check('hosting shows a code of 12', /^[A-HJ-NP-Z2-9]{12}$/.test(code), code);
  await b.join(`${code.slice(0, 4)}-${code.slice(4, 8)} ${code.slice(8).toLowerCase()}`);
  check('both pages enter the match, the code typed in groups', await a.inMatch() && await b.inMatch());

  const hash = (p) => p.page.evaluate(() => window.trenches.host.PlayAct('{"a":"poll"}').then((v) => JSON.parse(v).log.length));
  await sleep(2000);
  check('both see the same events', await hash(a) === await hash(b), `${await hash(a)} ${await hash(b)}`);
  const writes = await a.page.evaluate(async () => {
    let n = 0;
    const put = IDBObjectStore.prototype.put;
    IDBObjectStore.prototype.put = function (...x) { n++; return put.apply(this, x); };
    await new Promise((r) => setTimeout(r, 3000));
    IDBObjectStore.prototype.put = put;
    return n;
  });
  check('an idle match is not written again', writes === 0, `${writes} writes in 3 s`);

  // Nothing the page asks for by itself may pile up in front of a click, however slowly the engine answers.
  const lag = await b.page.evaluate(async () => {
    const t = window.trenches, real = t.host.PlayAct, pause = (ms) => new Promise((r) => setTimeout(r, ms));
    t.host.PlayAct = async (x) => { await pause(1000); return real.call(t.host, x); };
    await pause(6000);
    const began = performance.now();
    await t.act({ a: 'select', m: '' });
    const ms = performance.now() - began;
    t.host.PlayAct = real;
    return ms;
  });
  check('a guest\'s click waits for one poll at most', lag < 5000, `${Math.round(lag)} ms, the engine taking 1000 ms a call`);
  // The answer to a command brings its events: the view that comes back has them, with no waiting about.
  const step = (p) => p.page.evaluate(async () => {
    const t = window.trenches, v = t.view, was = v.log.length;
    if (!v.yourMove) return null;
    const hint = v.hints.find((h) => h.decision);
    const began = performance.now();
    if (hint) await t.act({ a: 'hint', i: hint.index });
    else {
      if (v.mode !== 'Place') await t.act({ a: 'key', k: 'l' });
      const zone = t.view.scene.zones.find((z) => z.seatLetter === v.seat).area, n = v.scene.models.length;
      await t.act({ a: 'click', x: zone.x0 + zone.width / 2, y: 8 + 3 * n });
    }
    return { fresh: t.view.log.length > was, ms: Math.round(performance.now() - began) };
  });
  const guestSteps = [];
  for (let i = 0; i < 40 && guestSteps.length < 3; i++) {
    const mine = await step(b);
    if (mine) guestSteps.push(mine); else await step(a);
    await sleep(300);
  }
  check('a guest\'s commands come back with their events', guestSteps.length === 3 && guestSteps.every((s) => s.fresh), JSON.stringify(guestSteps));
  const idle = await b.page.evaluate(async () => { let best = 1e9; for (let i = 0; i < 12; i++) { const t = performance.now(); await window.trenches.host.PlayAct('{"a":"poll"}'); best = Math.min(best, performance.now() - t); } return best; });
  check('a poll does not wait about', idle < 45, `${Math.round(idle)} ms at best`);

  const before = await a.kept();
  await b.reload();
  await b.page.click('[data-do=rejoin-saved]');
  check('the guest closes its page and rejoins', await b.inMatch(60000) && (await b.status()).connection === 'Connected', await b.note(100));

  await sleep(1000);
  await a.reload();
  await a.page.click('[data-do=rejoin-saved]');
  check('the host closes its page and goes on with the match', await a.inMatch(60000), await a.note(100));
  const after = await a.kept();
  check('on the same dice', after.seed === before.seed && after.rolls === before.rolls && before.seed > 0, JSON.stringify([before, after]));
  // Its page stayed open: the engine finds the host again by itself.
  let back = {};
  for (let i = 0; i < 90; i++) { back = await b.status(); if (back.connection === 'Connected' && !back.away && !(await a.status()).away) break; await sleep(1000); }
  check('the guest finds the host again by itself', back.connection === 'Connected' && !back.away && !(await a.status()).away, JSON.stringify([back, await a.status()]));
  check('no page errors', a.problems.length + b.problems.length === 0, [...a.problems, ...b.problems].join(' | '));
  await a.ctx.close(); await b.ctx.close();
  if (live) return;

  // Each page is cut off from a different service: they still share one.
  const c = await player(browser, base, 'host', { hub, block: ['peerjs'] }), d = await player(browser, base, 'guest', { hub });
  await d.join(await c.host());
  check('a host without PeerJS and a guest with it still meet', await c.inMatch(60000) && await d.inMatch(10000), await d.note(100));
  await c.ctx.close(); await d.ctx.close();

  // A dice message that the browser hands over before it says the channel is open is kept, not refused.
  const lateOpen = () => {
    const d = Object.getOwnPropertyDescriptor(RTCDataChannel.prototype, 'onopen');
    Object.defineProperty(RTCDataChannel.prototype, 'onopen', { ...d, set(f) { d.set.call(this, f && ((ev) => setTimeout(() => f.call(this, ev), 1500))); } });
  };
  for (const late of ['guest', 'host']) {
    const h = await player(browser, base, 'host', { hub, init: late === 'host' ? lateOpen : undefined }), g = await player(browser, base, 'guest', { hub, init: late === 'guest' ? lateOpen : undefined });
    await g.join(await h.host());
    check(`the dice are agreed when the ${late}'s page hears a message before the channel opens`, await h.inMatch(30000) && await g.inMatch(10000), await g.note(100));
    await h.ctx.close(); await g.ctx.close();
  }

  const e = await player(browser, base, 'mistyped', { hub, query: '?signal=peerjs', init: () => localStorage.setItem('trenches.turn', 'turn:turn.example.org:3478') });
  await e.join('ABCDEFGHJKLM');
  const first = await e.note();
  check('a mistyped code says so, not that a network blocks it', /code/.test(first) && !/network/i.test(first), first);
  await e.join('ABCDEFGHJKLM');
  const again = await e.note();
  check('trying again gives the same answer', again === first, again);
  await e.join('ABCD');
  check('half a code is refused at once', /12/.test(await e.note(3000)), await e.note(100));
  check('a TURN address without a password does not stop hosting', /^\w{12}$/.test(await e.host().catch(async () => await e.note(100))));
  // Closed before anybody came: there is nothing to go back to.
  await e.reload();
  await e.page.click('[data-do=rejoin-saved]');
  const never = await e.note();
  check('a match that never began is not offered again', /never began/.test(never) && await e.page.locator('[data-do=rejoin-saved]').count() === 0, never);
  await e.ctx.close();
});
finish('peer check');
