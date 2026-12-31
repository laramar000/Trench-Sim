import { J } from '../../rig';
import { V, clamp01, smooth, turn } from '../maths';
import { across, add, out, rest, uprightShield, type Pose, type Side } from '../pose';
import { aimSide, type Build } from './build';

// What a hit does to a figure that stays up. First the knock, which nobody chooses: the part that is struck goes, the hips come
// after it, the head is left behind and whips. Then what hurts: it folds over the wound, its knees give, a hand goes to it, what
// it carries sags. Then it gets itself together, from the feet up.

/** knock: how hard it is thrown (degrees of the chest); pain: how far it folds (0..1); clutch: whether a hand goes to the wound;
 *  flail: how far the arms are thrown; step: how far it is driven off its place (inches for a figure an inch and a half tall);
 *  steps: in how many steps (0: the feet stay). */
export interface Hurt { knock: number; pain: number; clutch: boolean; flail: number; step: number; steps: 0 | 1 | 2 }

/** How hard one figure is moved by it: plate and mass take the most of it. */
export const give = (build: Build) => (build.b.wheels ? 0.5 : build.b.stout ? 0.66 : build.b.gait === 'fours' ? 0.75 : 1);

/** The knock, over its time (0..1 of the whole): there at once, out of it through a small swing the other way. */
const shock = (s: number) => (s <= 0 ? 0 : s < 0.055 ? Math.sin(s / 0.055 * Math.PI / 2) : 1 - 1.16 * smooth((s - 0.055) / 0.27) + 0.16 * smooth((s - 0.33) / 0.25));
const ache = (s: number) => smooth((s - 0.09) / 0.2) * (1 - smooth((s - 0.5) / 0.46));

/** way: the way it is thrown, in its own frame (x to its left, z ahead); side: which shoulder is struck (1 its left, -1 its
 *  right); s: how much of the time is gone. */
export function hurt(under: Pose, build: Build, h: Hurt, way: { x: number; z: number }, side: 1 | -1, s: number): Pose {
  const { b, R, leg: L } = build, g = give(build), o = rest(), K = h.knock * g, k = shock(s), hips = shock(s - 0.03), neck = shock(s - 0.045), n = h.pain * ache(s), nHead = h.pain * ache(s - 0.03), nHand = h.pain * ache(s - 0.05);
  const shake = n * Math.sin(s * 46) * 0.5 * (1 - smooth((s - 0.3) / 0.3));   // it trembles at the worst of it
  if (b.wheels) { o.hipQ.copy(turn(way.z * K * 0.5 * k, 0, -way.x * K * 0.5 * k)); o.chestQ.copy(turn(way.z * K * 0.4 * neck, side * K * 0.2 * k, -way.x * K * 0.3 * neck)); o.hip.y = -0.01 * L * n; return add(under, o); }
  // Struck in front it goes back; from behind it is arched forward by it, the head left back.
  const pitch = way.z < 0 ? way.z * K * k : way.z * K * (0.75 * hips - 1.1 * k), roll = -way.x * K * 0.9;
  o.hipQ.copy(turn(way.z * K * 0.42 * hips + 9 * n, side * K * 0.35 * hips, roll * 0.4 * hips + 2 * side * n));
  o.chestQ.copy(turn(pitch + 23 * n + shake, side * K * 0.85 * k * (way.z < 0 ? -1 : 1) - 7 * side * n, roll * k - 5 * side * n));
  // The head stays where it was as the chest goes, then is thrown after it.
  o.headQ.copy(turn(way.z * K * (1.25 * neck - 0.9 * k) + 15 * nHead, -side * K * 0.5 * k * (way.z < 0 ? -1 : 1) + side * 8 * nHead, -way.x * K * (1.1 * neck - 0.8 * k) + 4 * side * nHead));
  if (b.gait === 'fours') return add(under, mauled(o, build, h, way, side, s, K));
  if (b.gait === 'float') o.hip.y = -L * (0.03 * k + 0.12 * n);
  else o.hip.set(way.x * 0.05 * L * hips, -L * ((0.05 + 0.002 * K) * hips * (h.steps ? 1.3 : 1) + 0.19 * n), way.z * 0.04 * L * hips);
  const lead = aimSide(b), off = across(lead), arm = build.arm, held = b.two || b.asIs || b.guard;
  // The arms are thrown out by it; what is held in both hands, and a shield, go together and less far.
  const fling = h.flail * g;
  for (const i of [0, 1] as Side[]) {
    const f = shock(s - 0.02 - 0.02 * i) * fling * (b.two ? 0.35 : b.guard && i === 0 ? 0.4 : 1), a = arm[i];
    if (b.two && i === off) continue;
    o.hand[i].p.set((b.two ? -way.x * 0.2 : out(i) * 0.4) * a * f, a * (0.3 * f - (held && i === lead ? 0.2 : 0.14) * nHand), a * (-way.z * 0.3 * f + 0.1 * nHand));
    o.hand[i].q.copy(turn(-16 * f + (held ? 17 : 12) * nHand, 0, -out(i) * 10 * f));
  }
  if (b.bend) {
    // A tower that is hit: the hull is driven over by it, and rocks from leg to leg before it stands still.
    const rock = (s1: number) => (s1 <= 0 ? 0 : smooth(s1 / 0.12) * Math.exp(-3.2 * s1) * Math.sin(s1 * 17) * (1 - smooth((s - 0.75) / 0.25))), far = (0.35 + 0.65 * h.pain) * side;
    o.hipQ.multiply(turn(0.4 * way.z * K * hips, 0, 7 * far * rock(s))); o.chestQ.multiply(turn(0.6 * way.z * K * hips, 0, 10 * far * rock(s - 0.03))); o.headQ.multiply(turn(-0.8 * way.z * K * neck, 0, 34 * far * rock(s - 0.07)));
    o.hip.x += -0.05 * L * far * rock(s);
    o.hand[1].q.multiply(turn(16 * rock(s - 0.05) * h.pain, 0, 0));
  }
  else if (b.stout && !b.gait) {
    // Plate does not fold: it is a weight that starts to go. It sinks over the leg on the side that was struck, the deeper the harder the hit, hangs there, and is heaved up again in two goes.
    const deep = h.steps === 2 ? 1 : h.steps === 1 ? 0.6 : 0.2, slips = 0.3 * smooth((s - 0.6) / 0.07) * (1 - smooth((s - 0.68) / 0.12)), w = deep * (ache(s) + slips * deep), late = deep * (ache(s - 0.05) + slips * deep);
    o.hip.y -= 0.17 * L * w; o.hip.x += 0.1 * side * L * w;
    if (b.two) o.hand[lead].p.y += 0.16 * arm[lead] * w;   // (what it carries is kept off the ground)
    o.hipQ.multiply(turn(5 * w, -9 * side * w, -7 * side * w)); o.chestQ.multiply(turn(5 * late, -10 * side * late, -10 * side * late)); o.headQ.multiply(turn(8 * late, 6 * side * late, -9 * side * late));
  }
  if (b.guard) uprightShield(o);
  const made = add(under, o);
  // A hand to where it hurts: low on the front of the trunk, on the side that was struck.
  if (h.clutch && !b.stout && !b.guard && !(b.two && b.bare)) {
    const w = smooth((s - 0.13) / 0.17) * (1 - smooth((s - 0.56) / 0.36)), hand = R(off === 0 ? J.HandL : J.HandR), pelvis = R(J.Hips);
    const belly = V(out(off) * 0.05 * arm[off] + side * 0.05 * arm[off], pelvis.y + (build.chest.y - pelvis.y) * 0.75, build.chest.z + 0.42 * arm[off]);
    made.hand[off].p.lerp(belly.sub(hand), w); made.hand[off].q.slerp(turn(-20, -out(off) * 30), w * (b.bare ? 0 : 0.6));
  }
  return made;
}

/** A beast's: it is thrown back on its haunches with its head whipped aside; then the shoulder that was struck gives way, that paw is
 *  held up off the ground and the head comes round to the wound; it sets the paw down again and shakes itself. */
function mauled(o: Pose, build: Build, h: Hurt, way: { x: number; z: number }, side: 1 | -1, s: number, K: number): Pose {
  const { b, leg: L, arm } = build, k = shock(s), hips = shock(s - 0.03), neck = shock(s - 0.045), n = h.pain * ache(s), late = h.pain * ache(s - 0.05), deep = b.ape ? 0.65 : b.hound ? 0.5 : b.low ? 0.3 : 1;   // (deep: a head that hangs low has nowhere to go)
  const limp = smooth((h.pain - 0.25) / 0.6) * smooth((s - 0.1) / 0.17) * (1 - smooth((s - 0.56) / 0.24)), off = smooth((s - 0.62) / 0.08) * (1 - smooth((s - 0.8) / 0.16)) * smooth((h.pain - 0.3) / 0.6), shake = off * Math.sin((s - 0.62) * 62), ahead = way.z < 0 ? 1 : -0.6;
  o.hip.set(way.x * 0.08 * L * hips - side * 0.07 * L * limp, -L * (0.09 * hips + 0.13 * n), way.z * 0.12 * L * hips);
  o.hipQ.copy(turn(-0.45 * K * hips * ahead + 3 * n, side * K * 0.3 * hips - 4 * side * n, -5 * side * n + 2 * shake));
  o.chestQ.copy(turn(-0.5 * K * k * ahead + 11 * n * deep, side * K * 0.8 * k - 5 * side * late, -way.x * K * 0.6 * k - 11 * side * n - 5 * shake));
  o.headQ.copy(turn(-K * 1.2 * neck * ahead + 8 * late * deep, side * K * 1.7 * neck + 30 * side * late * (1 - off), side * K * 0.8 * neck + 14 * shake));
  const i: Side = side === 1 ? 0 : 1; o.hand[i].p.set(-out(i) * 0.05, 0.3, -0.12).multiplyScalar(arm[i] * limp);
  return o;
}

/** How far off its place it is now (0..1), and each foot: whether it leads the stagger or follows. */
export function staggered(h: Hurt, s: number): { body: number; foot: (first: boolean) => { w: number; up: number } } {
  const go = (a: number, b: number) => { const q = clamp01((s - a) / (b - a)); return { w: smooth(q), up: Math.sin(Math.PI * q) }; };
  if (h.steps === 0) return { body: shock(s) * (1 - smooth((s - 0.4) / 0.3)), foot: () => ({ w: 0, up: 0 }) };
  const late = h.steps === 2, home = smooth((s - 0.55) / 0.36);
  return {
    // Carried back over the foot that catches it; with two steps it goes on after the first.
    body: Math.sin(clamp01(s / (late ? 0.26 : 0.17)) * Math.PI / 2) - home,
    foot: (first) => {
      const back = first ? go(0.72, 0.94) : go(0.54, 0.74);
      if (!late) { const out = first ? go(0.02, 0.13) : go(0.17, 0.29), far = first ? 1.35 : 0.6; return { w: far * (out.w - back.w), up: out.up + back.up }; }
      const one = first ? go(0.02, 0.11) : go(0.1, 0.21), two = first ? go(0.2, 0.31) : go(0.31, 0.4), a = first ? 0.75 : 1.15, z = first ? 1.45 : 0.85;
      return { w: a * one.w + (z - a) * two.w - z * back.w, up: one.up + two.up * (first ? 1 : 0.4) + back.up };
    },
  };
}
