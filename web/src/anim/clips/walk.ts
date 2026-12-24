import { J } from '../../rig';
import { V, clamp01, smooth, turn } from '../maths';
import { add, mix, out, rest, type Pose, type Side } from '../pose';
import { aimSide, type Build } from './build';

// Standing and going: the body over its feet (the feet themselves: gait.ts, feet.ts).

/** A walk under way: phase in steps times pi (0 as the left foot comes down, pi the right), weight fading it in and out, run 0
 *  (a walk) to 1 (flat out), how much of the time both feet are off the ground (0..1), how hard it gathers speed (1) or pulls up
 *  (-1), how it leans into a bend, how far ahead of the body it looks (both radians, to its left). */
export interface Walk { phase: number; weight: number; run: number; flight: number; push: number; bank: number; look: number }

/** Something that wanders between -1 and 1 and rests between: a new mark every so many seconds, reached in a share of them. */
function wander(t: number, every: number, seed: number, share: number): number {
  const mark = (i: number) => { const s = Math.sin(i * 127.1 + seed * 311.7) * 43758.5453; return (s - Math.floor(s)) * 2 - 1; };
  const i = Math.floor(t / every), p = t / every - i;
  return mark(i) + (mark(i + 1) - mark(i)) * smooth((p - 1 + share) / share);
}

// Standing: the chest swells and settles, the weight goes from one leg to the other and back, now and then it looks round, and
// what it holds follows a little late. Nothing keeps time with anything else.
export function breathe(build: Build, phase: number): Pose {
  const { b, style, leg } = build, p = rest();
  if (phase === 0) return p;
  const t = phase / 1.5, float = b.gait === 'float', fours = b.gait === 'fours';
  // In: quicker; out: slower, with a rest at the bottom.
  const breath = Math.sin(phase + 0.35 * Math.cos(phase)), side = wander(t, 6.3, 1, 0.3), look = wander(t, 4.7, 2, 0.17), nod = wander(t, 7.9, 3, 0.2);
  if (b.wheels) { p.chestQ.copy(turn(-0.6 * breath, 0.8 * look, 0)); return p; }   // (iron: it only throbs)
  if (float) {
    p.hip.set(0.02 * leg * Math.sin(t * 0.7), 0.045 * leg * Math.sin(t * 1.15), 0.02 * leg * Math.sin(t * 0.53 + 1));
    p.hipQ.copy(turn(1.2 * Math.sin(t * 0.8 + 1), 2.5 * side, 1.6 * Math.sin(t * 0.7 + 0.6)));
    p.chestQ.copy(turn(-1.8 * breath * style.breath + 1.5, 4 * look, -1.4 * Math.sin(t * 0.7)));
    p.headQ.copy(turn(2 * nod, 13 * look, 2.5 * side));
    return p;
  }
  if (fours) {
    p.hip.set(0.02 * leg * side, -0.012 * leg * breath, 0);
    p.hipQ.copy(turn(0, 1.5 * side, 1.5 * side)); p.chestQ.copy(turn(-1.6 * breath, 3 * look)); p.headQ.copy(turn(5 * nod, 15 * look, 4 * side));
    return p;
  }
  // The weight over one leg: that hip out and up, the shoulders level against it.
  p.hip.set(0.07 * leg * side, -0.02 * leg * Math.abs(side) + 0.004 * leg * breath, 0.008 * leg * nod);
  p.hipQ.copy(turn(0, 3.5 * side, 3.6 * side));
  p.chestQ.copy(turn(-2.8 * breath * style.breath + 1.5 * nod, 7 * look - 2 * side, -4.2 * side));
  p.headQ.copy(turn(2.1 * breath * style.breath + 5 * nod, 26 * look, 1.2 * side));
  const heavy = b.two ? 0.5 : 1;
  for (const i of [0, 1] as Side[]) {
    if (b.guard && i === 0) { p.hand[0].p.set(0, 0.006 * breath, 0.004 * nod); continue; }
    p.hand[i].p.set(0, 0.012 * leg * breath * heavy, 0.012 * leg * nod * heavy);
    p.hand[i].q.copy(turn(1.8 * nod * heavy - 0.8 * breath, 0, 1.2 * side * out(i) * heavy));
  }
  return p;
}

// Going: the trunk leans into it and the head stays level and looks where it is going; the hips rise and fall with the steps,
// come over the leg that carries and turn with the one that leads; the shoulders turn against them; free arms pump, bent at
// the elbow, and a weapon in both hands is carried across the body and rides with the shoulders.
export function stride(build: Build, { phase, run, flight, push, bank, look }: Walk): Pose {
  const { R, axis, arm, style, b } = build, p = rest(), k = b.stride ?? 1, s = Math.sin(phase), c = Math.cos(phase), DEG = 180 / Math.PI, L = build.leg;
  const roll = bank * DEG;
  if (b.wheels) {
    // It rocks back as it sets off and forward as it stops, and jolts over the ground.
    p.hipQ.copy(turn(-2.5 * push + 0.5 * Math.sin(phase * 2.3), 0, 0.7 * Math.sin(phase * 1.7) - roll * 0.15)); p.chestQ.copy(turn(-1.2 * push, 0, 0.5 * Math.sin(phase * 1.7 - 0.8)));
    p.hip.y = 0.008 * L * Math.abs(Math.sin(phase * 1.7));
    return p;
  }
  if (b.gait === 'float') {
    // It is drawn along: the skirts trail, the head comes last out of a stop.
    const tilt = 5 + 6 * run + 9 * push;
    p.hipQ.copy(turn(tilt, 0, 2 * Math.sin(phase * 0.5) - roll)); p.chestQ.copy(turn(3 + 4 * push, 4 * Math.sin(phase * 0.5), -roll * 0.3)); p.headQ.copy(turn(-(tilt + 3) * 0.8, look * DEG * 0.6, roll * 0.8));
    p.hip.y = 0.05 * L * Math.sin(phase * 0.5 + 1) + 0.04 * L;
    return p;
  }
  if (b.gait === 'fours') {
    const f = 0.4 + 0.6 * run;
    p.hip.set(0.02 * L * s, L * f * 0.07 * Math.cos(phase * 2), 0);
    p.hipQ.copy(turn(5 * f * Math.sin(phase * 2 + 0.5) - 3 * push, 5 * f * c, 3 * s - roll * 0.5)); p.chestQ.copy(turn(-7 * f * Math.sin(phase * 2 + 0.5) + 3 * push, -9 * f * c, -4 * s)); p.headQ.copy(turn(3 * f * Math.sin(phase * 2 + 1.4), 4 * f * c + look * DEG * 0.6, 0));
    return p;
  }
  const hipY = (R(J.HipL).y + R(J.HipR).y) / 2;
  const rise = Math.min(0.26, Math.max(-0.09, (0.93 - 0.05 * run - 0.03 * Math.abs(push)) * L - hipY));   // a kneeling or crouching figure gets up to run
  // Walking it is highest over the foot that is down; running it is lowest there and highest in the air.
  const running = clamp01(flight * 4), bob = -0.022 * (1 - running) + (0.035 + 0.05 * flight) * running;
  p.hip.set(0.045 * L * s * (1 - 0.4 * run), rise + L * k * bob * Math.cos(phase * 2), L * 0.05 * push);
  const lean = 8 + 11 * run + style.lean + 11 * push, swing = 0.7 + 0.5 * run;
  p.hipQ.copy(turn(lean * 0.45, -8 * k * swing * c, 3 * k * s - roll * 0.7));
  p.chestQ.copy(turn(lean * 0.55 + 2 * swing * Math.cos(phase * 2 + 0.6), 17 * k * swing * c * style.sway, -4.5 * k * s - roll * 0.3));
  p.headQ.copy(turn(-lean * 0.75 - 1.2 * swing * Math.cos(phase * 2 + 0.6), -9 * k * swing * c + look * DEG * 0.6, 1.5 * k * s + roll * 0.8));
  for (const i of [0, 1] as Side[]) {
    const fore = i === 0 ? -c : c, late = i === 0 ? -Math.cos(phase - 0.35) : Math.cos(phase - 0.35);   // the arm swings against its own leg, the hand a little after
    if (b.two) {
      // Carried: it falls and is caught at each step, a moment after the hips.
      p.hand[i].p.set(0.02 * L * Math.sin(phase - 0.5), 0.028 * L * swing * Math.cos(phase * 2 - 0.9), 0.03 * L * run);
      p.hand[i].q.copy(turn(5 * run + 3.5 * swing * Math.cos(phase * 2 - 0.9), 3 * swing * Math.cos(phase - 0.6), 2.5 * swing * Math.sin(phase - 0.5)));
      continue;
    }
    if (b.guard && i === 0) { p.hand[0].p.set(0, 0.05 + 0.02 * L * Math.cos(phase * 2 - 0.9), 0.1); p.hand[0].q.copy(turn(-10 + 2 * Math.cos(phase * 2 - 0.9))); continue; }
    const by = k * swing * (axis[i] ? 0.55 : 1) * arm[i], ahead = Math.max(0, late), back = Math.max(0, -late);
    p.hand[i].p.set(out(i) * by * (0.05 * back - 0.16 * ahead), by * (0.1 * run + 0.22 * ahead + 0.1 * back), by * (0.06 + 0.3 * late));
    p.hand[i].q.copy(turn(-(16 * fore + 6) * k * swing * (axis[i] ? 0.45 : 1), 0, 0));
  }
  return p;
}

/** Pulled up: what is left of the way it was going goes out through the knees and the shoulders. p: 0 as it stops, 1 at rest;
 *  hard: how fast it came. */
export function settle(build: Build, p: number, hard: number): Pose {
  const o = rest(), L = build.leg, w = Math.pow(1 - p, 2), dip = Math.sin(Math.PI * Math.min(1, p * 1.7)) * (1 - p), over = Math.sin(p * Math.PI * 2) * w;
  if (build.b.gait === 'float') { o.hipQ.copy(turn(-7 * over * hard)); o.chestQ.copy(turn(-4 * over * hard)); o.headQ.copy(turn(5 * over * hard)); return o; }
  o.hip.set(0, -0.09 * L * dip * hard, 0.03 * L * over * hard);
  o.chestQ.copy(turn((8 * dip - 3 * over) * hard)); o.headQ.copy(turn(-6 * dip * hard));
  if (build.b.gait !== 'fours') for (const i of [0, 1] as Side[]) { o.hand[i].p.set(0, -0.035 * L * dip * hard, 0); o.hand[i].q.copy(turn(4 * dip * hard)); }
  return o;
}

/** Turning on the spot: the head looks first, the shoulders follow it, the hips and feet come last, and the body sinks a
 *  little between the feet. far: the whole turn (radians), p: how much of its time is gone. */
export function round(under: Pose, build: Build, far: number, p: number): Pose {
  const o = rest(), DEG = 180 / Math.PI, ahead = (by: number, most: number) => Math.max(-most, Math.min(most, (smooth(p * by) - smooth(p)) * far * DEG)), sunk = Math.sin(Math.PI * clamp01(p)) * Math.min(1, Math.abs(far));
  const head = ahead(2.2, 50), chest = ahead(1.5, 22), k = build.b.gait === 'fours' ? 0.6 : 1;
  o.chestQ.copy(turn(3 * sunk * k, chest * k, 0)); o.headQ.copy(turn(-2 * sunk, (head - chest) * k, 0));
  if (build.b.gait !== 'float') o.hip.y = -0.045 * build.leg * sunk;
  if (!build.b.two && build.b.gait !== 'fours') for (const i of [0, 1] as Side[]) o.hand[i].p.set(0, 0.03 * build.arm[i] * sunk, (i === 0 ? 1 : -1) * Math.sign(far) * 0.06 * build.arm[i] * Math.sin(Math.PI * clamp01(p * 1.2 - 0.2)));
  return add(under, o);
}

/** Up a wall or a ladder: hand over hand, the body close in and hanging from the higher one, then the trunk goes over the edge and
 *  a knee follows. p: 0 at the foot, 1 on top (backwards for a way down); n: in how many pulls. One hand keeps a two-handed
 *  weapon or a shield. */
export function climb(under: Pose, build: Build, p: number, n: number): Pose {
  const { b, R } = build, L = build.leg, o = rest(), w = smooth(p / 0.12) * (1 - smooth((p - 0.9) / 0.1)), u = p / 0.86 * n, c = Math.cos(Math.PI * u), s = Math.sin(Math.PI * u), over = smooth((p - 0.62) / 0.16) * (1 - smooth((p - 0.8) / 0.2));
  const hipY = (R(J.HipL).y + R(J.HipR).y) / 2;
  o.hip.set(0.05 * L * c, Math.min(0.1, 0.86 * L - hipY) - 0.05 * L * Math.abs(s) - 0.2 * L * over, -0.06 * L);
  o.hipQ.copy(turn(4 + 26 * over, 5 * c, 5 * c)); o.chestQ.copy(turn(-3 + 30 * over, -7 * c, -6 * c)); o.headQ.copy(turn(-20 + 6 * over, 4 * c));
  if (b.gait === 'fours') { o.hipQ.copy(turn(-48 * (1 - over))); o.hip.z -= 0.22 * L * (1 - over); o.chestQ.copy(turn(-8 * (1 - over), 6 * c)); return mix(under, o, w); }
  const keeps: Side | null = b.two ? aimSide(b) : b.guard ? 0 : null;
  for (const i of [0, 1] as Side[]) {
    if (i === keeps) { o.hand[i].p.set(0, 0.04 * L, 0.02 * L); continue; }
    const shoulder = R(i === 0 ? J.ShoulderL : J.ShoulderR), hand = R(i === 0 ? J.HandL : J.HandR), arm = build.arm[i];
    // It reaches up as the other holds, then holds while the body comes up past it.
    const v = ((u + (i === 0 ? 0 : 1)) % 2 + 2) % 2, hold = keeps === null ? v : (u * 2 % 2 + 2) % 2, h = hold < 0.7 ? smooth(hold / 0.7) : 1 - (hold - 0.7) / 1.3;
    const to = shoulder.clone().add(V(-out(i) * 0.04 * arm, arm * (0.1 + 0.72 * h) * (1 - 0.9 * over) - 0.35 * arm * over, arm * (0.52 - 0.1 * h)));
    o.hand[i].p.copy(to.sub(hand)); o.hand[i].q.copy(turn(-30 * h * (build.axis[i] ? 0.3 : 1)));
  }
  return mix(under, o, w);
}

/** A leap: sunk down with the arms back, thrown up and out, the knees drawn in, reaching for the ground, and taken by the
 *  knees. dive: down on to someone, the weapon already going up. */
export function leap(under: Pose, build: Build, q: number, dive: boolean): Pose {
  const { b, arm } = build, L = build.leg, o = rest();
  const down = smooth(q / 0.15) * (1 - smooth((q - 0.17) / 0.07)), air = smooth((q - 0.18) / 0.1) * (1 - smooth((q - 0.62) / 0.08)), land = smooth((q - 0.65) / 0.07) * (1 - smooth((q - 0.74) / 0.26));
  // The hips go first, the chest a moment after, the head and the hands last.
  const late = (by: number) => { const r = q - by; return { down: smooth(r / 0.15) * (1 - smooth((r - 0.17) / 0.07)), air: smooth((r - 0.18) / 0.1) * (1 - smooth((r - 0.62) / 0.08)), land: smooth((r - 0.65) / 0.07) * (1 - smooth((r - 0.74) / 0.26)) * (1 - smooth((q - 0.93) / 0.07)) }; };
  const C = late(0.02), H = late(0.035);
  o.hip.set(0, -0.34 * L * down - 0.38 * L * land + 0.02 * L * air, -0.05 * L * down + 0.02 * L * air);
  o.hipQ.copy(turn(17 * down + 9 * air + 14 * land)); o.chestQ.copy(turn(25 * C.down + (dive ? -6 : 7) * C.air + 22 * C.land, 5 * C.air, 0)); o.headQ.copy(turn(-22 * H.down + 8 * H.air - 24 * H.land));
  if (b.gait === 'fours') { o.hip.y *= 0.5; o.hipQ.copy(turn(-14 * air + 8 * land)); o.chestQ.copy(turn(-6 * air + 6 * land)); return add(under, o); }
  for (const i of [0, 1] as Side[]) {
    const k = b.two || b.guard && i === 0 ? 0.35 : 1, side = b.two ? 0 : out(i);
    const { down, air, land } = late(b.two ? 0.035 : 0.03 + 0.025 * i), one = i === 0 ? 1 : 0.8;   // (one arm a little after the other, and lower)
    o.hand[i].p.set(side * arm[i] * k * (0.1 * down + 0.34 * air * one + 0.16 * land), arm[i] * k * (0.06 * down + (dive ? 0.6 : 0.36) * air * one - 0.12 * land), arm[i] * k * (-0.38 * down * (b.two ? 0 : 1) + 0.14 * air + 0.24 * land));
    o.hand[i].q.copy(turn((12 * down - (dive ? 30 : 12) * air + 14 * land) * k));
  }
  return add(under, o);
}
