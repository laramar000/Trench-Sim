import * as THREE from 'three';
import { J } from '../../rig';
import { RAD, V, clamp01, smooth, turn } from '../maths';
import { add, mix, out, play, rest, uprightShield, type Clip, type Pose, type Side } from '../pose';
import { keys, shielded, strikeSide, type Build, type Key, type Timed } from './build';

// Blows. A clip's clock: 0 wound up, 1 landing, 2 followed through, 3 the weapon brought back under control.

/** How a throw goes: faded in from what went before, over, and out again. */
export function swing(under: Pose, clip: Clip, a: Timed, t: number, low: number): Pose {
  const lead = a.hit - a.t0, wound = a.t0 + lead * 0.55, tail = a.t1 - a.hit;
  const c = t < wound ? 0 : t < a.hit ? Math.pow((t - wound) / (a.hit - wound), 1.6) : 1 + Math.sin(clamp01((t - a.hit) / (tail * 0.35)) * Math.PI / 2);
  const w = smooth((t - a.t0) / Math.max(lead * 0.55, 1e-6)) * (1 - smooth((t - a.hit - tail * 0.35) / (tail * 0.65)));
  return mix(under, play(clip, c), w, w * low);
}

/** What a blow meets: flesh, a shield it springs back from, a weapon that turns it aside, or nothing but air. */
export type Met = 'body' | 'block' | 'parry' | 'air';
/** How a blow is aimed. most: how much of a thrust there is room for; drop: how far down it goes (degrees); sink: how far one that cannot stoop
 *  goes down on its knees instead (0 to 1). */
export interface Aim { most: number; drop: number; met: Met; sink?: number }

/** A blow under way. The hips lead, the chest follows them and the weapon comes last; all meet as it lands. It bites for a
 *  moment, goes through (or not, by what it met) and is brought back before the figure stands easy again. */
export function strikeAt(under: Pose, build: Build, clip: Clip, a: Timed, t: number, low: number, { most, drop, met, sink = 0 }: Aim): Pose {
  const lead = a.hit - a.t0, tail = a.t1 - a.hit, q = clamp01((t - a.t0) / Math.max(lead, 1e-6)), s = clamp01((t - a.hit) / tail), stab = thrusts(build);
  const loose = 0.62;   // the share of the wind-up before it is let go
  let c = 0;
  if (t < a.hit) c = Math.pow(clamp01((q - loose) / (1 - loose)), 1.7);
  else if (met === 'block') c = 1 - 0.55 * Math.sin(clamp01((s - 0.015) / 0.13) * Math.PI / 2) * (1 - 0.4 * smooth((s - 0.13) / 0.3));
  else {
    const bite = met === 'body' ? 0.045 : 0, through = clamp01((s - bite) / 0.2);
    c = 1 + (stab ? smooth(through) : Math.sin(through * Math.PI / 2)) + smooth((s - 0.32) / 0.36);
  }
  const cap = (x: number) => (stab && most < 1 ? (x < 1 ? x * most : x < 2 ? most + (x - 1) * (2 - most) : x) : x);
  const early = c < 1 && t < a.hit ? 4 * c * (1 - c) : 0;
  const p = play(clip, cap(c)), hips = play(clip, c + 0.3 * early), chest = play(clip, c + 0.13 * early);
  const o = { ...p, hip: hips.hip.clone(), hipQ: hips.hipQ, chestQ: chest.chestQ };
  // Loaded: the body goes on gathering until it is let go.
  const load = smooth(q / loose) * (1 - smooth((q - loose) / 0.2)); o.hip.y -= 0.05 * build.leg * load;
  const down = drop * (t < a.hit ? smooth(c * 1.3) : 1 - smooth((s - 0.3) / 0.35)), jar = met === 'block' ? Math.sin(Math.PI * clamp01(s / 0.2)) : 0, turned = met === 'parry' && t >= a.hit ? Math.sin(Math.PI / 2 * clamp01(s / 0.12)) * (1 - smooth((s - 0.3) / 0.35)) : 0, past = met === 'air' && t >= a.hit ? smooth(s / 0.14) * (1 - smooth((s - 0.22) / 0.35)) : 0;
  let made: Pose = o;
  if (Math.abs(down) + jar + turned + past > 1e-4) {
    const side = strikeSide(build.b), extra = rest(), way = out(side), L = build.leg;
    extra.hipQ.copy(turn(0.35 * down - 5 * jar + 7 * past, way * (6 * turned)));
    extra.chestQ.copy(turn(0.65 * down - 13 * jar + 11 * past + 3 * turned, way * (13 * turned + 8 * jar - 10 * past), way * -7 * turned));
    extra.headQ.copy(turn(-0.35 * down + 9 * jar - 10 * past, way * -14 * turned));
    extra.hip.set(0, -L * (0.16 * Math.max(0, down) / 40 + 0.05 * past + 0.04 * jar), L * (0.05 * past - 0.09 * jar));
    // One whose back is a boiler or a hump bends its knees for what lies before it, and lets its arms down.
    if (sink > 0 && drop > 0) { const g = sink * down / drop; extra.hip.y -= 0.34 * L * g; for (const i of [0, 1] as Side[]) if (i === side || build.b.two) extra.hand[i].p.y -= 0.34 * build.arm[i] * g; }
    if (!build.b.gait) { const arm = build.arm[side]; extra.hand[side].p.set(way * 0.3 * arm * turned, 0.06 * arm * turned, -0.12 * arm * jar); extra.hand[side].q.copy(turn(0, way * 26 * turned)); }
    made = add(o, extra);
  }
  if (build.b.guard) uprightShield(made);
  // It is up in the first half of the wind-up, and let down from the feet: the hips square first, the arms last.
  const up = smooth(q / (loose * 0.92)), w = up * (1 - smooth((s - 0.6) / 0.4)), legs = up * (1 - smooth((s - 0.5) / 0.4));
  return mix(under, made, w, legs * low);
}

const thrusts = (build: Build) => build.b.gait !== 'fours' && (build.b.blow === 'stab' || !!build.b.stings);

/** Where a blow lands, in the figure's own units: how far ahead and how high its point or its head is. most: how much of the
 *  thrust the arms make. */
export function lands(build: Build, clip: Clip, most = 1): { z: number; y: number } {
  if (build.b.stings) {
    const p = play(clip, most), pelvis = build.R(J.Hips), neck = build.R(J.Neck), chestQ = p.hipQ.clone().multiply(p.chestQ), chestAt = build.chest.clone().sub(pelvis).applyQuaternion(p.hipQ).add(pelvis).add(p.hip);
    const at = V(0, ...build.b.stings).sub(neck).applyQuaternion(chestQ.clone().multiply(p.headQ)).add(neck.sub(build.chest).applyQuaternion(chestQ).add(chestAt)); return { z: at.z, y: at.y };
  }
  const p = { ...play(clip, 1), hand: play(clip, most).hand }, side = strikeSide(build.b), pelvis = build.R(J.Hips), hand = build.R(side === 0 ? J.HandL : J.HandR), axis = build.axis[side], chestQ = p.hipQ.clone().multiply(p.chestQ);
  if (build.b.gait === 'fours') { const h = hand.add(p.hand[side].p); return { z: h.z, y: h.y }; }
  const chestAt = build.chest.clone().sub(pelvis).applyQuaternion(p.hipQ).add(pelvis).add(p.hip), h = hand.add(p.hand[side].p).sub(build.chest).applyQuaternion(chestQ).add(chestAt);
  // (Whichever end of it is swung forward: a butt is the other one.)
  if (axis && !build.b.bare) { const dir = axis.dir.clone().applyQuaternion(chestQ.clone().multiply(p.hand[side].q)); h.add(dir.multiplyScalar(dir.z < -0.2 ? axis.back : axis.front * (thrusts(build) ? 1 : 0.92))); }
  return { z: h.z, y: h.y };
}

/** The blow a figure strikes with what it holds. heft: how much of the body goes into it (1: a blade; more: a great weapon). */
export function blow(build: Build, heft = 1): Clip {
  const { b } = build, side = strikeSide(b), o = out(side), n = b.swing ?? 1, two = b.two ? 1 : 0, y = (d: number) => o * d * n;
  const k = (at: number, chest: [number, number], hip: [number, number], shift: [number, number], reach: [number, number, number], dir: [number, number, number] | null): Key =>
    ({ at, chest: turn(chest[0] * n * heft, y(chest[1]) * Math.sqrt(heft)), hipQ: turn(hip[0] * n * heft, y(hip[1]) * Math.sqrt(heft)), hip: V(0, shift[0] * build.leg * heft, shift[1] * build.leg * n), reach: V(...reach), dir: dir ? V(...dir) : null });
  if (b.stings) {
    // Drawn up and back in the air, its arms opening, and then the whole of it goes in behind its mouth; it drinks, and pulls free.
    const made = keys(build, [k(0, [-16, 5], [-14, 4], [0.22, -0.34], [0.34, -0.42, 0.30], null), k(1, [13, 0], [19, 0], [0.02, 0.26], [0.42, -0.62, 0.10], null), k(2, [16, 0], [22, 0], [-0.05, 0.31], [0.42, -0.62, 0.06], null), k(3, [2, -3], [2, -2], [0.10, -0.04], [0.26, -0.60, 0.26], null)], side);
    [10, -30, -32, -2].forEach((d, n) => made[n].pose.headQ.copy(turn(d)));
    if (!b.two) { const i = (side === 0 ? 1 : 0) as Side, a = build.arm[i], w = out(i); made[0].pose.hand[i].p.set(w * 0.22 * a, 0.18 * a, 0.02 * a); made[1].pose.hand[i].p.set(w * 0.10 * a, 0.10 * a, 0.12 * a); made[2].pose.hand[i].p.set(w * 0.04 * a, 0.06 * a, 0.10 * a); made[3].pose.hand[i].p.set(w * 0.05 * a, 0.05 * a, 0); }
    return made;
  }
  if (b.ape) {
    // It rears back on its hind legs, clear of the other, and one great paw comes down from over its head.
    const made = keys(build, [k(0, [-16, 18], [-34, 8], [0.42, -0.5], [0.45, 0.62, 0.3], null), k(1, [0, -14], [-20, -8], [0.2, -0.34], [-0.05, -0.1, 0.92], null), k(2, [8, -20], [-8, -10], [0.04, -0.3], [-0.35, -0.6, 0.62], null), k(3, [0, -5], [-2, -3], [0, -0.1], [0.0, -0.72, 0.5], null)], side);
    const other = (side === 0 ? 1 : 0) as Side, a = build.arm[other];
    made[0].pose.hand[other].p.set(0, 0.36 * a, 0.1 * a); made[1].pose.hand[other].p.set(0, 0.2 * a, 0);
    made[0].pose.headQ.copy(turn(36, y(-10))); made[1].pose.headQ.copy(turn(14, y(10))); made[2].pose.headQ.copy(turn(-2, y(18))); made[3].pose.headQ.copy(turn(-2, y(4)));
    return made;
  }
  if (b.hound) {
    // Crouched back on its haunches, it springs up at the other, the head flung forward and what is in its jaws with it, a paw raking after; then it tears loose sideways.
    const made = keys(build, [k(0, [9, 10], [-13, 6], [-0.20, -0.36], [0.02, -0.55, 0.45], null), k(1, [-5, -8], [-12, -4], [0.06, 0.16], [-0.10, -0.15, 0.92], null), k(2, [2, -20], [-4, -10], [0.0, 0.10], [-0.25, -0.55, 0.62], null), k(3, [1, -5], [0, -3], [-0.03, 0], [0.05, -0.68, 0.5], null)], side);
    const other = (side === 0 ? 1 : 0) as Side, a = build.arm[other];
    made[1].pose.hand[other].p.set(0, 0.42 * a, 0.30 * a);
    made[0].pose.headQ.copy(turn(-6, y(-8))); made[1].pose.headQ.copy(turn(-14, y(4))); made[2].pose.headQ.copy(turn(-8, y(34), y(16))); made[3].pose.headQ.copy(turn(-3, y(6)));
    return made;
  }
  if (b.gait === 'fours') {
    // Rears up on its hind legs, comes down with the leading claw and tears back.
    const dip = b.low ? 0.15 : 1, up = b.low ? 0.16 : 0;   // up: the paw set down flat, not through the ground
    const made = keys(build, [k(0, [-24, 20], [-18, 8], [0.08, -0.16], [0.3, 0.2, 0.5], null), k(1, [13 * dip, -16], [5 * dip, -8], [-0.06 * dip, 0.2], [-0.15, -0.3, 0.9], null), k(2, [18 * dip, -26], [7 * dip, -11], [-0.12 * dip, 0.16], [-0.4, -0.75 + up, 0.5], null), k(3, [2, -6], [0, -3], [-0.03, 0.02], [0.05, -0.8 + up, 0.6], null)], side);
    const other = (side === 0 ? 1 : 0) as Side;
    made[0].pose.hand[other].p.set(0, 0.2, 0.05); made[1].pose.hand[other].p.set(0, 0.04, 0.08);
    made[0].pose.headQ.copy(turn(14, y(-14))); made[1].pose.headQ.copy(turn(-6, y(10))); made[2].pose.headQ.copy(turn(4, y(22))); made[3].pose.headQ.copy(turn(-2, y(4)));
    return made;
  }
  let made: Clip;
  if ((b.blow ?? 'chop') === 'stab') {
    // Drawn back to the hip with the weight on the rear leg, driven home from it, and pulled out again.
    made = keys(build, two
      ? b.low ? [k(0, [0, 28], [-3, 14], [-0.05, -0.13], [0.04, -0.42, 0.08], [-0.05, -0.05, 1]), k(1, [16, -8], [9, -12], [-0.16, 0.15], [-0.25, -0.5, 0.72], [0, -0.42, 1]), k(2, [8, 12], [4, 2], [-0.09, 0.02], [-0.12, -0.46, -0.08], [0.25, -0.35, 1]), k(3, [2, 20], [1, 8], [-0.05, -0.04], [-0.08, -0.48, -0.06], [0.55, -0.05, 0.8])]
      : [k(0, [0, 34], [-4, 16], [-0.05, -0.14], [0.06, -0.44, 0.02], [-0.03, 0.1, 1]), k(1, [15, -10], [9, -14], [-0.17, 0.16], [-0.3, -0.2, 0.82], [0, 0.02, 1]), k(2, [7, 18], [3, 4], [-0.09, 0.0], [-0.04, -0.36, 0.14], [0, 0.1, 1]), k(3, [4, 18], [1, 7], [-0.06, -0.02], [-0.1, -0.42, 0.3], [-0.25, 0.4, 1])]
      : [k(0, [-6, 34], [-4, 16], [-0.04, -0.13], [0.18, -0.25, 0], [0, 0.05, 1]), k(1, [15, -26], [9, -14], [-0.15, 0.16], [-0.25, -0.05, 0.95], [0, -0.03, 1]), k(2, [6, 6], [3, 0], [-0.08, 0.02], [0.0, -0.2, 0.35], [0, 0.08, 1]), k(3, [3, 8], [1, 3], [-0.05, 0], [0.0, -0.35, 0.4], [-0.1, 0.35, 1])], side);
  } else if (b.blow === 'claw') {
    // Raked across and down, one hand and then the other coming in under it.
    made = keys(build, [k(0, [-8, 38], [-4, 16], [-0.06, -0.12], [0.55, 0.45, 0.05], null), k(1, [18, -14], [9, -12], [-0.17, 0.15], [-0.2, 0.02, 0.92], null), k(2, [24, -32], [11, -18], [-0.2, 0.14], [-0.5, -0.42, 0.55], null), k(3, [14, -14], [5, -6], [-0.12, 0.04], [0.05, -0.35, 0.6], null)], side);
    if (!b.asIs && b.bare) {
      const i = (side === 0 ? 1 : 0) as Side, a = build.arm[i], w = out(i);
      made[0].pose.hand[i].p.set(0, 0.2 * a, 0.25 * a); made[1].pose.hand[i].p.set(w * 0.25 * a, 0.12 * a, -0.2 * a); made[2].pose.hand[i].p.set(w * 0.3 * a, 0.3 * a, -0.1 * a); made[3].pose.hand[i].p.set(w * 0.05 * a, 0.25 * a, 0.3 * a);
    }
  } else if (b.blow === 'slash') {
    // Drawn back beside the shoulder and cut across to the other side.
    made = keys(build, [k(0, [-5, 40], [-4, 17], [-0.05, -0.13], [0.5, 0.42, 0.02], [0.75, 0.75, -0.4]), k(0.6, [6, 12], [4, 2], [-0.12, 0.06], [0.3, 0.3, 0.65], [0.95, 0.35, 0.4]),
      k(1, [15, -12], [8, -11], [-0.16, 0.15], [-0.15, 0.05, 0.92], [0.2, 0.05, 1]), k(2, [17, -42], [9, -21], [-0.17, 0.14], [-0.75, -0.25, 0.5], [-1, -0.35, 0.35]), k(3, [6, -12], [3, -4], [-0.08, 0.03], [-0.1, -0.2, 0.6], [-0.35, 0.8, 0.5])], side);
  } else if (b.blow === 'lash') {
    // Whipped round from behind the shoulder; the chain comes after (Dangle).
    made = keys(build, [k(0, [-9, 38], [-5, 16], [-0.03, -0.13], [0.38, 0.62, -0.14], [0.3, 0.9, -0.5]), k(0.55, [2, 14], [2, 3], [-0.09, 0.05], [0.55, 0.55, 0.4], [0.7, 0.7, 0.2]),
      k(1, [16, -14], [8, -11], [-0.15, 0.14], [-0.05, 0.12, 0.92], [0.25, 0.25, 1]), k(2, [22, -40], [10, -20], [-0.17, 0.14], [-0.7, -0.25, 0.5], [-0.8, -0.35, 0.5]), k(3, [7, -10], [3, -4], [-0.08, 0.03], [-0.05, 0, 0.55], [0.05, 0.9, 0.35])], side);
  } else if (b.blow === 'heave') {
    // The haft stays out beside the helm: back over the shoulder, up on that side and down before the feet.
    made = keys(build, [k(0, [-8, 30], [-5, 14], [-0.06, -0.13], [0.3, 0.05, 0.45], [0.75, 0.75, -0.2]), k(0.55, [2, 14], [1, 3], [-0.06, 0.03], [0.3, 0.25, 0.7], [0.45, 0.95, 0.3]),
      k(1, [16, -6], [8, -8], [-0.16, 0.14], [-0.02, -0.15, 0.93], [0.02, -0.12, 1]), k(2, [24, -18], [11, -12], [-0.22, 0.14], [-0.15, -0.55, 0.7], [-0.15, -0.6, 0.8]), k(3, [12, -2], [5, 0], [-0.13, 0.03], [0.15, -0.3, 0.6], [0.4, 0.5, 0.7])], side);
  } else {
    made = keys(build, [
      k(0, [-13, 32], [-6, 15], [-0.04, -0.14], [two ? -0.18 : 0.14, 0.52, 0.14], [0.25, 0.85, -0.5]),
      k(0.55, [2, 6], [2, 1], [-0.05, 0.05], [two ? -0.25 : -0.05, 0.48, 0.55], [0.05, 0.95, 0.35]),
      k(1, [17, -16], [9, -12], [-0.16, 0.15], [-0.3, -0.05, 0.82], [-0.1, 0.0, 1]),
      k(2, [26, -33], [12, -19], [-0.21, 0.15], [-0.5, -0.5, 0.55], [-0.4, -0.55, 0.75]),
      k(3, [10, -8], [5, -3], [-0.11, 0.03], [two ? -0.25 : -0.08, -0.25, 0.55], [0.05, 0.6, 0.75]),
    ], side);
  }
  if (b.guard) for (const m of made) shielded(m.pose, -12);
  return watched(made);
}

/** The eyes stay on the one struck. */
function watched(made: Clip): Clip {
  for (const m of made) { const e = new THREE.Euler().setFromQuaternion(m.pose.hipQ.clone().multiply(m.pose.chestQ), 'YXZ'); m.pose.headQ.copy(turn(-e.x / RAD * 0.5, -e.y / RAD * 0.75)); }
  return made;
}

/** A blow with nothing to strike with: a long gun's butt swung up from under; else the same arm, with less behind it. */
export function butt(build: Build): Clip {
  const { b } = build, side = strikeSide(b), o = out(side), L = build.leg;
  if (b.stings || !(b.two && b.shot === 'shoulder')) return blow(build, 0.75);
  const k = (at: number, chest: [number, number], hip: [number, number], shift: [number, number], reach: [number, number, number], dir: [number, number, number]): Key =>
    ({ at, chest: turn(chest[0], o * chest[1]), hipQ: turn(hip[0], o * hip[1]), hip: V(0, shift[0] * L, shift[1] * L), reach: V(...reach), dir: V(...dir) });
  return watched(keys(build, [k(0, [4, 30], [-2, 14], [-0.1, -0.12], [0.1, -0.55, 0.0], [-0.35, 0.9, 0.25]), k(0.5, [8, 4], [4, 0], [-0.12, 0.04], [-0.02, -0.4, 0.45], [-0.45, 0.85, -0.1]), k(1, [9, -30], [7, -16], [-0.1, 0.15], [-0.2, 0.05, 0.72], [-0.45, 0.35, -0.85]),
    k(2, [7, -40], [6, -20], [-0.08, 0.14], [-0.35, 0.22, 0.62], [-0.5, 0.05, -0.95]), k(3, [5, -4], [2, 0], [-0.08, 0.02], [-0.15, -0.25, 0.45], [-0.3, 0.9, 0.1])], side));
}

/** The end of a charge: it runs into the other with all it has. A shield is driven into them, a long weapon shoved across them,
 *  claws take hold, and anyone else comes in behind the shoulder with the weapon already back for the blow. */
export function barge(build: Build): Clip {
  const { b, leg: L } = build, side = strikeSide(b), o = out(side), free = (side === 0 ? 1 : 0) as Side;
  const k = (at: number, chest: [number, number], hip: [number, number], shift: [number, number], reach: [number, number, number], dir: [number, number, number] | null): Key =>
    ({ at, chest: turn(chest[0], o * chest[1]), hipQ: turn(hip[0], o * hip[1]), hip: V(0, shift[0] * L, shift[1] * L), reach: V(...reach), dir: dir && !b.asIs ? V(...dir) : null });
  if (b.ape) {
    // Out of its last bound it comes up on its hind legs and falls on them with both paws.
    const made = keys(build, [k(0, [-12, 0], [-28, 0], [0.3, -0.34], [0, 0, 0], null), k(1, [0, 0], [-28, 0], [0.32, -0.36], [0, 0, 0], null), k(2, [5, 0], [-18, 0], [0.16, -0.36], [0, 0, 0], null), k(3, [0, 0], [-1, 0], [-0.03, -0.08], [0, 0, 0], null)], side);
    made.forEach((m, n) => { for (const i of [0, 1] as Side[]) { const [x, up, on] = [[0.12, 1.15, 0.35], [-0.1, 0.95, 0.5], [-0.05, 0.4, 0.3], [0, 0, 0]][n], a = build.arm[i]; m.pose.hand[i].p.set(out(i) * x * a, up * a, on * a); } });
    made[0].pose.headQ.copy(turn(40)); made[1].pose.headQ.copy(turn(18)); made[2].pose.headQ.copy(turn(-4)); made[3].pose.headQ.copy(turn(-2));
    return made;
  }
  if (b.hound) {
    // It throws its breast at them, checked and reared, the head flung up and aside so that its long snout goes past them and not through.
    const made = keys(build, [k(0, [-4, 0], [-6, 0], [0, -0.2], [0, 0, 0], null), k(1, [-12, 10], [-14, 4], [0.10, -0.06], [0, 0, 0], null), k(2, [-7, 6], [-8, 2], [0.03, -0.12], [0, 0, 0], null), k(3, [-3, 3], [0, 0], [-0.04, 0], [0, 0, 0], null)], side);
    for (const m of made) m.pose.hand[side].p.set(0, 0, 0);
    made[0].pose.headQ.copy(turn(-8, 6)); made[1].pose.headQ.copy(turn(-22, 34)); made[2].pose.headQ.copy(turn(-14, 26)); made[3].pose.headQ.copy(turn(-10, -4));
    return made;
  }
  if (b.gait === 'fours') {
    const made = keys(build, [k(0, [-10, 0], [-6, 0], [-0.1, -0.15], [0, 0, 0], null), k(1, [8, 4], [6, 0], [0.02, 0.24], [0, 0, 0], null), k(2, [3, -8], [2, -3], [-0.08, 0.14], [0, 0, 0], null), k(3, [-3, 3], [0, 0], [-0.04, 0], [0, 0, 0], null)], side);
    for (const m of made) m.pose.hand[side].p.set(0, 0, 0);
    made[0].pose.headQ.copy(turn(14)); made[1].pose.headQ.copy(turn(-14)); made[2].pose.headQ.copy(turn(6, 16)); made[3].pose.headQ.copy(turn(-4, -6));
    return made;
  }
  if (b.wheels) return [[0, 0, -0.03, -1.5], [1, 0, 0.05, 3.5], [2, 0, -0.02, -1.6], [3, 0, 0, 0.4]].map(([at, y, z, tip]) => { const p = rest(); p.hip.set(0, y * L, z * L); p.hipQ.copy(turn(tip)); p.chestQ.copy(turn(tip * 0.5)); return { at, pose: p }; });
  let made: Clip;
  if (b.two && !b.bare) {
    const over = b.blow === 'stab';
    made = keys(build, [k(0, [10, 14], [4, 6], [-0.12, -0.05], [-0.06, -0.3, 0.3], over ? [-0.7, 0.75, 0.15] : [-0.75, 0.7, 0]), k(1, [15, -6], [12, -8], [-0.14, 0.16], [-0.12, -0.12, 0.72], over ? [-0.85, 0.5, 0.2] : [-0.9, 0.45, 0.1]),
      k(2, [10, -4], [7, -5], [-0.11, 0.12], [-0.12, -0.08, 0.78], [-0.85, 0.5, 0.15]), k(3, [4, 12], [2, 6], [-0.08, 0.0], [-0.08, -0.35, 0.4], [-0.45, 0.85, 0.2])], side);
  } else if (b.bare || b.blow === 'claw') {
    made = keys(build, [k(0, [-6, 10], [-2, 4], [-0.06, -0.06], [0.45, 0.25, 0.3], null), k(1, [20, -8], [12, -6], [-0.16, 0.18], [0.0, 0.0, 0.85], null), k(2, [24, -4], [12, -4], [-0.2, 0.15], [-0.1, -0.2, 0.62], null), k(3, [12, 4], [5, 2], [-0.12, 0.03], [0.05, -0.4, 0.55], null)], side);
    if (!b.two) { const a = build.arm[free], w = out(free); made[0].pose.hand[free].p.set(w * 0.25 * a, 0.7 * a, 0.3 * a); made[1].pose.hand[free].p.set(-w * 0.08 * a, 0.62 * a, 0.6 * a); made[2].pose.hand[free].p.set(-w * 0.12 * a, 0.42 * a, 0.48 * a); made[3].pose.hand[free].p.set(0, 0.2 * a, 0.25 * a); }
  } else {
    // Shoulder first, the weapon drawn back behind it.
    made = keys(build, [k(0, [8, 14], [4, 6], [-0.12, -0.04], [0.3, -0.1, 0.1], [0.3, 0.9, 0.1]), k(1, [16, 36], [12, 16], [-0.16, 0.17], [0.42, 0.1, -0.12], [0.35, 0.9, -0.25]),
      k(2, [11, 32], [7, 12], [-0.12, 0.13], [0.42, 0.18, -0.1], [0.35, 0.95, -0.2]), k(3, [4, 14], [2, 6], [-0.08, 0], [0.25, -0.05, 0.25], [0.15, 0.95, 0.15])], side);
    const a = build.arm[free], w = out(free), put = (m: Clip[number], x: number, y: number, z: number, tip = 0) => { m.pose.hand[free].p.set(w * x * a, y * a, z * a); if (b.guard) m.pose.hand[free].q.copy(turn(tip)); };
    if (b.perch) for (const m of made) put(m, 0.12, 0.12, -0.05);
    else if (b.guard) { put(made[0], 0, 0.2, 0.1, -12); put(made[1], -0.1, 0.32, 0.4, -4); put(made[2], -0.05, 0.42, 0.5, -16); put(made[3], 0, 0.15, 0.2, -10); }
    else { put(made[0], -0.1, 0.3, 0.2); put(made[1], -0.3, 0.5, 0.32); put(made[2], -0.2, 0.42, 0.5); put(made[3], 0, 0.15, 0.2); }
  }
  return watched(made);
}
