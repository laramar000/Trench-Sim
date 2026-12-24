import * as THREE from 'three';
import { J, type Rig } from './rig';
import { Dangle, Skirt, cutSkirt, weld, type Cut, type Hung } from './cloth';
import type { Foot } from './gait';

// Hand-made motions (walk and run, aiming and firing, blows, throws, breathing) laid over each figure's own rest pose.
// A pose is a small set of handles: hips, chest, head, the two hands (with what they hold) and the feet; the arms and legs
// reach for them (two-bone IK), so a two-handed weapon stays in both hands whatever pose the figure was sculpted in.
// Display only: a motion ends at the rest pose and never moves the model on the table.

const RAD = Math.PI / 180;
const V = (x = 0, y = 0, z = 0) => new THREE.Vector3(x, y, z);
const Q = () => new THREE.Quaternion();
const clamp01 = (p: number) => Math.min(1, Math.max(0, p));
const smooth = (p: number) => { const c = clamp01(p); return c * c * (3 - 2 * c); };
/** A turn from pitch (positive: forward), yaw (positive: to the figure's left) and roll, in degrees. */
const turn = (pitch: number, yaw = 0, roll = 0) => Q().setFromEuler(new THREE.Euler(pitch * RAD, yaw * RAD, roll * RAD, 'YXZ'));

type Side = 0 | 1;   // 0 the figure's left hand, 1 its right
const out = (side: Side) => (side === 0 ? 1 : -1);   // the figure faces +z, so its left is +x

/** How a figure carries itself. Everything not said: right hand, one-handed, a chopping blow, an ordinary stride. */
interface Bearing {
  /** The hand that leads a blow and the one that aims (the right unless said). */
  strike?: Side; aim?: Side;
  /** The hand that throws a grenade (the one that does not aim, unless that carries a shield or the like). */
  lob?: Side;
  /** One weapon in both hands: the other hand stays on it. */
  two?: boolean;
  /** A blow: swung overhead, cut across with an edge, whipped round (a flail), heaved over the shoulder (a head too broad to
   *  swing over), thrust, or clawed. low: a thrust that comes down on smaller folk. */
  blow?: 'chop' | 'slash' | 'lash' | 'heave' | 'stab' | 'claw'; low?: boolean;
  /** What a shot is for one that holds no gun: fire or light sent from what it holds, or a stone hurled by the free hand. */
  fling?: Fling;
  /** A shot, by what the figure holds. A gun: a long one to the shoulder, a heavy one from the hip, a pistol with that arm
   *  alone. No gun: a cast (the arm, or both, winds up and is flung forward and up, with no kick), or only a heave of the body. */
  shot?: 'shoulder' | 'hip' | 'arm' | 'cast' | 'none';
  /** In a cast, what is held keeps its own way up (else it is swung upright, never levelled at the target). */
  asIs?: boolean;
  /** Goes on all fours, or glides without steps. */
  gait?: 'fours' | 'float';
  /** Share of the ordinary stride (long robes, short legs) and of a blow's reach. */
  stride?: number; swing?: number;
  /** The weapon's axis found from its shape points the wrong way, or is hidden by what hangs on it (then given). */
  flip?: boolean; dir?: [number, number, number];
  /** Carries a shield or board in the left hand: held out clear of the legs. */
  guard?: boolean;
  /** Claws and gauntlets are part of the arm, not held. */
  bare?: boolean;
}

const BEARINGS: Record<string, Bearing> = {
  'assault-beast': { fling: 'hurl', gait: 'fours', blow: 'claw', shot: 'none', bare: true },
  'barbed-wire-banshee': { fling: 'fire', gait: 'float', blow: 'stab', shot: 'cast' },
  'blind-marksman': { two: true, blow: 'stab', shot: 'shoulder' },
  'bombard-witch': { fling: 'fire', gait: 'float', shot: 'cast', asIs: true },
  'brand-sworn-heavy-infantry': { fling: 'fire', two: true, shot: 'cast', flip: true },
  castigator: { fling: 'light', blow: 'lash', lob: 1, guard: true, shot: 'cast', asIs: true, stride: 0.8 },
  chorister: { fling: 'fire', blow: 'claw', shot: 'cast', asIs: true, aim: 0, stride: 0.6 },
  'combat-engineer': { two: true, blow: 'stab', shot: 'shoulder' },
  'combat-medic': { shot: 'arm' },
  'ecclesiastic-prisoner': { fling: 'hurl', lob: 1, two: true, blow: 'stab', shot: 'none', bare: true, stride: 0.4 },   // both hands locked in the board
  'goetic-warlock': { fling: 'fire', blow: 'claw', shot: 'cast', bare: true, stride: 0.8 },
  'heretic-priest': { fling: 'fire', strike: 0, flip: true, shot: 'cast', asIs: true, stride: 0.7 },
  'heretic-trooper': { two: true, blow: 'stab', shot: 'shoulder' },
  'holy-warrior': { fling: 'light', two: true, shot: 'cast' },
  lieutenant: { fling: 'hurl', blow: 'slash', shot: 'cast' },
  'mechanized-heavy-infantry': { two: true, blow: 'stab', low: true, shot: 'hip', stride: 0.8 },
  'night-commando': { fling: 'hurl', blow: 'claw', shot: 'cast', bare: true },
  'reliquary-walker': { fling: 'light', lob: 1, shot: 'none', swing: 0.7 },
  rifleman: { two: true, blow: 'stab', shot: 'shoulder' },
  'sanctified-giant': { fling: 'light', two: true, shot: 'cast', dir: [-0.76, 0.62, 0.15] },
  'scripture-guardian': { fling: 'light', lob: 1, strike: 0, shot: 'cast', asIs: true, stride: 0.5, swing: 0.7 },
  shield: { fling: 'hurl', lob: 1, guard: true, shot: 'cast' },
  'shock-trooper': { fling: 'hurl', two: true, shot: 'cast' },
  'sin-eater': { fling: 'hurl', blow: 'heave', two: true, shot: 'cast', flip: true, stride: 0.8 },
  skirmisher: { two: true, blow: 'stab', shot: 'shoulder' },
  standard: { fling: 'light', two: true, flip: true, blow: 'stab', shot: 'none', strike: 0, aim: 0 },
  'stigmatic-nun': { strike: 0, blow: 'slash', shot: 'arm', stride: 0.7 },
  'trench-cleric': { lob: 1, shot: 'arm', stride: 0.8 },
  'trench-pilgrim': { two: true, blow: 'stab', shot: 'shoulder' },
  'war-prophet': { fling: 'light', flip: true, shot: 'cast', asIs: true, stride: 0.7, swing: 0.8 },
  wretched: { fling: 'hurl', lob: 0, shot: 'cast', asIs: true, aim: 0 },
  yeoman: { two: true, blow: 'stab', shot: 'shoulder' },
};

export type Fling = 'fire' | 'light' | 'hurl';

interface Hold { p: THREE.Vector3; q: THREE.Quaternion }
/** The handles, all as differences from rest. Hands (and what they hold) are in the chest's frame. (The feet: gait.ts.) */
interface Pose { hip: THREE.Vector3; hipQ: THREE.Quaternion; chestQ: THREE.Quaternion; headQ: THREE.Quaternion; hand: [Hold, Hold] }

const rest = (): Pose => ({ hip: V(), hipQ: Q(), chestQ: Q(), headQ: Q(), hand: [{ p: V(), q: Q() }, { p: V(), q: Q() }] });

function mix(a: Pose, b: Pose, w: number): Pose {
  if (w <= 0) return a;
  if (w >= 1) return b;
  const hold = (i: Side): Hold => ({ p: a.hand[i].p.clone().lerp(b.hand[i].p, w), q: a.hand[i].q.clone().slerp(b.hand[i].q, w) });
  return {
    hip: a.hip.clone().lerp(b.hip, w), hipQ: a.hipQ.clone().slerp(b.hipQ, w), chestQ: a.chestQ.clone().slerp(b.chestQ, w), headQ: a.headQ.clone().slerp(b.headQ, w),
    hand: [hold(0), hold(1)],
  };
}

/** One motion on the clock: it begins at t0, fires or lands at hit and is back at rest by t1. */
export interface Act { kind: 'shoot' | 'strike' | 'throw'; t0: number; hit: number; t1: number }
/** A walk under way: phase in steps (half cycles) times pi, a left step ending on every even one; weight fading it in and
 *  out, run 0 (walk) to 1 (charge), and how much of the time both feet are off the ground (0..1). */
export interface Walk { phase: number; weight: number; run: number; flight: number }
/** The feet now, in the world, and the way from there into the skeleton's space. */
export interface Ground { feet: Foot[]; level: number; into: THREE.Matrix4; turn: THREE.Quaternion; scale: number }

/** The actions an update's beats bring: when each begins, lands and is over. soonest is the first moment it may begin. */
export function actOf(beat: { kind: string; t0: number; seconds: number }, planned: number, soonest: number): Act | null {
  // The engine's own length for the beat: how much shorter it came (Fast, a long update) is how much shorter the rest is.
  const full: Record<string, number> = { MuzzleFlash: 0.08, Flame: 0.35, Lunge: 0.25, Lob: 0.45 };
  if (!(beat.kind in full)) return null;
  const pace = Math.min(1, Math.max(0.35, planned / full[beat.kind])) * (beat.seconds / Math.max(planned, 1e-6));
  const kind = beat.kind === 'Lunge' ? 'strike' : beat.kind === 'Lob' ? 'throw' : 'shoot';
  const hit = beat.kind === 'Lunge' ? beat.t0 + beat.seconds * 0.48 : beat.t0;
  return { kind, hit, t0: Math.max(soonest, hit - (kind === 'shoot' ? 0.26 : 0.32) * pace), t1: hit + (beat.kind === 'Flame' ? 0.95 : 0.62) * pace };
}

/** Steps: each covers this share of the figure's height, or more so that there are at most so many a second. */
export const STEP = { length: 0.5, most: 7 };

type Clip = { at: number; pose: Pose }[];
/** A foot as sculpted: the ankle, the turn that sets it flat on its sole, the way its toes point, and the ball's distance. */
interface Sole { ankle: THREE.Vector3; flat: THREE.Quaternion; toe: THREE.Vector3; ball: number; high: number }
interface Shape { axis: ({ dir: THREE.Vector3; back: number; front: number } | null)[]; clips: Map<string, Clip>; soles: [Sole, Sole]; cut: Cut | null; hung: Hung | null }
interface Key { chest: THREE.Quaternion; hipQ: THREE.Quaternion; hip: THREE.Vector3; reach: THREE.Vector3; dir: THREE.Vector3 | null; at: number }

export class Mover {
  private readonly b: Bearing;
  private readonly R: (j: number) => THREE.Vector3;
  private readonly chest: THREE.Vector3;
  private readonly arm: [number, number];
  private readonly leg: number;
  /** Where the weapon of each hand points at rest, and how far it runs behind and ahead of the hand. */
  private readonly axis: Shape['axis'];
  private readonly clips: Map<string, Clip>;
  private readonly soles: [Sole, Sole];
  readonly skirt: Skirt | null;
  /** What hangs from the weapon on a chain or a cord. */
  readonly dangle: Dangle | null;
  private clock = 0;

  constructor(private readonly rig: Rig, figure: THREE.Object3D, file: string, space: THREE.Object3D) {
    const name = file.replace(/^.*\//, '').replace(/\.glb$/, '');
    this.b = BEARINGS[name] ?? {};
    this.R = (j) => rig.jointRest(j);
    this.chest = rig.chestRest();
    const far = (a: number, b: number, c: number) => this.R(a).distanceTo(this.R(b)) + this.R(b).distanceTo(this.R(c));
    this.arm = [far(J.ShoulderL, J.ElbowL, J.HandL), far(J.ShoulderR, J.ElbowR, J.HandR)];
    this.leg = (far(J.HipL, J.KneeL, J.FootL) + far(J.HipR, J.KneeR, J.FootR)) / 2;
    // Worked out once per loaded figure: every redraw makes new clones of it, which share the shapes and this.
    let shape: Shape | undefined, first: THREE.BufferGeometry | null = null;
    figure.traverse((o) => { const mesh = o as THREE.SkinnedMesh; if (!first && mesh.isSkinnedMesh) { first = mesh.geometry; shape = mesh.geometry.userData.shape as Shape | undefined; } });
    if (!shape) {
      if (name !== 'mechanized-heavy-infantry') freeArms(figure, this.R, this.chest, name, !!this.b.bare);   // (its file binds each plate whole)
      const soles = standFeet(figure, this.R, name), pair = (a: number, b: number): [THREE.Vector3, THREE.Vector3] => [this.R(a), this.R(b)];
      const cut = cutSkirt(figure, name, { hip: pair(J.HipL, J.HipR), knee: pair(J.KneeL, J.KneeR), ankle: [soles[0].ankle.clone(), soles[1].ankle.clone()], chest: this.chest.clone() }, BONES);
      shape = { axis: holdWeapons(figure, name, [this.R(J.HandL), this.R(J.HandR)], this.b), clips: new Map(), soles, cut, hung: hangLoose(figure, name) };
      if (first) (first as THREE.BufferGeometry).userData.shape = shape;
    }
    this.axis = shape.axis; this.clips = shape.clips; this.soles = shape.soles;
    this.skirt = shape.cut ? new Skirt(shape.cut, figure, space) : null;
    this.dangle = shape.hung ? new Dangle(shape.hung, figure, space) : null;
  }

  /** How it steps, in its own units: whether it does at all, where each foot is set under the body (the hands too, on all
   *  fours), how far the body passes over a foot that is down, a step's share of the usual, and how high a foot is picked up. */
  gait(run: number): { floats: boolean; rest: THREE.Vector3[]; under: THREE.Vector3[]; hold: number; step: number; lift: number } {
    const b = this.b, k = b.stride ?? 1, fours = b.gait === 'fours', L = this.leg, rest = [this.soles[0].ankle.clone(), this.soles[1].ankle.clone()];
    const under = rest.map((a, i) => { const hip = this.R(i === 0 ? J.HipL : J.HipR); return fours ? a.clone() : V(a.x + (hip.x - a.x) * 0.5, 0, hip.z - 0.05 * L); });
    if (fours) { const mid = (rest[0].z + rest[1].z) / 2; under.forEach((u) => { u.z = mid; }); for (const j of [J.HandL, J.HandR]) { const h = this.R(j); rest.push(h); under.push(V(h.x, 0, (this.R(J.HandL).z + this.R(J.HandR).z) / 2)); } }
    return { floats: b.gait === 'float', rest, under, hold: L * (0.68 + 0.1 * run) * (fours ? 0.7 : Math.pow(k, 0.7)), step: fours ? 1 : Math.pow(k, 0.7), lift: L * (0.2 + 0.1 * run) * Math.pow(k, 1.7) };
  }

  private strikeSide(): Side { return this.b.strike ?? 1; }
  private aimSide(): Side { return this.b.aim ?? 1; }
  private shotKind(): NonNullable<Bearing['shot']> { return this.b.shot ?? 'cast'; }
  /** Whether it holds a gun: only then does a shot kick, throw out a case or leave from the weapon's tip. */
  get gun(): boolean { const s = this.shotKind(); return s !== 'cast' && s !== 'none'; }

  /** What it sends in place of a bullet (null: it holds a gun). */
  get fling(): Fling | null { return this.gun ? null : this.b.fling ?? 'hurl'; }
  private lobSide(): Side { return this.b.lob ?? ((this.aimSide() === 0 ? 1 : 0) as Side); }

  /** Poses the figure: breathing, then the walk, then the actions under way at moment t, each laid over the one before. */
  pose(t: number, walk: Walk | null, acts: Act[], breath: number, ground: Ground | null = null): void {
    this.clock = t;
    let p = this.breathe(breath);
    if (walk && walk.weight > 0) p = mix(p, this.stride(walk), walk.weight);
    for (const a of acts) {
      if (t <= a.t0 || t >= a.t1) continue;
      if (a.kind === 'shoot' && this.fling !== 'hurl') p = this.shoot(p, a, t);
      else {
        const clip = a.kind === 'strike' ? this.clip('strike') : this.clip('throw');
        // The clip's clock: 0 the wind-up reached, 1 the blow landing, 2 the follow-through; faded in from what went before.
        const lead = a.hit - a.t0, wound = a.t0 + lead * 0.55, tail = a.t1 - a.hit;
        const c = t < wound ? 0 : t < a.hit ? Math.pow((t - wound) / (a.hit - wound), 1.6) : 1 + Math.sin(clamp01((t - a.hit) / (tail * 0.35)) * Math.PI / 2);
        p = mix(p, play(clip, c), smooth((t - a.t0) / Math.max(lead * 0.55, 1e-6)) * (1 - smooth((t - a.hit - tail * 0.35) / (tail * 0.65))));
      }
    }
    this.solve(p, ground, walk ? walk.weight * (0.4 + 0.6 * walk.run) : 0);
  }

  /** Where the aimed gun's muzzle is now, in the world (null: no gun held to aim). */
  muzzle(): THREE.Vector3 | null {
    const side = this.aimSide(), axis = this.axis[side];
    if (!axis || !this.gun) return null;
    return this.rig.carried(side === 0 ? J.HandL : J.HandR, this.R(side === 0 ? J.HandL : J.HandR).add(axis.dir.clone().multiplyScalar(axis.front)));
  }

  /** The hand that throws, now, in the world. */
  hand(side: Side = this.lobSide()): THREE.Vector3 { const j = side === 0 ? J.HandL : J.HandR; return this.rig.carried(j, this.R(j)); }

  /** Where what it flings leaves from, now, in the world: the hand, the tip of what it holds, a maw or a shrine. */
  source(): THREE.Vector3 {
    const side = this.aimSide(), axis = this.axis[side], b = this.b;
    if (this.fling === 'hurl') return this.hand();
    if (b.shot === 'none' && !b.two) return this.rig.carried(J.Neck, this.R(J.Neck).lerp(this.chest, 0.3).add(V(0, 0, this.arm[side] * 0.5)));
    if (!axis || b.bare || b.gait === 'float' && b.asIs || Math.max(axis.front, -axis.back) < this.arm[side] * 0.3) return this.hand(side);
    const j = side === 0 ? J.HandL : J.HandR;
    return this.rig.carried(j, this.R(j).add(axis.dir.clone().multiplyScalar(axis.front)));
  }

  // Breathing: the chest swells and settles a little, the head keeps level.
  private breathe(phase: number): Pose {
    const p = rest();
    if (phase === 0) return p;
    const s = Math.sin(phase), float = this.b.gait === 'float';
    p.chestQ.copy(turn(-1.3 * s, 0.8 * Math.sin(phase * 0.5)));
    p.headQ.copy(turn(1.1 * s, 0.9 * Math.sin(phase * 0.37)));
    p.hip.y = float ? 0.012 * s : 0.004 * s;
    return p;
  }

  // The stride of the body: the hips rise and fall with the steps and turn with the leading leg, the shoulders turn against
  // them, free arms swing. (The feet themselves are set down in the world: gait.ts.)
  private stride({ phase, run, flight }: Walk): Pose {
    const p = rest(), b = this.b, k = b.stride ?? 1, s = Math.sin(phase), c = Math.cos(phase);
    if (b.gait === 'float') {
      p.hipQ.copy(turn(7 + 5 * run, 0, 2.5 * s)); p.chestQ.copy(turn(4, 5 * s)); p.headQ.copy(turn(-8, -4 * s));
      p.hip.y = 0.02 * Math.sin(phase * 2);
      return p;
    }
    const L = this.leg, fours = b.gait === 'fours';
    const hipY = (this.R(J.HipL).y + this.R(J.HipR).y) / 2;
    const rise = fours ? 0 : Math.min(0.26, Math.max(-0.05, (0.92 - 0.04 * run) * L - hipY));   // a kneeling or crouching figure gets up to run
    // Walking it is highest over the foot that is down; running it is lowest there and highest in the air.
    p.hip.set(0, rise + L * k * Math.cos(phase * 2) * (-0.018 + (0.04 + 0.1 * flight) * Math.min(1, flight * 3)), 0);
    p.hipQ.copy(turn(fours ? 3 * Math.sin(phase * 2) : 5 + 3 * run, fours ? 0 : -7 * k * c, 2.5 * k * s));
    p.chestQ.copy(turn(fours ? -5 * Math.sin(phase * 2) : 6 + 4 * run, fours ? 0 : 15 * k * c, -3.5 * k * s));
    p.headQ.copy(turn(fours ? 0 : -8 - 5 * run, fours ? 0 : -8 * k * c, 1 * k * s));
    if (fours) return p;
    for (const i of [0, 1] as Side[]) {
      const fore = i === 0 ? -c : c;   // the arm swings against its own leg
      if (b.two) {
        p.hand[i].q.copy(turn(4 * Math.sin(phase * 2), 0)); p.hand[i].p.set(0, 0.012 * Math.sin(phase * 2 + 1), 0);
      } else {
        const swing = this.arm[i] * (this.axis[i] ? 0.1 : 0.3) * k * fore;
        p.hand[i].p.set(0, Math.abs(swing) * 0.35, swing);
        if (b.guard && i === 0) { p.hand[0].p.set(0, 0.05, 0.1); p.hand[0].q.copy(turn(-10)); continue; }
        p.hand[i].q.copy(turn(-14 * k * fore * (this.axis[i] ? 0.5 : 1), 0));
      }
    }
    return p;
  }

  // A gun: up to the aim, a sharp kick at the shot that settles, and down again. No gun: wound up, flung forward as the shot
  // leaves, held a moment and down again.
  private shoot(under: Pose, a: Act, t: number): Pose {
    const clip = this.clip('shoot'), lead = a.hit - a.t0, up = smooth((t - a.t0) / Math.max(lead * (this.gun ? 0.85 : 0.6), 1e-6));
    const after = t - a.hit, tail = a.t1 - a.hit;
    const second = !this.gun ? smooth((after + lead * 0.35) / (lead * 0.35 + tail * 0.08))
      : after < 0 ? 0 : after < tail * 0.06 ? after / (tail * 0.06) : Math.pow(clamp01(1 - (after - tail * 0.06) / (tail * 0.4)), 2);
    return mix(under, mix(clip[0].pose, clip[1].pose, second), up * (1 - smooth((after - tail * 0.45) / (tail * 0.55))));
  }

  // The keyed poses of a motion for this figure, worked out once.
  private clip(what: 'shoot' | 'strike' | 'throw'): Clip {
    let made = this.clips.get(what);
    if (!made) this.clips.set(what, made = what === 'shoot' ? this.aimed() : what === 'strike' ? this.blow() : this.lob());
    return made;
  }

  private aimed(): Clip {
    const b = this.b, side = this.aimSide(), o = out(side), arm = this.arm[side], shot = this.shotKind(), axis = this.axis[side];
    const key = (chest: THREE.Quaternion, hipQ: THREE.Quaternion, hip: THREE.Vector3, reach: THREE.Vector3, dir: THREE.Vector3 | null, at: number): Key => ({ chest, hipQ, hip, reach, dir, at });
    if (shot === 'none') {
      // Drawn back, then heaved forward.
      const a = rest(), k = rest();
      a.chestQ.copy(turn(-6)); a.hip.z = -0.02; k.chestQ.copy(turn(12)); k.hip.z = 0.035;
      return [{ at: 0, pose: a }, { at: 1, pose: k }];
    }
    if (shot === 'cast') {
      const way = (x: number, y: number, z: number) => (b.asIs ? null : V(x, y, z));
      const made = this.keys([
        key(turn(-7, o * 20), turn(-2, o * 7), V(0, -0.01, -0.025), b.two ? V(-0.22, -0.05, 0.35) : V(0.25, 0.4, 0.05), way(0.1, 1, -0.35), 0),
        key(turn(10, -o * 10), turn(3, -o * 4), V(0, -0.025, 0.05), b.two ? V(-0.15, 0.4, 0.55) : V(-0.1, 0.25, 0.82), way(0, 0.85, 0.5), 1),
      ], side);
      for (const m of made) {
        m.pose.headQ.copy(turn(-2, -o * 6));
        if (b.guard) { m.pose.hand[0].p.set(0, 0.05, 0.1); m.pose.hand[0].q.copy(turn(-10)); }
      }
      return made;
    }
    const fwd = V(0, 0.02, 1), climb = V(0, 0.17, 1);
    if (shot === 'shoulder') {
      // The butt to the shoulder: the shoulder turned back, the off hand out along the barrel, the cheek to the stock.
      const z = Math.min(0.72, Math.max(0.42, (0.03 - (axis?.back ?? -0.15)) / arm));
      const hold = V(-0.24, -0.02, z);
      const keys = [key(turn(4, o * 24), turn(2, o * 8), V(0, -0.015, 0.012), hold, fwd, 0), key(turn(-3, o * 29), turn(0, o * 8), V(0, -0.01, -0.012), V(hold.x, hold.y + 0.05, z - 0.13), climb, 1)];
      const made = this.keys(keys, side);
      for (const m of made) m.pose.headQ.copy(turn(3, -o * 22, o * 7));
      return made;
    }
    if (shot === 'hip') {
      const hold = V(-0.1, -0.52, 0.42);
      const made = this.keys([key(turn(6, o * 16), turn(3, o * 6), V(0, -0.025, 0.015), hold, fwd, 0), key(turn(-5, o * 20), turn(-1, o * 6), V(0, -0.015, -0.02), V(-0.1, -0.46, 0.26), V(0, 0.13, 1), 1)], side);
      for (const m of made) m.pose.headQ.copy(turn(0, -o * 16));
      return made;
    }
    // One arm out straight: a pistol levelled.
    const made = this.keys([key(turn(4, -o * 10), turn(1, -o * 4), V(0, -0.01, 0.02), V(-0.16, 0.0, 0.93), fwd, 0), key(turn(-4, -o * 2), turn(0, -o * 3), V(0, 0, -0.012), V(-0.12, 0.16, 0.78), V(0, 0.36, 1), 1)], side);
    for (const m of made) m.pose.headQ.copy(turn(0, o * 10));
    return made;
  }

  private blow(): Clip {
    const b = this.b, side = this.strikeSide(), o = out(side), n = b.swing ?? 1, two = b.two ? 1 : 0, y = (d: number) => o * d * n;
    const k = (at: number, chest: [number, number], hip: [number, number], shift: [number, number], reach: [number, number, number], dir: [number, number, number] | null): Key =>
      ({ at, chest: turn(chest[0] * n, y(chest[1])), hipQ: turn(hip[0] * n, y(hip[1])), hip: V(0, shift[0], shift[1] * n), reach: V(...reach), dir: dir ? V(...dir) : null });
    if (b.gait === 'fours') {
      // Rears up on its hind legs and comes down with the leading claw.
      const made = this.keys([k(0, [-20, 18], [-14, 6], [0.05, -0.05], [0.25, 0.1, 0.55], null), k(1, [10, -14], [2, -6], [-0.02, 0.1], [-0.15, -0.35, 0.85], null), k(2, [14, -20], [4, -8], [-0.03, 0.1], [-0.35, -0.75, 0.55], null)], side);
      const other = (side === 0 ? 1 : 0) as Side;
      made[0].pose.hand[other].p.set(0, 0.2, 0.05); made[1].pose.hand[other].p.set(0, 0.04, 0.08);
      return made;
    }
    let made: Clip;
    if ((b.blow ?? 'chop') === 'stab') {
      made = this.keys(two
        ? b.low ? [k(0, [2, 26], [-2, 9], [-0.02, -0.045], [0.02, -0.4, 0.15], [-0.05, -0.1, 1]), k(1, [18, -6], [8, -6], [-0.06, 0.085], [-0.25, -0.5, 0.72], [0, -0.42, 1]), k(2, [15, -2], [7, -4], [-0.05, 0.07], [-0.2, -0.5, 0.6], [0, -0.35, 1])]
        : [k(0, [2, 30], [-2, 10], [-0.01, -0.045], [0.02, -0.42, 0.12], [-0.05, 0.12, 1]), k(1, [16, -6], [7, -6], [-0.045, 0.085], [-0.3, -0.22, 0.78], [0, 0.02, 1]), k(2, [13, -2], [6, -4], [-0.04, 0.07], [-0.24, -0.28, 0.6], [0, 0.08, 1])]
        : [k(0, [-4, 30], [-2, 10], [0, -0.04], [0.15, -0.25, 0.1], [0, 0.05, 1]), k(1, [16, -22], [7, -8], [-0.04, 0.085], [-0.25, -0.05, 0.93], [0, -0.03, 1]), k(2, [12, -16], [6, -6], [-0.035, 0.07], [-0.25, -0.15, 0.75], [0, 0.03, 1])], side);
    } else if (b.blow === 'claw') {
      made = this.keys([k(0, [-10, 32], [-3, 10], [0, -0.035], [0.45, 0.4, 0.15], null), k(1, [17, -16], [7, -7], [-0.04, 0.075], [-0.25, 0.02, 0.88], null), k(2, [24, -38], [9, -12], [-0.05, 0.075], [-0.7, -0.4, 0.5], null)], side);
    } else if (b.blow === 'slash') {
      // Drawn back beside the shoulder and cut across to the other side.
      made = this.keys([k(0, [-6, 36], [-3, 12], [0, -0.04], [0.5, 0.4, 0.1], [0.75, 0.75, -0.4]), k(0.6, [6, 14], [3, 4], [-0.02, 0.03], [0.3, 0.3, 0.65], [0.95, 0.35, 0.4]),
        k(1, [16, -10], [7, -5], [-0.045, 0.085], [-0.15, 0.05, 0.92], [0.2, 0.05, 1]), k(2, [18, -36], [8, -12], [-0.05, 0.08], [-0.75, -0.25, 0.5], [-1, -0.35, 0.35])], side);
    } else if (b.blow === 'lash') {
      // Whipped round from behind the shoulder; the chain comes after (Dangle).
      made = this.keys([k(0, [-10, 34], [-4, 11], [0.005, -0.04], [0.35, 0.6, -0.1], [0.3, 0.9, -0.5]), k(0.55, [2, 16], [1, 5], [-0.01, 0.02], [0.55, 0.55, 0.4], [0.7, 0.7, 0.2]),
        k(1, [16, -12], [7, -6], [-0.04, 0.08], [-0.05, 0.12, 0.92], [0.25, 0.25, 1]), k(2, [22, -36], [9, -12], [-0.05, 0.08], [-0.7, -0.25, 0.5], [-0.8, -0.35, 0.5])], side);
    } else if (b.blow === 'heave') {
      // The haft stays out beside the helm: back over the shoulder, up on that side and down before the feet.
      made = this.keys([k(0, [-8, 26], [-4, 9], [-0.01, -0.04], [0.3, 0.05, 0.45], [0.75, 0.75, -0.2]), k(0.55, [2, 14], [1, 4], [-0.01, 0.02], [0.3, 0.25, 0.7], [0.45, 0.95, 0.3]),
        k(1, [16, -4], [7, -3], [-0.045, 0.08], [-0.02, -0.15, 0.93], [0.02, -0.12, 1]), k(2, [24, -14], [10, -6], [-0.055, 0.08], [-0.15, -0.55, 0.7], [-0.15, -0.6, 0.8])], side);
    } else {
      made = this.keys([
        k(0, [-12, 28], [-4, 9], [0.005, -0.04], [two ? -0.18 : 0.12, 0.5, 0.18], [0.25, 0.85, -0.5]),
        k(0.55, [2, 6], [1, 2], [-0.01, 0.02], [two ? -0.25 : -0.05, 0.48, 0.55], [0.05, 0.95, 0.35]),
        k(1, [18, -14], [7, -6], [-0.045, 0.08], [-0.3, -0.05, 0.82], [-0.1, 0.0, 1]),
        k(2, [27, -30], [10, -10], [-0.055, 0.08], [-0.5, -0.5, 0.55], [-0.4, -0.55, 0.75]),
      ], side);
    }
    if (b.guard) for (const m of made) { m.pose.hand[0].p.set(0, 0.05, 0.1); m.pose.hand[0].q.copy(turn(-12)); }
    // The eyes stay on the one struck.
    for (const m of made) { const e = new THREE.Euler().setFromQuaternion(m.pose.hipQ.clone().multiply(m.pose.chestQ), 'YXZ'); m.pose.headQ.copy(turn(-e.x / RAD * 0.5, -e.y / RAD * 0.75)); }
    return made;
  }

  // A grenade: the off hand draws back over the shoulder and throws; a weapon stays in the other.
  private lob(): Clip {
    const side = this.lobSide(), o = out(side);
    const k = (at: number, pitch: number, yaw: number, z: number, reach: THREE.Vector3): Key => ({ at, chest: turn(pitch, o * yaw), hipQ: turn(0, o * yaw * 0.3), hip: V(0, -0.01, z), reach, dir: null });
    return this.keys([k(0, -12, 30, -0.04, V(0.3, 0.45, -0.25)), k(0.6, 0, 5, 0.02, V(0.05, 0.75, 0.3)), k(1, 12, -16, 0.05, V(-0.1, 0.45, 0.75)), k(2, 20, -28, 0.055, V(-0.4, -0.35, 0.7))], side, true);
  }

  /** Keys to poses: the leading hand reaches a point given from its shoulder (outward, up, forward, in arm's lengths), and
   *  what it holds is swung from one key's direction to the next. */
  private keys(keys: Key[], side: Side, free = false): Clip {
    const o = out(side), shoulder = this.R(side === 0 ? J.ShoulderL : J.ShoulderR), hand = this.R(side === 0 ? J.HandL : J.HandR), pelvis = this.R(J.Hips);
    let now = this.axis[side]?.dir.clone() ?? null;
    const held = Q();
    return keys.map((k) => {
      const p = rest();
      p.hip.copy(k.hip); p.hipQ.copy(k.hipQ); p.chestQ.copy(k.chest);
      const chestQ = k.hipQ.clone().multiply(k.chest), back = chestQ.clone().invert();
      const chestAt = pelvis.clone().add(k.hip).add(this.chest.clone().sub(pelvis).applyQuaternion(k.hipQ));
      const from = shoulder.clone().sub(this.chest).applyQuaternion(chestQ).add(chestAt);
      const to = from.add(V(k.reach.x * o, k.reach.y, k.reach.z).multiplyScalar(this.arm[side]));
      if (this.b.gait === 'fours') p.hand[side].p.copy(to.sub(hand));
      else p.hand[side].p.copy(to.sub(chestAt).applyQuaternion(back).add(this.chest).sub(hand));
      if (k.dir && now && !free) {
        const dir = V(k.dir.x * o, k.dir.y, k.dir.z).normalize();
        held.premultiply(Q().setFromUnitVectors(now, dir));
        now = dir;
        p.hand[side].q.copy(back.clone().multiply(held));
      }
      return { at: k.at, pose: p };
    });
  }

  // The handles to bones.
  private solve(p: Pose, ground: Ground | null, run: number): void {
    const { rig, b, R } = this, pelvis = R(J.Hips);
    const hipAt = pelvis.clone().add(p.hip), chestQ = p.hipQ.clone().multiply(p.chestQ);
    const byHip = (x: THREE.Vector3) => x.clone().sub(pelvis).applyQuaternion(p.hipQ).add(hipAt);
    const chestAt = byHip(this.chest);
    const byChest = (x: THREE.Vector3) => x.clone().sub(this.chest).applyQuaternion(chestQ).add(chestAt);
    rig.begin();
    rig.put(J.Hips, p.hipQ, hipAt);
    rig.putChest(chestQ, chestAt);
    const headQ = chestQ.clone().multiply(p.headQ), neck = byChest(R(J.Neck));
    rig.put(J.Neck, headQ, neck);
    rig.put(J.HeadTop, headQ, R(J.HeadTop).sub(R(J.Neck)).applyQuaternion(headQ).add(neck));

    // The hands: each where its handle says; with one weapon in both, the off hand goes where the weapon takes it.
    const fours = b.gait === 'fours', shoulders = [byChest(R(J.ShoulderL)), byChest(R(J.ShoulderR))], hands = [R(J.HandL), R(J.HandR)];
    const paw = (i: Side) => { const f = ground?.feet[2 + i]; return f && p.hand[i].p.lengthSq() < 1e-8 ? V(f.x, ground!.level + f.lift + hands[i].y * ground!.scale, f.z).applyMatrix4(ground!.into) : null; };
    const at = ([0, 1] as Side[]).map((i) => paw(i) ?? (fours ? hands[i].clone().add(p.hand[i].p) : byChest(hands[i].clone().add(p.hand[i].p))));
    const held = ([0, 1] as Side[]).map((i) => (fours ? Q() : chestQ.clone().multiply(p.hand[i].q)));
    const within = (i: Side) => { const d = at[i].clone().sub(shoulders[i]), most = this.arm[i] * 0.985, n = d.length(); if (n > most) at[i].copy(shoulders[i]).add(d.multiplyScalar(most / n)); };
    const lead = this.aimSide(), off = (lead === 0 ? 1 : 0) as Side;
    within(lead);
    if (b.two) {
      const along = hands[off].clone().sub(hands[lead]).applyQuaternion(held[lead]);
      const grip = V(); let s = 1;
      // Too far along the weapon to reach: the hand slides back towards the other until it holds.
      do { grip.copy(at[lead]).addScaledVector(along, s); s -= 0.1; } while (s > 0.25 && grip.distanceTo(shoulders[off]) > this.arm[off] * 0.985);
      // A throw lets go of it with the off hand (its handle is moved on its own).
      const loose = clamp01(p.hand[off].p.length() / 0.12);
      at[off].lerpVectors(grip, at[off], this.throwing(p, off) ? loose : 0);
      held[off].copy(held[lead]);
    }
    within(off);
    const limb = (a: number, e: number, h: number, from: THREE.Vector3, to: THREE.Vector3, base: THREE.Quaternion, item: THREE.Quaternion | null, itemAt: THREE.Vector3 | null): void => {
      const ra = R(a), re = R(e), rh = R(h), l1 = ra.distanceTo(re), l2 = re.distanceTo(rh);
      const restWay = rh.clone().sub(ra).applyQuaternion(base), way = to.clone().sub(from), d = Math.max(1e-4, Math.min(way.length(), (l1 + l2) * 0.999));
      const dir = way.clone().normalize(), swing = arc(restWay, way);
      // The elbow or knee keeps to the side it bends at rest, carried round with the limb.
      const bend = re.clone().sub(ra).applyQuaternion(base).applyQuaternion(swing);
      bend.addScaledVector(dir, -bend.dot(dir));
      if (bend.lengthSq() < 1e-6) { bend.set(0, 0, h === J.FootL || h === J.FootR ? 1 : -1).addScaledVector(dir, h === J.FootL || h === J.FootR ? -dir.z : dir.z); }
      bend.normalize();
      const x = (l1 * l1 - l2 * l2 + d * d) / (2 * d), y = Math.sqrt(Math.max(0, l1 * l1 - x * x));
      const elbow = from.clone().addScaledVector(dir, x).addScaledVector(bend, y), end = from.clone().addScaledVector(dir, d);
      const upper = arc(re.clone().sub(ra).applyQuaternion(base), elbow.clone().sub(from)).multiply(base);
      const lower = arc(rh.clone().sub(re).applyQuaternion(upper), end.clone().sub(elbow)).multiply(upper);
      rig.put(a, upper, from); rig.put(e, lower, elbow); rig.put(h, item ?? lower, itemAt ?? end);
    };
    // A two-handed weapon hangs on one hand's bone in the file, whichever that is: both bones carry it alike.
    const other = b.two ? hands[off].clone().sub(hands[lead]).applyQuaternion(held[lead]).add(at[lead]) : null;
    const item = (i: Side) => (b.bare ? null : held[i]);
    limb(J.ShoulderL, J.ElbowL, J.HandL, shoulders[0], at[0], chestQ, item(0), off === 0 ? other : null);
    limb(J.ShoulderR, J.ElbowR, J.HandR, shoulders[1], at[1], chestQ, item(1), off === 1 ? other : null);
    const knees: THREE.Vector3[] = [], ankles: THREE.Vector3[] = [];
    for (const i of [0, 1] as Side[]) {
      const [h, n, f] = i === 0 ? [J.HipL, J.KneeL, J.FootL] : [J.HipR, J.KneeR, J.FootR], sole = this.soles[i], from = byHip(R(h));
      const rh = R(h), rn = R(n), l1 = rh.distanceTo(rn), l2 = rn.distanceTo(sole.ankle);
      const to = sole.ankle.clone(), q = Q();
      if (ground && ground.feet[i]) this.foot(ground.feet[i], sole, ground, to, q);
      const way = to.clone().sub(from), d = Math.max(1e-4, Math.min(way.length(), (l1 + l2) * 0.999)), dir = way.clone().normalize();
      const swing = arc(sole.ankle.clone().sub(rh).applyQuaternion(p.hipQ), way);
      const bend = rn.clone().sub(rh).applyQuaternion(p.hipQ).applyQuaternion(swing);
      bend.addScaledVector(dir, -bend.dot(dir));
      // The knee bends forward, over the toes: as sculpted while the leg is where it was, more so the straighter it stood.
      if (ground) bend.normalize().multiplyScalar(0.6).add(V(0, 0, 0.5).applyQuaternion(q).addScaledVector(dir, -V(0, 0, 0.5).applyQuaternion(q).dot(dir)).multiplyScalar(ground.feet[i].flat));
      if (bend.lengthSq() < 1e-8) bend.set(0, 0, 1).addScaledVector(dir, -dir.z);
      bend.normalize();
      const x = (l1 * l1 - l2 * l2 + d * d) / (2 * d), y = Math.sqrt(Math.max(0, l1 * l1 - x * x));
      const knee = from.clone().addScaledVector(dir, x).addScaledVector(bend, y), ankle = from.clone().addScaledVector(dir, d);
      const upper = arc(rn.clone().sub(rh).applyQuaternion(p.hipQ), knee.clone().sub(from)).multiply(p.hipQ);
      const lower = arc(sole.ankle.clone().sub(rn).applyQuaternion(upper), ankle.clone().sub(knee)).multiply(upper);
      rig.put(h, upper, from); rig.put(n, lower, knee);
      rig.put(f, q, R(f).sub(sole.ankle).applyQuaternion(q).add(ankle));
      knees.push(knee); ankles.push(ankle);
    }
    rig.end();
    this.skirt?.hang(p.hipQ, pelvis, hipAt, knees, ankles, V(0, 0, -run));
    this.dangle?.swing(this.clock, this.dangle.hung.hinge.clone().sub(hands[1]).applyQuaternion(held[1]).add(at[1]));
  }

  // One foot: where its ankle is and how the foot is turned, in the skeleton's space.
  private foot(f: Foot, sole: Sole, g: Ground, to: THREE.Vector3, q: THREE.Quaternion): void {
    const yaw = turn(0, f.yaw / RAD), side = V(0, 1, 0).cross(sole.toe), tip = Q().setFromAxisAngle(side, f.pitch * RAD);
    // As sculpted: the ankle over its spot. Flat: rolled over the ball of the foot as the heel comes up.
    const own = V(0, sole.ankle.y, 0), ball = sole.toe.clone().multiplyScalar(sole.ball);
    if (f.pitch !== 0 && f.flat < 1) { own.sub(ball).applyQuaternion(tip).add(ball); }
    const flat = f.pitch > 0 ? ball.clone().add(ball.clone().negate().setY(sole.high).applyQuaternion(tip)) : V(0, sole.high, 0);
    const local = own.lerp(flat, f.flat).multiplyScalar(g.scale).applyQuaternion(yaw);
    to.copy(local).add(V(f.x, g.level + f.lift, f.z)).applyMatrix4(g.into);
    q.copy(tip).slerp(tip.clone().multiply(sole.flat), f.flat).premultiply(yaw).premultiply(g.turn);
  }

  private throwing(p: Pose, off: Side): boolean { return p.hand[off].p.lengthSq() > p.hand[off === 0 ? 1 : 0].p.lengthSq() * 1.0001; }
}

function play(clip: Clip, at: number): Pose {
  for (let i = 1; i < clip.length; i++) if (at < clip[i].at) return mix(clip[i - 1].pose, clip[i].pose, (at - clip[i - 1].at) / (clip[i].at - clip[i - 1].at));
  return clip[clip.length - 1].pose;
}

// The shortest turn taking direction a to direction b.
function arc(a: THREE.Vector3, b: THREE.Vector3): THREE.Quaternion {
  return a.lengthSq() < 1e-12 || b.lengthSq() < 1e-12 ? Q() : Q().setFromUnitVectors(a.clone().normalize(), b.clone().normalize());
}

/** The files bind each point to its nearest bones, so where a hand rests by the body a patch of tunic or skirt is bound to that
 *  forearm and would be dragged along when the arm moves. Such patches (they lie to one side of the forearm; a sleeve goes
 *  round it) are given back to the trunk and legs. Drawn exactly as before at rest. Done once per loaded figure. */
function freeArms(figure: THREE.Object3D, R: (j: number) => THREE.Vector3, chest: THREE.Vector3, name: string, bare: boolean): void {
  const trunk: [string, THREE.Vector3, THREE.Vector3][] = [['pelvis', R(J.Hips), chest], ['chest', chest, R(J.Neck)],
    ['upperleg.L', R(J.HipL), R(J.KneeL)], ['upperleg.R', R(J.HipR), R(J.KneeR)], ['lowerleg.L', R(J.KneeL), R(J.FootL)], ['lowerleg.R', R(J.KneeR), R(J.FootR)]];
  const arms: [string, THREE.Vector3, THREE.Vector3][] = [['lowerarm.L', R(J.ElbowL), R(J.HandL)], ['lowerarm.R', R(J.ElbowR), R(J.HandR)]];
  const from = (p: THREE.Vector3, a: THREE.Vector3, b: THREE.Vector3): THREE.Vector3 => {
    const ab = b.clone().sub(a), t = clamp01(p.clone().sub(a).dot(ab) / Math.max(ab.lengthSq(), 1e-9));
    return p.clone().sub(ab.multiplyScalar(t).add(a));
  };
  figure.traverse((o) => {
    const mesh = o as THREE.SkinnedMesh;
    if (!mesh.isSkinnedMesh || /Weapon|Shield/.test(`${mesh.name} ${mesh.parent?.name ?? ''}`)) return;
    const g = mesh.geometry, index = g.getAttribute('skinIndex') as THREE.BufferAttribute, weight = g.getAttribute('skinWeight') as THREE.BufferAttribute;
    const bone = (n: string) => mesh.skeleton.bones.findIndex((x) => x.name === n || x.name === n.replace('.', ''));
    const { place, members, near, pieces } = weld(g);
    const trunkOf = (n: number): void => {
      const d = trunk.map(([name, a, b]) => ({ to: bone(name), d: from(place[n], a, b).length() })).sort((x, y) => x.d - y.d);
      const second = Math.max(0, 1 - (d[1].d - d[0].d) / Math.max(0.02, d[0].d * 0.6)) * 0.5;
      for (const i of members[n]) { index.setXYZW(i, d[0].to, d[1].to, 0, 0); weight.setXYZW(i, 1 - second, second, 0, 0); }
    };
    const share = (n: number, bones: number[]) => { const i = members[n][0]; let w = 0; for (let c = 0; c < 4; c++) if (bones.includes(index.getComponent(i, c))) w += weight.getComponent(i, c); return w; };
    const spread = (n0: number, seen: Set<number>, may: (n: number) => boolean): number[] => {
      const patch = [n0]; seen.add(n0);
      for (let k = 0; k < patch.length; k++) for (const m of near[patch[k]]) if (!seen.has(m) && may(m)) { seen.add(m); patch.push(m); }
      return patch;
    };
    const limbs = [0, 1].map((s) => [bone(['upperarm.L', 'upperarm.R'][s]), bone(['lowerarm.L', 'lowerarm.R'][s])]);
    const belt = (name === 'blind-marksman' ? /Hip|Accent/ : /Hip|Coat/).test(`${mesh.name} ${mesh.parent?.name ?? ''}`);
    const body = /Body/.test(`${mesh.name} ${mesh.parent?.name ?? ''}`) && name !== 'reliquary-walker';   // (the Walker is all hull plates)
    pieces.forEach((piece, order) => {
      if (body && order === 0) {
        // The body itself: of the patches bound to a forearm, the one that goes round it is the arm; the others are the trunk's.
        arms.forEach(([, a, b], s) => {
          const own = [limbs[s][1]], met = new Set<number>(), bound = (n: number) => share(n, own) > 0, patches: { patch: number[]; away: number }[] = [];
          for (const n0 of piece) {
            if (met.has(n0) || !bound(n0)) continue;
            const patch = spread(n0, met, bound);
            patches.push({ patch, away: patch.reduce((w, n) => w + from(place[n], a, b).length(), 0) / patch.length + (patch.length < 8 ? 1 : 0) });
          }
          patches.sort((x, y) => x.away - y.away).slice(1).forEach((x) => x.patch.forEach(trunkOf));
          if (patches.length === 0) return;
          // On a stout figure even that one runs on over the flank: what is far from the elbow along the skin, but not along
          // the arm, is the trunk's too.
          const main = patches[0].patch, long = a.distanceTo(b), way = new Map<number, number>();
          const thick = main.map((n) => from(place[n], a, b).length()).sort((x, y) => x - y)[main.length >> 1];
          let edge = [...main].sort((x, y) => place[x].distanceTo(a) - place[y].distanceTo(a)).slice(0, 5);
          edge.forEach((n) => way.set(n, 0));
          while (edge.length > 0) {
            const next = new Set<number>();
            for (const n of edge) for (const m of near[n]) { const d = way.get(n)! + place[n].distanceTo(place[m]); if (d < (way.get(m) ?? Infinity)) { way.set(m, d); next.add(m); } }
            edge = [...next];
          }
          const ab = b.clone().sub(a).normalize();
          const cut = main.filter((n) => way.get(n)! > Math.min(long, Math.max(0, place[n].clone().sub(a).dot(ab))) + Math.max(0.13, 2.4 * thick));
          cut.forEach(trunkOf);
        });
        return;
      }
      // A rivet, a spike, a rim: it goes with what it sits on.
      if (piece.length <= 24) {
        let best = 0.03, host = -1;
        for (const other of pieces) { if (other.length <= 24) break; for (const n of other) for (const k of piece) { const d = place[n].distanceTo(place[k]); if (d < best) { best = d; host = n; } } }
        if (host >= 0) {
          const h = members[host][0];
          for (const n of piece) for (const i of members[n]) { index.setXYZW(i, index.getX(h), index.getY(h), index.getZ(h), index.getW(h)); weight.setXYZW(i, weight.getX(h), weight.getY(h), weight.getZ(h), weight.getW(h)); }
          return;
        }
      }
      // A plate, a strap, a skirt: it goes with the arm when most of it does (a pauldron, a sleeve), else not at all.
      limbs.forEach((limb) => {
        const on = piece.filter((n) => share(n, limb) > 0);
        if (on.length === 0) return;
        const [, a, b] = arms[limbs.indexOf(limb)], sum = V(); let all = 0;
        for (const n of piece) { const d = from(place[n], a, b); sum.add(d); all += d.length(); }
        const fore = piece.reduce((w, n) => w + share(n, [limb[1]]), 0) / piece.length > 0.5;
        // By a forearm: a sleeve or bracer goes round it, a spike sits on it; a pouch or a strap's end only hangs beside it.
        const beside = fore && (belt || (!bare && sum.length() / Math.max(all, 1e-9) > 0.6 && all / piece.length > 0.05));
        const mid = piece.reduce((w, n) => w + place[n].x, 0) / piece.length, reach = R(limb === limbs[0] ? J.ShoulderL : J.ShoulderR).x;
        const trunkPlate = !fore && !bare && mid / reach < 0.75;   // a breastplate under a thick arm
        const hose = fore && name === 'heretic-trooper' && limb === limbs[0];   // the mask's hose hangs past the resting hand
        if (beside || hose || trunkPlate || piece.reduce((w, n) => w + share(n, limb), 0) / piece.length < 0.6) { on.forEach(trunkOf); return; }
        // All of it on one bone, so a plate stays a plate.
        const upper = piece.reduce((w, n) => w + share(n, [limb[0]]) - share(n, [limb[1]]), 0) >= 0;
        for (const n of piece) for (const i of members[n]) { index.setXYZW(i, limb[upper ? 0 : 1], 0, 0, 0); weight.setXYZW(i, 1, 0, 0, 0); }
      });
    });
    index.needsUpdate = weight.needsUpdate = true;
  });
}

/** The file's bones (the skirt's ring is numbered after them). */
const BONES = 16;

/** The files bind a foot to its shin, so it could only slope with it. Here it goes to the foot's own bone (which carries
 *  nothing else). Done once per loaded figure; returns how each foot was sculpted. */
function standFeet(figure: THREE.Object3D, R: (j: number) => THREE.Vector3, name: string): [Sole, Sole] {
  const walker = name === 'reliquary-walker' || name === 'mechanized-heavy-infantry';   // an iron boot: a high ankle, its sole flat in the file
  const legs = [[J.HipL, J.KneeL, J.FootL], [J.HipR, J.KneeR, J.FootR]].map(([h, k, f]) => ({ thigh: R(h).distanceTo(R(k)), knee: R(k), foot: R(f) }));
  const high = walker ? 0.09 : legs[0].thigh * 0.2;
  // The file gives the ground under each ankle, not the ankle: both shins are as long as the one that stands flat.
  const shin = Math.min(...legs.map((l) => l.knee.distanceTo(l.foot.clone().setY(high))));
  const points: THREE.Vector3[][] = [[], []];
  const each = (visit: (p: THREE.Vector3, side: Side, i: number, index: THREE.BufferAttribute, weight: THREE.BufferAttribute, bones: [number, number], part: string) => void) => figure.traverse((o) => {
    const mesh = o as THREE.SkinnedMesh, part = `${mesh.name} ${mesh.parent?.name ?? ''}`;
    if (!mesh.isSkinnedMesh) return;
    const at = mesh.geometry.getAttribute('position') as THREE.BufferAttribute, index = mesh.geometry.getAttribute('skinIndex') as THREE.BufferAttribute, weight = mesh.geometry.getAttribute('skinWeight') as THREE.BufferAttribute;
    const bone = (n: string) => mesh.skeleton.bones.findIndex((x) => x.name === n || x.name === n.replace('.', ''));
    const pairs: [number, number][] = [[bone('lowerleg.L'), bone('foot.L')], [bone('lowerleg.R'), bone('foot.R')]];
    for (let i = 0; i < at.count; i++) for (const s of [0, 1] as Side[]) for (let c = 0; c < 4; c++) if (index.getComponent(i, c) === pairs[s][0] && weight.getComponent(i, c) > 0.5) visit(V().fromBufferAttribute(at, i), s, i, index, weight, pairs[s], part);
    index.needsUpdate = weight.needsUpdate = true;
  });
  each((p, s, _i, _x, _w, _b, part) => { if (/Body/.test(part)) points[s].push(p); });
  const soles = legs.map((l, s): Sole => {
    const across = Math.hypot(l.knee.x - l.foot.x, l.knee.z - l.foot.z), y = Math.max(high, across < shin ? l.knee.y - Math.sqrt(shin * shin - across * across) : l.knee.y + high * 0.5);
    const ankle = V(l.foot.x, Math.min(y, high * 3), l.foot.z);
    let tip = V(0, 0, high * 2), far = 0;
    if (!walker) for (const p of points[s]) { const d = p.clone().sub(ankle), n = d.length(); if (n > far && n < high * 3.4 && (l.knee.y < high * 1.5 ? d.z < 0 : d.z > 0) && Math.abs(d.x) < 0.7 * Math.abs(d.z) + 0.01 && p.y < ankle.y + high * 0.4 && d.dot(l.knee.clone().sub(ankle)) < 0.35 * n * shin) { far = n; tip = d; } }
    // The toes' way over the ground (a kneeling foot points back: it turns under, not round).
    const ahead = tip.z > 0 ? V(tip.x, 0, tip.z).normalize() : V(0, 0, 1), along = tip.dot(ahead);
    const now = Math.atan2(-tip.y, along), flat = Math.asin(clamp01((high - 0.012) / Math.max(tip.length(), high)));
    const by = walker || name === 'assault-beast' || Math.abs(now - flat) < 6 * RAD ? 0 : flat - now;
    return { ankle, high: by === 0 ? ankle.y : high, toe: ahead, ball: high * 1.5, flat: Q().setFromAxisAngle(V(0, 1, 0).cross(ahead), by) };
  }) as [Sole, Sole];
  const up = soles.map((o) => V(0, 1, 0).applyQuaternion(o.flat.clone().invert()));
  each((p, s, i, index, weight, [own, foot]) => {
    const above = p.clone().sub(soles[s].ankle).dot(up[s]), share = 1 - smooth((above + high * 0.35) / (high * 0.7));
    if (share <= 0 || p.distanceTo(soles[s].ankle) > high * 4.5) return;
    let slot = -1, w = 0;
    for (let c = 0; c < 4; c++) { if (index.getComponent(i, c) === own) w = weight.getComponent(i, c); else if (slot < 0 && weight.getComponent(i, c) < 0.002) slot = c; }
    for (let c = 0; c < 4; c++) if (index.getComponent(i, c) === own) { if (share > 0.98 || slot < 0) index.setComponent(i, c, share > 0.5 ? foot : own); else { weight.setComponent(i, c, w * (1 - share)); index.setComponent(i, slot, foot); weight.setComponent(i, slot, w * share); } }
  });
  return soles;
}

/** The number of the bone for what hangs from a weapon: after the skirt's. */
const LOOSE = BONES + 18;
/** What hangs from the weapon in the right hand: the pieces (by their middle) and where they hang. */
const HANGS: Record<string, { mesh: RegExp; piece: (c: THREE.Vector3) => boolean; hinge: [number, number, number] }> = {
  castigator: { mesh: /Weapon$|Weapon /, piece: (c) => c.x < -0.35, hinge: [-0.325, 1.115, 0.01] },
  'sanctified-giant': { mesh: /Weapon/, piece: (c) => c.y < 1.04 && c.x < -0.25 && c.z > 0.28, hinge: [-0.33, 1.05, 0.355] },
  'barbed-wire-banshee': { mesh: /Accent/, piece: () => true, hinge: [-0.195, 0.86, 0.48] },
};
function hangLoose(figure: THREE.Object3D, name: string): Hung | null {
  const what = HANGS[name];
  if (!what) return null;
  const hinge = V(...what.hinge), sum = V(); let n = 0;
  figure.traverse((o) => {
    const mesh = o as THREE.SkinnedMesh;
    if (!mesh.isSkinnedMesh || !what.mesh.test(`${mesh.name} ${mesh.parent?.name ?? ''}`)) return;
    const index = mesh.geometry.getAttribute('skinIndex') as THREE.BufferAttribute, weight = mesh.geometry.getAttribute('skinWeight') as THREE.BufferAttribute, { place, members, pieces } = weld(mesh.geometry);
    for (const piece of pieces) {
      if (!what.piece(piece.reduce((a, i) => a.add(place[i]), V()).divideScalar(piece.length))) continue;
      for (const i of piece) { sum.add(place[i]); n++; for (const k of members[i]) { index.setXYZW(k, LOOSE, 0, 0, 0); weight.setXYZW(k, 1, 0, 0, 0); } }
    }
    index.needsUpdate = weight.needsUpdate = true;
  });
  return n === 0 ? null : { bone: LOOSE, hinge, way: sum.divideScalar(n).sub(hinge) };
}

/** The files bind a held weapon to the forearm. Here it goes to the hand's own bone (which carries nothing else), so a wrist
 *  can turn it; at rest and in a fall it is drawn exactly as before. Done once per loaded figure (its clones share the shapes).
 *  Returns each hand's weapon: where it points and how far it runs behind and ahead of the hand. */
function holdWeapons(figure: THREE.Object3D, name: string, hands: [THREE.Vector3, THREE.Vector3], b: Bearing): Shape['axis'] {
  const points: [THREE.Vector3[], THREE.Vector3[]] = [[], []];
  figure.traverse((o) => {
    const mesh = o as THREE.SkinnedMesh;
    if (!mesh.isSkinnedMesh) return;
    const part = `${mesh.name} ${mesh.parent?.name ?? ''}`, geometry = mesh.geometry, held = /Weapon|Shield/.test(part);
    const bone = (n: string) => mesh.skeleton.bones.findIndex((x) => x.name === n || x.name === n.replace('.', ''));
    const fore = [bone('lowerarm.L'), bone('lowerarm.R')], hand = [bone('hand.L'), bone('hand.R')], pelvis = bone('pelvis');
    if (hand[0] < 0 || hand[1] < 0) return;
    const at = geometry.getAttribute('position'), index = geometry.getAttribute('skinIndex') as THREE.BufferAttribute, weight = geometry.getAttribute('skinWeight') as THREE.BufferAttribute;
    const p = V();
    {
      const whole = held || (name === 'barbed-wire-banshee' && /Accent/.test(part));
      for (let i = 0; i < at.count; i++) {
        p.fromBufferAttribute(at as THREE.BufferAttribute, i);
        const give = (to: number) => { index.setXYZW(i, to, 0, 0, 0); weight.setXYZW(i, 1, 0, 0, 0); };
        if (name === 'heretic-trooper' && /Weapon2/.test(part)) give(pelvis);   // the blade in its scabbard rides the hip
        else if (name === 'night-commando' && held) give(p.y < 0.2 ? bone(p.x > 0 ? 'foot.L' : 'foot.R') : fore[p.x > 0 ? 0 : 1]);   // claws on both hands and feet
        else if (name === 'standard' && /Accent/.test(part) && p.y > 0.6 && p.x < -0.04) give(hand[0]);   // the flag goes with its staff
        else if (name === 'shield' && /Accent/.test(part) && p.z > 0.19) give(hand[0]);   // the shield's painted face
        else if (name === 'scripture-guardian' && /Chest|Accent/.test(part) && p.x < -0.12 && p.y > 0.4 && p.y < 0.9 && p.z > 0.2) give(hand[1]);   // the book
        else if (whole && !b.bare) for (let c = 0; c < 4; c++) for (const s of [0, 1]) if (index.getComponent(i, c) === fore[s] && weight.getComponent(i, c) > 0) index.setComponent(i, c, hand[s]);
      }
      index.needsUpdate = weight.needsUpdate = true;
    }
    if (!held || b.bare || (name === 'heretic-trooper' && /Weapon2/.test(part))) return;
    const s = b.two ? null : hand.indexOf(index.getX(0));
    if (s === -1) return;
    for (let i = 0; i < at.count; i++) { p.fromBufferAttribute(at as THREE.BufferAttribute, i); if (s === null) { points[0].push(p.clone()); points[1].push(p.clone()); } else points[s].push(p.clone()); }
  });
  return points.map((all, s) => {
    if (all.length < 4) return null;
    const mid = all.reduce((a, x) => a.add(x), V()).divideScalar(all.length);
    // The longest way through the weapon's points, pointing to the end farther from the hand.
    let dir = all.reduce((a, x) => (x.distanceTo(mid) > a.distanceTo(mid) ? x : a), all[0]).clone().sub(mid).normalize();
    for (let k = 0; k < 12; k++) { const n = V(); for (const x of all) { const d = x.clone().sub(mid); n.addScaledVector(d, d.dot(dir)); } dir = n.normalize(); }
    const run = all.map((x) => x.clone().sub(hands[s]).dot(dir));
    let back = Math.min(...run), front = Math.max(...run);
    const lead = s === (b.strike ?? 1);   // the notes on the axis are about the weapon a blow is struck with
    if (lead && b.dir) { dir.set(...b.dir).normalize(); }
    else if ((-back > front) !== (lead && !!b.flip)) { dir.negate(); [back, front] = [-front, -back]; }
    return { dir, back, front };
  });
}
