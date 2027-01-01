import type { Score } from './act';

// What a beast does where a man would use his hands: with its muzzle, its two forepaws and its weight. Scores like the others
// (clips/act.ts): `free` is one forepaw and `paw` the other; one that is not named stands where it stood. Each keeps the moment of
// the man's score it takes the place of, for the effects.

/** Nose to the ground, then the earth torn up and thrown back under the chest, one paw and the other; a shake to be rid of it. */
export const scrapes: Score = [
  { at: 0, s: {} },
  { at: 0.14, s: { hip: [0, -0.02, -0.1], hipQ: [9, 0, 0], chest: [22, 6, 0], head: [20, 8, 0] } },
  ...[0.27, 0.375, 0.48, 0.585, 0.69].flatMap((b, i): Score => {
    const o = i % 2 === 0 ? 1 : -1, k = i % 2 === 0 ? 'free' : 'paw';
    return [
      { at: b - 0.04, s: { hip: [-0.05 * o, 0, -0.1], hipQ: [10, 3 * o, 0], chest: [20, 10 * o, -7 * o], head: [16, -6 * o, 0], [k]: [0, -0.68, 0.52] } },
      { at: b + 0.02, s: { hip: [-0.07 * o, -0.06, -0.08], hipQ: [13, -3 * o, 0], chest: [30, -9 * o, 7 * o], head: [10, 7 * o, 0], [k]: [-0.05, -0.85, 0.1] } },
    ];
  }),
  { at: 0.8, s: { hip: [0, 0, -0.04], hipQ: [2, 0, 0], chest: [4, 5, 9], head: [4, 14, 16] } },
  { at: 0.87, s: { hip: [0, 0, -0.02], hipQ: [1, 0, 0], chest: [2, -5, -8], head: [0, -14, -14] } },
  { at: 1, s: {} },
];

/** A hollow scraped out, what it has in its jaws set down in it, and the earth drawn over with the muzzle and pressed with a paw; it backs off from it. */
export const buries: Score = [
  { at: 0, s: {} },
  { at: 0.1, s: { hip: [-0.04, 0, -0.06], hipQ: [7, 2, 0], chest: [16, 8, -5], head: [12, -4, 0], free: [0, -0.68, 0.5] } },
  { at: 0.17, s: { hip: [-0.06, -0.05, -0.06], hipQ: [10, -2, 0], chest: [26, -7, 5], head: [8, 5, 0], free: [-0.05, -0.85, 0.12] } },
  { at: 0.27, s: { hip: [0, -0.03, 0], hipQ: [9, 0, 0], chest: [24, 0, 0], head: [6, 4, 0] } },
  { at: 0.38, s: { hip: [0, -0.16, 0.08], hipQ: [13, 0, 0], chest: [38, -3, 0], head: [16, 0, 0] } },
  { at: 0.5, s: { hip: [0, -0.14, 0.1], hipQ: [13, 3, 0], chest: [37, 9, 0], head: [6, 15, 9] } },
  { at: 0.6, s: { hip: [0, -0.15, 0.07], hipQ: [13, -3, 0], chest: [37, -9, 0], head: [8, -14, -9], paw: [0, -0.72, 0.5] } },
  { at: 0.69, s: { hip: [0.06, -0.14, 0.12], hipQ: [13, -4, 2], chest: [32, -11, -6], head: [2, 6, 0], paw: [0, -0.85, 0.42] } },
  { at: 0.84, s: { hip: [0, -0.02, -0.16], hipQ: [1, 0, 0], chest: [6, 2, 0], head: [14, 0, 0] } },
  { at: 1, s: {} },
];

/** Its jaws close on it; it drags at it with all its weight, twice, hauls it up and throws it down before itself, and leans on it. */
export const hauls: Score = [
  { at: 0, s: {} },
  { at: 0.14, s: { hip: [0, -0.1, 0.1], hipQ: [11, 0, 0], chest: [34, 0, 0], head: [6, 0, 0] } },
  { at: 0.25, s: { hip: [0.04, -0.16, -0.14], hipQ: [-4, 5, 0], chest: [20, 9, 5], head: [8, 8, 9] } },
  { at: 0.31, s: { hip: [0, -0.13, -0.06], hipQ: [2, 0, 0], chest: [25, 0, 0], head: [6, 0, 0] } },
  { at: 0.43, s: { hip: [-0.04, 0.02, -0.26], hipQ: [-15, -5, 0], chest: [-12, -9, -5], head: [-14, -8, -8] } },
  { at: 0.56, s: { hip: [0, -0.08, 0.1], hipQ: [13, 0, 0], chest: [36, 3, 0], head: [-2, 0, 0], free: [0, -0.7, 0.58] } },
  { at: 0.72, s: { hip: [0, -0.1, 0.13], hipQ: [13, -2, 0], chest: [33, -4, 0], head: [-6, 0, 0], free: [0, -0.74, 0.54] } },
  { at: 1, s: {} },
];

/** One that stands: come up to slowly, head low, smelt out, and the wound licked from below in long strokes; a push with the brow. */
export const nuzzles: Score = [
  { at: 0, s: {} },
  { at: 0.14, s: { hip: [0, -0.1, -0.06], hipQ: [4, 0, 0], chest: [14, 5, 0], head: [14, 10, 8] } },
  { at: 0.3, s: { hip: [0, -0.08, 0.02], hipQ: [1, 0, 0], chest: [6, -3, 0], head: [12, -4, -5] } },
  { at: 0.4, s: { hip: [0, -0.04, 0.05], hipQ: [-3, 0, 0], chest: [-4, -4, 0], head: [-12, -3, 7] } },
  { at: 0.5, s: { hip: [0, -0.08, 0.03], hipQ: [1, 0, 0], chest: [5, -1, 0], head: [11, 3, 8] } },
  { at: 0.6, s: { hip: [0, -0.03, 0.06], hipQ: [-4, 0, 0], chest: [-5, 2, 0], head: [-14, 4, 9] } },
  { at: 0.73, s: { hip: [0, -0.05, 0.09], hipQ: [2, 0, 0], chest: [6, 5, 0], head: [16, 6, 3] } },
  { at: 0.86, s: { hip: [0, -0.01, -0.06], chest: [-3, 0, 0], head: [-4, -10, -6] } },
  { at: 1, s: {} },
];

/** One that lies: down on its forelegs beside it, the muzzle along it, licking, and a push from beneath to have it stir. */
export const nudges: Score = [
  { at: 0, s: {} },
  { at: 0.16, s: { hip: [0, -0.12, -0.1], hipQ: [8, 3, 0], chest: [24, 8, 0], head: [10, 10, 6] } },
  { at: 0.3, s: { hip: [0, -0.2, -0.04], hipQ: [13, 0, 0], chest: [36, -6, 0], head: [6, -8, -6] } },
  { at: 0.4, s: { hip: [0, -0.18, 0], hipQ: [12, 0, 0], chest: [32, -3, 0], head: [-5, -2, 7] } },
  { at: 0.5, s: { hip: [0, -0.2, -0.02], hipQ: [13, 0, 0], chest: [36, 2, 0], head: [7, 3, 9] } },
  { at: 0.61, s: { hip: [0, -0.17, 0.02], hipQ: [11, 0, 0], chest: [30, 4, 0], head: [-8, 5, 8] } },
  { at: 0.7, s: { hip: [0, -0.2, 0.06], hipQ: [13, 0, 0], chest: [36, 1, 0], head: [5, 0, 0] } },
  { at: 0.78, s: { hip: [0, -0.1, 0.08], hipQ: [7, 0, 0], chest: [22, 0, 0], head: [-16, 0, 0] } },
  { at: 0.88, s: { hip: [0, -0.03, -0.08], hipQ: [1, 0, 0], chest: [7, 0, 0], head: [6, -12, -12] } },
  { at: 1, s: {} },
];

/** Its brow laid against the other, and kept there. */
export const lays: Score = [
  { at: 0, s: {} },
  { at: 0.2, s: { hip: [0, -0.1, -0.08], hipQ: [5, 0, 0], chest: [18, 4, 0], head: [20, 0, 0] } },
  { at: 0.44, s: { hip: [0, -0.07, 0.08], hipQ: [1, 0, 0], chest: [5, -3, 0], head: [24, -4, -4] } },
  { at: 0.72, s: { hip: [0, -0.09, 0.1], hipQ: [2, 0, 0], chest: [7, -3, 0], head: [28, -5, -6] } },
  { at: 0.87, s: { hip: [0, 0, -0.05], hipQ: [-3, 0, 0], chest: [-7, 0, 0], head: [-14, 0, 0] } },
  { at: 1, s: {} },
];

/** Down on its forelegs with its jaw to the ground; then up, the throat bared to the sky. */
export const bows: Score = [
  { at: 0, s: {} },
  { at: 0.2, s: { hip: [0, -0.1, -0.24], hipQ: [13, 0, 0], chest: [30, 0, 0], head: [8, 0, 0], free: [0, -0.68, 0.55] } },
  { at: 0.36, s: { hip: [0, -0.16, -0.28], hipQ: [15, 0, 0], chest: [36, 0, 0], head: [12, 0, 0], free: [0, -0.7, 0.55] } },
  { at: 0.53, s: { hip: [0, -0.1, -0.16], hipQ: [-10, 0, 0], chest: [-20, 0, 0], head: [-30, 4, 0] } },
  { at: 0.74, s: { hip: [0, -0.12, -0.19], hipQ: [-12, 0, 0], chest: [-23, 0, 0], head: [-36, 7, 4] } },
  { at: 1, s: {} },
];

/** A breath drawn from the ground, the head thrown up, and the roar sent along the way they are to go, a paw brought down with it. */
export const bays: Score = [
  { at: 0, s: {} },
  { at: 0.14, s: { hip: [0, -0.14, -0.14], hipQ: [5, 0, 0], chest: [20, 7, 0], head: [14, 6, 0] } },
  { at: 0.3, s: { hip: [0, -0.02, -0.26], hipQ: [-15, 0, 0], chest: [-26, 5, 0], head: [-18, 0, 0], free: [0.1, -0.62, 0.45] } },
  { at: 0.44, s: { hip: [0, -0.12, 0.18], hipQ: [7, 0, 0], chest: [12, -3, 0], head: [-26, 0, 0], free: [0, -0.86, 0.34] } },
  { at: 0.58, s: { hip: [0, -0.13, 0.2], hipQ: [8, -3, 0], chest: [13, -12, 0], head: [-24, -14, -6] } },
  { at: 0.72, s: { hip: [0, -0.12, 0.18], hipQ: [7, 3, 0], chest: [12, 10, 0], head: [-20, 15, 6] } },
  { at: 1, s: {} },
];
