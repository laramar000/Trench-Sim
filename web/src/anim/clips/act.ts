import { J } from '../../rig';
import { Q, V, arc, clamp01, smooth, turn } from '../maths';
import { across, add, out, rest, uprightShield, type Pose, type Side } from '../pose';
import { aimSide, type Build } from './build';
import type { Carriage } from '../profile';
import type * as THREE from 'three';

// What a figure does with its hands besides fighting: spells, prayers, tending, digging. Each is a score: a few stances on a
// clock from 0 to 1, that begin and end as the figure stands. A stance is written in numbers and laid over whatever is under it,
// so it goes on breathing; the parts of the body are never in step: the eyes go first, the hips and chest after, the hands last.

type Three = [number, number, number];
/** hip: in shares of its leg; hipQ, chest, head: degrees of pitch (forward), yaw (towards the free hand's side) and roll. free, main: where
 *  the free hand and the one that holds the weapon reach, from the shoulder (outward, up, ahead, in arm's lengths; not said: they
 *  stay as they are). dir: which way what the main hand holds points. kneel: down on one knee (0..1). touch: how far the free hand
 *  goes to the thing it is about. wide: how far that elbow is held out. */
export interface Stance { hip?: Three; hipQ?: Three; chest?: Three; head?: Three; free?: Three; main?: Three; /** A beast's other forepaw. */ paw?: Three; dir?: Three; kneel?: number; touch?: number; wide?: number }
export type Score = { at: number; s: Stance }[];

/** The hand that is free, or can be freed, for a gesture (null: both are held fast). */
export function freeSide(b: Carriage): Side | null {
  if (b.two) return b.bare || b.shot === 'none' ? null : across(aimSide(b));
  return b.guard ? 1 : b.lob ?? across(aimSide(b));
}

const ZERO: Three = [0, 0, 0];
/** A value at a moment; one a stance does not give keeps, as it fades in or out, to the one beside it (w: how much of it there is). */
function at<K extends 'free' | 'main' | 'paw' | 'dir' | 'hip' | 'hipQ' | 'chest' | 'head'>(score: Score, k: K, q: number): { v: Three; w: number } {
  let i = 1; while (i < score.length - 1 && q >= score[i].at) i++;
  const a = score[i - 1], b = score[i], p = smooth((q - a.at) / Math.max(b.at - a.at, 1e-6)), x = a.s[k], y = b.s[k], u = x ?? y ?? ZERO, v = y ?? x ?? ZERO;
  return { v: [0, 1, 2].map((n) => u[n] + (v[n] - u[n]) * p) as Three, w: (x ? 1 - p : 0) + (y ? p : 0) };
}
function amount(score: Score, k: 'kneel' | 'touch' | 'wide', q: number): number {
  let i = 1; while (i < score.length - 1 && q >= score[i].at) i++;
  const a = score[i - 1], b = score[i], p = smooth((q - a.at) / Math.max(b.at - a.at, 1e-6)), x = a.s[k] ?? 0;
  return x + ((b.s[k] ?? 0) - x) * p;
}
/** Kept down where it hides: on a knee, low over it, the weapon close. */
export const KEPT: Stance = { kneel: 0.95, hip: [0, -0.06, 0], hipQ: [9, 0, 0], chest: [25, 4, 0], head: [-16, 4, 0], main: [0, -0.55, 0.38], dir: [-0.1, 0.35, 0.95] };
export const DOWN: Score = [{ at: 0, s: KEPT }, { at: 1, s: KEPT }];
/** How far each part is ahead (or behind) on the clock. */
const LAG = { head: 0.025, hips: 0, chest: -0.018, free: -0.042, main: -0.03 };

export const kneeling = (score: Score, q: number): number => amount(score, 'kneel', clamp01(q));
/** How deep it goes down on its knee: a shrine and one that floats have none, plate and robes get in the way. */
export const bends = (b: Carriage): number => (b.wheels ? 0 : b.gait ? 0.35 : b.stout ? 0.62 : (b.stride ?? 1) < 0.6 ? 0.35 : 1);

/** The pose of a score at q. thing: what the free hand goes to, in the skeleton's space; wild: a beast that swings
 *  its foreleg freely. */
export function perform(under: Pose, build: Build, score: Score, q: number, low: number, thing: THREE.Vector3 | null = null, wild = false): Pose {
  const { b, R, leg: L } = build, off = freeSide(b), lead = off === null ? aimSide(b) : across(off), o = out(off ?? across(lead)), e = rest(), all = b.wheels ? 0.22 : 1, t = clamp01(q);
  const angle = (k: 'hipQ' | 'chest' | 'head', lag: number, most: number) => { const { v, w } = at(score, k, clamp01(t + lag)), h = w * most; return turn(v[0] * h, v[1] * o * h, v[2] * o * h); };
  const hip = at(score, 'hip', t), down = amount(score, 'kneel', t) * bends(b), fours = b.gait === 'fours', paws = fours && score.some((k) => k.s.paw);
  e.hip.set(hip.v[0] * o * hip.w, hip.v[1] * hip.w * (fours ? 0.6 : 1), hip.v[2] * hip.w).multiplyScalar(L * all * low); e.hip.y -= 0.47 * L * down * low;
  e.hipQ.copy(Q().slerp(angle('hipQ', LAG.hips, all * (fours ? 0.6 : 1)), low));
  e.chestQ.copy(angle('chest', LAG.chest, all * (fours ? 0.55 : 1))); e.headQ.copy(angle('head', LAG.head, all));
  const made = add(under, e);
  if (b.wheels) return made;
  made.hand = [{ p: made.hand[0].p.clone(), q: made.hand[0].q.clone() }, { p: made.hand[1].p.clone(), q: made.hand[1].q.clone() }];
  const none = () => ({ p: V(), belt: 0, to: 0, out: 0, free: 0 }), loose = [{ ...none(), ...made.loose?.[0] }, { ...none(), ...made.loose?.[1] }] as NonNullable<Pose['loose']>;
  // From the skeleton's space into the chest's frame, where the hands' handles are.
  const pelvis = R(J.Hips), chestQ = made.hipQ.clone().multiply(made.chestQ), back = chestQ.clone().invert(), chestAt = build.chest.clone().sub(pelvis).applyQuaternion(made.hipQ).add(pelvis).add(made.hip);
  const put = (side: Side, reach: THREE.Vector3 | null, k: Three): THREE.Vector3 => {
    const shoulder = R(side === 0 ? J.ShoulderL : J.ShoulderR).sub(build.chest).applyQuaternion(chestQ).add(chestAt), hand = R(side === 0 ? J.HandL : J.HandR);
    const to = reach ?? shoulder.clone().add(V(k[0] * out(side), k[1], k[2]).multiplyScalar(build.arm[side]));
    // A beast's foreleg reaches low and nearly straight, never into the ground: folded up like an arm, its elbow would stand over its back.
    if (fours && !wild) { const d = to.clone().sub(shoulder), far = build.arm[side] * 0.9; d.y = Math.min(d.y, -0.62 * far); d.z = Math.max(d.z, paws ? 0 : 0.1 * far); to.copy(shoulder).add(d.setLength(far)); to.y = Math.max(to.y, hand.y); }
    return fours ? to.sub(hand) : to.sub(chestAt).applyQuaternion(back).add(build.chest).sub(hand);
  };
  if (paws) { const other = at(score, 'paw', clamp01(t + LAG.free)); if (other.w > 0) made.hand[lead].p.lerp(put(lead, null, other.v), other.w); }
  const main = at(score, 'main', clamp01(t + LAG.main)), dir = at(score, 'dir', clamp01(t + LAG.main)), free = at(score, 'free', clamp01(t + LAG.free)), touch = thing ? amount(score, 'touch', clamp01(t + LAG.free)) : 0;
  if (main.w > 0 && !(b.guard && lead === 0) && !fours && !(b.shot === 'hip' && off !== null)) {
    made.hand[lead].p.lerp(put(lead, null, main.v), main.w);
    const axis = build.axis[lead];
    if (dir.w > 0 && axis && !b.asIs && !b.bare) made.hand[lead].q.slerp(back.clone().multiply(arc(axis.dir, V(dir.v[0] * out(lead), dir.v[1], dir.v[2]))), dir.w);
  }
  // (A gun carried at the hip hangs there while the other hand works, its muzzle kept just off the ground however it stoops.)
  if (b.shot === 'hip' && off !== null && build.axis[lead]) made.hand[lead].q.slerp(back.clone().multiply(arc(build.axis[lead]!.dir, V(0.1 * out(lead), -0.28, 0.95))), 0.75 * Math.max(main.w, touch, free.w * 0.6));
  if (off !== null && Math.max(free.w, touch) > 0) {
    const h = made.hand[off], w = Math.max(free.w, touch);
    const to = put(off, null, free.w > 0 ? free.v : ZERO);
    if (touch > 0) to.lerp(put(off, thing!.clone(), ZERO), free.w > 0 ? touch : 1);
    // What that hand holds itself is turned down and out of the way of the one it touches.
    const axis = build.axis[off];
    if (touch > 0 && axis && !b.two && !b.asIs && !b.bare && !fours) h.q.slerp(back.clone().multiply(arc(axis.dir, V(0.45 * out(off), -1, -0.35))), touch);
    h.p.lerp(to, w); loose[off].free = w; loose[off].out = Math.max(loose[off].out, amount(score, 'wide', t));
  }
  made.loose = loose;
  if (b.guard) uprightShield(made);
  return made;
}

/** Where the feet go as it kneels: the front one out ahead, the other back on its toes (shares of the leg; heel in degrees). */
export function knelt(k: number, leads: boolean): { z: number; lift: number; heel: number } {
  const p = leads ? clamp01(k * 1.7) : clamp01((k - 0.3) * 1.5), w = smooth(p);
  return { z: (leads ? 0.2 : -0.24) * w, lift: Math.sin(Math.PI * p) * 0.45, heel: leads ? 0 : 38 * w };
}

/** A tremble (a hand that works, a body in pain): small, and never the same twice. */
export function tremble(p: Pose, build: Build, t: number, by: number, hand = 0): Pose {
  if (by <= 0 && hand <= 0) return p;
  const e = rest(), off = freeSide(build.b), n = (a: number) => Math.sin(t * a) * 0.6 + Math.sin(t * a * 1.63 + 1) * 0.4;
  e.chestQ.copy(turn(1.6 * by * n(23), 1.2 * by * n(17))); e.headQ.copy(turn(2.4 * by * n(27), 3 * by * n(15), 2 * by * n(19)));
  if (off !== null) e.hand[off].p.set(n(13) * 0.06, n(17) * 0.05, n(11) * 0.05).multiplyScalar(build.arm[off] * hand);
  return { ...add(p, e), loose: p.loose };
}
