import { J } from '../../rig';
import { V, clamp01, smooth, turn } from '../maths';
import { add, out, rest, uprightShield, type Pose, type Side } from '../pose';
import { aimSide, type Build } from './build';
import { give } from './react';

// What a figure does between the hit that finishes it and going limp, by what killed it. s: 0 as it begins, 1 as it goes limp;
// t: seconds. The fall goes on from the last of it, as fast as it was going. Each is laid over what the figure was doing.

/** Both arms (or the one that is free of a two-handed weapon) drawn to a place on the trunk: across in arm's lengths, up in shares
 *  of the trunk from the hips to the chest, ahead of it. */
function hands(o: Pose, build: Build, to: (i: Side) => [number, number, number], w: number, both = true): void {
  const { b, R, arm } = build, lead = aimSide(b);
  for (const i of [0, 1] as Side[]) {
    if (b.bare && b.two || b.guard && i === 0 || (!both || b.two) && i === lead) continue;
    const [x, y, z] = to(i), hips = R(J.Hips), at = V(x * arm[i], hips.y + (build.chest.y - hips.y) * y, build.chest.z + z * arm[i]);
    o.hand[i].p.lerp(at.sub(R(i === 0 ? J.HandL : J.HandR)), w);
  }
}

/** Run through: doubled over it, a hand to the belly, the knees going, held up a moment by nothing but spite. */
export function runThrough(under: Pose, build: Build, s: number, side: 1 | -1): Pose {
  const { b, leg: L } = build, o = rest(), g = give(build), fold = smooth(s / 0.42), sink = Math.pow(clamp01(s), 1.8), sway = Math.sin(s * 5) * s;
  if (b.wheels) { o.hipQ.copy(turn(3 * fold, 0, 3 * side * sway)); return add(under, o); }
  o.hipQ.copy(turn(12 * fold + 6 * sink, 4 * side * fold, 5 * side * sway)); o.chestQ.copy(turn((30 * fold + 10 * sink) * g, -9 * side * fold, 6 * side * sway)); o.headQ.copy(turn(-22 * smooth(s / 0.25) + 50 * smooth((s - 0.4) / 0.5), 6 * side * fold));
  if (b.bend) { o.hip.set(0.1 * L * side * sway, -0.12 * L * sink, 0.05 * L * sink); return add(under, o); }
  if (b.gait === 'fours') { o.hip.y = -0.3 * L * sink; o.chestQ.copy(turn(14 * fold, 0, 8 * side * sway)); return add(under, o); }
  o.hip.set(0.05 * L * side * sway, -L * (0.12 * fold + 0.4 * sink), -0.08 * L * fold + 0.1 * L * sink);
  const made = add(under, o);
  hands(made, build, (i) => [out(i) * 0.05, 0.55 - 0.08 * i, 0.34], fold);
  if (b.two) { const l = aimSide(b); made.hand[l].p.add(V(0, -0.35 * build.arm[l] * sink, 0)); made.hand[l].q.multiply(turn(34 * fold)); }
  if (b.guard) uprightShield(made);
  return made;
}

/** Alight: it beats at itself, thrown this way and that, blind, and goes down on its knees. */
export function ablaze(under: Pose, build: Build, s: number, t: number): Pose {
  const { b, arm, leg: L } = build, o = rest(), up = smooth(s / 0.14), sink = smooth((s - 0.68) / 0.32), g = give(build) * up, n = (f: number, k: number) => Math.sin(t * f + k) * 0.7 + Math.sin(t * f * 1.73 + k * 2.1) * 0.45;
  if (b.wheels) { o.chestQ.copy(turn(1.5 * n(17, 0), 2 * n(13, 2), 2 * n(15, 1))); return add(under, o); }
  o.hipQ.copy(turn(5 * n(6, 1) * g + 14 * sink, 14 * n(5, 0) * g, 6 * n(6.5, 3) * g)); o.chestQ.copy(turn((-10 * (1 - sink) + 16 * n(8, 0.6)) * g + 26 * sink, 20 * n(7, 2) * g, 12 * n(7.4, 1.1) * g)); o.headQ.copy(turn((-20 * (1 - sink) + 13 * n(10, 1.7)) * g + 18 * sink, 24 * n(9, 0.4) * g, 8 * n(8, 3) * g));
  o.hip.y = -L * (0.1 * up + 0.05 * Math.abs(n(8, 0)) * g + 0.38 * sink);
  if (b.gait === 'fours') { o.hip.y *= 0.4; o.hipQ.copy(turn(0, 10 * n(6, 0) * g, 5 * n(6, 2) * g)); return add(under, o); }
  const made = add(under, o);
  for (const i of [0, 1] as Side[]) {
    if (b.two && i !== aimSide(b)) continue;
    const k = (b.two || b.guard && i === 0 ? 0.35 : 1) * g * (1 - 0.6 * sink), a = arm[i];
    made.hand[i].p.add(V(out(i) * a * (0.22 + 0.2 * n(9.5, i * 2)) * k, a * (0.42 + 0.34 * n(11, 1 + i * 1.7)) * k, a * (0.18 + 0.3 * n(10, 3 + i)) * k)); made.hand[i].q.multiply(turn(35 * n(10, i) * k, 0, 20 * n(8, i + 2) * k));
  }
  return made;
}

/** Choking: hands to the throat, the chest heaving for air that does not come, and down where it stands. */
export function choking(under: Pose, build: Build, s: number, t: number): Pose {
  const { b, leg: L } = build, o = rest(), up = smooth(s / 0.22), sink = smooth((s - 0.5) / 0.5), heave = Math.max(0, Math.sin(t * 9.5)) * up * (1 - 0.6 * sink), g = give(build);
  if (b.wheels) { o.chestQ.copy(turn(2 * heave)); return add(under, o); }
  o.hipQ.copy(turn(6 * up + 8 * sink, 0, 5 * Math.sin(t * 3) * up)); o.chestQ.copy(turn((16 * up + 17 * heave + 14 * sink) * g, 5 * Math.sin(t * 4) * up, 4 * Math.sin(t * 3.4) * up)); o.headQ.copy(turn(-26 * up + 30 * heave + 26 * sink, 10 * Math.sin(t * 5) * up));
  o.hip.y = -L * (0.1 * up + 0.05 * heave + 0.42 * sink);
  if (b.gait === 'fours') { o.hip.y *= 0.5; return add(under, o); }
  const made = add(under, o);
  hands(made, build, (i) => [out(i) * 0.1, 1.32, 0.3 - 0.04 * heave], up);
  if (b.two) made.hand[aimSide(b)].q.multiply(turn(30 * up));
  if (b.guard) uprightShield(made);
  return made;
}

/** Seized by no hand: bent back like a bow, the arms flung out stiff, up on its toes, and let go. */
export function seized(under: Pose, build: Build, s: number, t: number): Pose {
  const { b, arm, leg: L } = build, o = rest(), up = smooth(s / 0.35), shake = up * Math.sin(t * 52), g = give(build);
  o.hipQ.copy(turn(-8 * up * g)); o.chestQ.copy(turn((-24 * up + 1.2 * shake) * g, 0, 1.5 * shake)); o.headQ.copy(turn(-32 * up + 2 * shake));
  if (b.wheels) return add(under, o);
  o.hip.set(0, 0.035 * L * up, 0.1 * L * up);
  const made = add(under, o);
  if (b.gait !== 'fours') for (const i of [0, 1] as Side[]) { if (b.two && i !== aimSide(b)) continue; const k = b.two || b.guard && i === 0 ? 0.4 : 1; made.hand[i].p.add(V(out(i) * 0.5 * arm[i] * up * k, 0.2 * arm[i] * up * k, -0.25 * arm[i] * up * k)); made.hand[i].q.multiply(turn(-20 * up * k, 0, -out(i) * 25 * up * k)); }
  return made;
}

/** The strings cut: the head drops, then the shoulders, then the knees. */
export function crumple(under: Pose, build: Build, s: number, side: 1 | -1): Pose {
  const { b, leg: L } = build, o = rest(), a = smooth(s / 0.5), c = smooth((s - 0.15) / 0.6), d = Math.pow(clamp01((s - 0.2) / 0.8), 1.7);
  o.headQ.copy(turn(32 * a, 0, 10 * side * a)); o.chestQ.copy(turn(18 * c, 8 * side * c, 7 * side * c)); o.hipQ.copy(turn(-6 * d, 0, 6 * side * d));
  if (b.wheels) return add(under, o);
  o.hip.set(0.06 * L * side * d, -0.4 * L * d, -0.08 * L * d);
  // (A hull does not fold: it leans over the leg that gives, the spire after it.)
  if (b.bend) { o.headQ.copy(turn(0, 0, 7 * side * c)); o.chestQ.copy(turn(3 * c, 0, 5 * side * c)); o.hipQ.copy(turn(0, 5 * side * d, 15 * side * d)); o.hip.x *= 2; o.hip.y = -0.12 * L * d; return add(under, o); }
  if (b.gait === 'fours') o.hip.y *= 0.6;
  else for (const i of [0, 1] as Side[]) { o.hand[i].p.set(0, -0.2 * build.arm[i] * c, 0); o.hand[i].q.copy(turn(22 * c)); }
  return add(under, o);
}
