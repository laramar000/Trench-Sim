// Two pages introduced by copy and paste, with no service at all: node tools/web/peer-paste-check.mjs <publish-dir>
import { check, finish, player, services, sleep, withPages } from './peer-lib.mjs';

await withPages(process.argv[2], 5196, async (browser, base) => {
  const hub = await services(), block = ['peerjs', 'nostr'];
  const a = await player(browser, base, 'host', { hub, block }), b = await player(browser, base, 'guest', { hub, block });
  const text = async (p, not = '') => {
    await p.page.waitForFunction((old) => { const t = document.querySelector('[data-id=paste-blob]')?.value ?? ''; return t.length > 40 && t !== old; }, not, { timeout: 60000 });
    return p.page.inputValue('[data-id=paste-blob]');
  };
  await a.page.selectOption('[data-field=game]', 'melee');
  await a.page.click('[data-do=host-paste]');
  const offer = await text(a);
  await b.page.fill('[data-field=code]', offer.slice(0, 200));
  await b.page.click('[data-do=join]');
  check('half a text is refused in words', /whole text/.test(await b.note()), await b.note(100));
  await b.page.fill('[data-field=code]', offer);
  await b.page.click('[data-do=join]');
  const answer = await text(b);
  check('the guest has a reply to send back', answer !== offer);
  await a.page.fill('[data-field=paste]', offer);
  await a.page.click('[data-do=paste-reply]');
  check('the host pasting its own text is told', /reply/.test(await a.note(5000)), await a.note(100));
  await sleep(Number(process.env.WAIT ?? 45) * 1000); // people take a while to send a text back
  await a.page.fill('[data-field=paste]', answer);
  await a.page.click('[data-do=paste-reply]');
  check('both pages enter the match by copy and paste', await a.inMatch() && await b.inMatch(), `${await a.note(100)} ${await b.note(100)}`);
  // The host's page reloads with no service to be found at: both wait. As soon as the services answer they meet again.
  await sleep(1500);
  await a.page.reload();
  check('the host is back in the match by itself', await a.inMatch(60000));
  await sleep(25000);
  check('with no service the guest waits', (await b.status()).connection === 'Reconnecting', JSON.stringify(await b.status()));
  block.length = 0;
  let met = false;
  for (let i = 0; i < 120 && !met; i++) { const s = [await a.status(), await b.status()]; met = s.every((x) => x.connection === 'Connected' && !x.away); await sleep(1000); }
  check('with a service they are together again with no click', met, JSON.stringify([await a.status(), await b.status()]));
  check('no page errors', a.problems.length + b.problems.length === 0, [...a.problems, ...b.problems].join(' | '));
});
finish('peer paste');
