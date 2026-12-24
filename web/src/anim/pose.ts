import * as THREE from 'three';
import { Q, V } from './maths';

// A pose is a small set of handles, all as differences from the figure's own rest: hips, chest, head and the two hands (with
// what they hold, in the chest's frame). body.ts turns it into bones, so one motion fits every rig and build. The feet are
// not here: they are set down in the world (gait.ts).
export type Side = 0 | 1;   // 0 the figure's left hand, 1 its right
/** Which way is outward for a side (the figure faces +z, so its left is +x). */
export const out = (side: Side) => (side === 0 ? 1 : -1);
export const across = (side: Side): Side => (side === 0 ? 1 : 0);

export interface Hold { p: THREE.Vector3; q: THREE.Quaternion }
/** A hand off its hold while the weapon stays where it is: moved by p (skeleton space), a share of the way to the pouch at its own
 *  hip, and a share of the way to the other hand; and how far its elbow is held out and down from the body (0: as sculpted). free:
 *  how far the off hand has let go of a weapon held in both and goes by its own handle. */
export interface Loose { p: THREE.Vector3; belt: number; to: number; out: number; free?: number }
export interface Pose { hip: THREE.Vector3; hipQ: THREE.Quaternion; chestQ: THREE.Quaternion; headQ: THREE.Quaternion; hand: [Hold, Hold]; loose?: [Loose, Loose] }

export const rest = (): Pose => ({ hip: V(), hipQ: Q(), chestQ: Q(), headQ: Q(), hand: [{ p: V(), q: Q() }, { p: V(), q: Q() }] });

/** One pose passing into another. `low`: the share for the hips where that differs (an aim laid over legs that still walk). */
export function mix(a: Pose, b: Pose, w: number, low = w): Pose {
  if (w <= 0 && low <= 0) return a;
  if (w >= 1 && low >= 1) return b;
  const hold = (i: Side): Hold => ({ p: a.hand[i].p.clone().lerp(b.hand[i].p, w), q: a.hand[i].q.clone().slerp(b.hand[i].q, w) });
  return {
    hip: a.hip.clone().lerp(b.hip, low), hipQ: a.hipQ.clone().slerp(b.hipQ, low), chestQ: a.chestQ.clone().slerp(b.chestQ, w), headQ: a.headQ.clone().slerp(b.headQ, w),
    hand: [hold(0), hold(1)], ...((a.loose || b.loose) && { loose: [loosed(a, b, 0, w), loosed(a, b, 1, w)] as [Loose, Loose] }),
  };
}
const held: Loose = { p: V(), belt: 0, to: 0, out: 0 };
const loosed = (a: Pose, b: Pose, i: Side, w: number): Loose => { const x = a.loose?.[i] ?? held, y = b.loose?.[i] ?? held; return { p: x.p.clone().lerp(y.p, w), belt: x.belt + (y.belt - x.belt) * w, to: x.to + (y.to - x.to) * w, out: x.out + (y.out - x.out) * w, free: (x.free ?? 0) + ((y.free ?? 0) - (x.free ?? 0)) * w }; };

/** A pose with another's differences laid on top (small ones: a breath, a jolt). */
export function add(a: Pose, b: Pose): Pose {
  const hold = (i: Side): Hold => ({ p: a.hand[i].p.clone().add(b.hand[i].p), q: a.hand[i].q.clone().multiply(b.hand[i].q) });
  return { hip: a.hip.clone().add(b.hip), hipQ: a.hipQ.clone().multiply(b.hipQ), chestQ: a.chestQ.clone().multiply(b.chestQ), headQ: a.headQ.clone().multiply(b.headQ), hand: [hold(0), hold(1)], loose: a.loose };
}

/** A shield is kept on edge before the body however that bends, so it never lies across the legs. */
export function uprightShield(p: Pose): void {
  const trunk = p.hipQ.clone().multiply(p.chestQ), e = new THREE.Euler().setFromQuaternion(trunk, 'YXZ'), fold = Math.max(0, e.x);
  p.hand = [{ p: p.hand[0].p.clone(), q: p.hand[0].q.clone() }, p.hand[1]];   // (a clip's own keys are never changed)
  p.hand[0].q.slerp(trunk.clone().invert().multiply(Q().setFromAxisAngle(V(0, 1, 0), e.y)).multiply(p.hand[0].q), 0.85);
  p.hand[0].p.y += 0.12 * Math.sin(fold); p.hand[0].p.z += 0.16 * Math.sin(fold);
}

/** Keyed poses. */
export type Clip = { at: number; pose: Pose }[];
export function play(clip: Clip, at: number): Pose {
  for (let i = 1; i < clip.length; i++) if (at < clip[i].at) return mix(clip[i - 1].pose, clip[i].pose, (at - clip[i - 1].at) / (clip[i].at - clip[i - 1].at));
  return clip[clip.length - 1].pose;
}
