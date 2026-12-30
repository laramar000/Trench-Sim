// Commit-reveal helpers, no browser: node tools/web/peer-fair-check.mjs
import { webcrypto } from 'node:crypto';

const hex = (buf) => [...new Uint8Array(buf)].map((b) => b.toString(16).padStart(2, '0')).join('');
const bytes = (h) => Uint8Array.from(h.match(/../g).map((x) => parseInt(x, 16)));
async function hashSeed(seedHex) {
  return hex(await webcrypto.subtle.digest('SHA-256', bytes(seedHex)));
}
async function combinedSeed(hostHex, guestHex) {
  const both = new Uint8Array(64);
  both.set(bytes(hostHex), 0);
  both.set(bytes(guestHex), 32);
  const digest = new Uint8Array(await webcrypto.subtle.digest('SHA-256', both));
  return new DataView(digest.buffer).getInt32(0, true) & 0x7fffffff;
}

let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };

const host = '11'.repeat(32), guest = '22'.repeat(32);
const hh = await hashSeed(host), gh = await hashSeed(guest);
check('a hash is 64 hex digits', hh.length === 64 && gh.length === 64);
check('the hash matches only that seed', (await hashSeed(host)) === hh && (await hashSeed(guest)) !== hh);
const a = await combinedSeed(host, guest), b = await combinedSeed(host, guest), swapped = await combinedSeed(guest, host);
check('the combined seed is stable and order-sensitive', a === b && a !== swapped && a >= 0, String(a));
console.log(failures === 0 ? 'peer fair: PASS' : `peer fair: ${failures} FAIL`);
process.exit(failures === 0 ? 0 : 1);
