import type * as THREE from 'three';
import { V, turn } from '../maths';
import { across, out, rest, type Clip, type Pose, type Side } from '../pose';
import type { Carriage } from '../profile';
import { keys, strikeSide, type Build, type Key } from './build';

// How a blow that fails is met, always in place: on the shield, by the weapon, by swaying from it, or by hull and plate.
export type Ward = 'block' | 'parry' | 'sway' | 'stand';
export function wardOf(b: Carriage): Ward {
  if (b.wheels || (b.stout && b.shot === 'hip')) return 'stand';   // (a great gun is no thing to parry with: the plate takes it)
  if (b.guard && !b.perch) return 'block';
  if (b.gait || b.bare || b.shot === 'arm' || (b.stride ?? 1) <= 0.5) return 'sway';
  return 'parry';
}

/** Met: ready as it comes (0), jarred by it (1), and giving way before the guard is taken up again (2). */
export function ward(build: Build): Clip {
  const { b, leg: L } = build, how = wardOf(b), side = strikeSide(b), o = out(side);
  const pose = (at: number, hip: [number, number, number], hipQ: THREE.Quaternion, chestQ: THREE.Quaternion, headQ: THREE.Quaternion, hands?: (p: Pose) => void) => {
    const p = rest(); p.hip.set(hip[0] * L, hip[1] * L, hip[2] * L); p.hipQ.copy(hipQ); p.chestQ.copy(chestQ); p.headQ.copy(headQ); hands?.(p);
    return { at, pose: p };
  };
  // Plate: the shoulder on the far side of the gun is turned into the blow, which rocks it back on its heels.
  if (how === 'stand' && !b.wheels) return [pose(0, [0, -0.1, 0.07], turn(5, o * 14), turn(9, o * 24), turn(2, o * -26)), pose(1, [0, -0.15, -0.09], turn(-4, o * 9), turn(-6, o * 13, o * 3), turn(10, o * -16)), pose(2, [0, -0.06, 0.04], turn(3, o * 4), turn(5, o * 5), turn(-3, o * -8))];
  if (how === 'stand') return [pose(0, [0, 0, 0.01], turn(1), turn(1), turn(0)), pose(1, [0, 0, -0.05], turn(-3.4, 0, 1.4), turn(-2, 1.5), turn(-2)), pose(2, [0, 0, 0.015], turn(0.7), turn(0.5), turn(0))];
  if (how === 'block') {
    // Down behind it, that shoulder and foot into it; the blow drives it back on to the chest.
    const arm = build.arm[0], shield = (up: number, fwd: number, tip: number, yaw: number, back: number) => (p: Pose) => {
      p.hand[0].p.set(-0.12 * arm, up * arm, fwd * arm); p.hand[0].q.copy(turn(tip, yaw));
      p.hand[1].p.set(-0.05 * arm, -0.12 * arm, back * arm); p.hand[1].q.copy(turn(-8));
    };
    return [pose(0, [0, -0.15, 0.09], turn(7, -14), turn(9, -16), turn(-5, 24), shield(0.34, 0.42, -14, 16, -0.2)),
      pose(1, [0, -0.21, -0.12], turn(-3, -8), turn(-7, -4), turn(13, 12), shield(0.26, 0.12, 9, 4, -0.1)),
      pose(2, [0, -0.13, 0.03], turn(4, -10), turn(6, -10), turn(-2, 16), shield(0.18, 0.3, -6, 8, -0.1))];
  }
  if (how === 'parry') {
    // The weapon is swept up across the line, takes the blow and carries it out to the side.
    const two = b.two, k = (at: number, chest: [number, number], hip: [number, number], shift: [number, number], reach: [number, number, number], dir: [number, number, number]): Key =>
      ({ at, chest: turn(chest[0], o * chest[1]), hipQ: turn(hip[0], o * hip[1]), hip: V(0, shift[0] * L, shift[1] * L), reach: V(...reach), dir: dir && !b.asIs ? V(...dir) : null });
    const made = keys(build, [k(0, [5, -16], [5, -9], [-0.15, 0.04], two ? [-0.24, -0.25, 0.66] : [-0.42, -0.05, 0.78], [-0.62, 0.78, 0.25]), k(1, [-10, 12], [-3, 5], [-0.21, -0.12], two ? [0.0, -0.18, 0.48] : [0.05, 0.1, 0.62], [-0.4, 0.88, -0.15]),
      k(2, [5, 30], [3, 13], [-0.14, -0.02], two ? [0.24, -0.26, 0.5] : [0.55, 0.02, 0.62], [0.35, 0.85, 0.4])], side);
    made[0].pose.headQ.copy(turn(-3, o * 10)); made[1].pose.headQ.copy(turn(7, o * -8, o * 5)); made[2].pose.headQ.copy(turn(-2, o * -24));
    return made;
  }
  // Swayed from: the head leaves the line first, the trunk goes after it, the hips stay over the feet.
  const s = o;
  if (b.gait === 'fours') return [pose(0, [0.1 * s, -0.12, -0.14], turn(-5, 8 * s, 5 * s), turn(-9, 16 * s), turn(8, 14 * s)), pose(1, [0.14 * s, -0.17, -0.2], turn(-7, 10 * s, 7 * s), turn(-13, 22 * s), turn(16, 16 * s)), pose(2, [0.02, -0.06, 0.03], turn(3, -2 * s), turn(5, -4 * s), turn(-6, 0))];
  const free = across(side) as Side, hands = (up: number, wide: number, back: number) => (p: Pose) => {
    for (const i of [0, 1] as Side[]) { const a = build.arm[i], share = b.two || b.asIs ? 0.3 : i === free ? 1 : 0.6; p.hand[i].p.set(out(i) * wide * a * share, up * a * share, back * a * share); }
  };
  const still = b.gait === 'float' ? 1.25 : 1;
  return [pose(0, [0.13 * s, -0.1, -0.1], turn(-6 * still, 8 * s, 5 * s), turn(-13 * still, 18 * s, 13 * s), turn(6, -14 * s, -8 * s), hands(0.22, 0.22, 0.08)),
    pose(1, [0.17 * s, -0.16, -0.14], turn(-8 * still, 10 * s, 7 * s), turn(-19 * still, 24 * s, 17 * s), turn(12, -20 * s, -12 * s), hands(0.34, 0.34, 0.02)),
    pose(2, [0.03 * s, -0.12, 0.05], turn(5, -4 * s), turn(9, -6 * s), turn(-10, 6 * s), hands(0.08, 0.06, 0.14))];
}
