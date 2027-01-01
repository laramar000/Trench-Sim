import { clamp01, smooth } from '../maths';
import type { Motion } from '../motion';
import { gathering, roar, SENT, wielding } from '../clips/cast';
import { freeSide, type Score } from '../clips/act';
import { bays, bows, lays } from '../clips/beast';
import { during, gesture } from './gesture';

// Spells and prayers, how they fail, and what they do to the one they are laid on.

/** A spell: gathered at the hand, drawn back, sent. */
export const conjure: Motion = gesture({
  full: 0.55, land: 0.82, lead: 0.45, tail: 0.55, peak: SENT,
  score: (_m, _s, f) => { const b = f.unit.rig?.mover.build.b; return !b ? gathering : b.gait === 'fours' ? roar : freeSide(b) === null || b.asIs || b.guard ? wielding : gathering; },
  shake: (q) => [0.45 * during(q, 0.14, SENT, 0.1), 0.25 * during(q, 0.14, 0.4, 0.1)],
});

/** A prayer: the head bowed over a hand on the heart, then the hand and the face lifted. */
const prayer: Score = [
  { at: 0, s: {} },
  { at: 0.17, s: { kneel: 0.1, hipQ: [4, 0, 0], chest: [15, -4, 0], head: [24, 0, 0], free: [-0.36, -0.22, 0.34], main: [0.08, -0.62, 0.2], dir: [0.08, 1, 0.05], wide: 0.7 } },
  { at: 0.36, s: { kneel: 0.13, hipQ: [5, 0, 0], chest: [18, -5, 0], head: [27, 0, 0], free: [-0.37, -0.24, 0.33], main: [0.08, -0.62, 0.2], dir: [0.08, 1, 0.05], wide: 0.7 } },
  { at: 0.53, s: { hip: [0, 0.01, -0.04], hipQ: [-4, 4, 0], chest: [-10, 8, 0], head: [-20, 2, 0], free: [0.2, 0.72, 0.42], main: [0.14, -0.64, 0.1], dir: [0.1, 1, 0], wide: 0.3 } },
  { at: 0.74, s: { hip: [0, 0.015, -0.05], hipQ: [-5, 4, 0], chest: [-13, 9, 0], head: [-24, 3, 0], free: [0.24, 0.8, 0.36], main: [0.14, -0.64, 0.1], dir: [0.1, 1, 0], wide: 0.3 } },
  { at: 1, s: {} },
];
export const PRAYED = 0.53;
export const pray: Motion = gesture({ full: 0.6, land: 0.75, lead: 0.45, tail: 0.65, peak: PRAYED, score: prayer, beast: bows });

/** An order, or a voice laid on another: breath drawn in, the arm flung up, and down along the way they are to go. */
export const CALLED = 0.44;
export const command: Motion = gesture({
  full: 0.6, land: 0.62, lead: 0.36, tail: 0.75, peak: CALLED, beast: bays,
  score: [
    { at: 0, s: {} },
    { at: 0.14, s: { hip: [0, -0.06, -0.03], hipQ: [3, 4, 0], chest: [10, 12, 0], head: [8, -6, 0], free: [0.05, -0.55, 0.3], main: [0.12, -0.55, 0.2], wide: 0.6 } },
    { at: 0.3, s: { hip: [0, 0.015, -0.07], hipQ: [-5, 12, 0], chest: [-12, 20, 0], head: [-6, -20, 0], free: [0.36, 0.84, 0.22], main: [0.18, -0.55, 0.12], wide: 0.2 } },
    { at: CALLED, s: { hip: [0, -0.12, 0.12], hipQ: [8, -8, 0], chest: [12, -18, 0], head: [-14, 18, 0], free: [-0.04, 0.16, 0.97], main: [0.24, -0.58, 0] } },
    { at: 0.72, s: { hip: [0, -0.12, 0.13], hipQ: [8, -9, 0], chest: [13, -21, 0], head: [-16, 22, 0], free: [-0.06, 0.2, 0.96], main: [0.24, -0.58, 0] } },
    { at: 1, s: {} },
  ],
});

/** Hands laid on a friend beside it; on one farther off, the hand held out to them. */
export const BLESSING = 0.44;
export const layHands: Motion = gesture({
  full: 0.55, land: 0.7, lead: 0.36, tail: 0.85, peak: BLESSING, about: 'other', beast: lays,
  score: [
    { at: 0, s: {} },
    { at: 0.18, s: { kneel: 0.08, hipQ: [3, 0, 0], chest: [13, 0, 0], head: [22, 0, 0], free: [-0.35, -0.2, 0.34], main: [0.1, -0.64, 0.18], dir: [0.1, 1, 0.05], wide: 0.7 } },
    { at: BLESSING, s: { kneel: 0.12, hip: [0, 0, 0.07], hipQ: [6, -6, 0], chest: [9, -13, 0], head: [6, 10, 0], free: [-0.05, 0.14, 0.96], touch: 1, main: [0.14, -0.66, 0.12], dir: [0.1, 1, 0.05], wide: 0.3 } },
    { at: 0.74, s: { kneel: 0.14, hip: [0, 0, 0.08], hipQ: [6, -7, 0], chest: [11, -14, 0], head: [16, 12, 0], free: [-0.05, 0.12, 0.95], touch: 1, main: [0.14, -0.66, 0.12], dir: [0.1, 1, 0.05], wide: 0.3 } },
    { at: 1, s: {} },
  ],
});

/** A friend's weapon hallowed: the hand along it, the head bowed over it, and lifted from it. */
export const sanctify: Motion = gesture({
  full: 0.6, land: 0.6, lead: 0.36, tail: 0.85, peak: 0.4, about: 'other', beast: lays,
  score: [
    { at: 0, s: {} },
    { at: 0.2, s: { kneel: 0.1, hip: [0, 0, 0.05], hipQ: [6, 0, 0], chest: [14, -6, 0], head: [16, 4, 0], free: [0, -0.05, 0.85], touch: 0.9, main: [0.12, -0.68, 0.15], dir: [0.1, 1, 0.05], wide: 0.4 } },
    { at: 0.4, s: { kneel: 0.14, hip: [0, 0, 0.07], hipQ: [7, -5, 0], chest: [20, -12, 0], head: [22, 6, 0], free: [0, -0.35, 0.85], touch: 0.7, main: [0.12, -0.68, 0.15], dir: [0.1, 1, 0.05], wide: 0.4 } },
    { at: 0.6, s: { hip: [0, 0, 0], hipQ: [0, 0, 0], chest: [-3, 4, 0], head: [-6, 0, 0], free: [0.02, 0.42, 0.75], main: [0.12, -0.68, 0.15], dir: [0.1, 1, 0.05], wide: 0.3 } },
    { at: 0.76, s: { hip: [0, 0, 0], hipQ: [0, 0, 0], chest: [-2, 3, 0], head: [6, 0, 0], free: [0.02, 0.4, 0.72], main: [0.12, -0.68, 0.15], dir: [0.1, 1, 0.05], wide: 0.3 } },
    { at: 1, s: {} },
  ],
});

/** A rite that breaks: what was raised is torn out of the hand, which is snatched back; it stoops over it and shakes it off. */
export const broken: Motion = gesture({
  full: 0, land: 0, lead: 0, tail: 1, peak: 0,
  score: [
    { at: 0, s: {} },
    { at: 0.09, s: { hip: [0, -0.05, -0.05], hipQ: [-5, 8, 0], chest: [-15, 20, 3], head: [-6, -28, -6], free: [0.4, 0.32, 0.4], wide: 0.6 } },
    { at: 0.24, s: { hip: [0, -0.14, -0.06], hipQ: [5, 5, 0], chest: [22, 12, 4], head: [22, 10, 6], free: [-0.32, -0.38, 0.32], main: [0.14, -0.62, 0.15], wide: 1 } },
    { at: 0.52, s: { hip: [0, -0.15, -0.04], hipQ: [6, 4, 0], chest: [26, 8, 3], head: [20, 6, 5], free: [-0.34, -0.4, 0.3], main: [0.14, -0.64, 0.15], wide: 1 } },
    { at: 0.68, s: { hip: [0, -0.04, 0], hipQ: [2, 0, 0], chest: [8, -4, 0], head: [12, -16, 0], free: [0.15, -0.82, 0.12] } },
    { at: 0.8, s: { chest: [4, 2, 0], head: [10, 14, 0], free: [0.18, -0.85, 0.05] } },
    { at: 1, s: {} },
  ],
  shake: (q) => [0.9 * during(q, 0.12, 0.5), 0.5 * during(q, 0.12, 0.5)],
});

/** A risk that did not come off: a foot goes from under it, it catches itself, and its shoulders sink. */
export const falter: Motion = gesture({
  full: 0, land: 0, lead: 0, tail: 0.85, peak: 0,
  score: [
    { at: 0, s: {} },
    { at: 0.14, s: { hip: [0.12, -0.2, 0.06], hipQ: [8, 6, 9], chest: [17, 10, 12], head: [-10, -6, -8], free: [0.7, -0.1, 0.35], wide: 0.3 } },
    { at: 0.28, s: { hip: [0.05, -0.22, 0.02], hipQ: [10, 2, 3], chest: [24, 2, 2], head: [-4, 0, -2], free: [0.45, -0.5, 0.45], wide: 0.4 } },
    { at: 0.55, s: { hip: [0, -0.07, 0], hipQ: [4, 0, 0], chest: [14, 0, 0], head: [19, -8, 0], free: [0.1, -0.88, 0.12] } },
    { at: 0.72, s: { hip: [0, -0.05, 0], hipQ: [3, 0, 0], chest: [10, 0, 0], head: [17, 10, 0], free: [0.1, -0.9, 0.08] } },
    { at: 1, s: {} },
  ],
  whole: (f, _m, _s, q) => {
    const u = f.unit; if (f.walk || u.rig?.mover.floats || f.turning) return;
    const a = clamp01(q / 0.14), z = clamp01((q - 0.58) / 0.22), w = 0.16 * u.tall * (smooth(a) - smooth(z)), dx = Math.sin(f.yaw), dy = Math.cos(f.yaw);
    f.shift.x += dx * w * 0.4; f.shift.y += dy * w * 0.4;
    f.tread.push((leads) => (leads ? { x: dx * w, z: dy * w, lift: 0.5 * Math.sin(Math.PI * a) + 0.7 * Math.sin(Math.PI * z), pitch: 0 } : { x: 0, z: 0, lift: 0, pitch: 22 * (smooth(a) - smooth(z)) }));
  },
});

/** A curse takes hold: the breath stops, the head is dragged round, it folds with a hand at its face, and comes slowly out of it. */
export const hexed: Motion = gesture({
  full: 0.3, land: 0.2, lead: 0.05, tail: 1.05, peak: 0.05,
  score: [
    { at: 0, s: {} },
    { at: 0.12, s: { hip: [0, 0.01, -0.05], hipQ: [-6, 0, 0], chest: [-17, -6, 0], head: [-24, 10, 12], free: [0.35, -0.35, 0.3], wide: 0.5 } },
    { at: 0.3, s: { hip: [0, -0.2, -0.04], hipQ: [8, 6, 3], chest: [26, 12, 5], head: [20, -14, 14], free: [-0.24, 0.24, 0.3], main: [0.16, -0.68, 0.15], wide: 1 } },
    { at: 0.56, s: { hip: [0, -0.23, -0.02], hipQ: [9, 2, -3], chest: [30, 2, -5], head: [16, 10, -12], free: [-0.24, 0.22, 0.3], main: [0.16, -0.7, 0.15], wide: 1 } },
    { at: 0.78, s: { hip: [0, -0.07, 0], hipQ: [3, 0, 0], chest: [12, 0, 0], head: [16, 0, 0], free: [0.05, -0.55, 0.3], main: [0.1, -0.68, 0.15], wide: 0.4 } },
    { at: 1, s: {} },
  ],
  shake: (q) => [1.5 * during(q, 0.1, 0.66, 0.1), 0.3 * during(q, 0.28, 0.6)],
});

/** Blood rains on it: it draws its head in under a raised arm, looks at what is on its hand, and wipes it off. */
export const drenched: Motion = gesture({
  full: 0, land: 0, lead: 0, tail: 1.1, peak: 0,
  score: [
    { at: 0, s: {} },
    { at: 0.2, s: { hip: [0, -0.1, -0.03], hipQ: [4, 0, 0], chest: [13, 6, 4], head: [20, -10, 8], free: [0.05, 0.42, 0.34], wide: 0.8 } },
    { at: 0.46, s: { hip: [0, -0.13, -0.03], hipQ: [5, 0, 0], chest: [18, 2, 4], head: [22, 8, 8], free: [0.02, 0.4, 0.34], wide: 0.8 } },
    { at: 0.64, s: { hip: [0, -0.04, 0], hipQ: [2, 0, 0], chest: [7, 4, 0], head: [22, 8, 0], free: [-0.05, -0.3, 0.62], wide: 0.3 } },
    { at: 0.8, s: { chest: [4, 0, 0], head: [10, 4, 0], free: [0.22, -0.84, 0.1] } },
    { at: 1, s: {} },
  ],
  shake: (q) => [0.7 * during(q, 0.14, 0.55), 0],
});

/** Blessed: the weight goes off it; the chest fills, the face comes up, and it stands to its arms again. */
export const blessed: Motion = gesture({
  full: 0, land: 0, lead: 0, tail: 1.05, peak: 0,
  score: [
    { at: 0, s: {} },
    { at: 0.18, s: { hip: [0, -0.04, 0], hipQ: [3, 0, 0], chest: [9, 0, 0], head: [17, 0, 0], free: [0.02, -0.66, 0.36], wide: 0.4 } },
    { at: 0.42, s: { hip: [0, 0.015, -0.04], hipQ: [-3, 0, 0], chest: [-13, 4, 0], head: [-19, 0, 0], free: [0.32, -0.58, 0.42] } },
    { at: 0.64, s: { hip: [0, 0.015, -0.04], hipQ: [-3, 0, 0], chest: [-14, 4, 0], head: [-20, 0, 0], free: [0.34, -0.55, 0.42] } },
    { at: 0.8, s: { hip: [0, 0, 0], chest: [-6, 0, 0], head: [-4, 0, 0], free: [-0.2, -0.5, 0.4] } },
    { at: 1, s: {} },
  ],
});

/** Tended: it looks down at the place, tries that shoulder, and draws itself up. */
export const mended: Motion = gesture({
  full: 0, land: 0, lead: 0, tail: 0.95, peak: 0,
  score: [
    { at: 0, s: {} },
    { at: 0.2, s: { hipQ: [3, 0, 0], chest: [11, 12, 0], head: [18, 18, 4], free: [-0.32, -0.52, 0.3], wide: 0.6 } },
    { at: 0.42, s: { hipQ: [2, -4, 0], chest: [4, -14, -6], head: [14, 10, 4], free: [-0.06, -0.62, 0.36], wide: 0.7 } },
    { at: 0.62, s: { hip: [0, 0.01, -0.03], hipQ: [-3, 4, 0], chest: [-9, 11, 5], head: [-6, -6, 0], free: [0.2, -0.75, 0.1], wide: 0.6 } },
    { at: 0.78, s: { hip: [0, 0.01, 0], hipQ: [-1, 0, 0], chest: [-5, 0, 0], head: [-3, 0, 0], free: [0.1, -0.8, 0.12] } },
    { at: 1, s: {} },
  ],
});

/** Saved by a charm: an arm flung up before the face; then it finds itself whole, and the hand closes on what it wears. */
export const warded: Motion = gesture({
  full: 0, land: 0, lead: 0, tail: 0.95, peak: 0,
  score: [
    { at: 0, s: {} },
    { at: 0.11, s: { hip: [0, -0.16, -0.08], hipQ: [-3, 10, 0], chest: [-6, 20, 5], head: [12, -26, 0], free: [-0.22, 0.28, 0.5], main: [0.2, -0.5, 0.2], wide: 1 } },
    { at: 0.32, s: { hip: [0, -0.16, -0.07], hipQ: [0, 9, 0], chest: [2, 16, 4], head: [12, -20, 0], free: [-0.24, 0.24, 0.46], main: [0.2, -0.5, 0.2], wide: 1 } },
    { at: 0.52, s: { hip: [0, -0.04, 0], hipQ: [2, 0, 0], chest: [7, 0, 0], head: [18, 0, 0], free: [-0.38, -0.2, 0.3], wide: 0.8 } },
    { at: 0.76, s: { chest: [0, 0, 0], head: [2, 0, 0], free: [-0.38, -0.2, 0.3], wide: 0.8 } },
    { at: 1, s: {} },
  ],
  shake: (q) => [0.5 * during(q, 0.05, 0.34), 0],
});

/** The moment (on the beat) one who vanishes is elsewhere: the smoke is thickest then. */
export const GONE = 0.5;
export const vanish: Motion = gesture({
  always: true,
  full: 0.5, land: 0.5, lead: 0.25, tail: 0.7, peak: 0.28,
  score: [
    { at: 0, s: {} },
    { at: 0.24, s: { kneel: 0.3, hip: [0, -0.14, 0], hipQ: [10, 0, 0], chest: [30, 14, 0], head: [22, 0, 0], free: [-0.3, 0.05, 0.45], main: [-0.1, -0.45, 0.35], wide: 1 } },
    { at: 0.36, s: { kneel: 0.4, hip: [0, -0.2, 0], hipQ: [12, 0, 0], chest: [34, 6, 0], head: [16, 0, 0], free: [-0.3, 0.02, 0.42], main: [-0.1, -0.45, 0.35], wide: 1 } },
    { at: 0.62, s: { kneel: 0.1, hip: [0, -0.05, 0], hipQ: [3, 0, 0], chest: [8, -12, 0], head: [-8, -14, 0], free: [0.3, -0.4, 0.3], wide: 0.6 } },
    { at: 1, s: {} },
  ],
  whole: (f, m) => {
    const from = m.beat.from;
    if (from && f.t < m.hit) { f.x = from.x; f.y = from.y; f.up = f.stood - f.unit.standing; }
  },
});

/** Dragged by another's will: its own body will not have it. The chest is pulled ahead, the head and arms hang back, and the feet
 *  scrape and catch. */
export const driven: Motion = gesture({
  always: true,
  full: 0.5, land: 0.5, lead: 0.25, tail: 0.7, peak: 0.32,
  score: [
    { at: 0, s: {} },
    { at: 0.09, s: { hip: [0, -0.05, 0.1], hipQ: [-10, 0, 0], chest: [-16, 8, 4], head: [-26, 0, 8], free: [0.62, -0.42, 0.14], main: [0.35, -0.62, 0.08], wide: 0.3 } },
    { at: 0.32, s: { hip: [0, -0.12, 0.14], hipQ: [-13, -6, -4], chest: [-20, -10, -6], head: [-22, 8, -10], free: [0.7, -0.38, 0.14], main: [0.38, -0.6, 0.08], wide: 0.3 } },
    { at: 0.55, s: { hip: [0, -0.1, 0.1], hipQ: [-10, 4, 4], chest: [-14, 8, 5], head: [-18, -6, 10], free: [0.62, -0.4, 0.14], main: [0.35, -0.62, 0.08], wide: 0.3 } },
    { at: 0.7, s: { hip: [0, -0.16, -0.02], hipQ: [10, 0, 0], chest: [22, 0, 0], head: [10, 0, 0], free: [0.3, -0.6, 0.45], wide: 0.4 } },
    { at: 1, s: {} },
  ],
  shake: (q) => [1.1 * during(q, 0.06, 0.6), 0],
  whole: (f, m) => {
    const { from, at, t0, t1 } = m.beat, u = f.unit; if (!from || !at || f.t >= t1) return;
    // It is pulled in lurches: fast, caught, fast again.
    const p = clamp01((f.t - t0) / Math.max(t1 - t0, 1e-6)), go = clamp01(p + 0.045 * Math.sin(p * Math.PI * 6) * (1 - p)), e = smooth(go);
    f.x = from.x + (at.x - from.x) * e; f.y = from.y + (at.y - from.y) * e; f.up = (f.stood - u.standing) * (1 - e);
    const beat = p * Math.PI * 6, on = 1 - p, far = 0.1 * u.tall, d = Math.hypot(at.x - from.x, at.y - from.y) || 1, x = (at.x - from.x) / d, y = (at.y - from.y) / d;
    f.tread.push((leads) => { const s = Math.sin(beat + (leads ? 0 : Math.PI)); return { x: -x * far * s * on, z: -y * far * s * on, lift: Math.max(0, Math.cos(beat + (leads ? 0 : Math.PI))) * 0.5 * on, pitch: 20 * on }; });
  },
});

/** An attack spoken, not fired: the whole figure behind a word, the hand held at the one it is for. */
export const invoke: Motion = gesture({
  full: 0.08, land: 0, lead: 0.36, tail: 1, peak: SENT,
  score: (_m, _s, f) => { const b = f.unit.rig?.mover.build.b; return b?.gait === 'fours' ? roar : b && (freeSide(b) === null || b.asIs) ? wielding : gathering; },
  shake: (q) => [0.5 * during(q, 0.14, 0.7, 0.1), 0],
});
