// Commit-reveal dice: each side hashes a 32-byte seed, then reveals it. Combined seed drives the host's dice.

const hex = (buf: ArrayBuffer): string => [...new Uint8Array(buf)].map((b) => b.toString(16).padStart(2, '0')).join('');

export function randomSeed(): string {
  const bytes = new Uint8Array(32);
  crypto.getRandomValues(bytes);
  return hex(bytes.buffer);
}

export async function hashSeed(seedHex: string): Promise<string> {
  const bytes = Uint8Array.from(seedHex.match(/../g)!.map((h) => parseInt(h, 16)));
  return hex(await crypto.subtle.digest('SHA-256', bytes));
}

export async function commitMatches(hash: string, seedHex: string): Promise<boolean> {
  return (await hashSeed(seedHex)) === hash.toLowerCase();
}

export async function combinedSeed(hostHex: string, guestHex: string): Promise<number> {
  const host = Uint8Array.from(hostHex.match(/../g)!.map((h) => parseInt(h, 16)));
  const guest = Uint8Array.from(guestHex.match(/../g)!.map((h) => parseInt(h, 16)));
  const both = new Uint8Array(64);
  both.set(host, 0);
  both.set(guest, 32);
  const digest = new Uint8Array(await crypto.subtle.digest('SHA-256', both));
  const view = new DataView(digest.buffer);
  return view.getInt32(0, true) & 0x7fffffff;
}

export type FairMsg =
  | { peer: 1; t: 'commit'; hash: string }
  | { peer: 1; t: 'reveal'; seed: string };

export const isFair = (raw: string): FairMsg | null => {
  try {
    const m = JSON.parse(raw) as FairMsg;
    return m && m.peer === 1 && (m.t === 'commit' || m.t === 'reveal') ? m : null;
  } catch { return null; }
};
