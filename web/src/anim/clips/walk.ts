import { J } from '../../rig';
import { V, clamp01, smooth, turn } from '../maths';
import { across, add, mix, out, rest, type Pose, type Side } from '../pose';
import { LANDED } from '../motions/way';
import { aimSide, type Build } from './build';

// Going: the body over its feet (the feet themselves: gait.ts, feet.ts). Standing is in stand.ts.

/** Whether one that goes like an ape or a dog bounds at this speed: both paws together, then both hind feet. */
export const bounds = (b: Build['b'], run: number) => (!!b.ape || !!b.hound) && run > 0.55;

/** A walk under way: phase in steps times pi (0 as the left foot comes down, pi the right), weight fading it in and out, run 0
 *  (a walk) to 1 (flat out), how much of the time both feet are off the ground (0..1), how hard it gathers speed (1) or pulls up
 *  (-1), how it leans into a bend, how far ahead of the body it looks (both radians, to its left). */
export interface Walk { phase: number; weight: number; run: number; flight: number; push: number; bank: number; look: number;
  /** Going backwards (0..1), getting out of a fight (0 or 1), and looking back over a shoulder (-1..1, to its left). */
  back: number; flees: number; glance: number }

// Going: the trunk leans into it and the head stays level and looks where it is going; the hips rise and fall with the steps,
// come over the leg that carries and turn with the one that leads; the shoulders turn against them; free arms pump, bent at
// the elbow, and a weapon in both hands is carried across the body and rides with the shoulders.
export function stride(build: Build, { phase, run, flight, push, bank, look, back: rear, flees, glance }: Walk): Pose {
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
    const tilt = 8 + 10 * run + 12 * push;
    p.hipQ.copy(turn(tilt, 0, 2 * Math.sin(phase * 0.5) - roll)); p.chestQ.copy(turn(5 + 6 * push, 6 * Math.sin(phase * 0.5), -roll * 0.3 - 3 * Math.sin(phase * 0.5 - 0.7))); p.headQ.copy(turn(-(tilt + 5) * 0.75, look * DEG * 0.6 + 70 * glance, roll * 0.8));
    p.hip.set(0.07 * L * Math.sin(phase * 0.5), 0.06 * L * Math.sin(phase * 0.5 + 1) + (0.17 + 0.05 * run) * L, 0);
    // The arms are left behind, the one with a load less.
    for (const i of [0, 1] as Side[]) { const w = b.asIs && i === aimSide(b) || axis[i] ? 0.35 : 1, a = arm[i], lag = Math.sin(phase * 0.5 - 1.1 - 0.5 * i); p.hand[i].p.set(out(i) * (0.12 + 0.05 * lag) * a * w, 0.05 * a * lag * w, -(0.2 + 0.16 * run + 0.2 * push) * a * w); p.hand[i].q.copy(turn(-(6 + 8 * run + 8 * push) * w)); }
    return p;
  }
  if (b.ape) {
    // Its weight goes from paw to paw, the shoulder over the one that carries; running, it throws itself from its hind legs to its paws.
    const g = bounds(b, run) ? 1 : 0, w = 1 - g, c2 = Math.cos(phase * 2 + 0.4);
    p.hip.set(0.09 * L * s * w, L * (0.06 * c2 * w + 0.18 * s * g), L * 0.05 * c * g);
    p.hipQ.copy(turn(w * (3 * Math.sin(phase * 2 + 0.5) - 3 * push) - (s > 0 ? 20 : 3) * s * g, 11 * c * w, 8 * s * w - roll * 0.5));
    p.chestQ.copy(turn(w * (-4 * Math.sin(phase * 2 + 0.5) + 3 * push) + 5 * Math.sin(phase + 0.7) * g, -17 * c * w, -13 * s * w));
    p.headQ.copy(turn(w * 4 * Math.sin(phase * 2 + 1.4) + 9 * s * g, 8 * c * w + look * DEG * 0.6, 5 * s * w));
    return p;
  }
  if (b.hound) {
    // Going, shoulders and rump swing against each other and the head nods low from side to side; running, its back bends and is flung out straight.
    const g = bounds(b, run) ? 1 : 0, w = 1 - g, c2 = Math.cos(phase * 2 + 0.3), bent = Math.sin(phase + 0.9);
    p.hip.set(0.06 * L * s * w, L * (0.055 * c2 * w + 0.13 * s * g), L * 0.05 * c * g);
    p.hipQ.copy(turn(w * (4 * Math.sin(phase * 2 + 0.5) - 3 * push) - 12 * s * g + 6 * bent * g, 10 * c * w, 7 * s * w - roll * 0.5));
    p.chestQ.copy(turn(w * (-6 * Math.sin(phase * 2 + 0.5) + 3 * push) - 9 * bent * g, -17 * c * w, -10 * s * w));
    p.headQ.copy(turn(w * (7 * Math.sin(phase * 2 + 1.4) - 4) + (9 * s - 8) * g, 13 * Math.cos(phase - 0.5) * w + look * DEG * 0.6, 6 * s * w));
    return p;
  }
  if (b.gait === 'fours') {
    const f = 0.4 + 0.6 * run;
    const k1 = b.low ? 1 : 1.7;   // (long forelegs: the shoulders roll over the paw that carries, and the long head swings after them)
    p.hip.set(0.02 * k1 * L * s, L * f * 0.07 * Math.cos(phase * 2), 0);
    p.hipQ.copy(turn(5 * f * Math.sin(phase * 2 + 0.5) - 3 * push, 5 * k1 * f * c, 3 * k1 * s - roll * 0.5)); p.chestQ.copy(turn(-7 * f * Math.sin(phase * 2 + 0.5) + 3 * push, -9 * k1 * f * c, -4 * k1 * k1 * s)); p.headQ.copy(turn(3 * k1 * f * Math.sin(phase * 2 + 1.4), 4 * k1 * k1 * f * Math.cos(phase - 0.4) + look * DEG * 0.6, (k1 - 1) * 6 * Math.sin(phase - 0.5)));
    return p;
  }
  const hipY = (R(J.HipL).y + R(J.HipR).y) / 2;
  const rise = Math.min(0.26, Math.max(-0.09, (0.93 - 0.05 * run - 0.03 * Math.abs(push)) * L - hipY));   // a kneeling or crouching figure gets up to run
  // Walking it is highest over the foot that is down; running it is lowest there and highest in the air.
  const running = clamp01(flight * 4), bob = -0.022 * (1 - running) + (0.035 + 0.05 * flight) * running;
  p.hip.set(0.045 * L * s * (1 - 0.4 * run), rise + L * k * bob * Math.cos(phase * 2) - L * (0.1 * rear + 0.05 * flees), L * 0.05 * push);
  // Backwards it leans away from what it watches, low on its knees; fleeing it keeps low.
  const ahead1 = 1 - rear, lean = (8 + 11 * run + style.lean + 11 * push) * ahead1 + (7 - 6 * push) * rear + 7 * flees * ahead1, swing = (0.7 + 0.5 * run) * (1 - 0.35 * rear), side1 = 14 * rear;
  p.hipQ.copy(turn(lean * 0.45, -8 * k * swing * c, 3 * k * s - roll * 0.7));
  p.chestQ.copy(turn(lean * 0.55 + 2 * swing * Math.cos(phase * 2 + 0.6), 17 * k * swing * c * style.sway + side1 + 20 * glance, -4.5 * k * s - roll * 0.3));
  p.headQ.copy(turn(-lean * 0.75 - 1.2 * swing * Math.cos(phase * 2 + 0.6), -9 * k * swing * c + look * DEG * 0.6 * ahead1 - side1 + 62 * glance, 1.5 * k * s + roll * 0.8));
  if (b.lurch) {
    const o = 0.5 - 0.5 * s, late1 = Math.sin(phase - 0.7);   // (o: how far it is over its bad leg)
    p.hip.x += 0.075 * L * s; p.hip.y -= 0.055 * L * o * o;
    p.hipQ.multiply(turn(5 * o, -5 * c, 6 * s)); p.chestQ.multiply(turn(7 * o + 3 * Math.cos(phase * 2 - 0.8), 7 * c, -14 * late1)); p.headQ.multiply(turn(-5 * o, -6 * c, 12 * Math.sin(phase - 1.4)));
  }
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
  if (b.bend) {
    // A tower on two short legs: it leans out over the one that carries, comes down hard on each, and what stands on it and hangs from it sways after.
    const fell = (late: number) => { const x = phase - late, q = x / Math.PI - Math.floor(x / Math.PI); return smooth(q / 0.16) * Math.exp(-3.6 * q) * (1 - smooth((q - 0.8) / 0.2)); }, st = fell(0), st1 = fell(0.35), hard = 0.75 + 0.5 * run;
    p.hip.x += 0.075 * L * s; p.hip.y -= 0.085 * L * st * hard;
    p.hipQ.multiply(turn(2.4 * st * hard, 0, -6.5 * s)); p.chestQ.multiply(turn(5 * st1 * hard, 0, -5.5 * Math.sin(phase - 0.55))); p.headQ.multiply(turn(12 * fell(0.6) * hard, 0, -15 * Math.sin(phase - 1)));
    for (const i of [0, 1] as Side[]) { p.hand[i].p.y -= 0.035 * L * st1 * hard; p.hand[i].p.x += 0.03 * L * Math.sin(phase - 0.8); p.hand[i].q.multiply(turn((i === 0 ? 4 : 8) * fell(0.5) * hard, 0, 4 * Math.sin(phase - 0.9))); }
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
  const { b, R } = build, L = build.leg, o = rest(), w = smooth(p / (b.stout ? 0.3 : 0.12)) * (1 - smooth((p - 0.82) / 0.18)), u = p / 0.86 * n, c = Math.cos(Math.PI * u), s = Math.sin(Math.PI * u), over = smooth((p - 0.62) / 0.16) * (1 - smooth((p - 0.8) / 0.2)) * (b.bend ? 0.6 : b.stout ? 0.85 : 1);
  const hipY = (R(J.HipL).y + R(J.HipR).y) / 2;
  // Each pull: it sinks on to the lower leg, then heaves itself up over the arm that holds.
  const pull = Math.pow(Math.abs(s), 1.5);
  const heft = b.stout ? 1.45 : 1;   // (plate has to be hauled up)
  o.hip.set(0.09 * L * c * heft, Math.min(0.1, 0.86 * L - hipY) + 0.04 * L - 0.13 * L * (1 - pull) * heft - 0.2 * L * over, -0.06 * L);
  o.hipQ.copy(turn(4 + 26 * over + 5 * (1 - pull) * heft, 8 * c * heft, 8 * c * heft)); o.chestQ.copy(turn(-5 + 30 * over + 9 * pull * heft, -12 * c * heft, -12 * c * heft)); o.headQ.copy(turn(-24 + 6 * over, 6 * c, 5 * c));
  if (b.gait === 'fours') { const up = 1 - smooth((p - 0.6) / 0.24); o.hip.set(0.05 * L * c, -0.1 * L * (1 - pull) * up, -0.4 * L * up); o.hipQ.copy(turn(-26 * up + 8 * pull * up, 0, 5 * c * up)); o.chestQ.copy(turn(-6 * up, 7 * c * up)); o.headQ.copy(turn(14 * up)); return mix(under, o, w); }
  const keeps: Side | null = b.two ? aimSide(b) : b.guard ? 0 : null;
  // One in plate with a great weapon heaves that up before it, lays it over the edge and bears down on it, and takes it up again last of
  // all; the other arm is free of it, and does the hauling.
  const great = !!b.stout && !!b.two && !b.bare, borne = great ? smooth((p - 0.16) / 0.26) * (1 - smooth((p - 0.74) / 0.16)) : 0, press = borne * smooth((p - 0.44) / 0.2);
  if (great) { const none = () => ({ p: V(), belt: 0, to: 0, out: 0, free: 0 }); o.loose = [none(), none()]; o.loose[across(keeps!)].free = smooth((p - 0.1) / 0.22) * (1 - smooth((p - 0.74) / 0.22)); }
  for (const i of [0, 1] as Side[]) {
    if (i === keeps && great) { const arm = build.arm[i]; o.hand[i].p.set(0, 0.04 * L + arm * (0.42 * borne - 0.3 * press), 0.02 * L + arm * 0.22 * borne); o.hand[i].q.copy(turn(-16 * borne + 10 * press)); continue; }
    if (i === keeps) { o.hand[i].p.set(0, 0.04 * L, 0.02 * L); continue; }
    const shoulder = R(i === 0 ? J.ShoulderL : J.ShoulderR), hand = R(i === 0 ? J.HandL : J.HandR), arm = build.arm[i];
    // It reaches up as the other holds, then holds while the body comes up past it.
    const v = ((u + (i === 0 ? 0 : 1)) % 2 + 2) % 2, hold = keeps === null ? v : (u * 2 % 2 + 2) % 2, h = hold < 0.7 ? smooth(hold / 0.7) : 1 - (hold - 0.7) / 1.3;
    const to = shoulder.clone().add(V(-out(i) * 0.04 * arm, arm * (keeps === null ? 0.46 + 0.48 * h : 0.56 + 0.4 * h) * (1 - 0.9 * over) - 0.35 * arm * over, arm * (0.44 + 0.08 * over)));
    // (From behind it the hand comes round the shoulder, not through it.)
    o.hand[i].p.copy(to.sub(hand).multiplyScalar(b.bend ? 0.6 : 1)).x += out(i) * arm * 1.6 * (1 - w) * clamp01((shoulder.z - hand.z) / arm * 2); o.hand[i].q.copy(turn(-30 * h * (build.axis[i] ? 0.3 : 1)));
    // (In plate it swings up in front at arm's length: drawn up close past the shoulder, the elbow would whip round.)
    if (b.stout && !b.bend) o.hand[i].p.z += 0.5 * arm * (1 - w);
  }
  return mix(under, o, w);
}

/** Up over an edge no higher than itself: hands on it (motions/travel.ts holds them there), a heave from the legs, the trunk down over
 *  the edge as a foot is set on it, and up off the hands. q: 0 before it, 1 on top. */
export function vault(under: Pose, build: Build, q: number): Pose {
  const { b } = build, L = build.leg, o = rest(), k = b.stout ? 0.8 : 1, w = smooth(q / 0.1) * (1 - smooth((q - 0.86) / 0.14));
  const load = smooth(q / 0.12) * (1 - smooth((q - 0.15) / 0.12)), low = smooth((q - 0.26) / 0.2) * (1 - smooth((q - 0.62) / 0.34)), over = smooth((q - 0.34) / 0.18) * (1 - smooth((q - 0.62) / 0.3)), swing = Math.sin(Math.PI * clamp01((q - 0.2) / 0.6));
  o.hip.set(0.05 * L * swing, -0.24 * L * load - 0.44 * L * low, 0.03 * L * load - 0.1 * L * over);
  o.hipQ.copy(turn(8 * load + 30 * over * k, -9 * swing, 6 * swing)); o.chestQ.copy(turn(12 * load + 24 * over * k, 12 * swing, -5 * swing)); o.headQ.copy(turn(-14 * load - 34 * over * k, -4 * swing, 0));
  // What it carries is kept up before the chest, clear of the ground.
  for (const i of [0, 1] as Side[]) if (b.two ? i === aimSide(b) : b.guard && i === 0) { o.hand[i].p.set(-out(i) * 0.02 * L, (0.1 + 0.16 * over) * L, 0.05 * L); o.hand[i].q.copy(turn(-26 * over)); }
  return mix(under, o, w);
}

/** Down off an edge into a trench: it sinks on the leg that stays, one foot goes out and down, a hand is left on the edge as long as it reaches,
 *  and the knees take it, the one in front first. */
export function stepDown(under: Pose, build: Build, q: number): Pose {
  const { b, arm } = build, L = build.leg, o = rest(), k = b.stout ? 0.75 : 1, w = smooth(q / 0.08) * (1 - smooth((q - 0.94) / 0.06));
  const at = (r: number) => ({ sink: smooth(r / 0.26) * (1 - smooth((r - 0.4) / 0.26)), land: smooth((r - LANDED + 0.05) / 0.11) * (1 - smooth((r - LANDED - 0.06) / 0.24)) }), H = at(q), C = at(q - 0.03), N = at(q - 0.06), side = Math.sin(Math.PI * clamp01((q - 0.1) / 0.6));
  o.hip.set(0, -0.36 * L * H.sink - 0.27 * L * H.land * k, -0.07 * L * H.sink);
  o.hipQ.copy(turn(12 * H.sink + 9 * H.land, 10 * side, -4 * side)); o.chestQ.copy(turn(10 * C.sink + 13 * C.land * k, 10 * side, -5 * side)); o.headQ.copy(turn(4 * N.sink - 16 * N.land, -14 * side, 5 * side));
  for (const i of [0, 1] as Side[]) {
    const free = b.two || b.guard && i === 0 ? 0.3 : 1;
    o.hand[i].p.set(b.two ? 0 : out(i) * arm[i] * free * 0.2 * side, arm[i] * free * (0.22 * side - 0.1 * C.land), arm[i] * free * (0.12 * side + 0.16 * C.land)); o.hand[i].q.copy(turn((-10 * side + 10 * C.land) * free));
  }
  return mix(under, add(under, o), w);
}

/** A leap: sunk down with the arms back, thrown up and out, the knees drawn in, reaching for the ground, and taken by the
 *  knees, which give the faster the harder it comes down. dive: down on to someone, the weapon already going up; fall: how fast it lands. */
export function leap(under: Pose, build: Build, q: number, dive: boolean, fall: number): Pose {
  const { b, arm } = build, L = build.leg, o = rest();
  const down = smooth(q / 0.15) * (1 - smooth((q - 0.17) / 0.07)), air = smooth((q - 0.18) / 0.1) * (1 - smooth((q - 0.62) / 0.08)), deep = (b.gait === 'fours' ? 0.22 : 0.4) * L, sinks = Math.min(0.12, Math.max(0.02, deep * Math.E / Math.max(fall, 1e-3))), touched = (r: number) => (r <= LANDED ? 0 : r < LANDED + sinks ? (r - LANDED) / sinks * Math.exp(1 - (r - LANDED) / sinks) : 1 - smooth((r - LANDED - sinks) / (1 - LANDED - sinks))), land = touched(q);
  // The hips go first, the chest a moment after, the head and the hands last.
  const late = (by: number) => { const r = q - by; return { down: smooth(r / 0.15) * (1 - smooth((r - 0.17) / 0.07)), air: smooth((r - 0.18) / 0.1) * (1 - smooth((r - 0.62) / 0.08)), land: smooth((r - 0.66) / 0.1) * (1 - smooth((r - 0.78) / 0.22)) * (1 - smooth((q - 0.92) / 0.08)) }; };
  const C = late(0.025), H = late(0.055);
  o.hip.set(0, -0.34 * L * down * (b.gait === 'fours' ? 0.5 : 1) - deep * land + 0.02 * L * air, -0.05 * L * down + 0.02 * L * air);
  o.hipQ.copy(turn(17 * down + 9 * air + 14 * land)); o.chestQ.copy(turn(25 * C.down + (dive ? -6 : 7) * C.air + 22 * C.land, 5 * C.air, 0)); o.headQ.copy(turn(-22 * H.down + 8 * H.air - 24 * H.land));
  if (b.gait === 'fours') { o.hipQ.copy(turn(-14 * air + 9 * land)); o.chestQ.copy(turn(-6 * C.air + 9 * C.land)); o.headQ.copy(turn(-10 * H.down + 6 * H.air - 14 * H.land)); return add(under, o); }
  for (const i of [0, 1] as Side[]) {
    const k = b.two || b.guard && i === 0 ? 0.35 : 1, side = b.two ? 0 : out(i);
    const { down, air, land } = late(b.two ? 0.07 : 0.045 + 0.03 * i), one = i === 0 ? 1 : 0.8;   // (one arm a little after the other, and lower)
    o.hand[i].p.set(side * arm[i] * k * (0.1 * down + 0.34 * air * one + 0.16 * land), arm[i] * k * (0.06 * down + (dive ? 0.6 : 0.36) * air * one - 0.12 * land), arm[i] * k * (-0.38 * down * (b.two ? 0 : 1) + 0.14 * air + 0.24 * land));
    o.hand[i].q.copy(turn((12 * down - (dive ? 30 : 12) * air + 14 * land) * k));
  }
  return add(under, o);
}
