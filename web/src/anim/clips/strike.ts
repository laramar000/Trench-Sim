import * as THREE from 'three';
import { RAD, V, clamp01, smooth, turn } from '../maths';
import { mix, out, play, type Clip, type Pose, type Side } from '../pose';
import { keys, shielded, strikeSide, type Build, type Key, type Timed } from './build';

// Blows.

// A blow or a throw. The clip's clock: 0 the wind-up reached, 1 the blow landing, 2 the follow-through; faded in from what
// went before and out again.
export function swing(under: Pose, clip: Clip, a: Timed, t: number, low: number): Pose {
  const lead = a.hit - a.t0, wound = a.t0 + lead * 0.55, tail = a.t1 - a.hit;
  const c = t < wound ? 0 : t < a.hit ? Math.pow((t - wound) / (a.hit - wound), 1.6) : 1 + Math.sin(clamp01((t - a.hit) / (tail * 0.35)) * Math.PI / 2);
  const w = smooth((t - a.t0) / Math.max(lead * 0.55, 1e-6)) * (1 - smooth((t - a.hit - tail * 0.35) / (tail * 0.65)));
  return mix(under, play(clip, c), w, w * low);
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
  if (b.guard) for (const m of made) shielded(m.pose, -12);
  // The eyes stay on the one struck.
  for (const m of made) { const e = new THREE.Euler().setFromQuaternion(m.pose.hipQ.clone().multiply(m.pose.chestQ), 'YXZ'); m.pose.headQ.copy(turn(-e.x / RAD * 0.5, -e.y / RAD * 0.75)); }
  return made;
}
