import { V, clamp01, smooth, turn } from '../maths';
import { across, add, out, rest, uprightShield, type Pose, type Side } from '../pose';
import { aimSide, type Build } from './build';
import { hold } from './stand';

// How the day goes, and what happens near by. Each is a gesture that comes and goes (s: 0..1 of its time); the spirits it leaves
// a model in show in how it stands from then on (stand.ts).

const span = (s: number, a: number, z: number, i = 0.12, o = i) => smooth((s - a) / i) * (1 - smooth((s - z + o) / o));
/** The arms, or what they hold, by so much of an arm's length; a two-handed weapon and a shield go less. */
function arms(o: Pose, build: Build, by: (i: Side) => [number, number, number], pitch: number, w: number): void {
  const { b, arm } = build, off = across(aimSide(b));
  for (const i of [0, 1] as Side[]) {
    if (b.two && i === off) continue;
    const k = w * (b.two ? 0.45 : b.guard && i === 0 ? 0.35 : 1), [x, y, z] = by(i);
    o.hand[i].p.set(out(i) * x * arm[i] * k, y * arm[i] * k, z * arm[i] * k); o.hand[i].q.copy(turn(pitch * k));
  }
}

/** The word goes round that the day is lost: a start back from it, then small, looking for a way out. */
export function dread(under: Pose, build: Build, s: number, side: 1 | -1): Pose {
  const { b, leg: L } = build, o = rest(), k = b.gait === 'fours' ? 0.6 : 1, jump = span(s, 0.02, 0.36, 0.08, 0.24), cower = span(s, 0.26, 1, 0.2, 0.34), look = span(s, 0.34, 0.62, 0.08) - span(s, 0.58, 0.92, 0.1), shake = cower * Math.sin(s * 95);
  if (b.wheels) { o.chestQ.copy(turn(-2 * jump + 0.5 * shake)); return add(under, o); }
  o.hip.set(0, -L * (0.05 * jump + 0.13 * cower) * k, -L * (0.13 * jump + 0.06 * cower)); o.hipQ.copy(turn(-7 * jump + 6 * cower));
  o.chestQ.copy(turn((-15 * jump + 17 * cower) * k, 13 * side * look, shake)); o.headQ.copy(turn(13 * jump - 17 * cower, 34 * side * look, 7 * side * jump + shake));
  if (b.gait !== 'fours') arms(o, build, () => [0.14 * jump - 0.12 * cower, 0.3 * jump + 0.12 * cower, 0.26 * jump + 0.04 * cower], -16 * jump, 1);
  if (b.guard) uprightShield(o);
  return add(under, o);
}

/** They hold after all: a long breath, the head up, and the feet set again. */
export function resolve(under: Pose, build: Build, s: number): Pose {
  const { b, leg: L } = build, o = rest(), breath = span(s, 0.04, 0.6, 0.26, 0.14), set = span(s, 0.48, 1, 0.09, 0.36), k = b.gait === 'fours' ? 0.6 : 1;
  if (b.wheels) { o.chestQ.copy(turn(-1.5 * breath + 1.5 * set)); return add(under, o); }
  o.hip.y = L * (0.02 * breath - 0.15 * set) * k; o.hip.z = 0.05 * L * set;
  o.chestQ.copy(turn((-19 * breath + 13 * set) * k)); o.headQ.copy(turn(-9 * breath - 5 * set));
  if (b.gait !== 'fours') arms(o, build, () => [0.08 * breath, 0.13 * breath + 0.07 * set, 0.18 * set - 0.05 * breath], -5 * breath + 9 * set, 1);
  if (b.guard) uprightShield(o);
  return add(under, o);
}

/** The day is won. Each cheers as it can: the weapon thrust at the sky, a beast rears, one that floats rises with its arms wide.
 *  times: how often; wild: how far it throws itself into it. */
export function cheer(under: Pose, build: Build, s: number, times: number, wild: number, side: 1 | -1): Pose {
  const { b, leg: L } = build, o = rest(), up = span(s, 0.12, 0.97, 0.13, 0.24), dip = span(s, 0, 0.2, 0.09, 0.09), run = clamp01((s - 0.18) / 0.62), pump = times > 1 ? up * (0.5 - 0.5 * Math.cos(run * times * Math.PI * 2)) : 0, lead = aimSide(b), off = across(lead);
  if (b.wheels) { o.chestQ.copy(turn(-3 * up + 1.5 * Math.sin(run * times * 6.3) * up)); o.hip.y = 0.015 * L * pump; return add(under, o); }
  if (b.gait === 'fours') {
    // Up off its forelegs, and a roar.
    const roar = up * Math.sin(s * 70);
    o.hipQ.copy(turn(-27 * up + 5 * dip)); o.hip.set(0, L * (0.05 * up - 0.12 * dip), -0.14 * L * up); o.chestQ.copy(turn(-14 * up + 1.2 * roar, 9 * side * Math.sin(run * 6.3) * up)); o.headQ.copy(turn(-19 * up + 8 * dip, 13 * side * Math.sin(run * 6.3) * up, 2 * roar));
    for (const i of [0, 1] as Side[]) o.hand[i].p.set(out(i) * 0.14 * build.arm[i] * up, build.arm[i] * (0.62 + 0.12 * Math.sin(run * 9 + i * 2)) * up, 0.3 * build.arm[i] * up);
    return add(under, o);
  }
  const float = b.gait === 'float';
  o.hip.set(0.04 * L * side * up, L * ((float ? 0.26 : 0.02) * up - 0.12 * dip - (float ? 0 : 0.075) * pump * wild), 0.03 * L * up);
  o.hipQ.copy(turn(4 * dip - 2 * up, 7 * side * up)); o.chestQ.copy(turn(9 * dip - (8 + 6 * wild) * up + 6 * pump * wild, 10 * out(off) * up * (b.two ? 0.3 : 1), 3 * side * up)); o.headQ.copy(turn(5 * dip - 15 * up + 5 * pump));
  const made = add(under, o), high = 0.72 + 0.2 * up - 0.4 * pump;
  if (float || b.bare) for (const i of [0, 1] as Side[]) { if (b.two) made.hand[i].p.add(V(0, 0.42 * build.arm[i] * up - 0.1 * pump, 0.1 * build.arm[i] * up)); else if (!(b.asIs && i === lead)) hold(made, build, i, [0.55, high - 0.12 * i, 0.1], null, up); else made.hand[i].p.add(V(0, 0.3 * build.arm[i] * up, 0)); }
  else if (b.two) hold(made, build, lead, [-0.12, 0.42 + 0.24 * up - 0.38 * pump, 0.3], [0.32, 0.92, 0.2], up);
  else {
    hold(made, build, lead, [0.16, high, 0.16], b.asIs ? null : [0.05, 1, 0.12], up);
    // The free hand: a fist at the side, or the shield thrown wide.
    if (b.guard) { made.hand[0].p.add(V(0.24, 0.1, 0.04).multiplyScalar(build.arm[0] * up)); made.hand[0].q.multiply(turn(-8 * up, 20 * up)); }
    else made.hand[off].p.add(V(out(off) * 0.16, 0.24 + 0.08 * pump, 0.08).multiplyScalar(build.arm[off] * up));
  }
  return made;
}

/** The day is lost: the head goes, then the shoulders, then the arms; it cannot believe it. down: how far its knees give. */
export function despair(under: Pose, build: Build, s: number, down: number, side: 1 | -1): Pose {
  const { b, leg: L } = build, o = rest(), head = span(s, 0.02, 1, 0.22, 0.3), chest = span(s, 0.12, 1, 0.26, 0.3), knees = span(s, 0.24, 1, 0.3, 0.34), no = span(s, 0.4, 0.84, 0.1) * Math.sin(s * 34);
  if (b.wheels) { o.chestQ.copy(turn(2.5 * chest)); return add(under, o); }
  const k = b.gait === 'fours' ? 0.5 : 1;
  o.headQ.copy(turn(17 * head, 13 * no, 4 * side * head)); o.chestQ.copy(turn(15 * chest * k, 0, 4 * side * chest)); o.hipQ.copy(turn(4 * knees)); o.hip.set(0.04 * L * side * knees, -L * (0.05 + 0.16 * down) * knees * k, -0.03 * L * knees);
  if (b.gait !== 'fours') arms(o, build, () => [-0.03, -0.22, 0.07], 13, chest);
  if (b.guard) uprightShield(o);
  return add(under, o);
}

/** Runs for it: the arms up over the head, bent low, and a look back over the shoulder. */
export function cringe(under: Pose, build: Build, s: number, side: 1 | -1): Pose {
  const { b, leg: L } = build, o = rest(), low = span(s, 0.02, 1, 0.12, 0.26), back = span(s, 0.5, 0.94, 0.12);
  if (b.wheels) { o.chestQ.copy(turn(2 * low)); return add(under, o); }
  const k = b.gait === 'fours' ? 0.5 : 1;
  o.hip.y = -0.15 * L * low * k; o.hipQ.copy(turn(6 * low)); o.chestQ.copy(turn(21 * low * k, 24 * side * back, 0)); o.headQ.copy(turn(11 * low - 20 * back, 46 * side * back, 0));
  if (b.gait !== 'fours') arms(o, build, () => [-0.06, 0.34, 0.2], -14, low);
  if (b.guard) uprightShield(o);
  return add(under, o);
}

/** A blast near by: down and away from it, an arm before the face. from: where it is, in its own frame (x to its left, z ahead);
 *  hard: 0..1 by how near. */
export function duck(under: Pose, build: Build, s: number, from: { x: number; z: number }, hard: number): Pose {
  const { b, leg: L } = build, o = rest(), g = (0.45 + 0.55 * hard) * (b.wheels ? 0.15 : b.stout ? 0.7 : b.gait === 'fours' ? 0.7 : 1), k = (s < 0.12 ? Math.sin(s / 0.12 * Math.PI / 2) : 1 - smooth((s - 0.4) / 0.6)) * g, late = (s < 0.05 ? 0 : s < 0.2 ? Math.sin((s - 0.05) / 0.15 * Math.PI / 2) : 1 - smooth((s - 0.3) / 0.34)) * g, peep = span(s, 0.52, 0.98, 0.14) * g;
  o.hip.set(-from.x * 0.1 * L * k, -0.27 * L * k, -from.z * 0.1 * L * k); o.hipQ.copy(turn(9 * k, 0, 4 * from.x * k));
  o.chestQ.copy(turn((from.z < -0.3 ? 32 : 23) * k, -28 * from.x * k, 11 * from.x * k)); o.headQ.copy(turn(23 * late - 13 * peep, -16 * from.x * late + 34 * from.x * peep, 9 * from.x * late));
  if (b.wheels) { o.hip.set(0, 0, 0); return add(under, o); }
  if (b.gait === 'fours') { o.chestQ.copy(turn(7 * k, -14 * from.x * k)); return add(under, o); }
  // The arm on that side goes up before the face.
  const near: Side = from.x >= 0 ? 0 : 1;
  arms(o, build, (i) => (i === near ? [-0.1, 0.52, 0.36] : [-0.04, 0.2, 0.18]), -12, late);
  if (b.guard) uprightShield(o);
  return add(under, o);
}

/** One of its own goes down: its head goes round to him, the shoulders a little after. yaw: how far round he is (degrees). */
export function glance(under: Pose, build: Build, s: number, yaw: number): Pose {
  const o = rest(), head = span(s, 0, 0.94, 0.16, 0.26), chest = span(s, 0.07, 0.98, 0.2, 0.28), to = Math.max(-78, Math.min(78, yaw)), k = build.b.wheels ? 0.04 : 1, start = span(s, 0, 0.3, 0.07, 0.2);
  o.hipQ.copy(turn(0, 0.1 * to * chest * k)); o.chestQ.copy(turn((-3 * start + 3 * chest) * k, 0.33 * to * chest * k)); o.headQ.copy(turn((7 * head - 5 * start) * k, 0.57 * to * head * k)); o.hip.y = -build.leg * (0.03 * start + 0.03 * chest) * k;
  return add(under, o);
}

/** Dropping: the arms thrown out and up, going round for something to hold, the trunk tipping forward. p: 0..1 of the drop;
 *  t: seconds. */
export function flail(under: Pose, build: Build, p: number, t: number): Pose {
  const { b, arm, leg: L } = build, o = rest(), w = smooth(p / 0.3), a = t * 15;
  if (b.wheels) { o.hipQ.copy(turn(9 * w)); return add(under, o); }
  o.hipQ.copy(turn(9 * w, 0, 6 * Math.sin(a * 0.4) * w)); o.chestQ.copy(turn(-13 * w, 9 * Math.sin(a * 0.6) * w, 6 * Math.sin(a * 0.5 + 1) * w)); o.headQ.copy(turn(25 * w, 0, 5 * Math.sin(a * 0.7) * w)); o.hip.y = 0.03 * L * w;
  if (b.gait === 'fours') { for (const i of [0, 1] as Side[]) o.hand[i].p.set(0, arm[i] * (0.24 + 0.16 * Math.sin(a + i * 2.4)) * w, arm[i] * 0.2 * Math.cos(a + i * 2.4) * w); return add(under, o); }
  const lead = aimSide(b);
  for (const i of [0, 1] as Side[]) { if (b.two && i !== lead) continue; const k = b.two ? 0.5 : b.guard && i === 0 ? 0.4 : 1; o.hand[i].p.set(out(i) * arm[i] * 0.45 * w * k, arm[i] * (0.62 + 0.2 * Math.sin(a + i * 2.2)) * w * k, arm[i] * (0.12 + 0.3 * Math.cos(a + i * 2.2)) * w * k); o.hand[i].q.copy(turn(-26 * w * k, 0, -out(i) * 16 * w * k)); }
  return add(under, o);
}

/** Down on its feet from it: everything folds, a hand to the ground, and up again. */
export function landed(under: Pose, build: Build, s: number): Pose {
  const { b, leg: L, arm } = build, o = rest(), k = (s < 0.12 ? Math.sin(s / 0.12 * Math.PI / 2) : 1 - smooth((s - 0.34) / 0.66)) * (b.wheels ? 0.1 : b.gait === 'fours' ? 0.5 : 1), late = span(s, 0.03, 0.9, 0.14, 0.5) * (b.gait === 'fours' ? 0.5 : 1);
  o.hip.set(0, -0.44 * L * k, -0.05 * L * k); o.hipQ.copy(turn(15 * k)); o.chestQ.copy(turn(27 * late)); o.headQ.copy(turn(9 * k - 19 * late));
  if (b.wheels || b.gait === 'fours') return add(under, o);
  const lead = aimSide(b);
  for (const i of [0, 1] as Side[]) { if (b.two && i !== lead) continue; o.hand[i].p.set(out(i) * 0.14 * arm[i] * late, -0.24 * arm[i] * late, 0.2 * arm[i] * late); }
  if (b.guard) uprightShield(o);
  return add(under, o);
}
