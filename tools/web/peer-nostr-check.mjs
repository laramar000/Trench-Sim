// The introduction over Nostr alone: node tools/web/peer-nostr-check.mjs <publish-dir> [--live]
// Two pages meet, and nothing the relays are given shows the match code or an address. --live uses the public relays.
import { check, finish, player, services, withPages } from './peer-lib.mjs';

const live = process.argv.includes('--live');
await withPages(process.argv[2], 5195, async (browser, base) => {
  const hub = live ? undefined : await services();
  const query = '?signal=nostr';
  const a = await player(browser, base, 'host', { hub, query }), b = await player(browser, base, 'guest', { hub, query });
  const code = await a.host();
  await b.join(code);
  check('both pages enter the match over Nostr', await a.inMatch() && await b.inMatch(), await b.note(100));
  check('no page errors', a.problems.length + b.problems.length === 0, [...a.problems, ...b.problems].join(' | '));
  if (live) return;
  const sent = hub.text.join('\n');
  const events = hub.text.filter((t) => t.startsWith('["EVENT"')).length;
  check('every event was signed', events > 1 && hub.unsigned === 0, `${events} events, ${hub.unsigned} refused`);
  check('the relays never see the code', !sent.toUpperCase().includes(code));
  const plain = /a=candidate|a=fingerprint|v=0|"sdp"|offer|answer/;
  const decoded = [...sent.matchAll(/[A-Za-z0-9+/=]{40,}/g)].map((m) => Buffer.from(m[0], 'base64').toString('latin1')).join('\n');
  check('the relays never see an address or an offer', !plain.test(sent) && !plain.test(decoded), sent.match(plain)?.[0] ?? '');
});
finish('peer nostr');
