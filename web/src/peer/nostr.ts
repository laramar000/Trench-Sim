// Nostr event ids and BIP-340 signatures: public relays drop unsigned events. The key says nothing about who is playing:
// each meeting makes its own, and what an event holds is sealed (signal.ts).
import { schnorr } from '@noble/curves/secp256k1.js';
import { sha256 } from '@noble/hashes/sha2.js';
import { bytesToHex } from '@noble/hashes/utils.js';

export interface NostrEvent { id: string; pubkey: string; created_at: number; kind: number; tags: string[][]; content: string; sig: string }

export type NostrSigner = (kind: number, tags: string[][], content: string) => NostrEvent;

export function makeSigner(): NostrSigner {
  const secret = schnorr.utils.randomSecretKey();
  const pubkey = bytesToHex(schnorr.getPublicKey(secret));
  return (kind, tags, content) => {
    const created_at = Math.floor(Date.now() / 1000);
    const id = sha256(new TextEncoder().encode(JSON.stringify([0, pubkey, created_at, kind, tags, content])));
    return { id: bytesToHex(id), pubkey, created_at, kind, tags, content, sig: bytesToHex(schnorr.sign(id, secret)) };
  };
}
