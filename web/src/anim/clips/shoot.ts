import type * as THREE from 'three';
import { V, clamp01, smooth, turn } from '../maths';
import { mix, out, type Clip, type Pose } from '../pose';
import { cast } from './cast';
import { aimSide, key, keys, lobSide, type Build, type Key, type Timed } from './build';

// Shots and throws.

// A gun: up to the aim, a sharp kick at the shot that settles, and down again. No gun: wound up, flung forward as the shot
// leaves, held a moment and down again.
export function shoot(under: Pose, clip: Clip, gun: boolean, a: Timed, t: number, low: number): Pose {
  const lead = a.hit - a.t0, up = smooth((t - a.t0) / Math.max(lead * (gun ? 0.85 : 0.6), 1e-6));
  const after = t - a.hit, tail = a.t1 - a.hit;
  const second = !gun ? smooth((after + lead * 0.35) / (lead * 0.35 + tail * 0.08))
    : after < 0 ? 0 : after < tail * 0.06 ? after / (tail * 0.06) : Math.pow(clamp01(1 - (after - tail * 0.06) / (tail * 0.4)), 2);
  const w = up * (1 - smooth((after - tail * 0.45) / (tail * 0.55)));
  return mix(under, mix(clip[0].pose, clip[1].pose, second), w, w * low);
}

/** Aiming (0) and the kick or the cast (1). */
export function aimed(build: Build): Clip {
  const { b } = build, side = aimSide(b), o = out(side), arm = build.arm[side], shot = b.shot ?? 'cast', axis = build.axis[side];
  if (shot === 'none' || shot === 'cast') return cast(build);
  const fwd = V(0, 0.02, 1), climb = V(0, 0.17, 1);
  if (shot === 'shoulder') {
    // The butt to the shoulder: the shoulder turned back, the off hand out along the barrel, the cheek to the stock.
    const z = Math.min(0.72, Math.max(0.42, (0.03 - (axis?.back ?? -0.15)) / arm));
    const hold = V(-0.24, -0.02, z);
    const poses = [key(turn(4, o * 24), turn(2, o * 8), V(0, -0.015, 0.012), hold, fwd, 0), key(turn(-3, o * 29), turn(0, o * 8), V(0, -0.01, -0.012), V(hold.x, hold.y + 0.05, z - 0.13), climb, 1)];
    const made = keys(build, poses, side);
    for (const m of made) m.pose.headQ.copy(turn(3, -o * 22, o * 7));
    return made;
  }
  if (shot === 'hip') {
    const hold = V(-0.1, -0.52, 0.42);
    const made = keys(build, [key(turn(6, o * 16), turn(3, o * 6), V(0, -0.025, 0.015), hold, fwd, 0), key(turn(-5, o * 20), turn(-1, o * 6), V(0, -0.015, -0.02), V(-0.1, -0.46, 0.26), V(0, 0.13, 1), 1)], side);
    for (const m of made) m.pose.headQ.copy(turn(0, -o * 16));
    return made;
  }
  // One arm out straight: a pistol levelled.
  const made = keys(build, [key(turn(4, -o * 10), turn(1, -o * 4), V(0, -0.01, 0.02), V(-0.16, 0.0, 0.93), fwd, 0), key(turn(-4, -o * 2), turn(0, -o * 3), V(0, 0, -0.012), V(-0.12, 0.16, 0.78), V(0, 0.36, 1), 1)], side);
  for (const m of made) m.pose.headQ.copy(turn(0, o * 10));
  return made;
}

// A grenade: the off hand draws back over the shoulder and throws; a weapon stays in the other.
export function lob(build: Build): Clip {
  const side = lobSide(build.b), o = out(side);
  const k = (at: number, pitch: number, yaw: number, z: number, reach: THREE.Vector3): Key => ({ at, chest: turn(pitch, o * yaw), hipQ: turn(0, o * yaw * 0.3), hip: V(0, -0.01, z), reach, dir: null });
  return keys(build, [k(0, -12, 30, -0.04, V(0.3, 0.45, -0.25)), k(0.6, 0, 5, 0.02, V(0.05, 0.75, 0.3)), k(1, 12, -16, 0.05, V(-0.1, 0.45, 0.75)), k(2, 20, -28, 0.055, V(-0.4, -0.35, 0.7))], side, true);
}
