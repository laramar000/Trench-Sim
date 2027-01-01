import * as THREE from 'three';
import { J, JOINTS } from '../../rig';
import { Q, V, arc, clamp01, smooth, turn } from '../maths';
import { across, out, type Side } from '../pose';
import type { Carriage } from '../profile';

// One who is down on the ground. The fall itself is the engine's solver's, which gives fifteen joints a frame; here a body is
// a few handles made from those joints and turned back into them, every bone as long as it was: where the hips are, how the
// trunk is turned, which way the head points, where hands and feet are and which way elbows and knees bend. So a man who is
// down can prop himself up, sink back, be struck, die or get to his feet from however he fell, on any rig.

export interface Lying {
  hips: THREE.Vector3; trunk: THREE.Quaternion;
  /** The head's way, in the trunk's frame. */
  head: THREE.Vector3;
  hand: [THREE.Vector3, THREE.Vector3]; foot: [THREE.Vector3, THREE.Vector3];
  /** Which way elbows and knees are bent (world). */
  elbow: [THREE.Vector3, THREE.Vector3]; knee: [THREE.Vector3, THREE.Vector3];
}

const ARMS = [[J.ShoulderL, J.ElbowL, J.HandL], [J.ShoulderR, J.ElbowR, J.HandR]] as const, LEGS = [[J.HipL, J.KneeL, J.FootL], [J.HipR, J.KneeR, J.FootR]] as const;
const sides = [0, 1] as Side[];
/** The fastest an elbow or a knee goes round its limb (radians a second). */
const TWIST = 10;
/** How much of its bulk a knee and a foot are raised by, down: it lies on its cloak all along. */
const LEGS_UP = { knee: 0.9, foot: 0.7 };
const wave = (t: number, every: number, seed: number) => Math.sin(t * 2 * Math.PI / every + seed * 2.4);

/** A body's measures (from its joints standing at rest) and the way between joints and handles. */
export class Body {
  readonly arm: number; readonly leg: number; readonly trunk: number; readonly limb: number; readonly thick: number; readonly heel: number;
  readonly standing: Lying;
  private drawn = -Infinity;
  private readonly bent = new Map<number, { bend: THREE.Vector3; dir: THREE.Vector3 }>();
  private readonly at: THREE.Vector3[];
  private readonly long: { arm: [number, number][]; leg: [number, number][]; neck: number };

  /** rest: the joints standing at rest where it stands and faces now; level: the ground there. */
  constructor(rest: number[], readonly yaw: number, readonly level: number, readonly tall: number, readonly b: Carriage) {
    const S = points(rest), back = turn(0, -yaw * 180 / Math.PI), hips = S[J.Hips], len = (a: number, c: number) => S[a].distanceTo(S[c]);
    this.at = S.map((p) => p.clone().sub(hips).applyQuaternion(back));
    this.long = { arm: ARMS.map(([a, e, h]) => [len(a, e), len(e, h)]), leg: LEGS.map(([a, e, h]) => [len(a, e), len(e, h)]), neck: len(J.Neck, J.HeadTop) };
    const both = (l: [number, number][]) => (l[0][0] + l[0][1] + l[1][0] + l[1][1]) / 2;
    this.arm = both(this.long.arm); this.leg = both(this.long.leg); this.trunk = len(J.Hips, J.Neck);
    // (As thick as the solver has it: Client.Core/Ragdoll.cs, Radii.)
    const half = Math.hypot(S[J.ShoulderL].x - S[J.ShoulderR].x, S[J.ShoulderL].z - S[J.ShoulderR].z) / 2;
    this.thick = Math.max(tall * 0.07, half * 0.6) + tall * (b.bulk ?? 0); this.limb = Math.max(tall * 0.04, half * 0.35);
    this.heel = this.limb + tall * (b.bulk ?? 0) * LEGS_UP.foot;
    this.standing = this.from(rest);
  }

  /** The handles of a body whose joints are here. */
  from(joints: number[]): Lying {
    const P = points(joints);
    const trunk = frame(P[J.Neck].clone().sub(P[J.Hips]), P[J.ShoulderL].clone().sub(P[J.ShoulderR])).multiply(frame(this.at[J.Neck].clone(), this.at[J.ShoulderL].clone().sub(this.at[J.ShoulderR])).invert());
    const bend = ([a, e, h]: readonly [number, number, number]) => { const way = P[h].clone().sub(P[a]).normalize(), o = P[e].clone().sub(P[a]); o.addScaledVector(way, -o.dot(way)); return o.lengthSq() < 1e-8 ? V(0, 1, 0) : o.normalize(); };
    return {
      hips: P[J.Hips].clone(), trunk, head: P[J.HeadTop].clone().sub(P[J.Neck]).applyQuaternion(trunk.clone().invert()).normalize(),
      hand: [P[J.HandL].clone(), P[J.HandR].clone()], foot: [P[J.FootL].clone(), P[J.FootR].clone()], elbow: [bend(ARMS[0]), bend(ARMS[1])], knee: [bend(LEGS[0]), bend(LEGS[1])],
    };
  }

  /** A joint that is fixed to the trunk. */
  on(l: Lying, joint: number): THREE.Vector3 { return this.at[joint].clone().applyQuaternion(l.trunk).add(l.hips); }
  /** A place on the trunk given in its own frame: out to a side and forward in arm's lengths, up in shares of the trunk. */
  spot(l: Lying, x: number, up: number, ahead: number): THREE.Vector3 { return V(x * this.arm, up * this.trunk, ahead * this.arm).applyQuaternion(l.trunk).add(l.hips); }

  /** The joints of a body with these handles; nothing goes under the ground (level). */
  joints(l: Lying, level: number, t: number): number[] {
    const gone = t - this.drawn, twist = gone >= 0 && gone < 0.1 ? TWIST * gone : Infinity;
    this.drawn = t;
    const P: THREE.Vector3[] = Array.from({ length: JOINTS }, () => V()), put = (j: number, p: THREE.Vector3) => { P[j].copy(p); };
    for (const j of [J.Hips, J.Neck, J.ShoulderL, J.ShoulderR, J.HipL, J.HipR]) put(j, this.on(l, j));
    put(J.HeadTop, l.head.clone().normalize().multiplyScalar(this.long.neck).applyQuaternion(l.trunk).add(P[J.Neck]));
    P[J.HeadTop].y = Math.max(P[J.HeadTop].y, level + this.thick * 0.8);
    const limb = ([a, e, h]: readonly [number, number, number], [l1, l2]: [number, number], to: THREE.Vector3, pole: THREE.Vector3) => {
      const goal = to.clone(); goal.y = Math.max(goal.y, level + Math.min(this.limb, this.standing.foot[0].y - this.level));
      const way = goal.sub(P[a]), d = Math.min(Math.max(way.length(), Math.abs(l1 - l2) + 0.12 * (l1 + l2)), (l1 + l2) * 0.999), dir = way.normalize();
      const x = (l1 * l1 - l2 * l2 + d * d) / (2 * d), y = Math.sqrt(Math.max(0, l1 * l1 - x * x));
      const bend = V(), set = () => put(e, P[a].clone().addScaledVector(dir, x).addScaledVector(bend, y));
      for (let k = 0; k < 32; k++) {
        bend.copy(pole).addScaledVector(V(0, 1, 0), k * 0.08); bend.addScaledVector(dir, -bend.dot(dir));
        if (bend.lengthSq() < 1e-8) bend.set(dir.z, 0, -dir.x);
        bend.normalize(); set();
        if (P[e].y >= level + this.limb * 0.8) break;
      }
      // An elbow or a knee does not jump to its other side in one picture: it is carried round with the limb, but never through the ground.
      const last = this.bent.get(e), was = last && last.bend.clone().applyQuaternion(arc(last.dir, dir)), far = was ? was.angleTo(bend) : 0;
      if (was && far > twist) {
        const want = bend.clone();
        bend.copy(was).applyAxisAngle(dir, (was.clone().cross(want).dot(dir) < 0 ? -1 : 1) * twist); set();
        if (P[e].y < level) { bend.copy(want); set(); }
      }
      this.bent.set(e, { bend: bend.clone(), dir: dir.clone() });
      put(h, P[a].clone().addScaledVector(dir, d));
    };
    for (const i of sides) { limb(ARMS[i], this.long.arm[i], l.hand[i], l.elbow[i]); limb(LEGS[i], this.long.leg[i], l.foot[i], l.knee[i]); }
    return P.flatMap((p) => [p.x, p.y, p.z]);
  }
}

/** How far the solver throws the feet from under the body in its first pictures (inches a picture), where a crouched suit is wider than it thinks. */
function flung(frames: number[]): number {
  const F = JOINTS * 3; let most = 0;
  for (let f = 1; f < Math.min(4, frames.length / F); f++) { const by = (j: number) => Math.hypot(...[0, 1, 2].map((k) => frames[f * F + j * 3 + k] - frames[(f - 1) * F + j * 3 + k])); most = Math.max(most, Math.max(by(J.FootL), by(J.FootR)) - by(J.Hips)); }
  return most;
}

/** The most a knee in plate swings round its leg from one of the solver's pictures to the next (radians). A hull's short iron legs swing half as far again. */
const SWING = 0.2;

/** Legs in plate are too heavy to be flung out as the trunk comes down on them: the feet stay where they stood while the knees fold, and go over
 *  little by little to where the solver has them, evened out; every bone as long as it was. */
function heavyLegs(frames: number[], swing: number): number[] {
  const made = frames.slice(), F = JOINTS * 3, n = frames.length / F, at = (f: number, j: number) => V(frames[f * F + j * 3], frames[f * F + j * 3 + 1], frames[f * F + j * 3 + 2]), put = (f: number, j: number, p: THREE.Vector3) => { made[f * F + j * 3] = p.x; made[f * F + j * 3 + 1] = p.y; made[f * F + j * 3 + 2] = p.z; };
  for (const [hip, knee, foot] of LEGS) {
    const l1 = at(0, hip).distanceTo(at(0, knee)), l2 = at(0, knee).distanceTo(at(0, foot)), stood = at(0, foot), low = stood.y;
    let last: THREE.Vector3 | null = null;
    for (let f = 1; f < n - 1; f++) {
      const half = Math.min(6, f, n - 1 - f), even = (j: number) => { const p = V(); let sum = 0; for (let k = -half; k <= half; k++) { const w = half + 1 - Math.abs(k); p.addScaledVector(at(f + k, j), w); sum += w; } return p.divideScalar(sum); };
      const from = at(f, hip), w = smooth(f / 20), to = stood.clone().lerp(even(foot), w), way = to.sub(from), d = Math.min(Math.max(way.length(), Math.abs(l1 - l2) + 0.25 * Math.min(l1, l2)), (l1 + l2) * 0.999), dir = way.normalize();
      const bend = at(0, knee).sub(at(0, hip)).lerp(even(knee).sub(from), w); bend.addScaledVector(dir, -bend.dot(dir)).normalize();
      // (a knee swings round, it never jumps to the other side of its leg in one picture)
      if (last) { const was = last.addScaledVector(dir, -last.dot(dir)).normalize(), far = was.angleTo(bend); if (far > swing) bend.copy(was.applyAxisAngle(dir, was.clone().cross(bend).dot(dir) < 0 ? -swing : swing)); }
      last = bend.clone();
      const x = (l1 * l1 - l2 * l2 + d * d) / (2 * d), end = from.clone().addScaledVector(dir, d);
      end.y = Math.max(end.y, low);
      put(f, knee, from.clone().addScaledVector(dir, x).addScaledVector(bend, Math.sqrt(Math.max(0, l1 * l1 - x * x)))); put(f, foot, end);
    }
  }
  return made;
}

/** The solver's frames for one with bulk: all of it is raised by that as the trunk goes over, the legs by less (LEGS_UP). */
export function prop(frames: number[], tall: number, b: Carriage): number[] {
  if (b.stout && (b.bend || flung(frames) > 0.075 * tall)) frames = heavyLegs(frames, b.bend ? SWING * 1.5 : SWING);
  if (!b.bulk) return frames;
  const out = frames.slice(), feet: number[] = [J.FootL, J.FootR], knees: number[] = [J.KneeL, J.KneeR];
  // (A hull's iron arms lie on the ground beside it.)
  const arms: Record<number, number> = b.bend ? { [J.HandL]: 0.1, [J.HandR]: 0.1, [J.ElbowL]: 0.5, [J.ElbowR]: 0.5 } : {};
  for (let f = 0; f < out.length; f += JOINTS * 3) {
    const up = [0, 1, 2].map((k) => out[f + J.Neck * 3 + k] - out[f + J.Hips * 3 + k]), over = 1 - clamp01(up[1] / (Math.hypot(up[0], up[1], up[2]) || 1));
    for (let j = 0; j < JOINTS; j++) out[f + j * 3 + 1] += tall * b.bulk * over * (arms[j] ?? (feet.includes(j) ? LEGS_UP.foot : knees.includes(j) ? LEGS_UP.knee : 1));
  }
  return out;
}

/** The fall of one that goes like an ape: the solver says where it is thrown, but its legs give way under it and it comes down
 *  on its belly, one arm flung out ahead and the other beneath it, the hind legs sprawled, the jaw on the ground. */
export function sprawl(frames: number[], body: Body): number[] {
  const n = frames.length / (JOINTS * 3), made: number[] = [], S = body.standing, T = body.tall, yaw = body.yaw, last = points(frames.slice(-JOINTS * 3));
  const level = Math.min(...[J.Hips, J.Neck].map((j) => last[j].y - body.thick), ...[J.HipL, J.HipR, J.ShoulderL, J.ShoulderR].map((j) => last[j].y - body.limb));
  const palm = Math.min(...S.hand.map((q) => q.y)) - body.level;   // (how high a wrist is over a palm that is down)
  const F = V(Math.sin(yaw), 0, Math.cos(yaw)), X = V(Math.cos(yaw), 0, -Math.sin(yaw)), put = (h: THREE.Vector3, x: number, z: number, y = 0) => h.clone().setY(level + y * T).addScaledVector(X, x * T).addScaledVector(F, z * T);
  for (let f = 0; f < n; f++) {
    const p = frames.slice(f * JOINTS * 3, (f + 1) * JOINTS * 3), hips = V(p[0], p[1], p[2]), s = f / Math.max(1, n - 1), by = hips.clone().sub(S.hips), under = V(hips.x, 0, hips.z);
    const from = copy(S); from.hips.copy(hips); for (const i of sides) { from.hand[i].add(by).setY(Math.max(from.hand[i].y, level + palm)); from.foot[i].add(by).setY(Math.max(from.foot[i].y, level + 0.02 * T)); }
    const h = under.setY(level), end: Lying = { hips: h.clone().setY(level + 0.235 * T), trunk: turn(0, yaw * 180 / Math.PI).multiply(turn(34, 0, 9)), head: S.head.clone().applyQuaternion(turn(-8, 26, 10)),
      hand: [put(h, 0.36, 0.86, palm / T), put(h, -0.5, 0.2, palm / T)], foot: [put(h, 0.44, -0.12, 0.03), put(h, -0.3, -0.42, 0.03)], elbow: [X.clone().setY(0.3), X.clone().negate().setY(0.5)], knee: [X.clone().addScaledVector(F, 0.6), X.clone().negate().addScaledVector(F, 0.3)] };
    // The hind legs go first, then the chest drops, and the head last.
    const l = between(from, end, smooth(s / 0.62), smooth((s - 0.12) / 0.6), smooth((s - 0.02) / 0.55), smooth((s - 0.1) / 0.62));
    l.hips.y = Math.max(level + 0.235 * T, hips.y + (level + 0.235 * T - hips.y) * smooth(s / 0.62));
    made.push(...body.joints(l, level, f * 1));
  }
  return made;
}

const points = (flat: number[]): THREE.Vector3[] => Array.from({ length: JOINTS }, (_, j) => V(flat[j * 3], flat[j * 3 + 1], flat[j * 3 + 2]));
function frame(up: THREE.Vector3, side: THREE.Vector3): THREE.Quaternion {
  const u = up.normalize(), x = side.addScaledVector(u, -side.dot(u)).normalize();
  return new THREE.Quaternion().setFromRotationMatrix(new THREE.Matrix4().makeBasis(x, u, x.clone().cross(u)));
}

const round = (a: THREE.Vector3, b: THREE.Vector3, w: number) => a.clone().applyQuaternion(Q().slerp(arc(a, b), clamp01(w)));
/** One body passing into another. hand, foot: the shares for those where they differ. */
export function between(a: Lying, b: Lying, w: number, hand: number | [number, number] = w, foot: number | [number, number] = w, trunk = w): Lying {
  const h = typeof hand === 'number' ? [hand, hand] : hand, f = typeof foot === 'number' ? [foot, foot] : foot;
  const go = (x: [THREE.Vector3, THREE.Vector3], y: [THREE.Vector3, THREE.Vector3], s: number[]) => sides.map((i) => x[i].clone().lerp(y[i], s[i])) as [THREE.Vector3, THREE.Vector3];
  const bend = (x: [THREE.Vector3, THREE.Vector3], y: [THREE.Vector3, THREE.Vector3], s: number[]) => sides.map((i) => round(x[i], y[i], s[i])) as [THREE.Vector3, THREE.Vector3];
  return { hips: a.hips.clone().lerp(b.hips, w), trunk: a.trunk.clone().slerp(b.trunk, trunk), head: round(a.head, b.head, trunk), hand: go(a.hand, b.hand, h), foot: go(a.foot, b.foot, f), elbow: bend(a.elbow, b.elbow, h), knee: bend(a.knee, b.knee, f) };
}
const copy = (l: Lying): Lying => ({ hips: l.hips.clone(), trunk: l.trunk.clone(), head: l.head.clone(), hand: [l.hand[0].clone(), l.hand[1].clone()], foot: [l.foot[0].clone(), l.foot[1].clone()], elbow: [l.elbow[0].clone(), l.elbow[1].clone()], knee: [l.knee[0].clone(), l.knee[1].clone()] });

/** How it lies: on its back or its face, the way (radians) its face is set when it sits up, the leg it draws up. */
export interface Fallen { end: Lying; level: number; back: boolean; yaw: number; lead: Side }

/** Reads how a body came to lie from the last frame of its fall. */
export function lies(body: Body, joints: number[]): Fallen {
  const end = body.from(joints), P = points(joints), chest = V(0, 0, 1).applyQuaternion(end.trunk), up = P[J.Neck].clone().sub(P[J.Hips]);
  const back = chest.y > -0.15, way = Math.hypot(up.x, up.z) > 0.3 * up.length() ? up.multiplyScalar(back ? -1 : 1) : chest;
  // The ground is what its trunk lies on.
  const level = Math.min(...[J.Hips, J.Neck].map((j) => P[j].y - body.thick), ...[J.HipL, J.HipR, J.ShoulderL, J.ShoulderR].map((j) => P[j].y - body.limb));
  const rest = body.standing, lead: Side = rest.foot[0].clone().sub(rest.foot[1]).dot(V(Math.sin(body.yaw), 0, Math.cos(body.yaw))) >= 0 ? 0 : 1;
  return { end, level, back, yaw: Math.atan2(way.x, way.z), lead };
}

const facing = (yaw: number, pitch: number, y = 0, roll = 0) => turn(0, yaw * 180 / Math.PI).multiply(turn(pitch, y, roll));

/** Down, not dead: propped on an elbow with a hand to the wound and a knee drawn up, or, on its face, up on both forearms.
 *  Beasts keep their legs under them as they fell and hold up the head; machines only lie. */
export function downed(body: Body, f: Fallen): Lying {
  const { b, arm: A, leg: L, thick, limb } = body, { end, level, back, yaw, lead } = f, o = copy(end);
  if (b.wheels) return o;
  if (b.ape) { const s = lead === 0 ? 1 : -1; o.trunk.copy(facing(yaw, 14, 0, -5 * s)); o.hips.y += 0.03 * body.tall; o.head = body.standing.head.clone().applyQuaternion(turn(6, 14 * s)); return o; }   // (up on its forearms)
  if (b.gait === 'fours') { o.head = round(end.head, body.standing.head, 0.75); o.trunk.slerp(facing(yaw, back ? -60 : 55), 0.35); return o; }
  const prop = across(lead), F = V(Math.sin(yaw), 0, Math.cos(yaw)), side = (i: Side) => V(Math.cos(yaw), 0, -Math.sin(yaw)).multiplyScalar(out(i));
  const flat = (p: THREE.Vector3, h: number) => p.setY(level + h);
  o.hips = flat(end.hips.clone(), thick);
  if (back) {
    o.trunk = facing(yaw, b.stout ? -62 : -52, out(prop) * 14, -out(prop) * 13);
    o.head = body.standing.head.clone().applyQuaternion(turn(26, 0, out(prop) * 8));
    const s = body.on(o, prop === 0 ? J.ShoulderL : J.ShoulderR);
    o.hand[prop] = flat(s.clone().addScaledVector(F, 0.34 * A).addScaledVector(side(prop), 0.2 * A), limb); o.elbow[prop] = F.clone().multiplyScalar(-0.6).add(V(0, -0.8, 0)).addScaledVector(side(prop), 0.25).normalize();
    o.hand[lead] = body.spot(o, out(lead) * 0.02, 0.36, 0.36); o.elbow[lead] = side(lead).add(V(0, -0.5, 0)).normalize();
    o.foot[lead] = flat(o.hips.clone().addScaledVector(F, 0.56 * L).addScaledVector(side(lead), 0.14 * L), body.heel); o.knee[lead] = V(0, 1, 0).addScaledVector(side(lead), 0.25).normalize();
    o.foot[prop] = flat(o.hips.clone().addScaledVector(F, 0.9 * L).addScaledVector(side(prop), 0.2 * L), body.heel); o.knee[prop] = V(0, 0.7, 0).addScaledVector(side(prop), 0.6).normalize();
    return o;
  }
  o.trunk = facing(yaw, b.stout ? 78 : 70, 0, out(prop) * 5);
  o.head = body.standing.head.clone().applyQuaternion(turn(-34));
  for (const i of sides) {
    const s = body.on(o, i === 0 ? J.ShoulderL : J.ShoulderR);
    o.hand[i] = flat(s.addScaledVector(F, (i === prop ? 0.5 : 0.3) * A).addScaledVector(side(i), (i === prop ? 0.12 : -0.05) * A), limb); o.elbow[i] = side(i).add(V(0, -0.9, 0)).addScaledVector(F, -0.3).normalize();
  }
  o.foot[prop] = flat(o.hips.clone().addScaledVector(F, -0.96 * L).addScaledVector(side(prop), 0.1 * L), body.heel); o.knee[prop] = V(0, -1, 0).addScaledVector(side(prop), 0.3).normalize();
  o.foot[lead] = flat(o.hips.clone().addScaledVector(F, -0.52 * L).addScaledVector(side(lead), 0.42 * L), body.heel); o.knee[lead] = side(lead).addScaledVector(F, 0.7).normalize();
  return o;
}

/** What a body that is down does while it waits: it breathes hard, sinks back when the arm gives and shoves itself up again,
 *  and works a leg. t: seconds, seed: its own; jolt: struck where it lies (0..1). */
export function stir(body: Body, f: Fallen, pose: Lying, t: number, seed: number, jolt: number): Lying {
  const { b, arm: A, leg: L } = body, o = copy(pose), { lead } = f, prop = across(lead), k = b.stout ? 0.7 : 1;
  const breath = Math.sin(t * 2.7 + seed + 0.5 * Math.sin(t * 2.7 + seed)) * (1 + 0.35 * wave(t, 11, seed));
  if (b.wheels) { o.trunk.premultiply(Q().setFromAxisAngle(V(1, 0, 0), 0.02 * jolt)); return o; }
  // Every eight seconds or so the arm gives.
  const every = 7.5 + 2.5 * Math.abs(Math.sin(seed * 5.1)), c = ((t + seed * 3.7) % every) / every, sag = smooth((c - 0.52) / 0.1) * (1 - smooth((c - 0.7) / 0.14)), heave = smooth((c - 0.68) / 0.05) * (1 - smooth((c - 0.84) / 0.06));
  const shake = heave * Math.sin(t * 38) * 0.7, fold = f.back ? -1 : 1;
  o.trunk.multiply(turn(fold * (17 * sag + 17 * jolt) * k - 1.6 * breath * k + shake, 5 * wave(t, 6.1, seed) * (1 - sag) + 6 * jolt, -out(prop) * 5 * sag));
  o.head.applyQuaternion(turn((f.back ? -34 : 48) * sag * k + 3 * breath - 14 * heave * fold * -1 + 30 * jolt * fold, 0, 9 * wave(t, 5.3, seed + 1) * (1 - sag)));
  if (b.gait === 'fours') { for (const i of sides) o.hand[i].y += 0.22 * A * jolt; const w = smooth((c - 0.2) / 0.05) * (1 - smooth((c - 0.32) / 0.08)); o.hand[lead].y += 0.18 * A * w; o.hand[lead].addScaledVector(V(Math.sin(f.yaw), 0, Math.cos(f.yaw)), -0.2 * A * w * Math.cos(t * 7)); return o; }
  const F = V(Math.sin(f.yaw), 0, Math.cos(f.yaw)), slide = smooth((c - 0.12) / 0.1) * (1 - smooth((c - 0.34) / 0.12));
  // The hand on the wound rides with the breath; the heel scrapes as he tries to push himself off.
  if (f.back) { o.hand[lead] = body.spot(o, out(lead) * (0.02 + 0.1 * sag), 0.36 - 0.1 * sag, 0.36 + 0.02 * breath); o.foot[prop].addScaledVector(F, -0.24 * L * slide); o.knee[prop].addScaledVector(V(0, 1, 0), 0.8 * slide).normalize(); o.foot[lead].addScaledVector(F, 0.07 * L * sag); o.knee[lead].addScaledVector(V(Math.cos(f.yaw), 0, -Math.sin(f.yaw)), out(lead) * (0.35 * sag + 0.08 * wave(t, 4.4, seed))).normalize(); }
  else { o.foot[lead].addScaledVector(F, 0.16 * L * slide); o.hand[prop].addScaledVector(F, 0.22 * A * slide); o.hand[prop].y += 0.12 * A * Math.sin(Math.PI * clamp01((c - 0.12) / 0.1)); }
  for (const i of sides) { o.hand[i].y += 0.4 * A * jolt * (i === prop ? 0.4 : 1); o.foot[i].y += 0.22 * L * jolt * (i === prop ? 1 : 0.5); }
  return o;
}

/** To its feet, p from 0 (as it lies) to 1 (standing): it pushes itself up to sit or to its knees, gets the front foot under it,
 *  leans on that knee, and heaves itself upright last of all. */
export function rising(body: Body, f: Fallen, from: Lying, p: number): Lying {
  const { b, arm: A, leg: L, thick, limb, level, yaw } = body, to = body.standing;
  if (p >= 1) return to;
  const part = (a: number, z: number) => smooth((p - a) / (z - a));
  if (b.wheels) { const w = part(0.05, 0.85), o = between(from, to, w); o.trunk.multiply(turn(5 * Math.sin(Math.PI * clamp01((p - 0.75) / 0.25)))); return o; }
  if (b.gait === 'fours') { const o = between(from, to, part(0.2, 0.95), part(0, 0.45), [part(0.3, 0.75), part(0.45, 0.9)], part(0.02, 0.7));
    // A heave that fails, then the haunches are up before the shoulders follow, and it shakes itself.
    const hump = (a: number, z: number) => Math.sin(Math.PI * clamp01((p - a) / (z - a))), k = b.hound ? 0.25 : b.low ? 0.6 : 1, tries = k * hump(0.06, 0.3), rump = hump(0.34, 0.86), shake = k * hump(0.78, 1) * Math.sin((p - 0.78) * 85);
    o.hips.y += L * (0.07 * tries - 0.12 * Math.sin(Math.PI * part(0.3, 0.9)) + 0.1 * rump * k);
    o.trunk.multiply(turn((-7 * tries + 13 * rump) * k, 0, 4 * shake)); o.head.applyQuaternion(turn(-12 * tries - 14 * rump * k, 0, 13 * shake));
    return o;
  }
  if (b.gait === 'float') {
    // Drawn up by the chest, the head and the arms hanging till the last.
    const o = between(from, to, part(0.05, 0.85), part(0.4, 1), part(0.2, 0.8), part(0.1, 0.75)), hang = Math.sin(Math.PI * clamp01(p * 1.1));
    o.hips.y += 0.18 * L * Math.sin(Math.PI * part(0.35, 1)); o.trunk.multiply(turn(-16 * hang)); o.head.applyQuaternion(turn(-30 * hang));
    return o;
  }
  const { lead } = f, prop = across(lead), dir = (y: number) => V(Math.sin(y), 0, Math.cos(y)), side = (y: number, i: Side) => V(Math.cos(y), 0, -Math.sin(y)).multiplyScalar(out(i));
  const far = Math.atan2(Math.sin(yaw - f.yaw), Math.cos(yaw - f.yaw)), y1 = f.yaw + far * 0.35, y2 = f.yaw + far * 0.85, ground = (v: THREE.Vector3, h: number, l = level) => v.setY(l + h);
  const home = to.hips.clone(), D = dir(y2), kneel = home.clone().addScaledVector(D, -0.16 * L), one = copy(to), two = copy(to), three = copy(to);
  // Up on a hand (or on hands and knees).
  if (f.back) {
    one.hips = ground(from.hips.clone().lerp(kneel, 0.3), thick * 1.15); one.trunk = facing(y1, 8, -out(prop) * 24, -out(prop) * 15);
    one.hand[prop] = ground(one.hips.clone().addScaledVector(side(y1, prop), 0.62 * A).addScaledVector(dir(y1), -0.3 * A), limb); one.elbow[prop] = side(y1, prop).addScaledVector(dir(y1), -0.8).normalize();
    one.foot[prop] = ground(one.hips.clone().addScaledVector(dir(y1), 0.3 * L).addScaledVector(side(y1, prop), 0.05 * L), limb); one.knee[prop] = side(y1, prop).addScaledVector(dir(y1), 0.8).normalize();
  } else {
    one.hips = ground(from.hips.clone().lerp(kneel, 0.4), limb + 0.4 * L); one.trunk = facing(y1, 62, 0, out(prop) * 6);
    one.hand[prop] = ground(body.on(one, prop === 0 ? J.ShoulderL : J.ShoulderR).addScaledVector(dir(y1), 0.12 * A).addScaledVector(side(y1, prop), 0.12 * A), limb); one.elbow[prop] = side(y1, prop).addScaledVector(dir(y1), -0.6).normalize();
    one.foot[prop] = ground(one.hips.clone().addScaledVector(dir(y1), -0.42 * L), limb); one.knee[prop] = dir(y1).add(V(0, -1, 0)).normalize();
  }
  one.head = to.head.clone().applyQuaternion(turn(f.back ? 24 : -22));
  // The front foot comes under him where it will stand.
  one.foot[lead] = ground(one.hips.clone().lerp(to.foot[lead], 0.55).addScaledVector(dir(y1), 0.24 * L).addScaledVector(side(y1, lead), 0.1 * L), limb); one.knee[lead] = V(0, 1, 0).addScaledVector(dir(y1), 0.6).normalize();
  one.hand[lead] = one.foot[lead].clone().lerp(body.on(one, lead === 0 ? J.ShoulderL : J.ShoulderR), 0.45); one.elbow[lead] = side(y1, lead).add(V(0, -0.4, 0)).normalize();
  // On one knee, bent over it.
  two.hips = ground(kneel.clone(), limb + 0.47 * L, body.level); two.trunk = facing(y2, 40, out(lead) * 8); two.head = to.head.clone().applyQuaternion(turn(16));
  two.foot[prop] = ground(kneel.clone().addScaledVector(D, -0.4 * L).addScaledVector(side(y2, prop), 0.1 * L), limb, body.level); two.knee[prop] = D.clone().add(V(0, -0.8, 0)).normalize();
  two.foot[lead] = to.foot[lead].clone(); two.knee[lead] = D.clone().add(V(0, 0.9, 0)).normalize();
  two.hand[lead] = two.foot[lead].clone().add(V(0, 0.52 * L, 0)).addScaledVector(D, 0.12 * L); two.elbow[lead] = side(y2, lead).add(V(0, 0.2, 0)).normalize();
  two.hand[prop] = ground(kneel.clone().addScaledVector(D, 0.34 * A).addScaledVector(side(y2, prop), 0.3 * A), limb + 0.1 * A, body.level); two.elbow[prop] = side(y2, prop).addScaledVector(D, -0.7).normalize();
  // Over the front foot, the back still bent.
  three.hips = home.clone().addScaledVector(D, 0.05 * L); three.hips.y -= 0.2 * L; three.trunk = facing(yaw, 34); three.head = to.head.clone().applyQuaternion(turn(8));
  for (const i of sides) three.hand[i] = to.hand[i].clone().lerp(body.on(three, i === 0 ? J.ShoulderL : J.ShoulderR).add(V(0, -0.8 * A, 0)), 0.55);
  three.knee[prop] = dir(yaw).add(V(0, 0.4, 0)).normalize(); three.knee[lead] = three.knee[prop].clone();

  const stages = [from, one, two, three, to], at = [0, 0.3, 0.6, 0.8, 1], i = p < at[1] ? 0 : p < at[2] ? 1 : p < at[3] ? 2 : 3, q = (p - at[i]) / (at[i + 1] - at[i]);
  // He gathers himself before the first and the last heave and hardly stops between them.
  const w = i === 0 ? q * q * (1.6 - 0.6 * q) : i === 3 ? 1 - Math.pow(1 - q, 1.8) : 0.45 * smooth(q) + 0.55 * q;
  const o = between(stages[i], stages[i + 1], w, [clamp01(w * 1.15), clamp01(w * 1.15)], [clamp01(q * 1.3), clamp01(q * 1.3)].map(smooth) as [number, number], smooth(q * 1.08) * 0.5 + w * 0.5);
  for (const s of sides) { const gone = stages[i].foot[s].distanceTo(stages[i + 1].foot[s]); if (gone > 0.04 * L) o.foot[s].y += Math.min(0.12 * L, gone * 0.3) * Math.sin(Math.PI * clamp01(q * 1.3)); }
  return o;
}
