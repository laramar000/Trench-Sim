import * as THREE from 'three';
import { J } from '../rig';
import { Q, RAD, V, clamp01, smooth, turn } from './maths';
import { mix, out, across, play, rest, type Clip, type Pose, type Side } from './pose';
import type { Carriage, Style } from './profile';
import type { Axis } from './skin';

// The poses of each motion, made for one figure from its measures and its carriage: no motion is written for a unit. A clip is
// worked out once per figure file and kept (body.ts).

/** A figure as a motion sees it: its joints at rest, its measures and how it carries itself. */
export interface Build {
  R: (joint: number) => THREE.Vector3; chest: THREE.Vector3; arm: [number, number]; leg: number; axis: (Axis | null)[]; b: Carriage; style: Style;
}
/** A walk under way: phase in steps (half cycles) times pi, a left step ending on every even one; weight fading it in and
 *  out, run 0 (walk) to 1 (charge), and how much of the time both feet are off the ground (0..1). */
export interface Walk { phase: number; weight: number; run: number; flight: number }
/** A motion on the clock: it begins at t0, fires or lands at hit and is back at rest by t1. */
export interface Timed { t0: number; hit: number; t1: number }

export const strikeSide = (b: Carriage): Side => b.strike ?? 1;
export const aimSide = (b: Carriage): Side => b.aim ?? 1;
export const lobSide = (b: Carriage): Side => b.lob ?? across(aimSide(b));
/** Whether it holds a gun: only then does a shot kick, throw out a case or leave from the weapon's tip. */
export const hasGun = (b: Carriage): boolean => b.shot === 'shoulder' || b.shot === 'hip' || b.shot === 'arm';

interface Key { chest: THREE.Quaternion; hipQ: THREE.Quaternion; hip: THREE.Vector3; reach: THREE.Vector3; dir: THREE.Vector3 | null; at: number }

// Breathing: the chest swells and settles a little, the head keeps level.
export function breathe({ b, style }: Build, phase: number): Pose {
  const p = rest();
  if (phase === 0) return p;
  const s = Math.sin(phase) * style.breath, float = b.gait === 'float';
  p.chestQ.copy(turn(-1.3 * s, 0.8 * Math.sin(phase * 0.5)));
  p.headQ.copy(turn(1.1 * s, 0.9 * Math.sin(phase * 0.37)));
  p.hip.y = float ? 0.012 * s : 0.004 * s;
  return p;
}

// The stride of the body: the hips rise and fall with the steps and turn with the leading leg, the shoulders turn against
// them, free arms swing. (The feet themselves are set down in the world: gait.ts.)
export function stride(build: Build, { phase, run, flight }: Walk): Pose {
  const { R, axis, arm, style, b } = build, p = rest(), k = b.stride ?? 1, s = Math.sin(phase), c = Math.cos(phase);
  if (b.gait === 'float') {
    p.hipQ.copy(turn(7 + 5 * run, 0, 2.5 * s)); p.chestQ.copy(turn(4, 5 * s)); p.headQ.copy(turn(-8, -4 * s));
    p.hip.y = 0.02 * Math.sin(phase * 2);
    return p;
  }
  const L = build.leg, fours = b.gait === 'fours';
  const hipY = (R(J.HipL).y + R(J.HipR).y) / 2;
  const rise = fours ? 0 : Math.min(0.26, Math.max(-0.05, (0.92 - 0.04 * run) * L - hipY));   // a kneeling or crouching figure gets up to run
  // Walking it is highest over the foot that is down; running it is lowest there and highest in the air.
  p.hip.set(0, rise + L * k * Math.cos(phase * 2) * (-0.018 + (0.04 + 0.1 * flight) * Math.min(1, flight * 3)), 0);
  p.hipQ.copy(turn(fours ? 3 * Math.sin(phase * 2) : 5 + 3 * run, fours ? 0 : -7 * k * c, 2.5 * k * s));
  p.chestQ.copy(turn(fours ? -5 * Math.sin(phase * 2) : 6 + 4 * run + style.lean, fours ? 0 : 15 * k * c * style.sway, -3.5 * k * s));
  p.headQ.copy(turn(fours ? 0 : -8 - 5 * run, fours ? 0 : -8 * k * c, 1 * k * s));
  if (fours) return p;
  for (const i of [0, 1] as Side[]) {
    const fore = i === 0 ? -c : c;   // the arm swings against its own leg
    if (b.two) {
      p.hand[i].q.copy(turn(4 * Math.sin(phase * 2), 0)); p.hand[i].p.set(0, 0.012 * Math.sin(phase * 2 + 1), 0);
    } else {
      const swing = arm[i] * (axis[i] ? 0.1 : 0.3) * k * fore;
      p.hand[i].p.set(0, Math.abs(swing) * 0.35, swing);
      if (b.guard && i === 0) { p.hand[0].p.set(0, 0.05, 0.1); p.hand[0].q.copy(turn(-10)); continue; }
      p.hand[i].q.copy(turn(-14 * k * fore * (axis[i] ? 0.5 : 1), 0));
    }
  }
  return p;
}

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

// A blow or a throw. The clip's clock: 0 the wind-up reached, 1 the blow landing, 2 the follow-through; faded in from what
// went before and out again.
export function swing(under: Pose, clip: Clip, a: Timed, t: number, low: number): Pose {
  const lead = a.hit - a.t0, wound = a.t0 + lead * 0.55, tail = a.t1 - a.hit;
  const c = t < wound ? 0 : t < a.hit ? Math.pow((t - wound) / (a.hit - wound), 1.6) : 1 + Math.sin(clamp01((t - a.hit) / (tail * 0.35)) * Math.PI / 2);
  const w = smooth((t - a.t0) / Math.max(lead * 0.55, 1e-6)) * (1 - smooth((t - a.hit - tail * 0.35) / (tail * 0.65)));
  return mix(under, play(clip, c), w, w * low);
}

/** Aiming (0) and the kick or the cast (1). */
export function aimed(build: Build): Clip {
  const { b } = build, side = aimSide(b), o = out(side), arm = build.arm[side], shot = b.shot ?? 'cast', axis = build.axis[side];
  const key = (chest: THREE.Quaternion, hipQ: THREE.Quaternion, hip: THREE.Vector3, reach: THREE.Vector3, dir: THREE.Vector3 | null, at: number): Key => ({ chest, hipQ, hip, reach, dir, at });
  if (shot === 'none') {
    // Drawn back, then heaved forward.
    const a = rest(), k = rest();
    a.chestQ.copy(turn(-6)); a.hip.z = -0.02; k.chestQ.copy(turn(12)); k.hip.z = 0.035;
    return [{ at: 0, pose: a }, { at: 1, pose: k }];
  }
  if (shot === 'cast') {
    const way = (x: number, y: number, z: number) => (b.asIs ? null : V(x, y, z));
    const made = keys(build, [
      key(turn(-7, o * 20), turn(-2, o * 7), V(0, -0.01, -0.025), b.two ? V(-0.22, -0.05, 0.35) : V(0.25, 0.4, 0.05), way(0.1, 1, -0.35), 0),
      key(turn(10, -o * 10), turn(3, -o * 4), V(0, -0.025, 0.05), b.two ? V(-0.15, 0.4, 0.55) : V(-0.1, 0.25, 0.82), way(0, 0.85, 0.5), 1),
    ], side);
    for (const m of made) {
      m.pose.headQ.copy(turn(-2, -o * 6));
      if (b.guard) { m.pose.hand[0].p.set(0, 0.05, 0.1); m.pose.hand[0].q.copy(turn(-10)); }
    }
    return made;
  }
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

/** A blow: wound up (0), landing (1), followed through (2). */
export function blow(build: Build): Clip {
  const { b } = build, side = strikeSide(b), o = out(side), n = b.swing ?? 1, two = b.two ? 1 : 0, y = (d: number) => o * d * n;
  const k = (at: number, chest: [number, number], hip: [number, number], shift: [number, number], reach: [number, number, number], dir: [number, number, number] | null): Key =>
    ({ at, chest: turn(chest[0] * n, y(chest[1])), hipQ: turn(hip[0] * n, y(hip[1])), hip: V(0, shift[0], shift[1] * n), reach: V(...reach), dir: dir ? V(...dir) : null });
  if (b.gait === 'fours') {
    // Rears up on its hind legs and comes down with the leading claw.
    const made = keys(build, [k(0, [-20, 18], [-14, 6], [0.05, -0.05], [0.25, 0.1, 0.55], null), k(1, [10, -14], [2, -6], [-0.02, 0.1], [-0.15, -0.35, 0.85], null), k(2, [14, -20], [4, -8], [-0.03, 0.1], [-0.35, -0.75, 0.55], null)], side);
    const other = (side === 0 ? 1 : 0) as Side;
    made[0].pose.hand[other].p.set(0, 0.2, 0.05); made[1].pose.hand[other].p.set(0, 0.04, 0.08);
    return made;
  }
  let made: Clip;
  if ((b.blow ?? 'chop') === 'stab') {
    made = keys(build, two
      ? b.low ? [k(0, [2, 26], [-2, 9], [-0.02, -0.045], [0.02, -0.4, 0.15], [-0.05, -0.1, 1]), k(1, [18, -6], [8, -6], [-0.06, 0.085], [-0.25, -0.5, 0.72], [0, -0.42, 1]), k(2, [15, -2], [7, -4], [-0.05, 0.07], [-0.2, -0.5, 0.6], [0, -0.35, 1])]
      : [k(0, [2, 30], [-2, 10], [-0.01, -0.045], [0.02, -0.42, 0.12], [-0.05, 0.12, 1]), k(1, [16, -6], [7, -6], [-0.045, 0.085], [-0.3, -0.22, 0.78], [0, 0.02, 1]), k(2, [13, -2], [6, -4], [-0.04, 0.07], [-0.24, -0.28, 0.6], [0, 0.08, 1])]
      : [k(0, [-4, 30], [-2, 10], [0, -0.04], [0.15, -0.25, 0.1], [0, 0.05, 1]), k(1, [16, -22], [7, -8], [-0.04, 0.085], [-0.25, -0.05, 0.93], [0, -0.03, 1]), k(2, [12, -16], [6, -6], [-0.035, 0.07], [-0.25, -0.15, 0.75], [0, 0.03, 1])], side);
  } else if (b.blow === 'claw') {
    made = keys(build, [k(0, [-10, 32], [-3, 10], [0, -0.035], [0.45, 0.4, 0.15], null), k(1, [17, -16], [7, -7], [-0.04, 0.075], [-0.25, 0.02, 0.88], null), k(2, [24, -38], [9, -12], [-0.05, 0.075], [-0.7, -0.4, 0.5], null)], side);
  } else if (b.blow === 'slash') {
    // Drawn back beside the shoulder and cut across to the other side.
    made = keys(build, [k(0, [-6, 36], [-3, 12], [0, -0.04], [0.5, 0.4, 0.1], [0.75, 0.75, -0.4]), k(0.6, [6, 14], [3, 4], [-0.02, 0.03], [0.3, 0.3, 0.65], [0.95, 0.35, 0.4]),
      k(1, [16, -10], [7, -5], [-0.045, 0.085], [-0.15, 0.05, 0.92], [0.2, 0.05, 1]), k(2, [18, -36], [8, -12], [-0.05, 0.08], [-0.75, -0.25, 0.5], [-1, -0.35, 0.35])], side);
  } else if (b.blow === 'lash') {
    // Whipped round from behind the shoulder; the chain comes after (Dangle).
    made = keys(build, [k(0, [-10, 34], [-4, 11], [0.005, -0.04], [0.35, 0.6, -0.1], [0.3, 0.9, -0.5]), k(0.55, [2, 16], [1, 5], [-0.01, 0.02], [0.55, 0.55, 0.4], [0.7, 0.7, 0.2]),
      k(1, [16, -12], [7, -6], [-0.04, 0.08], [-0.05, 0.12, 0.92], [0.25, 0.25, 1]), k(2, [22, -36], [9, -12], [-0.05, 0.08], [-0.7, -0.25, 0.5], [-0.8, -0.35, 0.5])], side);
  } else if (b.blow === 'heave') {
    // The haft stays out beside the helm: back over the shoulder, up on that side and down before the feet.
    made = keys(build, [k(0, [-8, 26], [-4, 9], [-0.01, -0.04], [0.3, 0.05, 0.45], [0.75, 0.75, -0.2]), k(0.55, [2, 14], [1, 4], [-0.01, 0.02], [0.3, 0.25, 0.7], [0.45, 0.95, 0.3]),
      k(1, [16, -4], [7, -3], [-0.045, 0.08], [-0.02, -0.15, 0.93], [0.02, -0.12, 1]), k(2, [24, -14], [10, -6], [-0.055, 0.08], [-0.15, -0.55, 0.7], [-0.15, -0.6, 0.8])], side);
  } else {
    made = keys(build, [
      k(0, [-12, 28], [-4, 9], [0.005, -0.04], [two ? -0.18 : 0.12, 0.5, 0.18], [0.25, 0.85, -0.5]),
      k(0.55, [2, 6], [1, 2], [-0.01, 0.02], [two ? -0.25 : -0.05, 0.48, 0.55], [0.05, 0.95, 0.35]),
      k(1, [18, -14], [7, -6], [-0.045, 0.08], [-0.3, -0.05, 0.82], [-0.1, 0.0, 1]),
      k(2, [27, -30], [10, -10], [-0.055, 0.08], [-0.5, -0.5, 0.55], [-0.4, -0.55, 0.75]),
    ], side);
  }
  if (b.guard) for (const m of made) { m.pose.hand[0].p.set(0, 0.05, 0.1); m.pose.hand[0].q.copy(turn(-12)); }
  // The eyes stay on the one struck.
  for (const m of made) { const e = new THREE.Euler().setFromQuaternion(m.pose.hipQ.clone().multiply(m.pose.chestQ), 'YXZ'); m.pose.headQ.copy(turn(-e.x / RAD * 0.5, -e.y / RAD * 0.75)); }
  return made;
}

// A grenade: the off hand draws back over the shoulder and throws; a weapon stays in the other.
export function lob(build: Build): Clip {
  const side = lobSide(build.b), o = out(side);
  const k = (at: number, pitch: number, yaw: number, z: number, reach: THREE.Vector3): Key => ({ at, chest: turn(pitch, o * yaw), hipQ: turn(0, o * yaw * 0.3), hip: V(0, -0.01, z), reach, dir: null });
  return keys(build, [k(0, -12, 30, -0.04, V(0.3, 0.45, -0.25)), k(0.6, 0, 5, 0.02, V(0.05, 0.75, 0.3)), k(1, 12, -16, 0.05, V(-0.1, 0.45, 0.75)), k(2, 20, -28, 0.055, V(-0.4, -0.35, 0.7))], side, true);
}

/** Keys to poses: the leading hand reaches a point given from its shoulder (outward, up, forward, in arm's lengths), and
 *  what it holds is swung from one key's direction to the next. */
function keys(build: Build, poses: Key[], side: Side, free = false): Clip {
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
