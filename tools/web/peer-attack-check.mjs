// Guests that do not play fair, against a match hosted by a page: node tools/web/peer-attack-check.mjs <publish-dir> [name...]
// Each opens the data channel with the page's own code and then sends what it likes. The host must drop it, keep its dice
// and its match, and still take an honest guest.
import { check, finish, player, services, sleep, withPages } from './peer-lib.mjs';

const only = process.argv.slice(3);
// Holds back what the guest's page would send by itself (window.held says which), so that the check sends instead.
const hold = () => { const send = RTCDataChannel.prototype.send; window.raw = (ch, t) => send.call(ch, t); RTCDataChannel.prototype.send = function (t) { if (window.held?.test(String(t))) return; send.call(this, t); }; };
const tools = `window.sha = async (h) => [...new Uint8Array(await crypto.subtle.digest('SHA-256', Uint8Array.from(h.match(/../g), (x) => parseInt(x, 16))))].map((x) => x.toString(16).padStart(2, '0')).join('');
window.pick = async (seed) => { const ch = window.links.at(-1); window.raw(ch, JSON.stringify({ peer: 1, t: 'commit', hash: await window.sha(seed) })); window.raw(ch, JSON.stringify({ peer: 1, t: 'reveal', seed })); };`;
const SEED = '07'.repeat(32);

await withPages(process.argv[2], 5197, async (browser, base) => {
  const run = async (name, work) => {
    if (only.length && !only.includes(name)) return;
    const hub = await services(), all = [];
    const open = async (who, o = {}) => { const p = await player(browser, base, who, { hub, ...o }); all.push(p); return p; };
    const cheat = async (held) => { const p = await open('cheat', { init: hold }); await p.page.evaluate((h) => { window.held = h ? new RegExp(h) : null; }, held); await p.page.evaluate(tools); return p; };
    try { await work(open, cheat, hub); } catch (e) { check(`${name}: ran to its end`, false, e instanceof Error ? e.message.slice(0, 300) : String(e)); }
    const problems = all.filter((p) => p.name === 'host').flatMap((p) => p.problems);
    check(`${name}: no errors on the host's page`, problems.length === 0, problems.join(' | '));
    for (const p of all) await p.ctx.close();
  };
  const opened = (p) => p.page.waitForFunction(() => window.links.at(-1)?.readyState === 'open', null, { timeout: 40000 });
  const closed = (p, ms = 45000) => p.page.waitForFunction(() => window.links[0]?.readyState === 'closed', null, { timeout: ms }).then(() => true, () => false);
  // The host has dropped the cheat and waits; an honest guest gets in.
  const stillOpenTo = async (name, open, a, code) => {
    check(`${name}: the host still waits`, (await a.status()).connection === 'Connected' && !(await a.status()).started && await a.page.locator('[data-id=online-waiting]').count() === 1, await a.note(100));
    const b = await open('guest');
    await b.join(code);
    check(`${name}: an honest guest joins next`, await b.inMatch(60000) && await a.inMatch(10000), await b.note(100));
  };

  await run('dice-again', async (open, cheat) => {
    const a = await open('host'), code = await a.host(), b = await cheat(null);
    await b.join(code);
    check('dice-again: the match begins', await a.inMatch() && await b.inMatch());
    await sleep(1000);
    const before = await a.kept();
    await b.page.evaluate((s) => window.pick(s), SEED);
    await sleep(2000);
    const after = await a.kept();
    check('dice-again: a guest cannot change the dice of a match in play', after.seed === before.seed && before.seed > 0, `${before.seed} ${after.seed}`);
    check('dice-again: it is cut off', await closed(b, 5000));
  });

  await run('dice-chosen', async (open, cheat) => {
    const a = await open('host'), code = await a.host(), b = await cheat('"reveal"|JoinMatch');
    await b.join(code);
    await b.page.waitForFunction(() => window.got.some((t) => t.includes('"reveal"')), null, { timeout: 40000 });
    // It has seen the host's seed, and commits again to one it likes.
    await b.page.evaluate((s) => window.pick(s), SEED);
    check('dice-chosen: a guest that commits again after seeing the host\'s seed is cut off', await closed(b, 5000));
    await stillOpenTo('dice-chosen', open, a, code);
  });

  await run('no-dice', async (open, cheat) => {
    const a = await open('host'), code = await a.host(), b = await cheat('.');
    await b.join(code);
    await opened(b);
    await b.page.evaluate((c) => window.raw(window.links[0], JSON.stringify({ v: 2, type: 'JoinMatch', code: c })), code);
    check('no-dice: a guest that joins without agreeing the dice is cut off', await closed(b, 5000));
    await stillOpenTo('no-dice', open, a, code);
  });

  await run('silent', async (open, cheat) => {
    const a = await open('host'), code = await a.host(), b = await cheat('.');
    await b.join(code);
    await opened(b);
    check('silent: a guest that says nothing is cut off', await closed(b));
    await stillOpenTo('silent', open, a, code);
  });

  await run('create', async (open, cheat) => {
    const a = await open('host'), code = await a.host(), b = await cheat('JoinMatch');
    await b.join(code);
    await b.page.waitForFunction(() => window.got.some((t) => t.includes('"reveal"')), null, { timeout: 40000 });
    await sleep(1000);
    await b.page.evaluate(() => { window.got.length = 0; window.raw(window.links[0], JSON.stringify({ v: 2, type: 'CreateMatch', scenario: 'melee' })); });
    await sleep(1500);
    check('create: a guest cannot make a match of its own', await b.page.evaluate(() => window.got.length) === 0 && await closed(b, 5000));
    await stillOpenTo('create', open, a, code);
  });

  await run('flood', async (open, cheat) => {
    const a = await open('host'), code = await a.host(), b = await cheat(null);
    await b.join(code);
    check('flood: the match begins', await a.inMatch() && await b.inMatch());
    await sleep(3000);
    const before = await a.kept();
    // The longest the host's page goes without running a timer.
    await a.page.evaluate(() => { let last = performance.now(); window.stall = 0; setInterval(() => { const now = performance.now(); window.stall = Math.max(window.stall, now - last); last = now; }, 50); });
    await b.page.evaluate(async () => {
      const ch = window.links[0], text = JSON.stringify({ v: 2, type: 'SubmitCommand', commandId: 'x', seq: 999, knownEvents: 1, command: { type: 'EndActivation', seat: 'Two' } });
      for (let i = 0; i < 40000 && ch.readyState === 'open'; i++) { window.raw(ch, text); if (i % 1000 === 999) await new Promise((r) => setTimeout(r)); }
    }).catch(() => {}); // cut off while it sends
    check('flood: a guest that floods is cut off', await closed(b, 10000));
    await sleep(3000);
    const stall = Math.round(await a.page.evaluate(() => window.stall));
    check('flood: the host\'s page keeps running', stall < 2500, `longest stall ${stall} ms`);
    let on = {};
    for (let i = 0; i < 40; i++) { on = await a.status(); if (!on.away) break; await sleep(1000); }
    const after = await a.kept();
    check('flood: the match is unharmed and the seat can be taken back', on.connection === 'Connected' && !on.away && after.seed === before.seed && after.rolls === before.rolls, JSON.stringify([on, before, after]));
  });

  await run('third', async (open, cheat, hub) => {
    const a = await open('host'), code = await a.host(), b = await open('guest');
    await b.join(code);
    check('third: the match begins', await a.inMatch() && await b.inMatch());
    // The third one is not held to a name the guest's page has.
    for (const id of hub.names.keys()) if (!id.endsWith('-host')) hub.names.delete(id);
    const before = await a.kept(), c = await cheat(null);
    await c.join(code);
    const said = await c.note();
    check('third: another browser with the code gets no connection', await c.page.evaluate(() => window.links.every((l) => l.readyState !== 'open') && window.got.length === 0) && said !== '', said);
    const [host, guest] = [await a.status(), await b.status()];
    check('third: the match goes on as it was', host.connection === 'Connected' && !host.away && guest.connection === 'Connected' && !guest.away && (await a.kept()).seed === before.seed, JSON.stringify([host, guest]));
    // The real guest leaves: now the third one gets a connection, but not the seat.
    await b.ctx.close();
    for (let i = 0; i < 20 && !(await a.status()).away; i++) await sleep(1000);
    await c.join(code);
    await c.note();
    check('third: with the guest away it still does not get the seat', !(await c.inMatch(1000)) && !!(await a.status()).away && (await a.kept()).seed === before.seed, await c.note(100));
  });
});
finish('peer attack');
