/** A seeded stream of numbers in [0, 1) from a text (the same text always gives the same stream). */
export function spread(seed: string): () => number {
  let h = 1779033703 ^ seed.length;
  for (let i = 0; i < seed.length; i++) { h = Math.imul(h ^ seed.charCodeAt(i), 3432918353); h = (h << 13) | (h >>> 19); }
  let a = h >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

export const between = (roll: () => number, lo: number, hi: number): number => lo + roll() * (hi - lo);
export const pick = <T>(roll: () => number, from: readonly T[]): T => from[Math.min(from.length - 1, Math.floor(roll() * from.length))];
