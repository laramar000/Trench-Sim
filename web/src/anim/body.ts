import * as THREE from 'three';
import { J, type Rig } from '../rig';
import { Dangle, Skirt, cutSkirt, hangOn, type Cut, type Hung } from '../cloth';
import type { Foot } from '../gait';
import type { Grip } from './motion';
import { Q, RAD, V, arc, clamp01, smooth, turn } from './maths';
import { across, type Clip, type Pose, type Side } from './pose';
import { PLATED } from './plated';
import { profileOf, type Carriage, type Fling, type Profile } from './profile';
import { armedOf, axesOf, hungOf } from './regrip';
import { BONES, freeArms, hangLoose, holdWeapons, standFeet, standPaws, type Axis, type Sole } from './skin';
import { aimSide, hasGun, lobSide, type Build } from './clips/build';
import { aimed, drawn, load, lob } from './clips/shoot';
import { barge, blow, butt } from './clips/strike';
import { ward } from './clips/ward';
import { Shell } from './shell';
import { easy, stand } from './clips/stand';

// A figure's body: it takes a pose (pose.ts) and sets the bones, the arms and legs reaching for the hands and feet (two-bone
// IK), so a two-handed weapon stays in both hands whatever pose the figure was sculpted in. It knows nothing of beats or
// time beyond the swing of what hangs loose. Display only: it never moves the model on the table.

/** The feet now, in the world, and the way from there into the skeleton's space. */
export interface Ground { feet: Foot[]; level: number; into: THREE.Matrix4; turn: THREE.Quaternion; scale: number; /** Its hands on an edge (motion.ts). */ grip?: readonly (Grip | null)[] }
/** One layer of a figure's pose, laid over what is under it. */
export type Lay = (under: Pose, body: Mover) => Pose;

interface Shape { axis: (Axis | null)[]; clips: Map<string, Clip>; soles: [Sole, Sole]; cut: Cut | null; hung: Hung | null; shell: Shell | null }
const CLIPS = { shoot: aimed, strike: (b) => blow(b), heavy: (b) => blow(b, 1.35), butt, barge, ward, throw: lob, draw: drawn, load } satisfies Record<string, (build: Build) => Clip>;

export class Mover {
  readonly profile: Profile;
  readonly build: Build;
  private readonly b: Carriage;
  private readonly R: (j: number) => THREE.Vector3;
  private readonly chest: THREE.Vector3;
  private readonly arm: [number, number];
  private readonly clips: Map<string, Clip>;
  readonly soles: [Sole, Sole];
  readonly skirt: Skirt | null;
  /** Its body, for one given its weapons here: its arms are kept before it (shell.ts). */
  private readonly shell: Shell | null;
  /** What hangs from the weapon on a chain or a cord. */
  readonly dangle: Dangle | null;
  /** What it stands with: its wounds and its spirits (clips/stand.ts). */
  bearing = easy();
  private clock = 0;

  constructor(private readonly rig: Rig, figure: THREE.Object3D, file: string, space: THREE.Object3D) {
    const armed = armedOf(figure);   // given other weapons than its file's (regrip.ts)
    this.profile = profileOf(file, armed?.carriage);
    const { name } = this.profile, b = this.b = this.profile.carriage;
    this.R = (j) => rig.jointRest(j);
    this.chest = rig.chestRest();
    const far = (a: number, e: number, h: number) => this.R(a).distanceTo(this.R(e)) + this.R(e).distanceTo(this.R(h));
    this.arm = [far(J.ShoulderL, J.ElbowL, J.HandL), far(J.ShoulderR, J.ElbowR, J.HandR)];
    // Worked out once per loaded figure: every redraw makes new clones of it, which share the shapes and this.
    const meshes: THREE.SkinnedMesh[] = [];
    let shape: Shape | undefined, first: THREE.BufferGeometry | null = null;
    figure.traverse((o) => { const mesh = o as THREE.SkinnedMesh; if (mesh.isSkinnedMesh) meshes.push(mesh); if (!first && mesh.isSkinnedMesh) { first = mesh.geometry; shape = mesh.geometry.userData.shape as Shape | undefined; } });
    if (!shape) {
      // (As its file binds it, for one that is given other weapons from the same file: regrip.ts.)
      figure.traverse((o) => { const g = (o as THREE.SkinnedMesh).isSkinnedMesh && (o as THREE.SkinnedMesh).geometry; if (g) g.userData.bound = [g.getAttribute('skinIndex').clone(), g.getAttribute('skinWeight').clone()]; });
      if (!PLATED.has(name) && !armed) freeArms(figure, this.R, this.chest, name, !!b.bare);   // (its file binds each plate whole)
      if (b.gait === 'fours' && b.low) standPaws(figure, this.R);
      const soles = standFeet(figure, this.R, name, !!b.stout), pair = (l: number, r: number): [THREE.Vector3, THREE.Vector3] => [this.R(l), this.R(r)];
      const cut = cutSkirt(figure, name, { hip: pair(J.HipL, J.HipR), knee: pair(J.KneeL, J.KneeR), ankle: [soles[0].ankle.clone(), soles[1].ankle.clone()], chest: this.chest.clone() }, BONES);
      if (cut) hangOn(cut, meshes);
      shape = { axis: armed ? axesOf(armed) : holdWeapons(figure, name, [this.R(J.HandL), this.R(J.HandR)], b), clips: new Map(), soles, cut, hung: armed ? hungOf(armed) : hangLoose(figure, name), shell: armed && b.gait !== 'fours' && name !== 'mechanized-heavy-infantry' ? new Shell(meshes, armed.metre) : null };
      if (first) (first as THREE.BufferGeometry).userData.shape = shape;
    }
    this.clips = shape.clips; this.soles = shape.soles; this.shell = shape.shell;
    this.skirt = shape.cut ? new Skirt(shape.cut, figure, space) : null;
    this.dangle = shape.hung ? new Dangle(shape.hung, figure, space) : null;
    const leg = (far(J.HipL, J.KneeL, J.FootL) + far(J.HipR, J.KneeR, J.FootR)) / 2;
    this.build = { R: this.R, chest: this.chest, arm: this.arm, leg, axis: shape.axis, b, style: this.profile.style };
  }

  /** How it steps, in its own units: whether it does at all, where each foot is set under the body (the hands too, on all
   *  fours), how far the body passes over a foot that is down, how high a foot is picked up and how far its heel comes up. */
  gait(run: number): { floats: boolean; kneels: boolean; rest: THREE.Vector3[]; under: THREE.Vector3[]; hold: number; lift: number; heel: number; toe: number } {
    const b = this.b, k = b.stride ?? 1, fours = b.gait === 'fours', L = this.build.leg, rest = [this.soles[0].ankle.clone(), this.soles[1].ankle.clone()];
    const under = rest.map((a, i) => { const hip = this.R(i === 0 ? J.HipL : J.HipR); return fours ? a.clone() : V(a.x + (hip.x - a.x) * 0.5, 0, hip.z - 0.02 * L); });
    if (fours) { const mid = (rest[0].z + rest[1].z) / 2; under.forEach((u) => { u.z = mid; }); for (const j of [J.HandL, J.HandR]) { const h = this.R(j); rest.push(h); under.push(V(h.x, 0, (this.R(J.HandL).z + this.R(J.HandR).z) / 2)); } }
    return { floats: this.floats, kneels: Math.min(this.R(J.KneeL).y, this.R(J.KneeR).y) < L * 0.3, rest, under, hold: L * (0.74 + 0.08 * run) * (fours ? 0.7 : Math.pow(k, 0.5)), lift: L * (0.16 + 0.26 * run) * Math.pow(k, b.stout ? 0.3 : 1.3), heel: (48 + 28 * run) * Math.sqrt(k) * (b.stout ? 0.45 : 1), toe: b.stout ? 5 : 13 };   // (plate treads flat: the whole boot is picked up and set down)
  }
  get floats(): boolean { return this.b.gait === 'float'; }

  /** Whether it holds a gun: only then does a shot kick, throw out a case or leave from the weapon's tip. */
  get gun(): boolean { return hasGun(this.b); }
  /** What it sends in place of a bullet (null: it holds a gun). */
  get fling(): Fling | null { return this.gun ? null : this.b.fling ?? 'hurl'; }

  /** The keyed poses of a motion for this figure, worked out once per figure file. */
  clip(what: keyof typeof CLIPS): Clip {
    let made = this.clips.get(what);
    if (!made) this.clips.set(what, made = CLIPS[what](this.build));
    return made;
  }

  /** Poses the figure at moment t: breathing (0: it holds still), then each layer over the one before. air: how hard it runs
   *  into the wind (0..1), for what it wears. */
  pose(t: number, breath: number, lays: Lay[], ground: Ground | null = null, air = 0): void {
    this.clock = t;
    this.solve(this.bent(lays.reduce((p, lay) => lay(p, this), stand(this.build, breath, this.bearing))), ground, air);
  }

  /** Only as far as a hull bends. */
  private bent(p: Pose): Pose {
    const by = this.b.bend;
    return by ? { ...p, chestQ: Q().slerp(p.chestQ, by[0]), headQ: Q().slerp(p.headQ, by[1]) } : p;
  }

  /** Where the aimed gun's muzzle is now, in the world (null: no gun held to aim). */
  muzzle(): THREE.Vector3 | null {
    const side = aimSide(this.b), axis = this.build.axis[side];
    if (!axis || !this.gun) return null;
    return this.rig.carried(side === 0 ? J.HandL : J.HandR, axis.tip.clone());
  }
  /** Which way the aimed gun points now, in the world, and where its breech is (null: no gun held). */
  barrel(): { way: THREE.Vector3; breech: THREE.Vector3 } | null {
    const side = aimSide(this.b), axis = this.build.axis[side], j = side === 0 ? J.HandL : J.HandR;
    if (!axis || !this.gun) return null;
    const breech = this.rig.carried(j, this.R(j));
    return { way: this.rig.carried(j, this.R(j).add(axis.dir)).sub(breech).normalize(), breech };
  }

  /** A hand and the way its forearm points, now, in the world. */
  pointing(side: Side): { at: THREE.Vector3; way: THREE.Vector3 } {
    const [e, h] = side === 0 ? [J.ElbowL, J.HandL] : [J.ElbowR, J.HandR], at = this.rig.carried(e, this.R(h)), elbow = this.rig.carried(e, this.R(e));
    return { at, way: at.clone().sub(elbow).normalize() };
  }

  /** The hand that throws, now, in the world. */
  hand(side: Side = lobSide(this.b)): THREE.Vector3 { return this.pointing(side).at; }   // (at the end of its forearm: a hand's own bone may be off with what it holds)

  /** Where what it flings leaves from, now, in the world: the hand, the tip of what it holds, a maw or a shrine. */
  source(): THREE.Vector3 {
    const b = this.b, side = aimSide(b), axis = this.build.axis[side];
    if (this.fling === 'hurl' || this.fling === 'chain') return this.hand();
    if (b.shot === 'none' && !b.two) return this.rig.carried(J.Neck, this.R(J.Neck).lerp(this.chest, 0.3).add(V(0, 0, this.arm[side] * 0.5)));
    if (!axis || b.bare || b.gait === 'float' && b.asIs || Math.max(axis.front, -axis.back) < this.arm[side] * 0.3) return this.hand(side);
    const j = side === 0 ? J.HandL : J.HandR;
    return this.rig.carried(j, this.R(j).add(axis.dir.clone().multiplyScalar(axis.front)));
  }

  /** How deep a hand or the middle of a forearm is by its stance alone: that much is as it should be. */
  private standing(i: Side, fore = false): number {
    const { R } = this, h = R(i === 0 ? J.HandL : J.HandR), p = fore ? R(i === 0 ? J.ElbowL : J.ElbowR).lerp(h, 0.45) : h, k = i + (fore ? 2 : 0);
    return this.stood[k] ??= Math.max(this.shell!.forward('chest', p, 0.035), this.shell!.forward('hips', p, 0.035));
  }
  private readonly stood: number[] = [];

  // The handles to bones.
  private solve(p: Pose, ground: Ground | null, air: number): void {
    const { rig, b, R } = this, pelvis = R(J.Hips);
    if (b.slung) p = { ...p, loose: undefined, hand: [0, 1].map((i) => (i === aimSide(b) ? { p: V(), q: Q() } : p.hand[i])) as Pose['hand'] };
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
    // (A paw is where it stands; one that is lifted for something goes by its own handle, from there little by little.)
    const paw = (i: Side) => { const f = ground?.feet[2 + i]; return f ? V(f.x, ground!.level + (f.h ?? 0) + f.lift + hands[i].y * ground!.scale, f.z).applyMatrix4(ground!.into).lerp(hands[i], smooth(p.hand[i].p.length() / (0.35 * this.arm[i]))).add(p.hand[i].p) : null; };
    const at = ([0, 1] as Side[]).map((i) => paw(i) ?? (fours ? hands[i].clone().add(p.hand[i].p) : byChest(hands[i].clone().add(p.hand[i].p))));
    const held = ([0, 1] as Side[]).map((i) => (fours ? Q() : chestQ.clone().multiply(p.hand[i].q)));
    const within = (i: Side) => { const d = at[i].clone().sub(shoulders[i]), most = this.arm[i] * 0.985, n = d.length(); if (n > most) at[i].copy(shoulders[i]).add(d.multiplyScalar(most / n)); };
    const lead = aimSide(b), off = across(lead);
    // A great gun at the hip is kept off the ground however the trunk bends over it.
    if (b.two && b.shot === 'hip' && this.build.axis[lead]) {
      const dir = this.build.axis[lead]!.dir.clone().applyQuaternion(held[lead]).normalize(), low = -0.32 - dir.y;
      if (low > 0) { const y = -0.32 - 0.22 * (1 - Math.exp(-low / 0.22)), flat = Math.hypot(dir.x, dir.z) || 1, k = Math.sqrt(1 - y * y) / flat; held[lead].premultiply(arc(dir, flat < 0.15 ? V(0, y, 1) : V(dir.x * k, y, dir.z * k))); }
    }
    // How far a point must come forward to be clear of its body, as that is turned now; and on that way.
    const { shell } = this, toChest = chestQ.clone().invert(), toHip = p.hipQ.clone().invert(), ahead = V(0, 0, 1).applyQuaternion(chestQ);
    const deep = (x: THREE.Vector3): number => (shell ? Math.max(shell.forward('chest', x.clone().sub(chestAt).applyQuaternion(toChest).add(this.chest), 0.035), shell.forward('hips', x.clone().sub(hipAt).applyQuaternion(toHip).add(pelvis), 0.035)) : 0);
    const clear = (i: Side, x: THREE.Vector3): number => (shell ? Math.max(0, deep(x) - this.standing(i)) : 0);
    if (shell && b.two) at[lead].addScaledVector(ahead, Math.max(clear(lead, at[lead]), clear(off, hands[off].clone().sub(hands[lead]).applyQuaternion(held[lead]).add(at[lead]))));
    else if (shell) at[lead].addScaledVector(ahead, clear(lead, at[lead]));
    within(lead);
    if (b.two) {
      const along = hands[off].clone().sub(hands[lead]).applyQuaternion(held[lead]);
      const grip = V(); let s = 1;
      // Too far along the weapon to reach: the hand slides back towards the other until it holds.
      do { grip.copy(at[lead]).addScaledVector(along, s); s -= 0.1; } while (s > 0.25 && grip.distanceTo(shoulders[off]) > this.arm[off] * 0.985);
      // A throw lets go of it with the off hand (its handle is moved on its own).
      const loose = clamp01(p.hand[off].p.length() / 0.12);
      at[off].lerpVectors(grip, at[off], Math.max(p.loose?.[off].free ?? 0, this.throwing(p, off) && !p.loose?.[off].free ? loose : 0));
      held[off].copy(held[lead]);
    }
    // (An arm that swings to throw goes its own way.)
    const swung = b.two && this.throwing(p, off) ? 1 - clamp01(p.hand[off].p.length() / 0.12) : 1;
    if (shell) at[off].addScaledVector(ahead, clear(off, at[off]) * swung);
    within(off);
    const limb = (a: number, e: number, h: number, from: THREE.Vector3, to: THREE.Vector3, base: THREE.Quaternion, item: THREE.Quaternion | null, itemAt: THREE.Vector3 | null): void => {
      const ra = R(a), re = R(e), rh = R(h), l1 = ra.distanceTo(re), l2 = re.distanceTo(rh);
      const restWay = rh.clone().sub(ra).applyQuaternion(base), way = to.clone().sub(from), d = Math.max(1e-4, Math.min(way.length(), (l1 + l2) * 0.999));
      const dir = way.clone().normalize(), swing = arc(restWay, way);
      // The elbow or knee keeps to the side it bends at rest, carried round with the limb.
      const bend = re.clone().sub(ra).applyQuaternion(base).applyQuaternion(swing);
      const wide = p.loose?.[a === J.ShoulderL ? 0 : 1].out ?? 0;
      if (wide > 0) bend.normalize().lerp(V(a === J.ShoulderL ? 0.8 : -0.8, -0.6, -0.1).applyQuaternion(base), wide);
      // (A foreleg that is drawn up folds out and down, never over the back.)
      const folded = fours && (a === J.ShoulderL || a === J.ShoulderR) ? smooth((0.8 - d / (l1 + l2)) / 0.45) : 0;
      if (folded > 0) bend.normalize().lerp(V(a === J.ShoulderL ? 0.7 : -0.7, -0.6, -0.5), folded);
      bend.addScaledVector(dir, -bend.dot(dir));
      if (bend.lengthSq() < 1e-6) { bend.set(0, 0, h === J.FootL || h === J.FootR ? 1 : -1).addScaledVector(dir, h === J.FootL || h === J.FootR ? -dir.z : dir.z); }
      bend.normalize();
      const x = (l1 * l1 - l2 * l2 + d * d) / (2 * d), y = Math.sqrt(Math.max(0, l1 * l1 - x * x));
      // (A forearm that would lie in the body: its elbow goes out and forward.)
      if (shell && !fours) {
        const i: Side = a === J.ShoulderL ? 0 : 1, mid = from.clone().addScaledVector(dir, x).addScaledVector(bend, y).lerp(to, 0.45), sunk = smooth(Math.max(0, deep(mid) - this.standing(i, true)) / (0.11 * this.arm[i])) * (i === off ? swung : 1);
        if (sunk > 0) {   // (round the line from shoulder to hand, less the further round it would have to go: it never swaps sides)
          const to = V(i === 0 ? 0.9 : -0.9, -0.15, 0.45).applyQuaternion(base), flat = to.addScaledVector(dir, -to.dot(dir)), by = Math.atan2(dir.dot(bend.clone().cross(flat)), bend.dot(flat));
          bend.applyAxisAngle(dir, by * sunk * smooth((Math.PI - Math.abs(by)) / 1.4) * smooth(flat.length() / 0.4));
        }
      }
      const elbow = from.clone().addScaledVector(dir, x).addScaledVector(bend, y), end = from.clone().addScaledVector(dir, d);
      const upper = arc(re.clone().sub(ra).applyQuaternion(base), elbow.clone().sub(from)).multiply(base);
      const lower = arc(rh.clone().sub(re).applyQuaternion(upper), end.clone().sub(elbow)).multiply(upper);
      rig.put(a, upper, from); rig.put(e, lower, elbow); rig.put(h, item ?? lower, itemAt ?? end);
    };
    // A hand let go of its hold for a moment (to a bolt, a pouch, the breech): the weapon stays where it is.
    const from = [at[0].clone(), at[1].clone()];
    if (p.loose) for (const i of [0, 1] as Side[]) {
      const l = p.loose[i], hip = R(i === 0 ? J.HipL : J.HipR), pouch = byHip(V(hip.x * 1.25, hip.y + this.build.leg * 0.14, hip.z + this.build.leg * 0.2));
      at[i].lerp(from[across(i)], l.to).lerp(pouch, l.belt).add(l.p);
    }
    for (const i of [0, 1] as Side[]) { const g = ground?.grip?.[i]; if (g) at[i].lerp(V(g.x, g.y, g.z).applyMatrix4(ground!.into), g.w); }
    const kept = (i: Side) => (p.loose && !b.bare && (b.two || i === lead) ? from[i] : null);
    // A two-handed weapon hangs on one hand's bone in the file, whichever that is: both bones carry it alike.
    const other = b.two ? hands[off].clone().sub(hands[lead]).applyQuaternion(held[lead]).add(from[lead]) : null;
    const item = (i: Side) => (b.bare && !(fours && b.low) ? null : held[i]);
    limb(J.ShoulderL, J.ElbowL, J.HandL, shoulders[0], at[0], chestQ, item(0), off === 0 ? other ?? kept(0) : kept(0));
    limb(J.ShoulderR, J.ElbowR, J.HandR, shoulders[1], at[1], chestQ, item(1), off === 1 ? other ?? kept(1) : kept(1));
    const knees: THREE.Vector3[] = [], ankles: THREE.Vector3[] = [];
    for (const i of [0, 1] as Side[]) {
      const [h, n, f] = i === 0 ? [J.HipL, J.KneeL, J.FootL] : [J.HipR, J.KneeR, J.FootR], sole = this.soles[i], from = byHip(R(h));
      const rh = R(h), rn = R(n), l1 = rh.distanceTo(rn), l2 = rn.distanceTo(sole.ankle);
      const to = sole.ankle.clone(), q = Q();
      if (ground && ground.feet[i]) this.foot(ground.feet[i], sole, ground, to, q);
      // One that floats takes its feet with it, and only the ground stops them.
      else if (this.floats) { to.copy(byHip(sole.ankle)); to.y = Math.max(to.y, sole.ankle.y); q.copy(p.hipQ); }
      const way = to.clone().sub(from), d = Math.max(1e-4, Math.min(way.length(), (l1 + l2) * 0.999)), dir = way.clone().normalize();
      const swing = arc(sole.ankle.clone().sub(rh).applyQuaternion(p.hipQ), way);
      const bend = rn.clone().sub(rh).applyQuaternion(p.hipQ).applyQuaternion(swing);
      bend.addScaledVector(dir, -bend.dot(dir));
      // The knee bends forward, over the toes: as sculpted while the leg is where it was, more so the straighter it stood.
      if (ground) bend.normalize().multiplyScalar(0.6).add(V(0, 0, 0.5).applyQuaternion(q).addScaledVector(dir, -V(0, 0, 0.5).applyQuaternion(q).dot(dir)).multiplyScalar(ground.feet[i].flat));
      if (bend.lengthSq() < 1e-8) bend.set(0, 0, 1).addScaledVector(dir, -dir.z);
      bend.normalize();
      // A foot picked up near the height of the hip (onto a high step) has no such side to keep: the knee goes round below and ahead of it, in line with the body.
      const high = this.b.gait === 'fours' ? 0 : smooth((dir.y + 0.72) / 0.35);
      if (high > 0) { const on = dir.clone().cross(V(1, 0, 0).applyQuaternion(p.hipQ)); if (on.lengthSq() > 0.05) bend.lerp(on.normalize(), high).addScaledVector(dir, -bend.dot(dir)).normalize(); }
      const x = (l1 * l1 - l2 * l2 + d * d) / (2 * d), y = Math.sqrt(Math.max(0, l1 * l1 - x * x));
      const knee = from.clone().addScaledVector(dir, x).addScaledVector(bend, y), ankle = from.clone().addScaledVector(dir, d);
      const upper = arc(rn.clone().sub(rh).applyQuaternion(p.hipQ), knee.clone().sub(from)).multiply(p.hipQ);
      const lower = arc(sole.ankle.clone().sub(rn).applyQuaternion(upper), ankle.clone().sub(knee)).multiply(upper);
      rig.put(h, upper, from); rig.put(n, lower, knee);
      rig.put(f, q, R(f).sub(sole.ankle).applyQuaternion(q).add(ankle));
      knees.push(knee); ankles.push(ankle);
    }
    rig.end();
    this.skirt?.hang(p.hipQ, pelvis, hipAt, knees, ankles, V(0, 0, -air));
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
    to.copy(local).add(V(f.x, g.level + (f.h ?? 0) + f.lift, f.z)).applyMatrix4(g.into);
    q.copy(tip).slerp(tip.clone().multiply(sole.flat), f.flat).premultiply(yaw).premultiply(g.turn);
  }

  private throwing(p: Pose, off: Side): boolean { return p.hand[off].p.lengthSq() > p.hand[across(off)].p.lengthSq() * 1.0001; }
}
