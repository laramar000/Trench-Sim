// The page's own dice agreement (web/src/peer/fair.ts) and sealed introduction (signal.ts), no browser:
// node tools/web/peer-fair-check.mjs
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { createRequire } from 'node:module';
import { fileURLToPath, pathToFileURL } from 'node:url';

const web = path.resolve(process.env.WEB ?? path.join(path.dirname(fileURLToPath(import.meta.url)), '../../web'));
const { buildSync } = createRequire(path.join(web, 'node_modules/vite/package.json'))('esbuild');
const out = fs.mkdtempSync(path.join(os.tmpdir(), 'trench-peer-'));
const load = async (name) => {
  const outfile = path.join(out, `${name}.mjs`);
  buildSync({ entryPoints: [path.join(web, 'src/peer', `${name}.ts`)], bundle: true, format: 'esm', outfile, logLevel: 'error' });
  return import(pathToFileURL(outfile).href);
};
let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };
const refused = (p) => p.then(() => false, () => true);

try {
  const { FairAgreement, asFair, combinedSeed, hashSeed, randomSeed } = await load('fair');
  const one = '11'.repeat(32), two = '22'.repeat(32);
  check('a hash is SHA-256 of the seed', await hashSeed('00'.repeat(32)) === '66687aadf862bd776c8fc18b8e9f8e20089714856ee233b3902a591d0d5f2925');
  check('the dice seed depends on both seeds and their order', new Set([await combinedSeed(one, two), await combinedSeed(two, one), await combinedSeed(one, one)]).size === 3 && await combinedSeed(one, two) >= 0);

  // Two honest sides.
  const toHost = [], toGuest = [];
  const host = await FairAgreement.begin(true, (t) => toGuest.push(asFair(t))), guest = await FairAgreement.begin(false, (t) => toHost.push(asFair(t)));
  check('a seed is not shown before the other side has committed', toGuest.length === 1 && toGuest[0].t === 'commit');
  await guest.take(toGuest[0]);
  await host.take(toHost[0]);
  const [h, g] = [await host.take(toHost[1]), await guest.take(toGuest[1])];
  check('both sides reach the same dice', h === g && h >= 0 && host.done && guest.done, `${h} ${g}`);
  check('a commit after the dice are agreed is refused', await refused(host.take(toHost[0])) && !host.done);

  // A guest that cheats: what it has sent, then the frame that must be refused.
  const commit = async (seed) => ({ peer: 1, t: 'commit', hash: await hashSeed(seed) }), reveal = (seed) => ({ peer: 1, t: 'reveal', seed });
  const mine = randomSeed(), better = randomSeed();
  for (const [name, frames] of [
    ['a second commit', [await commit(mine), await commit(better)]],
    ['a reveal of another seed', [await commit(mine), reveal(better)]],
    ['a second reveal', [await commit(mine), reveal(mine), reveal(mine)]],
    ['a reveal first', [reveal(mine)]],
    ['a hash that is none', [{ peer: 1, t: 'commit', hash: 'zz' }]],
    ['a frame that is neither', [{ peer: 1, t: 'other' }]],
  ]) {
    const side = await FairAgreement.begin(true, () => {});
    for (const f of frames.slice(0, -1)) await side.take(f);
    const no = await refused(side.take(frames.at(-1)));
    check(`${name} is refused, and nothing after it is taken`, no && await refused(side.take(await commit(mine))));
  }
  const side = await FairAgreement.begin(true, () => {});
  await side.take(await commit(mine));
  const racing = [side.take(reveal(mine)), side.take(await commit(better))];
  check('a commit sent while the seed is checked fails the agreement', (await Promise.all(racing.map(refused))).join() === 'true,true' && !side.done);
  let echo;
  const mirrored = await FairAgreement.begin(true, (t) => { echo = asFair(t); });
  check('the host\'s own commit sent back is refused', await refused(mirrored.take(echo)));

  const { readCode, readPaste, roomOf, writePaste } = await load('signal');
  const room = await roomOf('ABCDEFGHJKLM'), same = await roomOf('ABCDEFGHJKLM'), other = await roomOf('ABCDEFGHJKLN');
  const msg = { t: 'offer', id: 'x', sdp: 'v=0 a=candidate 192.0.2.7' };
  const box = await room.seal('guest', msg);
  check('a sealed offer opens with the same code', JSON.stringify(await same.open('guest', box)) === JSON.stringify(msg));
  check('and with no other code, side or changed text', await other.open('guest', box) === null && await room.open('host', box) === null && await room.open('guest', `${box.slice(0, -6)}AAAA==`) === null);
  check('the room name is not the code', room.tag === same.tag && room.tag !== other.tag && /^[0-9a-f]{32}$/.test(room.tag));
  check('a code is read as people write it', readCode(' abcd-efgh jklm ') === 'ABCDEFGHJKLM' && readCode('ABCDEFGH') === null && readCode('ABCDEFGHJKL0') === null);
  const paste = writePaste('ABCDEFGHJKLM', 'offer', msg.sdp);
  check('a pasted text survives line breaks and only fits its place', readPaste(paste.replace(/(.{20})/g, '$1\n'), 'offer').sdp === msg.sdp && await refused((async () => readPaste(paste, 'answer'))()));
} catch (e) { check('the check ran to its end', false, e instanceof Error ? e.message : String(e)); } finally { fs.rmSync(out, { recursive: true, force: true }); }
console.log(failures === 0 ? 'peer fair: PASS' : `peer fair: ${failures} FAIL`);
process.exit(failures === 0 ? 0 : 1);
