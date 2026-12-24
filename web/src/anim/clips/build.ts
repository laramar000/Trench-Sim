import * as THREE from 'three';
import { J } from '../../rig';
import { Q, V, turn } from '../maths';
import { out, across, rest, type Clip, type Pose, type Side } from '../pose';
import type { Carriage, Style } from '../profile';
import type { Axis } from '../skin';

// What every clip is made with. The poses of each motion are made for one figure from its measures and its carriage: no motion
// is written for a unit. A clip is worked out once per figure file and kept (body.ts). Walks are in walk.ts, shots and throws in
// shoot.ts, blows in strike.ts, spells in cast.ts.

/** A figure as a motion sees it: its joints at rest, its measures and how it carries itself. */
export interface Build {
  R: (joint: number) => THREE.Vector3; chest: THREE.Vector3; arm: [number, number]; leg: number; axis: (Axis | null)[]; b: Carriage; style: Style;
}
/** A motion on the clock: it begins at t0, fires or lands at hit and is back at rest by t1. */
export interface Timed { t0: number; hit: number; t1: number }

export const strikeSide = (b: Carriage): Side => b.strike ?? 1;
export const aimSide = (b: Carriage): Side => b.aim ?? 1;
export const lobSide = (b: Carriage): Side => b.lob ?? across(aimSide(b));
/** Whether it holds a gun: only then does a shot kick, throw out a case or leave from the weapon's tip. */
export const hasGun = (b: Carriage): boolean => b.shot === 'shoulder' || b.shot === 'hip' || b.shot === 'arm';

/** One moment of a clip: how the trunk is turned, where the leading hand reaches and where what it holds points. */
export interface Key { chest: THREE.Quaternion; hipQ: THREE.Quaternion; hip: THREE.Vector3; reach: THREE.Vector3; dir: THREE.Vector3 | null; at: number }

/** A key written out. */
export const key = (chest: THREE.Quaternion, hipQ: THREE.Quaternion, hip: THREE.Vector3, reach: THREE.Vector3, dir: THREE.Vector3 | null, at: number): Key => ({ chest, hipQ, hip, reach, dir, at });

/** Keys to poses: the leading hand reaches a point given from its shoulder (outward, up, forward, in arm's lengths), and
 *  what it holds is swung from one key's direction to the next. */
export function keys(build: Build, poses: Key[], side: Side, free = false): Clip {
  const { R, chest } = build, o = out(side), shoulder = R(side === 0 ? J.ShoulderL : J.ShoulderR), hand = R(side === 0 ? J.HandL : J.HandR), pelvis = R(J.Hips);
  let now = build.axis[side]?.dir.clone() ?? null;
  const held = Q();
  return poses.map((k) => {
    const p = rest();
    p.hip.copy(k.hip); p.hipQ.copy(k.hipQ); p.chestQ.copy(k.chest);
    const chestQ = k.hipQ.clone().multiply(k.chest), back = chestQ.clone().invert();
    const chestAt = pelvis.clone().add(k.hip).add(chest.clone().sub(pelvis).applyQuaternion(k.hipQ));
    const from = shoulder.clone().sub(chest).applyQuaternion(chestQ).add(chestAt);
    const to = from.add(V(k.reach.x * o, k.reach.y, k.reach.z).multiplyScalar(build.arm[side]));
    if (build.b.gait === 'fours') p.hand[side].p.copy(to.sub(hand));
    else p.hand[side].p.copy(to.sub(chestAt).applyQuaternion(back).add(chest).sub(hand));
    if (k.dir && now && !free) {
      const dir = V(k.dir.x * o, k.dir.y, k.dir.z).normalize();
      held.premultiply(Q().setFromUnitVectors(now, dir));
      now = dir;
      p.hand[side].q.copy(back.clone().multiply(held));
    }
    return { at: k.at, pose: p };
  });
}

/** A shield or board in the left hand held out clear of what the right one does. */
export function shielded(pose: Pose, tip = -10): void { pose.hand[0].p.set(0, 0.05, 0.1); pose.hand[0].q.copy(turn(tip)); }
