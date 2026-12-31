import type { Pose } from '../pose';
import type { Build, Timed } from './build';
import { clamp01 } from '../maths';
import { freeSide, perform, tremble, type Score } from './act';

// Spells and prayers, as scores (act.ts). A spell is gathered at a hand, drawn back with the whole body and sent; what it is sent
// with is the free hand, or what the figure holds when that is a relic or a staff.

/** When a spell leaves (on the score's clock). */
export const SENT = 0.47;
/** Gathered low before it, drawn back, sent. */
export const gathering: Score = [
  { at: 0, s: {} },
  { at: 0.17, s: { hip: [0, -0.07, -0.02], hipQ: [3, 6, 0], chest: [9, 12, 0], head: [16, 4, 0], free: [0.02, -0.38, 0.52], main: [0.2, -0.5, 0.22], wide: 0.5 } },
  { at: 0.3, s: { hip: [0, -0.1, -0.05], hipQ: [1, 11, 0], chest: [3, 20, 0], head: [10, -8, 0], free: [0.14, -0.12, 0.42], main: [0.24, -0.46, 0.2], wide: 0.7 } },
  { at: 0.4, s: { hip: [0, -0.07, -0.13], hipQ: [-5, 16, 0], chest: [-11, 30, 3], head: [2, -34, 0], free: [0.34, 0.34, 0.02], main: [0.2, -0.4, 0.3], wide: 0.6 } },
  { at: SENT, s: { hip: [0, -0.14, 0.14], hipQ: [9, -9, 0], chest: [15, -20, 0], head: [-14, 22, 0], free: [-0.1, 0.12, 0.97], main: [0.32, -0.55, -0.1] } },
  { at: 0.56, s: { hip: [0, -0.15, 0.15], hipQ: [10, -11, 0], chest: [17, -25, 0], head: [-15, 26, 0], free: [-0.16, 0.06, 0.95], main: [0.34, -0.56, -0.14] } },
  { at: 0.7, s: { hip: [0, -0.1, 0.09], hipQ: [7, -6, 0], chest: [12, -14, 0], head: [-8, 15, 0], free: [-0.08, -0.12, 0.82], main: [0.28, -0.56, 0] } },
  { at: 1, s: {} },
];
/** The same with what is held in both hands, or by one who holds a relic up: it is raised and brought down upon them. */
export const wielding: Score = [
  { at: 0, s: {} },
  { at: 0.17, s: { hip: [0, -0.08, 0], hipQ: [4, 0, 0], chest: [12, 6, 0], head: [16, 0, 0], main: [-0.06, -0.42, 0.45], free: [0.05, -0.4, 0.45], dir: [0, 1, 0.12] } },
  { at: 0.4, s: { hip: [0, 0.01, -0.11], hipQ: [-5, 12, 0], chest: [-14, 16, 0], head: [-8, -18, 0], main: [0.1, 0.42, 0.3], free: [0.35, 0.2, 0.25], dir: [0.05, 1, -0.22] } },
  { at: SENT, s: { hip: [0, -0.14, 0.13], hipQ: [9, -7, 0], chest: [16, -14, 0], head: [-14, 14, 0], main: [-0.05, 0.12, 0.88], free: [0.1, 0.05, 0.85], dir: [0, 0.8, 0.6] } },
  { at: 0.57, s: { hip: [0, -0.16, 0.14], hipQ: [10, -9, 0], chest: [19, -18, 0], head: [-16, 18, 0], main: [-0.08, 0.04, 0.88], free: [0.12, -0.02, 0.84], dir: [0, 0.72, 0.68] } },
  { at: 0.7, s: { hip: [0, -0.1, 0.08], hipQ: [6, -5, 0], chest: [11, -9, 0], head: [-8, 9, 0], main: [-0.05, -0.12, 0.7], free: [0.12, -0.2, 0.7], dir: [0, 0.95, 0.3] } },
  { at: 1, s: {} },
];

/** A spell or a stone sent at someone as a shot: on the attack's clock, it leaves at hit. */
export function send(under: Pose, build: Build, a: Timed, t: number, low: number): Pose {
  const q = t < a.hit ? SENT * clamp01((t - a.t0) / Math.max(a.hit - a.t0, 1e-6)) : SENT + (1 - SENT) * clamp01((t - a.hit) / Math.max(a.t1 - a.hit, 1e-6)), { b } = build;
  // (With both hands on it, or a relic in the hand that aims, that is what sends it.)
  const held = b.two || b.asIs || freeSide(b) === (b.aim ?? 1), p = perform(under, build, b.gait === 'fours' ? roar : held ? wield(b.two) : wielding, q, low);
  return tremble(p, build, t, q > 0.12 && q < SENT ? 0.4 : 0);
}
const kept = wielding.map(({ at, s }) => ({ at, s: { ...s, free: undefined } }));
const wield = (two: boolean | undefined): Score => (two ? kept : wielding);

/** What a beast sends comes out of its maw: the head goes back, and out over planted forelegs. */
export const roar: Score = [
  { at: 0, s: {} },
  { at: 0.22, s: { hip: [0, -0.1, -0.2], hipQ: [-6, 0, 0], chest: [-12, 0, 0], head: [22, 8, 0] } },
  { at: 0.4, s: { hip: [0, -0.06, -0.26], hipQ: [-14, 0, 0], chest: [-24, 0, 0], head: [-8, 0, 0] } },
  { at: SENT, s: { hip: [0, -0.12, 0.2], hipQ: [12, 0, 0], chest: [18, 0, 0], head: [-26, 0, 0] } },
  { at: 0.64, s: { hip: [0, -0.12, 0.16], hipQ: [10, 0, 0], chest: [16, 4, 0], head: [-20, 10, 4] } },
  { at: 1, s: {} },
];

/** A beast's stone: a paw closes on it, it is dragged back under the chest and slung out low from the shoulder. */
const sling: Score = [
  { at: 0, s: {} },
  { at: 0.16, s: { hip: [0, -0.1, -0.05], hipQ: [6, 0, 0], chest: [8, 8, 0], head: [10, 14, 0], free: [0.1, -0.86, 0.35] } },
  { at: 0.24, s: { hip: [0, -0.12, -0.12], hipQ: [-3, 8, 0], chest: [-8, 22, 0], head: [14, -6, 0], free: [0.68, -0.6, -0.12] } },
  { at: 0.33, s: { hip: [0, -0.1, -0.2], hipQ: [-12, 14, 0], chest: [-24, 34, 0], head: [16, -26, 0], free: [0.62, -0.1, -0.55] } },
  { at: 0.42, s: { hip: [0, -0.06, -0.06], hipQ: [-6, 4, 0], chest: [-10, 10, 0], head: [6, -8, 0], free: [0.75, 0.1, 0.2] } },
  { at: SENT, s: { hip: [0, -0.06, 0.2], hipQ: [4, -10, 0], chest: [6, -20, 0], head: [-4, 14, 0], free: [0.15, 0.1, 0.95] } },
  { at: 0.58, s: { hip: [0, -0.14, 0.26], hipQ: [10, -20, 0], chest: [16, -38, 0], head: [-10, 30, 0], free: [-0.6, -0.4, 0.6] } },
  { at: 1, s: {} },
];
export function slung(under: Pose, build: Build, a: Timed, t: number, low: number): Pose {
  const q = t < a.hit ? SENT * clamp01((t - a.t0) / Math.max(a.hit - a.t0, 1e-6)) : SENT + (1 - SENT) * clamp01((t - a.hit) / Math.max(a.t1 - a.hit, 1e-6));
  return perform(under, build, sling, q, low, null, true);
}
