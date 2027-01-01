import { V, clamp01, smooth } from '../maths';
import { toward, type Motion } from '../motion';
import { add, rest, type Pose } from '../pose';
import { KEPT, freeSide, type Score } from '../clips/act';
import type { Build } from '../clips/build';
import { buries, hauls, nudges, nuzzles, scrapes } from '../clips/beast';
import { during, gesture, lies, NEAR } from './gesture';

// The ACTIONS a model takes on itself, a friend or the ground before it. (Spells and prayers: casting.ts.)

/** Down behind what there is, small and still; a look to one side and the other; and up again, unless it is hidden now: then it stays. */
export const hide: Motion = gesture({
  full: 0.5, land: 0.45, lead: 0.24, tail: 1.05, peak: 0.22, live: true,
  score: (_m, _s, f) => (f.unit.hidden ? HIDDEN : HIDES),
});
const HIDES: Score = [
    { at: 0, s: {} },
    { at: 0.2, s: { kneel: 0.95, hip: [0, -0.06, 0], hipQ: [9, 0, 0], chest: [24, 4, 0], head: [-6, 0, 0], main: [0, -0.55, 0.38], dir: [-0.1, 0.35, 0.95] } },
    { at: 0.36, s: { kneel: 0.95, hip: [0, -0.06, 0], hipQ: [9, 0, 0], chest: [26, 8, 0], head: [-18, 34, 0], main: [0, -0.55, 0.38], dir: [-0.1, 0.35, 0.95] } },
    { at: 0.46, s: { kneel: 0.95, hip: [0, -0.06, 0], hipQ: [9, 0, 0], chest: [27, 7, 0], head: [-16, 30, 0], main: [0, -0.55, 0.38], dir: [-0.1, 0.35, 0.95] } },
    { at: 0.6, s: { kneel: 0.95, hip: [0, -0.06, 0], hipQ: [9, 0, 0], chest: [25, -8, 0], head: [-18, -34, 0], main: [0, -0.55, 0.38], dir: [-0.1, 0.35, 0.95] } },
    { at: 0.72, s: { kneel: 0.95, hip: [0, -0.06, 0], hipQ: [9, 0, 0], chest: [27, -5, 0], head: [-14, -24, 0], main: [0, -0.55, 0.38], dir: [-0.1, 0.35, 0.95] } },
    { at: 1, s: {} },
];
const HIDDEN: Score = [...HIDES.slice(0, -1), { at: 1, s: KEPT }];

/** When a stroke of the spade bites (on the score's clock). */
export const BITES = [0.27, 0.48, 0.69];
/** On one knee, the spade driven in, levered and the earth thrown aside, three times. */
export const digIn: Motion = gesture({
  full: 0.7, land: 0.5, lead: 0.35, tail: 0.7, peak: 0.4, about: 'ground', beast: scrapes,
  score: [
    { at: 0, s: {} },
    { at: 0.13, s: { kneel: 0.9, hipQ: [6, 0, 0], chest: [10, 6, 0], head: [14, 0, 0], free: [0.15, -0.35, 0.45], main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.5 } },
    ...BITES.flatMap((b, i): Score => [
      { at: b - 0.055, s: { kneel: 0.9, hip: [0, 0.03, -0.03], hipQ: [4, 4, 0], chest: [8 - i, 12, 0], head: [16, -4, 0], free: [0.18, -0.12, 0.42], main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.6 } },
      { at: b, s: { kneel: 0.98, hip: [0, -0.04, 0.05], hipQ: [12, -2, 0], chest: [30 + 2 * i, -8, 0], head: [6, 4, 0], free: [0.0, -0.75, 0.5], touch: 1, main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.4 } },
      { at: b + 0.1, s: { kneel: 0.92, hip: [0, 0.02, 0], hipQ: [6, 8, 0], chest: [16, 26, -4], head: [8, 10, 0], free: [0.62, -0.38, 0.3], main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.6 } },
    ]),
    { at: 1, s: {} },
  ],
});

/** Small pats of the working hand. */
function pat(p: Pose, build: Build, q: number, w: number): Pose {
  const off = freeSide(build.b); if (off === null) return p;
  const e = rest(); e.hand[off].p.copy(V(0, Math.abs(Math.sin((q - 0.42) * 45)) * 0.1, Math.sin((q - 0.42) * 22) * 0.05)).multiplyScalar(build.arm[off] * w);
  return { ...add(p, e), loose: p.loose };
}

/** Down on a knee; the thing laid in the earth with care, covered and patted flat; the hand drawn slowly away. */
export const setMine: Motion = gesture({
  full: 0.7, land: 0.5, lead: 0.35, tail: 0.85, peak: 0.36, about: 'ground', beast: buries,
  score: [
    { at: 0, s: {} },
    { at: 0.14, s: { kneel: 0.7, hipQ: [5, 0, 0], chest: [10, 6, 0], head: [16, 8, 0], free: [0.12, -0.85, 0.08], main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1] } },
    { at: 0.24, s: { kneel: 1, hipQ: [9, 0, 0], chest: [20, 2, 0], head: [12, 0, 0], free: [0.05, -0.5, 0.55], main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.4 } },
    { at: 0.38, s: { kneel: 1, hip: [0, -0.03, 0.05], hipQ: [13, 0, 0], chest: [33, -4, 0], head: [2, 4, 0], free: [0, -0.7, 0.5], touch: 1, main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.4 } },
    { at: 0.62, s: { kneel: 1, hip: [0, -0.03, 0.05], hipQ: [13, 0, 0], chest: [35, -3, 0], head: [0, 3, 0], free: [0, -0.7, 0.5], touch: 1, main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.4 } },
    { at: 0.78, s: { kneel: 0.85, hipQ: [7, 0, 0], chest: [16, 0, 0], head: [20, 0, 0], free: [0.1, -0.45, 0.45], main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.3 } },
    { at: 1, s: {} },
  ],
  over: (p, build, q) => { const w = during(q, 0.42, 0.64); return w > 0 ? pat(p, build, q, w) : p; },
});

/** Towards it a little at a time, held still, a turn of the fingers, and up with it as if it could still go off. */
export const defuse: Motion = gesture({
  full: 0.7, land: 0.5, lead: 0.35, tail: 0.95, peak: 0.36, about: 'ground',
  score: [
    { at: 0, s: {} },
    { at: 0.17, s: { kneel: 1, hipQ: [8, 0, 0], chest: [22, 0, 0], head: [8, 0, 0], free: [0.05, -0.5, 0.45], main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.3 } },
    { at: 0.36, s: { kneel: 1, hip: [0, -0.03, 0.05], hipQ: [13, 0, 0], chest: [33, -4, 0], head: [2, 8, 8], free: [0, -0.65, 0.5], touch: 0.93, main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.3 } },
    { at: 0.62, s: { kneel: 1, hip: [0, -0.03, 0.05], hipQ: [13, 0, 0], chest: [35, -4, 0], head: [0, 12, 12], free: [0, -0.65, 0.5], touch: 1, main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.3 } },
    { at: 0.82, s: { kneel: 0.9, hipQ: [5, 0, 0], chest: [6, 0, 0], head: [20, 0, 0], free: [0.0, -0.25, 0.5], main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.3 } },
    { at: 1, s: {} },
  ],
  shake: (q) => [0, 0.35 * during(q, 0.36, 0.62)],
});

/** Its own wound: a dressing out of the pouch, pressed on and held, the head back from the pain. */
export const bandage: Motion = gesture({
  full: 0.5, land: 0.5, lead: 0.25, tail: 0.9, peak: 0.3,
  score: [
    { at: 0, s: {} },
    { at: 0.15, s: { kneel: 0.12, hipQ: [3, 0, 0], chest: [8, 14, 0], head: [22, 22, 0], free: [0.1, -0.88, 0.08], main: [0.06, -0.62, 0.25] } },
    { at: 0.32, s: { kneel: 0.3, hip: [0, 0, -0.02], hipQ: [7, -4, 2], chest: [22, -8, -5], head: [22, -12, 0], free: [-0.34, -0.55, 0.3], main: [0.06, -0.62, 0.25], wide: 0.5 } },
    { at: 0.42, s: { kneel: 0.34, hip: [0, 0, -0.03], hipQ: [7, -4, 2], chest: [16, -9, -6], head: [-16, -4, -6], free: [-0.38, -0.55, 0.26], main: [0.06, -0.62, 0.25], wide: 0.5 } },
    { at: 0.66, s: { kneel: 0.3, hipQ: [6, -4, 2], chest: [21, -8, -4], head: [20, -12, 0], free: [-0.36, -0.57, 0.28], main: [0.06, -0.62, 0.25], wide: 0.5 } },
    { at: 1, s: {} },
  ],
  shake: (q) => [0.8 * during(q, 0.32, 0.5), 0.35 * during(q, 0.5, 0.68)],
});

const tendUp: Score = [
  { at: 0, s: {} },
  { at: 0.16, s: { kneel: 0.1, hipQ: [4, 0, 0], chest: [10, 12, 0], head: [14, 14, 0], free: [0.1, -0.85, 0.08], main: [0.12, -0.7, 0.18], dir: [0.1, 1, 0.05] } },
  { at: 0.36, s: { kneel: 0.18, hip: [0, 0, 0.05], hipQ: [6, -4, 0], chest: [14, -10, 0], head: [6, 6, 5], free: [-0.1, -0.1, 0.8], touch: 1, main: [0.12, -0.7, 0.18], dir: [0.1, 1, 0.05], wide: 0.4 } },
  { at: 0.7, s: { kneel: 0.18, hip: [0, 0, 0.06], hipQ: [6, -5, 0], chest: [16, -12, 0], head: [9, 8, 6], free: [-0.1, -0.1, 0.8], touch: 1, main: [0.12, -0.7, 0.18], dir: [0.1, 1, 0.05], wide: 0.4 } },
  { at: 1, s: {} },
];
const tendDown: Score = [
  { at: 0, s: {} },
  { at: 0.16, s: { kneel: 0.8, hipQ: [5, 0, 0], chest: [14, 10, 0], head: [14, 8, 0], free: [0.1, -0.85, 0.08], main: [0.14, -0.72, 0.15], dir: [0.1, 1, 0.05] } },
  { at: 0.34, s: { kneel: 1, hip: [0, -0.03, 0.05], hipQ: [12, 0, 0], chest: [30, -5, 0], head: [4, 4, 4], free: [0, -0.6, 0.6], touch: 1, main: [0.14, -0.72, 0.15], dir: [0.1, 1, 0.05], wide: 0.4 } },
  { at: 0.72, s: { kneel: 1, hip: [0, -0.03, 0.06], hipQ: [13, 0, 0], chest: [33, -7, 0], head: [2, 6, 6], free: [0, -0.6, 0.6], touch: 1, main: [0.14, -0.72, 0.15], dir: [0.1, 1, 0.05], wide: 0.4 } },
  { at: 1, s: {} },
];
/** A friend's wound: a dressing from the pouch, a step nearer (or down to it where it lies), and the hand at work. */
export const tend: Motion = gesture({
  full: 0.55, land: 0.5, lead: 0.28, tail: 0.95, peak: 0.32, about: 'other', beast: (o) => (o && lies(o) ? nudges : nuzzles),
  score: (m, stage) => { const o = stage.unit(m.beat.other); return o && lies(o) ? tendDown : tendUp; },
  shake: (q) => [0, 0.55 * during(q, 0.38, 0.7)],
});

/** The hold taken, the twist, the face brought close: done without haste. */
export const torture: Motion = gesture({
  full: 0.6, land: 0.6, lead: 0.36, tail: 0.75, peak: 0.36, about: 'other',
  score: [
    { at: 0, s: {} },
    { at: 0.18, s: { hip: [0, -0.04, -0.05], hipQ: [-2, 12, 0], chest: [-4, 24, 0], head: [6, -18, 0], free: [0.25, -0.05, 0.3], main: [0.1, -0.7, 0.15], dir: [0.1, 1, 0], wide: 0.7 } },
    { at: 0.36, s: { hip: [0, -0.1, 0.1], hipQ: [9, -8, 0], chest: [15, -14, 0], head: [4, 8, 0], free: [-0.1, 0, 0.8], touch: 1, main: [0.1, -0.7, 0.1], dir: [0.1, 1, 0], wide: 0.8 } },
    { at: 0.48, s: { hip: [0, -0.13, 0.08], hipQ: [8, -2, 5], chest: [18, 10, 13], head: [2, -8, 10], free: [-0.1, -0.1, 0.8], touch: 0.9, main: [0.1, -0.7, 0.1], dir: [0.1, 1, 0], wide: 1 } },
    { at: 0.7, s: { hip: [0, -0.13, 0.12], hipQ: [9, -3, 6], chest: [22, 8, 15], head: [-4, -8, 12], free: [-0.1, -0.1, 0.8], touch: 0.92, main: [0.1, -0.7, 0.1], dir: [0.1, 1, 0], wide: 1 } },
    { at: 1, s: {} },
  ],
  shake: (q) => [0.7 * during(q, 0.42, 0.68), 0.2 * during(q, 0.42, 0.68)],
});

/** Hands to work at something before it: hold taken low, a pull that sticks, a harder one that gives. */
export const work: Motion = gesture({
  full: 0.6, land: 0.5, lead: 0.3, tail: 0.8, peak: 0.34, about: 'ground',
  score: [
    { at: 0, s: {} },
    { at: 0.2, s: { kneel: 0.55, hipQ: [12, 0, 0], chest: [26, 0, 0], head: [2, 0, 0], free: [0, -0.62, 0.6], main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.3 } },
    { at: 0.34, s: { kneel: 0.5, hip: [0, 0.02, -0.08], hipQ: [8, 5, 0], chest: [18, 10, 0], head: [6, -6, 0], free: [0.02, -0.52, 0.5], main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.4 } },
    { at: 0.46, s: { kneel: 0.62, hipQ: [13, 0, 0], chest: [28, -4, 0], head: [2, 0, 0], free: [0, -0.62, 0.6], main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.3 } },
    { at: 0.64, s: { kneel: 0.1, hip: [0, 0, -0.12], hipQ: [-4, 12, 0], chest: [-8, 22, 0], head: [8, -14, 0], free: [0.1, -0.35, 0.4], main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.7 } },
    { at: 1, s: {} },
  ],
  shake: (q) => [0.6 * during(q, 0.28, 0.4) + 0.8 * during(q, 0.5, 0.62), 0],
});

/** Got hold of, heaved up against the chest, a lurch, and let down with all its weight. */
export const LANDS = 0.56;
export const barricade: Motion = gesture({
  full: 0.7, land: 0.8, lead: 0.56, tail: 0.6, peak: LANDS, about: 'ground', beast: hauls,
  score: [
    { at: 0, s: {} },
    { at: 0.17, s: { kneel: 0.6, hipQ: [14, 0, 0], chest: [28, 0, 0], head: [0, 0, 0], free: [0.05, -0.75, 0.4], main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.3 } },
    { at: 0.36, s: { kneel: 0.08, hip: [0, -0.02, -0.1], hipQ: [-6, 6, 0], chest: [-14, 8, 0], head: [10, 0, 0], free: [-0.1, -0.2, 0.5], main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.9 } },
    { at: 0.46, s: { kneel: 0.08, hip: [0, 0, -0.02], hipQ: [-3, 4, 0], chest: [-12, 4, 0], head: [6, 0, 0], free: [-0.1, -0.12, 0.6], main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.9 } },
    { at: LANDS, s: { kneel: 0.68, hip: [0, 0, 0.1], hipQ: [16, 0, 0], chest: [34, -2, 0], head: [-8, 0, 0], free: [0, -0.72, 0.6], main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.4 } },
    { at: 0.74, s: { kneel: 0.5, hip: [0, 0, 0.06], hipQ: [12, 0, 0], chest: [24, 0, 0], head: [2, 0, 0], free: [0, -0.6, 0.62], main: [0.12, -0.72, 0.2], dir: [0.1, 1, 0.1], wide: 0.4 } },
    { at: 1, s: {} },
  ],
  shake: (q) => [0.9 * during(q, 0.22, 0.46), 0],
});

/** What it carries set off: a hand to the catch, the head up, still. What comes next is the blast. */
export const detonate: Motion = gesture({
  full: 0.5, land: 0.6, lead: 0.3, tail: 0.75, peak: 0.36,
  score: [
    { at: 0, s: {} },
    { at: 0.2, s: { hip: [0, -0.06, 0], hipQ: [4, 0, 0], chest: [20, 0, 0], head: [22, 0, 0], free: [-0.3, -0.4, 0.42], main: [0.12, -0.7, 0.1], wide: 0.9 } },
    { at: 0.36, s: { hip: [0, -0.02, 0], hipQ: [-2, 0, 0], chest: [-6, -10, 0], head: [-10, 4, 0], free: [-0.38, -0.32, 0.3], main: [0.35, -0.65, -0.1], wide: 1 } },
    { at: 0.6, s: { hip: [0, 0, 0], hipQ: [-3, 0, 0], chest: [-11, -6, 0], head: [-20, 0, 0], free: [-0.38, -0.32, 0.3], main: [0.45, -0.6, -0.15], wide: 1 } },
    { at: 1, s: {} },
  ],
  shake: (q) => [0.5 * during(q, 0.36, 0.75), 0],
});

/** The shoulder down behind what it wears, and driven in. */
export const ram: Motion = gesture({
  full: 0.7, land: 0.4, lead: 0.3, tail: 0.6, peak: 0.38,
  score: [
    { at: 0, s: {} },
    { at: 0.24, s: { hip: [0, -0.16, -0.16], hipQ: [2, -14, 0], chest: [10, -26, 0], head: [-4, 24, 0], free: [0.1, -0.5, -0.1] } },
    { at: 0.38, s: { hip: [0, -0.2, 0.24], hipQ: [18, 16, 0], chest: [20, 34, 0], head: [-22, -30, 0], free: [-0.1, -0.3, 0.45], wide: 0.8 } },
    { at: 0.55, s: { hip: [0, -0.18, 0.2], hipQ: [16, 14, 0], chest: [22, 30, 0], head: [-20, -26, 0], free: [-0.1, -0.3, 0.42], wide: 0.8 } },
    { at: 1, s: {} },
  ],
  whole: (f, _m, _s, q) => {
    const u = f.unit; if (f.walk || u.rig?.mover.floats) return;
    const far = 0.22 * u.tall * (smooth((q - 0.22) / 0.16) - smooth((q - 0.62) / 0.3)), dx = Math.sin(f.yaw), dy = Math.cos(f.yaw);
    f.shift.x += dx * far; f.shift.y += dy * far;
    f.tread.push((leads) => { const a = clamp01(leads ? (q - 0.2) / 0.15 : (q - 0.36) / 0.12), z = clamp01(leads ? (q - 0.78) / 0.18 : (q - 0.62) / 0.18), w = 0.24 * u.tall * (leads ? 1 : 0.5) * (smooth(a) - smooth(z)); return { x: dx * w, z: dy * w, lift: Math.sin(Math.PI * a) + 0.7 * Math.sin(Math.PI * z), pitch: 0 }; });
  },
});

/** Between a friend and what is coming: a step across, wide and braced, the head down behind the arm. */
export const guard: Motion = gesture({
  full: 0.3, land: 0.8, lead: 0.24, tail: 0.8, peak: 0.26,
  score: [
    { at: 0, s: {} },
    { at: 0.14, s: { hip: [0, -0.12, 0], hipQ: [6, 0, 0], chest: [10, 0, 0], head: [-4, 0, 0], free: [0.4, -0.1, 0.3], main: [0.3, -0.35, 0.4], wide: 0.8 } },
    { at: 0.26, s: { hip: [0, -0.24, -0.02], hipQ: [4, 0, 0], chest: [6, -12, 0], head: [10, 10, 0], free: [-0.12, 0.12, 0.55], main: [0.35, -0.4, 0.35], wide: 1 } },
    { at: 0.6, s: { hip: [0, -0.24, -0.04], hipQ: [4, 0, 0], chest: [8, -14, 0], head: [16, 10, 0], free: [-0.14, 0.14, 0.5], main: [0.35, -0.4, 0.35], wide: 1 } },
    { at: 1, s: {} },
  ],
  whole: (f, m, stage, q) => {
    const d = toward(f, stage, m.beat.other, null), u = f.unit;
    if (!d || d.far < 0.01 || d.far > NEAR * 1.5 || u.rig?.mover.floats || u.rig?.mover.build.b.gait === 'fours' || f.walk) return;   // (a beast is as wide as the gap)
    const far = Math.min(0.34 * u.tall, d.far * 0.4), x = d.x / d.far, y = d.y / d.far, go = clamp01(q / 0.24), home = clamp01((q - 0.66) / 0.32), w = far * (smooth(go) - smooth(home));
    f.shift.x += x * w; f.shift.y += y * w;
    // The foot on that side goes first, and wide.
    const ahead = x * Math.sin(f.yaw) + y * Math.cos(f.yaw) > 0;
    f.tread.push((leads) => { const first = leads === ahead, a = clamp01(first ? go / 0.6 : (go - 0.45) / 0.55), z = clamp01(first ? (home - 0.45) / 0.55 : home / 0.6), s = far * ((first ? 1.35 : 0.65) * smooth(a) - (first ? 1.35 : 0.65) * smooth(z)); return { x: x * s, z: y * s, lift: Math.sin(Math.PI * a) + 0.7 * Math.sin(Math.PI * z), pitch: 0 }; });
  },
});
