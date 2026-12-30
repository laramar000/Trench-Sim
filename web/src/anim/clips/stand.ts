import { J } from '../../rig';
import { V, arc, clamp01, smooth, turn } from '../maths';
import { across, add, mix, out, rest, uprightShield, type Pose, type Side } from '../pose';
import type { Fidget } from '../styles';
import { aimSide, hasGun, type Build } from './build';
import { DOWN, bends, knelt, perform } from './act';

// Standing: breath, the weight on one leg and then the other, a look round, and now and then something to do with what it holds.
// How it stands is its faction's (styles.ts); that it is hurt, or has lost or won, shows in it until that is over.

/** What a model stands with: how badly it is hurt (0..1), its spirits, and how far they show; the parts of its breath in which it
 *  came to rest and was last disturbed (it takes up nothing new while it is busy). */
/** crouch: how far it is down where it hides; phase: where it is in its breath. */
export interface Bearing { hurt: number; mood: Mood | null; deep: number; since: number; until: number; quiet: number; crouch: number; phase: number }
export type Mood = 'shaken' | 'won' | 'lost';
export const easy = (): Bearing => ({ hurt: 0, mood: null, deep: 0, since: -Infinity, until: Infinity, quiet: 0, crouch: 0, phase: 0 });

const dice = (i: number, seed: number) => { const s = Math.sin(i * 127.1 + seed * 311.7) * 43758.5453; return s - Math.floor(s); };
/** Something that wanders between -1 and 1 and rests between: a new mark every so many seconds, reached in a share of them. */
function wander(t: number, every: number, seed: number, share: number): number {
  const mark = (i: number) => dice(i, seed) * 2 - 1, i = Math.floor(t / every), p = t / every - i;
  return mark(i) + (mark(i + 1) - mark(i)) * smooth((p - 1 + share) / share);
}

/** The hand with the weapon to a place given from its shoulder (outward, up, ahead, in arm's lengths, as the chest stands), what it
 *  holds pointed along dir (null: as it is); w: how far. The other hand keeps to a two-handed weapon by itself. */
export function hold(p: Pose, build: Build, side: Side, reach: [number, number, number], dir: [number, number, number] | null, w: number): void {
  const o = out(side), at = build.R(side === 0 ? J.ShoulderL : J.ShoulderR), hand = build.R(side === 0 ? J.HandL : J.HandR), a = build.arm[side], axis = build.axis[side]?.dir;
  p.hand[side].p.lerp(at.add(V(reach[0] * o, reach[1], reach[2]).multiplyScalar(a)).sub(hand), w);
  if (dir && axis && !build.b.bare) p.hand[side].q.slerp(arc(axis, V(dir[0] * o, dir[1], dir[2])), w);
}

/** What goes with what it holds. */
function toolkit(build: Build): Fidget[] {
  const { b } = build;
  if (b.wheels) return ['shudder'];
  if (b.gait === 'fours') return ['sniff', 'shake', 'paw', 'peer'];
  if (b.gait === 'float') return ['sway', 'peer', 'sway'];
  if (b.bare) return b.two ? ['roll', 'peer', 'roll'] : ['flex', 'roll', 'scan'];
  if (b.guard || b.cannon) return ['heft', 'scan', 'roll'];
  if (b.bow) return ['scan', 'roll'];   // (a grown bow is not turned over in the hand: its limbs would go through it)
  if (b.asIs) return ['bow', 'scan', 'roll'];
  if (b.two) return hasGun(b) ? ['inspect', 'scan', 'heft', 'roll'] : ['heft', 'scan', 'roll', 'flex'];
  return ['inspect', 'scan', 'roll'];
}
/** What a figure can do of what its faction likes to. */
const able = (build: Build, f: Fidget) => !(build.b.wheels || build.b.gait === 'fours' && !['twitch', 'peer'].includes(f) || build.b.gait === 'float' && ['roll', 'heft', 'inspect'].includes(f) || f === 'inspect' && (build.b.bare || build.b.two && !hasGun(build.b)));

const LASTS: Record<Fidget, number> = { scan: 3.6, heft: 1.7, inspect: 3.4, roll: 2, bow: 4, twitch: 0.8, peer: 2.6, flex: 2.4, sway: 5, shake: 1.2, sniff: 2.8, paw: 1.8, shudder: 1.1 };

/** One of them, q of the way through. */
function fidget(build: Build, what: Fidget, q: number, way: 1 | -1): Pose {
  const { b, leg: L, arm } = build, p = rest(), lead = aimSide(b), off = across(lead), S = (a: number, z: number, e = 0.12) => smooth((q - a) / e) * (1 - smooth((q - z + e) / e)), sin = Math.sin(Math.PI * q);
  switch (what) {
    // Over one shoulder, then the other, the weapon ready.
    case 'scan': {
      const one = S(0.02, 0.48, 0.16), two = S(0.44, 0.98, 0.2), y = way * (one - two), up = S(0, 1, 0.15);
      p.hipQ.copy(turn(0, 5 * y, 0)); p.chestQ.copy(turn(3 * up, 17 * y, 0)); p.headQ.copy(turn(-4 * up, 38 * y, 0)); p.hip.set(-0.05 * L * y, -0.03 * L * up, 0);
      if (b.two && !b.bare) p.hand[lead].p.set(0, 0.03 * arm[lead] * up, 0.08 * arm[lead] * up);
      break;
    }
    // Tosses its load higher: down with the knees, up with it, and settled.
    case 'heft': {
      const dip = S(0.02, 0.34, 0.14), up = S(0.26, 0.74, 0.14), land = S(0.6, 0.98, 0.14);
      p.hip.y = -0.07 * L * dip + 0.01 * L * up - 0.035 * L * land; p.chestQ.copy(turn(7 * dip - 5 * up + 2 * land, 0, 3 * way * up)); p.headQ.copy(turn(-4 * dip + 2 * up));
      for (const i of b.guard ? [0] : [lead]) { p.hand[i].p.set(0, arm[i] * (-0.07 * dip + 0.16 * up - 0.02 * land), 0.03 * arm[i] * up); p.hand[i].q.copy(turn(6 * dip - 9 * up)); }
      break;
    }
    // Looks over what it holds, turns it, and puts it back.
    case 'inspect': {
      const w = S(0.02, 0.96, 0.2), t = Math.sin((q - 0.2) / 0.6 * Math.PI * 2) * S(0.2, 0.8, 0.1);
      p.chestQ.copy(turn(7 * w, -8 * out(lead) * w, 0)); p.headQ.copy(turn(24 * w, 9 * out(lead) * w + 6 * t, 0)); p.hip.y = -0.02 * L * w;
      if (b.two) hold(p, build, lead, [-0.28, -0.3, 0.42], [-0.75, 0.5 + 0.12 * t, 0.42], 0.9 * w); else hold(p, build, lead, [-0.2, -0.22, 0.6], [-0.4, 0.8, 0.45], 0.9 * w);
      p.hand[lead].q.multiply(turn(0, 0, 14 * t));
      break;
    }
    // Works a stiff neck and shoulders.
    case 'roll': {
      const a = q * Math.PI * 2, w = S(0, 1, 0.2);
      p.chestQ.copy(turn((-5 * Math.cos(a) - 2) * w, 6 * way * Math.sin(a) * w, 5 * way * Math.sin(a + 0.8) * w)); p.headQ.copy(turn((6 + 11 * Math.cos(a)) * w, 0, 17 * way * Math.sin(a) * w));
      for (const i of [0, 1] as Side[]) if (!(b.two && i === off)) p.hand[i].p.set(0, arm[i] * 0.05 * Math.sin(a + i) * w, -0.04 * arm[i] * Math.cos(a) * w);
      break;
    }
    // Down with the head, what it holds brought in to the breast.
    case 'bow': {
      const w = S(0.02, 0.98, 0.24), lift = S(0.7, 1.3, 0.2) * w;
      p.hipQ.copy(turn(3 * w)); p.chestQ.copy(turn(12 * w - 6 * lift)); p.headQ.copy(turn(26 * w - 12 * lift, 0, 2 * way * w)); p.hip.y = -0.03 * L * w;
      if (!b.guard) p.hand[lead].p.set(-out(lead) * 0.12 * arm[lead] * w, 0.12 * arm[lead] * w, 0.1 * arm[lead] * w);
      if (!b.two && !b.bare && !b.guard) hold(p, build, off, [-0.42, -0.42, 0.4], null, 0.85 * w);
      break;
    }
    // Starts at something that is not there.
    case 'twitch': {
      const j = (a: number) => (q < a ? 0 : Math.exp(-(q - a) * 9) * smooth((q - a) / 0.05)), k = j(0.05), m = j(0.4);
      p.chestQ.copy(turn(-3 * k, 11 * way * k - 7 * way * m, 4 * way * k)); p.headQ.copy(turn(6 * k, 30 * way * k - 24 * way * m, 17 * way * k - 9 * way * m)); p.hip.y = -0.03 * L * (k + m);
      for (const i of [0, 1] as Side[]) if (!(b.two && i === off)) p.hand[i].p.set(out(i) * 0.03 * arm[i] * k, 0.06 * arm[i] * k, 0.05 * arm[i] * m);
      break;
    }
    // Leans out and stares at something.
    case 'peer': {
      const w = S(0.02, 0.95, 0.16), t = S(0.42, 0.95, 0.12), k = b.gait === 'fours' ? 0.5 : 1;
      p.hipQ.copy(turn(5 * w * k, 6 * way * w)); p.chestQ.copy(turn(13 * w * k, 10 * way * w, 5 * way * t)); p.headQ.copy(turn(-14 * w, 16 * way * w, 16 * way * t)); p.hip.set(0.05 * L * way * w, -0.06 * L * w, 0.05 * L * w * k);
      break;
    }
    // Opens the chest and tries its grip.
    case 'flex': {
      const w = S(0.02, 0.96, 0.22), t = Math.sin(q * Math.PI * 6) * S(0.25, 0.75, 0.1);
      p.chestQ.copy(turn(-9 * w, 4 * way * w, 2 * t)); p.headQ.copy(turn(3 * w - 3 * t, -6 * way * w, 8 * way * w));
      for (const i of [0, 1] as Side[]) { if (b.guard && i === 0 || b.two && i === off) continue; const k = b.two ? 0.4 : 1; p.hand[i].p.set(out(i) * 0.16 * arm[i] * w * k, 0.12 * arm[i] * w, -0.06 * arm[i] * w * k); p.hand[i].q.copy(turn(-10 * w + 8 * t, 0, -out(i) * 12 * w * k)); }
      break;
    }
    case 'sway': {
      const a = q * Math.PI * 4, w = sin;
      p.hip.x = 0.09 * L * way * Math.sin(a) * w * (b.gait === 'float' ? 1.5 : 1); p.hipQ.copy(turn(0, 5 * way * Math.sin(a) * w, 5 * way * Math.sin(a) * w)); p.chestQ.copy(turn(0, 8 * way * Math.sin(a - 0.6) * w, -8 * way * Math.sin(a - 0.5) * w)); p.headQ.copy(turn(6 * w, 0, 13 * way * Math.sin(a - 1) * w));
      if (!b.two && !b.guard && !b.asIs) for (const i of [0, 1] as Side[]) p.hand[i].p.set(out(i) * 0.1 * arm[i] * w, (0.1 + 0.08 * Math.sin(a + i * 2)) * arm[i] * w, 0);
      break;
    }
    // As a dog does, from the head back.
    case 'shake': {
      const a = q * Math.PI * 2 * 5, w = sin;
      p.headQ.copy(turn(8 * w, 0, 26 * Math.sin(a) * w)); p.chestQ.copy(turn(3 * w, 0, 13 * Math.sin(a - 0.9) * w)); p.hipQ.copy(turn(0, 0, 7 * Math.sin(a - 1.8) * w)); p.hip.y = -0.04 * L * w;
      break;
    }
    case 'sniff': {
      const w = S(0.02, 0.96, 0.18), n = Math.sin(q * Math.PI * 2 * 7) * S(0.2, 0.8, 0.1);
      p.hip.y = -0.05 * L * w; p.chestQ.copy(turn(9 * w, 8 * way * Math.sin(q * Math.PI * 2) * w)); p.headQ.copy(turn(17 * w + 3 * n, 20 * way * Math.sin(q * Math.PI * 2) * w));
      break;
    }
    // Rakes the ground with one claw.
    case 'paw': {
      const w = S(0, 1, 0.15), i: Side = way > 0 ? 0 : 1, r = (q * 2.5) % 1, back = r > 0.4;
      p.chestQ.copy(turn(3 * w, 0, 5 * out(i) * w)); p.headQ.copy(turn(12 * w, 8 * out(i) * w));
      p.hand[i].p.set(0, arm[i] * (back ? 0.02 : 0.02 + 0.12 * Math.sin(r / 0.4 * Math.PI)) * w, arm[i] * (back ? 0.16 - 0.3 * smooth((r - 0.4) / 0.6) : -0.14 + 0.3 * smooth(r / 0.4)) * w);
      break;
    }
    case 'shudder': p.chestQ.copy(turn(0.7 * Math.sin(q * 60) * sin, 0, 0.9 * Math.sin(q * 47) * sin)); p.hip.y = 0.004 * L * Math.sin(q * 71) * sin; break;
  }
  return p;
}

/** Sculpted on a knee, or too short of leg to stand up from. */
const kneels = (build: Build) => Math.min(build.R(J.KneeL).y, build.R(J.KneeR).y) < build.leg * 0.3;
/** How often a foot is moved as it stands (seconds, before its nature), and how long a step takes. */
const EVERY = 6.5, STEP = 0.62;
/** One foot after the other is picked up and set down a little elsewhere. foot: which goes now, at: how far it has come. */
function shuffle(build: Build, t: number): { foot: number; at: number; i: number; from: number } {
  const every = EVERY / build.style.restless, i = Math.floor(t / every), n = build.b.gait === 'fours' ? 4 : 2, from = (i + 0.1 + 0.55 * dice(i, 21)) * every;
  return { foot: ((i % n) + n) % n, at: (t - from) / STEP, i, from };
}
/** Where a foot (2 and 3: the paws) is off its place as it stands, in shares of the leg and in degrees: moved now and then, and down on
 *  a knee where it hides. leads: the one in front. */
export function footing(build: Build, i: number, leads: boolean, now: Bearing): { x: number; z: number; yaw: number; lift: number; heel: number; flat: number } {
  const { b, style, leg } = build, o = { x: 0, z: 0, yaw: 0, lift: 0, heel: 0, flat: 0 };
  if (b.wheels || b.gait === 'float') return o;
  const n = b.gait === 'fours' ? 4 : 2, k = clamp01((1 - now.quiet) * (1 - now.crouch) * 1.6 - (leads ? 0 : 0.6));
  if (now.phase !== 0 && k > 0) {
    const s = shuffle(build, now.phase / 1.5), slot = s.i - ((s.i - i) % n + n) % n, size = Math.min(1, (b.stride ?? 1)) * (n === 4 ? 0.7 : 1);
    // From the stride it is sculpted in it comes to stand on both feet, more or less, one a little ahead.
    const hip = build.R(i === 0 ? J.HipL : J.HipR), at = build.R(i === 0 ? J.FootL : J.FootR), up = n === 4 || kneels(build) ? 0 : 1;
    const mark = (j: number) => { const e = up * (0.62 + 0.38 * dice(j, 25)); return { e, x: out(i % 2 as Side) * (0.07 * dice(j, 22) - 0.01) * style.shift * size + e * (hip.x * 1.06 - at.x) * 0.6 / leg, z: 0.16 * (dice(j, 23) - 0.5) * size + e * (hip.z - 0.03 * leg - at.z + (leads ? 0.1 : -0.1) * leg) / leg, yaw: out(i % 2 as Side) * (20 * dice(j, 24) - 4) * size }; };
    const was = mark(slot - n), is = mark(slot), q = slot === s.i ? clamp01(s.at) : 1, w = smooth(q), of = (a: number, z: number) => (a + (z - a) * w) * k;
    o.x = of(was.x, is.x); o.z = of(was.z, is.z); o.yaw = n === 4 ? 0 : of(was.yaw, is.yaw); o.flat = of(was.e, is.e); o.lift = 0.1 * Math.sin(Math.PI * q) * k + 0.05 * Math.sin(Math.PI * k); o.heel = 16 * Math.sin(Math.PI * q) * (1 - q) * k;
  }
  if (now.crouch > 0 && !b.gait) { const by = bends(b), f = knelt(now.crouch, leads); o.z += f.z * by; o.lift += f.lift * 0.2; o.heel += f.heel * by; }
  return o;
}

export function stand(build: Build, phase: number, now: Bearing): Pose {
  const p = easyStand(build, phase, now);
  return now.crouch > 0 ? mix(p, perform(p, build, DOWN, 0, 1), smooth(now.crouch)) : p;
}
function easyStand(build: Build, phase: number, now: Bearing): Pose {
  const { b, style, leg } = build, p = rest();
  if (phase === 0) return p;
  const t = phase / 1.5, float = b.gait === 'float', fours = b.gait === 'fours', hurt = b.wheels ? 0 : now.hurt * (1 - 0.55 * now.quiet), low = now.mood === 'lost' ? now.deep : 0, afraid = now.mood === 'shaken' ? now.deep : 0, won = now.mood === 'won' ? now.deep : 0;
  // In: quicker; out: slower, with a rest at the bottom. Short of breath: quicker over it.
  const pant = Math.max(hurt * 0.8, afraid), slow = Math.sin(phase + 0.35 * Math.cos(phase)), breath = slow * (1 - 0.6 * pant) + Math.sin(phase * 2.3) * 0.75 * pant;
  // (Off the foot that is about to go.)
  const go = shuffle(build, t), off1 = b.gait ? 0 : smooth((go.at + 0.9) / 0.8) * (1 - smooth((go.at - 1.1) / 1.2)) * (1 - now.quiet);
  const side = wander(t, 6.3, 1, 0.3) * style.shift * (1 - 0.6 * hurt) * (1 - off1) - out(go.foot % 2 as Side) * off1, look = wander(t, 4.7, 2, 0.17) * (1 - 0.6 * Math.max(hurt, low)) + (afraid > 0 ? wander(t, 1.7, 5, 0.12) * afraid * 0.9 : 0), nod = wander(t, 7.9, 3, 0.2);
  // Out of a fidget's window nothing is begun; one that is broken off fades with what disturbs it.
  const every = 8.5 / style.restless, i = Math.floor(t / every), habits = [...style.habits.filter((h) => able(build, h)), ...toolkit(build)], what = habits[Math.floor(Math.pow(dice(i, 11), 1.4) * habits.length)];
  const begins = (i + dice(i, 12) * 0.35 + 0.15) * every, q = (t - begins) / LASTS[what], does = q > 0 && q < 1 && begins * 1.5 > now.since && begins * 1.5 < now.until ? (1 - now.quiet) * (1 - now.crouch) * (1 - 0.75 * Math.max(hurt, low, afraid)) : 0;
  const own = does > 0 ? fidget(build, what, q, dice(i, 13) < 0.5 ? 1 : -1) : null, done = (o: Pose) => (own ? add(o, does < 1 ? mix(rest(), own, does) : own) : o);
  if (b.wheels) { p.chestQ.copy(turn(-0.6 * breath, 0.8 * look, 0)); return done(p); }   // (iron: it only throbs)
  if (float) {
    p.hip.set(0.03 * leg * Math.sin(t * 0.7), 0.1 * leg + 0.06 * leg * Math.sin(t * 1.15) - 0.12 * leg * Math.max(hurt, low) + 0.08 * leg * won, 0.02 * leg * Math.sin(t * 0.53 + 1));
    p.hipQ.copy(turn(1.2 * Math.sin(t * 0.8 + 1) + 5 * hurt, 2.5 * side, 1.6 * Math.sin(t * 0.7 + 0.6) + 5 * hurt));
    p.chestQ.copy(turn(-2.4 * breath * style.breath + 1.5 + style.stoop * 0.5 + 12 * hurt + 9 * low + 7 * afraid - 5 * won, 5 * look, -1.4 * Math.sin(t * 0.7) + 5 * hurt));
    p.headQ.copy(turn(2 * nod + style.chin + 9 * hurt + 15 * low - 5 * won, 14 * look, 2.5 * side));
    return done(p);
  }
  if (fours) {
    p.hip.set(0.03 * leg * side, -0.016 * leg * breath - leg * (0.1 * hurt + 0.08 * low + 0.09 * afraid), -0.05 * leg * afraid);
    p.hipQ.copy(turn(0, 1.5 * side, 2 * side + 5 * hurt)); p.chestQ.copy(turn(-2.2 * breath * style.breath + 5 * hurt - 4 * won, 4 * look, 4 * hurt)); p.headQ.copy(turn(5 * nod + 12 * Math.max(hurt, low) - 10 * won, 16 * look, 4 * side));
    return done(p);
  }
  // On both feet it stands taller than in its stride.
  const ease = kneels(build) ? 0 : (footing(build, 0, true, now).flat + footing(build, 1, false, now).flat) / 2, tall = ease * Math.min(0.3, Math.max(-0.05, 0.985 * leg - (build.R(J.HipL).y + build.R(J.HipR).y) / 2));
  // The weight over one leg: that hip out and up, the shoulders level against it.
  const favour = dice(build.arm[0] * 97, 4) < 0.5 ? 1 : -1, tremble = afraid * Math.sin(phase * 17) * 0.7;
  p.hip.set(leg * (0.085 * side + 0.05 * favour * hurt), leg * (-0.028 * Math.abs(side) + 0.005 * breath - 0.085 * hurt - 0.075 * afraid - 0.05 * low) + tall, leg * (0.008 * nod - 0.03 * hurt - 0.03 * afraid));
  p.hipQ.copy(turn(4 * hurt + 3 * afraid, 4 * side, 4.2 * side + 3 * favour * hurt));
  p.chestQ.copy(turn(-3.6 * breath * style.breath + 1.5 * nod + style.stoop + 15 * hurt + 11 * low + 10 * afraid - 6 * won, 7 * look - 2 * side - 6 * favour * hurt, -4.8 * side + 5 * favour * hurt + tremble));
  p.headQ.copy(turn(2.6 * breath * style.breath + 5 * nod + style.chin + 7 * hurt + 21 * low - 12 * afraid - 5 * won, 26 * look, 1.2 * side + 3 * favour * hurt + tremble));
  const heavy = b.two ? 0.5 : 1, lead = aimSide(b), off = across(lead);
  for (const i of [0, 1] as Side[]) {
    if (b.guard && i === 0) { p.hand[0].p.set(0, 0.006 * breath - 0.05 * build.arm[0] * Math.max(hurt, low) + 0.12 * build.arm[0] * afraid, 0.004 * nod); continue; }
    p.hand[i].p.set(0, 0.018 * leg * breath * heavy, 0.012 * leg * nod * heavy);
    p.hand[i].q.copy(turn(1.8 * nod * heavy - 0.8 * breath, 0, 1.2 * side * out(i) * heavy));
  }
  // What it carries sinks as it tires or gives up, and is drawn in when it is afraid.
  const sag = Math.max(0.8 * hurt, low), high = build.R(lead === 0 ? J.HandL : J.HandR).y > build.R(lead === 0 ? J.ShoulderL : J.ShoulderR).y;
  if (!b.bare && !b.two && !b.asIs && !hasGun(b)) hold(p, build, lead, [0.12, -0.72, 0.34], [0.25, 0.1, 0.95], 0.9 * Math.max(sag, 0.5 * afraid));
  else if (!b.bare) { p.hand[lead].p.add(V(-out(lead) * 0.08 * afraid, (b.asIs && high ? -0.55 : -0.2) * sag + 0.06 * afraid, 0.05 * sag - 0.05 * afraid).multiplyScalar(build.arm[lead])); p.hand[lead].q.multiply(turn((b.asIs ? 7 : 17) * sag)); }
  else if (!b.two) for (const i of [0, 1] as Side[]) p.hand[i].p.add(V(-out(i) * 0.1 * afraid, -0.05 * sag + 0.2 * afraid, 0.08 * sag + 0.15 * afraid).multiplyScalar(build.arm[i]));
  // A hand kept on the wound.
  if (hurt > 0 && !b.two && !b.guard && !b.stout) {
    const w = smooth(hurt * 1.6) * (1 - now.quiet), hips = build.R(J.Hips), at = V(out(off) * 0.02 * build.arm[off], hips.y + (build.chest.y - hips.y) * 0.62, build.chest.z + 0.34 * build.arm[off]);
    p.hand[off].p.lerp(at.sub(build.R(off === 0 ? J.HandL : J.HandR)), w);
  }
  if (b.guard) uprightShield(p);
  return done(p);
}
