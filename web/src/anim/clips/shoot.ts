import * as THREE from 'three';
import { V, clamp01, smooth, turn, RAD } from '../maths';
import { across, mix, out, play, rest, type Clip, type Loose, type Pose, type Side } from '../pose';
import { jolt, type Weapon } from '../weapons';
import { aimSide, key, keys, lobSide, type Build, type Key, type Timed } from './build';

// Shots, reloads and throws. A figure never moves all at once: the eyes find the target first, then the hips and shoulders
// come round, then the hands bring the gun up; and the eyes leave the target last.

interface Parts { eyes: number; hips: number; chest: number; hands: number }
/** One pose passing into another part by part. */
function parted(a: Pose, b: Pose, w: Parts, low: number): Pose {
  const hands = mix(a, b, w.hands, w.hips * low);
  return { ...hands, chestQ: a.chestQ.clone().slerp(b.chestQ, w.chest), headQ: a.headQ.clone().slerp(b.headQ, w.eyes) };
}
/** Coming up (x 0..1) and going down again (y 0..1). */
const parts = (x: number, y = 0): Parts => ({
  eyes: smooth(x / 0.4) * (1 - smooth((y - 0.35) / 0.65)), hips: smooth(x / 0.62) * (1 - smooth((y - 0.2) / 0.8)),
  chest: smooth((x - 0.05) / 0.62) * (1 - smooth((y - 0.1) / 0.75)), hands: smooth((x - 0.1) / 0.7) * (1 - smooth(y / 0.75)),
});
/** The whole upper body bent up or down to a target higher or lower, and turned a little. */
function bent(p: Pose, rise: number, yaw = 0, nod = 0): Pose {
  return { ...p, hipQ: turn(-rise / RAD * 0.15).multiply(p.hipQ), chestQ: turn(-rise / RAD * 0.85 + nod, yaw).multiply(p.chestQ) };
}
const loose = (p: Pose, side: Side, by: Partial<Loose>): Pose => {
  const none = () => ({ p: V(), belt: 0, to: 0, out: 0 }), all = p.loose ?? [none(), none()];
  return { ...p, loose: [0, 1].map((i) => (i === side ? { ...all[i], ...by } : all[i])) as NonNullable<Pose['loose']> };
};
/** The arm that holds the grip keeps its elbow out from the ribs. */
const elbowed = (clip: Clip, side: Side): Clip => clip.map(({ at, pose }) => ({ at, pose: loose(pose, side, { out: 0.8 }) }));
/** The hand that works the bolt: up from the grip, back with it, forward and down again (q 0..1). */
function bolt(arm: number, way: THREE.Vector3, q: number): THREE.Vector3 {
  const up = smooth(q / 0.2) * (1 - smooth((q - 0.8) / 0.2)), back = smooth((q - 0.18) / 0.27) * (1 - smooth((q - 0.52) / 0.28));
  return way.clone().multiplyScalar(arm * (0.1 * up - 0.3 * back)).add(V(0, arm * 0.13 * up, 0));
}

/** How a shot goes: the weapon, seconds of the clock to one of the engine's, how far up the target is, and whether it is a jet. */
export interface Shot { w: Weapon; k: number; rise: number; jet: boolean }
/** When (engine seconds after the shot) a bolt is worked. */
export const BOLT = { from: 0.2, to: 0.56 };

/** A gun fired: up to the aim and held still there, thrown back by the shot and brought back onto the target, the bolt worked,
 *  and down again. clip: the aim (0) and the hardest kick (1). */
export function fire(under: Pose, build: Build, clip: Clip, side: Side, a: Timed, t: number, low: number, s: Shot): Pose {
  const { w, k } = s, x = (t - a.t0) / Math.max(a.hit - a.t0, 1e-6), after = (t - a.hit) / k, tail = (a.t1 - a.hit) / k, done = w.bolt && !s.jet ? 0.6 : 0.42;
  let pose = clip[0].pose, yaw = 0, nod = -1.6 * Math.sin(Math.PI * clamp01((x - 0.55) / 0.4));   // the muzzle comes up a little too far and settles
  if (after > 0 && s.jet) {
    // A jet pushes steadily and shakes; it is swept across the target.
    const on = smooth(after / 0.04) * (1 - smooth((after - 0.35) / 0.12)), shake = Math.sin(after * 151) * 0.5 + Math.sin(after * 97);
    pose = mix(pose, clip[1].pose, on * (0.16 + 0.03 * shake)); yaw = on * 5 * Math.sin((after / 0.35) * Math.PI * 2 - 0.6); nod = on * 3;
  } else if (after > 0) {
    const j = jolt(w, after);
    pose = mix(pose, clip[1].pose, Math.min(1, j * (w.kick + w.climb) / 2.7));
    // Brought down a shade past the aim, then still.
    nod = 1.3 * Math.min(1.2, w.kick) * Math.sin(Math.PI * clamp01((after / w.settle - 0.9) / 1.3)); yaw = -out(side) * 2.5 * w.kick * j;
    if (w.bolt && build.b.shot === 'shoulder') {
      const q = (after - BOLT.from) / (BOLT.to - BOLT.from);
      if (q > 0 && q < 1) { pose = loose(pose, side, { p: bolt(build.arm[side], V(0, 0, 1), q) }); nod += 2.2 * Math.sin(Math.PI * clamp01((q - 0.15) / 0.7)); yaw += out(side) * 2 * Math.sin(Math.PI * q); }
    }
  }
  return parted(under, bent(pose, s.rise, yaw, nod), parts(x, (after - done) / Math.max(tail - done, 1e-6)), low);
}

/** Taking aim without a shot: up, sunk into the stock, held, and down when nothing comes of it. p: 0 at the start, 1 aimed; y: going down. */
export function sight(under: Pose, clip: Clip, p: number, still: number, y: number, low: number, rise: number): Pose {
  const settle = smooth(still), pose = bent(clip[0].pose, rise, 0.9 * Math.sin(still * 9) * (1 - settle), 1.4 * settle - 1.6 * Math.sin(Math.PI * clamp01((p - 0.55) / 0.45)));
  const hip = pose.hip.clone().add(V(0, -0.012 * settle, 0.008 * settle));
  return parted(under, { ...pose, hip }, parts(p, y), low);
}

/** Loading: the gun lowered and tipped, the eyes on it, the breech opened, a round out of the pouch and in, the breech closed. */
export function reloading(under: Pose, build: Build, clip: Clip, q: number, y: number, low: number): Pose {
  const side = aimSide(build.b), off = across(side), arm = build.arm[side], way = V(-0.45 * out(side), 0.5, 0.75).normalize(), long = build.b.shot === 'shoulder';
  const push = Math.sin(Math.PI * clamp01((q - 0.66) / 0.14)), shut = Math.sin(Math.PI * clamp01((q - 0.84) / 0.12)), open = Math.sin(Math.PI * clamp01((q - 0.17) / 0.12));
  let pose = mix(clip[0].pose, clip[1].pose, Math.max(push, shut * 0.8, open * 0.6));
  const belt = smooth((q - 0.26) / 0.14) * (1 - smooth((q - 0.46) / 0.14)), to = smooth((q - 0.44) / 0.18) * (1 - smooth((q - 0.82) / 0.13));
  // A hand with a blade, a book or a shield in it stays where it is.
  if (build.b.two || !build.axis[off] && !build.b.guard) pose = loose(pose, off, { belt, to: build.b.two ? to * 0.8 : to, p: V(out(side) * -0.03 * to, arm * ((build.b.two ? 0.12 : -0.1) - 0.1 * push) * to, arm * 0.1 * to) });
  if (long) pose = loose(pose, side, { p: bolt(arm, way, q < 0.5 ? clamp01((q - 0.12) / 0.2) * 0.5 : 0.5 + clamp01((q - 0.8) / 0.14) * 0.5) });
  return parted(under, pose, parts(q / 0.2, y), low);
}

// One without a gun: wound up, flung forward as what it sends leaves, held a moment and down again.
export function shoot(under: Pose, clip: Clip, a: Timed, t: number, low: number): Pose {
  const lead = a.hit - a.t0, up = smooth((t - a.t0) / Math.max(lead * 0.6, 1e-6)), after = t - a.hit, tail = a.t1 - a.hit;
  const w = up * (1 - smooth((after - tail * 0.3) / (tail * 0.55)));
  return mix(under, mix(clip[0].pose, clip[1].pose, smooth((after + lead * 0.35) / (lead * 0.35 + tail * 0.08))), w, w * low);
}

/** Aiming (0) and the hardest kick there is (1), or the cast. */
export function aimed(build: Build): Clip {
  const { b } = build, side = aimSide(b), o = out(side), arm = build.arm[side], shot = b.shot ?? 'cast', axis = build.axis[side];
  if (shot === 'none' || shot === 'cast') return [{ at: 0, pose: rest() }];   // (a spell: cast.ts)
  const fwd = V(0, 0.02, 1);
  const looking = (made: Clip, aim: THREE.Quaternion, kicked: THREE.Quaternion): Clip => { made[0].pose.headQ.copy(aim); made[1].pose.headQ.copy(kicked); return elbowed(made, side); };
  if (shot === 'shoulder') {
    // The butt to the shoulder: the shoulder turned back, the off hand out along the barrel, the cheek to the stock.
    const z = Math.min(0.72, Math.max(0.42, (0.03 - (axis?.back ?? -0.15)) / arm)), hold = V(-0.24, -0.02, z);
    return looking(keys(build, [key(turn(6, o * 24), turn(3, o * 8), V(0, -0.025, 0.02), hold, fwd, 0), key(turn(-8, o * 33), turn(-1, o * 10), V(0, -0.02, -0.03), V(hold.x, hold.y + 0.05, z - 0.15), V(0, 0.2, 1), 1)], side),
      turn(3, -o * 22, o * 7), turn(9, -o * 24, o * 9));
  }
  if (shot === 'hip') {
    const hold = V(-0.1, -0.52, 0.42);
    return looking(keys(build, [key(turn(8, o * 16), turn(3, o * 6), V(0, -0.035, 0.02), hold, fwd, 0), key(turn(-7, o * 22), turn(-2, o * 7), V(0, -0.02, -0.03), V(-0.1, -0.44, 0.22), V(0, 0.16, 1), 1)], side),
      turn(-3, -o * 16), turn(4, -o * 18));
  }
  // One arm out straight: a pistol levelled, that shoulder leading.
  return looking(keys(build, [key(turn(4, -o * 14), turn(1, -o * 6), V(0, -0.012, 0.022), V(-0.2, 0.1, 0.93), fwd, 0), key(turn(-5, -o * 4), turn(-1, -o * 4), V(0, 0, -0.015), V(-0.12, 0.26, 0.74), V(0, 0.62, 1), 1)], side),
    turn(0, o * 14), turn(4, o * 8));
}

/** A small gun drawn by the free hand: at the belt (0), levelled (1), kicked up (2). */
export function drawn(build: Build): Clip {
  const side = lobSide(build.b), o = out(side);
  const made = keys(build, [key(turn(8, o * 14), turn(0, o * 5), V(0, -0.015, 0), V(0.12, -0.95, 0.05), null, 0), key(turn(4, -o * 16), turn(1, -o * 7), V(0, -0.012, 0.025), V(-0.14, -0.08, 0.99), null, 1), key(turn(-5, -o * 6), turn(-1, -o * 5), V(0, 0, -0.015), V(-0.12, 0.12, 0.92), null, 2)], side, true);
  made[0].pose.headQ.copy(turn(-2, -o * 8)); made[1].pose.headQ.copy(turn(-2, o * 16)); made[2].pose.headQ.copy(turn(4, o * 10));
  return made;
}
/** A small gun drawn, held up before the eyes and loaded, and put away (q 0..1; y: after). */
export function filled(under: Pose, clip: Clip, q: number, y: number, low: number): Pose {
  const up = smooth((q - 0.2) / 0.22) * (1 - smooth(y / 0.55)), push = Math.sin(Math.PI * clamp01((q - 0.64) / 0.14)) + 0.7 * Math.sin(Math.PI * clamp01((q - 0.84) / 0.12));
  const w = smooth(q / 0.2) * (1 - smooth((y - 0.5) / 0.5)), pose = play(clip, up * (0.52 - 0.1 * push));
  return parted(under, { ...pose, headQ: turn(16 * up + 3 * push).multiply(pose.headQ) }, { eyes: w, hips: w, chest: w, hands: w }, low);
}
/** Drawn, fired and put away. */
export function snapshot(under: Pose, clip: Clip, a: Timed, t: number, low: number, s: Shot): Pose {
  const x = (t - a.t0) / Math.max(a.hit - a.t0, 1e-6), after = (t - a.hit) / s.k, tail = (a.t1 - a.hit) / s.k, y = (after - 0.36) / (tail - 0.36);
  const up = smooth((x - 0.34) / 0.44) * (1 - smooth(y / 0.55)), j = after > 0 ? (s.jet ? 0.18 * smooth((0.45 - after) / 0.1) : Math.min(1, jolt(s.w, after) * (s.w.kick + s.w.climb) / 2.2)) : 0;
  const w = smooth(x / 0.34) * (1 - smooth((y - 0.5) / 0.5)), pose = bent(play(clip, up + j * up), s.rise * up, 0, 0);
  return parted(under, pose, { eyes: smooth(x / 0.25) * (1 - smooth((y - 0.6) / 0.4)), hips: w, chest: w, hands: w }, low);
}

/** The gun held to be loaded (0), and pressed down as a round goes in or a bolt goes home (1). */
export function load(build: Build): Clip {
  const { b } = build, side = aimSide(b), o = out(side), shot = b.shot ?? 'cast';
  if (shot === 'none' || shot === 'cast') return [{ at: 0, pose: rest() }];
  const [reach, dir, look] = shot === 'arm' ? [V(-0.2, -0.2, 0.55), V(-0.3, 0.75, 0.7), turn(20, o * 6)] : shot === 'hip' ? [V(-0.05, -0.55, 0.36), V(-0.12, 0.16, 1), turn(16, o * 12)] : [V(-0.05, -0.55, 0.4), V(-0.45, 0.5, 0.75), turn(24, o * 12)];
  const made = keys(build, [key(turn(7, o * 8), turn(2, o * 4), V(0, -0.02, 0), reach, dir, 0), key(turn(10, o * 11), turn(3, o * 5), V(0, -0.028, 0.005), V(reach.x, reach.y - 0.07, reach.z - 0.02), V(dir.x, dir.y - 0.08, dir.z), 1)], side);
  for (const m of made) m.pose.headQ.copy(look);
  return elbowed(made, side);
}

// A grenade: the off hand takes it from the belt (-1), draws back over the shoulder (0), whips over (1) and follows across the
// body (2); a weapon stays in the other.
export function lob(build: Build): Clip {
  const { b } = build, side = lobSide(b), o = out(side), other = across(side);
  const k = (at: number, pitch: number, yaw: number, y: number, z: number, reach: THREE.Vector3): Key => ({ at, chest: turn(pitch, o * yaw), hipQ: turn(pitch * 0.25, o * yaw * 0.35), hip: V(0, y, z), reach, dir: null });
  const made = keys(build, [k(-1, 9, 4, -0.02, 0, V(0.05, -0.9, 0.2)), k(0, -13, 34, -0.02, -0.055, V(0.42, 0.42, -0.42)), k(0.55, -4, 12, -0.01, 0, V(0.32, 0.72, 0.0)), k(1, 12, -14, -0.015, 0.05, V(-0.02, 0.62, 0.72)), k(2, 24, -34, -0.045, 0.065, V(-0.5, -0.45, 0.6))], side, true);
  for (const { pose, at } of made) {
    const e = new THREE.Euler().setFromQuaternion(pose.hipQ.clone().multiply(pose.chestQ), 'YXZ');
    pose.headQ.copy(at < 0 ? turn(6) : turn(-e.x / RAD * 0.7, -e.y / RAD * 0.85));   // the eyes on where it is to land
    if (b.two && b.shot) { pose.hand[other].p.set(0, -0.02, 0); }
  }
  return made;
}
/** The throw on the clock (its wind-up begins at t0, it leaves the hand at hit). */
export function hurl(under: Pose, clip: Clip, a: Timed, t: number, low: number): Pose {
  const x = (t - a.t0) / Math.max(a.hit - a.t0, 1e-6), y = (t - a.hit) / Math.max(a.t1 - a.hit, 1e-6);
  const at = x < 0.62 ? smooth((x - 0.28) / 0.34) - 1 : x < 1 ? Math.pow((x - 0.62) / 0.38, 1.7) : 1 + Math.sin(clamp01(y / 0.24) * Math.PI / 2);
  const up = smooth(x / 0.26);
  return parted(under, play(clip, at), { eyes: up * (1 - smooth((y - 0.55) / 0.45)), hips: up * (1 - smooth((y - 0.4) / 0.55)), chest: up * (1 - smooth((y - 0.32) / 0.5)), hands: up * (1 - smooth((y - 0.28) / 0.5)) }, low);
}
