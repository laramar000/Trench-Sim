// Nostr event ids and BIP-340 signatures. Public relays drop unsigned or badly keyed events.
import { schnorr } from '@noble/curves/secp256k1.js';
import { sha256 } from '@noble/hashes/sha2.js';

const hex = (bytes: Uint8Array): string => [...bytes].map((b) => b.toString(16).padStart(2, '0')).join('');
const bytes = (h: string): Uint8Array => Uint8Array.from(h.match(/../g)!.map((x) => parseInt(x, 16)));

export interface NostrEvent {
  id: string;
  pubkey: string;
  created_at: number;
  kind: number;
  tags: string[][];
  content: string;
  sig: string;
}

export interface NostrKeys {
  secret: Uint8Array;
  pubkey: string;
}

export function makeKeys(): NostrKeys {
  const secret = schnorr.utils.randomSecretKey();
  return { secret, pubkey: hex(schnorr.getPublicKey(secret)) };
}

export function eventId(ev: Pick<NostrEvent, 'pubkey' | 'created_at' | 'kind' | 'tags' | 'content'>): string {
  const raw = JSON.stringify([0, ev.pubkey, ev.created_at, ev.kind, ev.tags, ev.content]);
  return hex(sha256(new TextEncoder().encode(raw)));
}

export function signEvent(keys: NostrKeys, kind: number, tags: string[][], content: string): NostrEvent {
  const created_at = Math.floor(Date.now() / 1000);
  const unsigned = { pubkey: keys.pubkey, created_at, kind, tags, content };
  const id = eventId(unsigned);
  return { ...unsigned, id, sig: hex(schnorr.sign(bytes(id), keys.secret)) };
}

export function eventOk(ev: NostrEvent): boolean {
  try {
    if (!/^[0-9a-f]{64}$/.test(ev.id) || !/^[0-9a-f]{64}$/.test(ev.pubkey) || !/^[0-9a-f]{128}$/.test(ev.sig)) return false;
    if (eventId(ev) !== ev.id) return false;
    return schnorr.verify(bytes(ev.sig), bytes(ev.id), bytes(ev.pubkey));
  } catch { return false; }
}
