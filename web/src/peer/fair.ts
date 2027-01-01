// Commit-reveal dice: each side sends the hash of a 32-byte seed, then the seed. Both seeds make the host's dice.

const HEX32 = /^[0-9a-f]{64}$/;
const hex = (b: Uint8Array): string => [...b].map((x) => x.toString(16).padStart(2, '0')).join('');
const unhex = (h: string): Uint8Array => Uint8Array.from(h.match(/../g)!, (x) => parseInt(x, 16));
const sha256 = async (b: Uint8Array): Promise<Uint8Array> => new Uint8Array(await crypto.subtle.digest('SHA-256', b));

export const randomSeed = (): string => hex(crypto.getRandomValues(new Uint8Array(32)));
export const hashSeed = async (seed: string): Promise<string> => hex(await sha256(unhex(seed)));

// Host's seed first. Never negative: it seeds the engine's System.Random.
export async function combinedSeed(host: string, guest: string): Promise<number> {
  return new DataView((await sha256(unhex(host + guest))).buffer).getInt32(0, true) & 0x7fffffff;
}

export type FairMsg = { peer: 1; t: 'commit'; hash: string } | { peer: 1; t: 'reveal'; seed: string };

// Any frame marked as the dice agreement's, well formed or not; everything else is the match protocol's.
export function asFair(raw: string): Record<string, unknown> | null {
  try {
    const m = JSON.parse(raw) as Record<string, unknown> | null;
    return m && typeof m === 'object' && 'peer' in m ? m : null;
  } catch { return null; }
}

// The host's copy of the match, sent to the guest so it can take over if the host does not come back. Not a protocol
// message and not a change to the dice: the same seed and roll count the host already keeps.
export interface KeepMsg { peer: 1; t: 'keep'; journal: string; seed: number; rolls: number; matchId: string; gen: number }

export function asKeep(m: Record<string, unknown>): KeepMsg | null {
  return m.t === 'keep' && typeof m.journal === 'string' && m.journal.length > 0 && m.journal.length < 90_000_000
    && typeof m.seed === 'number' && Number.isInteger(m.seed) && m.seed >= 0
    && typeof m.rolls === 'number' && Number.isInteger(m.rolls) && m.rolls >= 0
    && typeof m.matchId === 'string' && m.matchId.length > 0 && m.matchId.length < 80
    && typeof m.gen === 'number' && Number.isInteger(m.gen) && m.gen >= 0 && m.gen < 1000
    ? m as unknown as KeepMsg : null;
}

// One side of one agreement: exactly one commit from the other side, then exactly one reveal that matches it. Anything
// else, at any time, fails it for good (take throws).
export class FairAgreement {
  private step: 'commit' | 'reveal' | 'checking' | 'done' | 'failed' = 'commit';
  private theirs = '';
  private readonly asHost: boolean;
  private readonly send: (text: string) => void;
  private readonly seed: string;
  private readonly hash: string;

  private constructor(asHost: boolean, send: (text: string) => void, seed: string, hash: string) {
    this.asHost = asHost;
    this.send = send;
    this.seed = seed;
    this.hash = hash;
  }

  // Sends this side's commit.
  static async begin(asHost: boolean, send: (text: string) => void): Promise<FairAgreement> {
    const seed = randomSeed();
    const fair = new FairAgreement(asHost, send, seed, await hashSeed(seed));
    fair.say({ peer: 1, t: 'commit', hash: fair.hash });
    return fair;
  }

  get done(): boolean { return this.step === 'done'; }

  // The dice seed once both seeds are known and match, null before that.
  async take(m: Record<string, unknown>): Promise<number | null> {
    if (this.step === 'commit' && m.t === 'commit' && typeof m.hash === 'string' && HEX32.test(m.hash) && m.hash !== this.hash) {
      this.theirs = m.hash;
      this.step = 'reveal';
      // Only now: the other side can no longer choose its seed.
      this.say({ peer: 1, t: 'reveal', seed: this.seed });
      return null;
    }
    if (this.step === 'reveal' && m.t === 'reveal' && typeof m.seed === 'string' && HEX32.test(m.seed)) {
      this.step = 'checking';
      const seed = m.seed;
      if (await hashSeed(seed) === this.theirs) {
        const dice = await (this.asHost ? combinedSeed(this.seed, seed) : combinedSeed(seed, this.seed));
        // A frame that came meanwhile has failed the agreement.
        if (this.step === 'checking') { this.step = 'done'; return dice; }
      }
    }
    this.step = 'failed';
    throw new Error('The dice could not be agreed.');
  }

  private say(m: FairMsg): void { this.send(JSON.stringify(m)); }
}
