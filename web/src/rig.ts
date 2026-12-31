import * as THREE from 'three';
import { Mover } from './anim/body';

// A figure's 16-bone skeleton, posed from a ragdoll fall (a port of client/scripts/BoardView.Ragdoll.cs: PoseRig) or by the
// hand-made motions in anim/. Display only: the fall's joint frames come from the same Client.Core solver the desktop uses.

// The skeleton's bone for each ragdoll joint (Client.Core.RagdollJoint's order).
const JOINT_BONES = ['pelvis', 'head', 'headtip', 'upperarm.L', 'upperarm.R', 'lowerarm.L', 'lowerarm.R', 'hand.L', 'hand.R',
  'upperleg.L', 'upperleg.R', 'lowerleg.L', 'lowerleg.R', 'foot.L', 'foot.R'];
export const J = { Hips: 0, Neck: 1, HeadTop: 2, ShoulderL: 3, ShoulderR: 4, ElbowL: 5, ElbowR: 6, HandL: 7, HandR: 8, HipL: 9, HipR: 10, KneeL: 11, KneeR: 12, FootL: 13, FootR: 14 } as const;
export const JOINTS = 15;

// three.js drops the characters it reserves from a node's name ("upperarm.L" becomes "upperarmL").
const plain = (name: string) => name.replace(/[.\[\]:/\\]/g, '').replace(/\s+/g, '_');

const v = () => new THREE.Vector3();

/** How a body is held, whatever its hands hold (Rig.body). */
export interface Bodily { turns: Map<string, THREE.Quaternion>; hips: THREE.Vector3 }

export class Rig {
  /** Bone index of each ragdoll joint and of the chest; bones sorted parents first. */
  private readonly bones: THREE.Bone[];
  private readonly joint: number[];
  private readonly chest: number;
  private readonly order: number[];
  private readonly parent: number[];
  private readonly restLocal: { p: THREE.Vector3; q: THREE.Quaternion; s: THREE.Vector3 }[];
  /** Each bone's rest pose in the space of the node that holds the skeleton. */
  private readonly restGlobal: { p: THREE.Vector3; q: THREE.Quaternion }[];
  private readonly space: THREE.Object3D;
  /** The hand-made motions, for this figure's build and what it carries. */
  readonly mover: Mover;
  /** How what each hand holds is turned from rest, in the world, as poseJoints last set it. */
  readonly hands: [THREE.Quaternion, THREE.Quaternion] = [new THREE.Quaternion(), new THREE.Quaternion()];
  private pending: ({ q: THREE.Quaternion; p: THREE.Vector3 } | null)[] = [];

  private constructor(bones: THREE.Bone[], joint: number[], chest: number, figure: THREE.Object3D, file: string) {
    this.bones = bones;
    this.joint = joint;
    this.chest = chest;
    this.parent = bones.map((b) => bones.indexOf(b.parent as THREE.Bone));
    this.space = bones[0].parent ?? bones[0];
    this.restLocal = bones.map((b) => ({ p: b.position.clone(), q: b.quaternion.clone(), s: b.scale.clone() }));
    const depth = (i: number): number => (this.parent[i] < 0 ? 0 : 1 + depth(this.parent[i]));
    this.order = bones.map((_, i) => i).sort((a, b) => depth(a) - depth(b));
    this.restGlobal = bones.map(() => ({ p: v(), q: new THREE.Quaternion() }));
    for (const i of this.order) {
      const r = this.restLocal[i], up = this.parent[i] < 0 ? null : this.restGlobal[this.parent[i]];
      this.restGlobal[i].q.copy(up ? up.q.clone().multiply(r.q) : r.q);
      this.restGlobal[i].p.copy(up ? r.p.clone().applyQuaternion(up.q).multiply(v().set(1, 1, 1)).add(up.p) : r.p);
    }
    this.made = (figure.userData.armed as { turned?: Record<string, number[]> } | undefined)?.turned ?? null;
    this.mover = new Mover(this, figure, file, this.space);
  }

  /** The rig of a figure (a clone with its bones), or null when it has no ragdoll skeleton. */
  static of(figure: THREE.Object3D, file = ''): Rig | null {
    const bones: THREE.Bone[] = [];
    figure.traverse((o) => { if ((o as THREE.Bone).isBone) bones.push(o as THREE.Bone); });
    if (bones.length === 0) return null;
    const find = (name: string) => bones.findIndex((b) => plain(b.name) === plain(name));
    const joint = JOINT_BONES.map(find), chest = find('chest');
    return joint.some((i) => i < 0) || chest < 0 ? null : new Rig(bones, joint, chest, figure, file);
  }

  /** Every bone back at its rest pose. */
  reset(): void {
    this.bones.forEach((b, i) => { b.position.copy(this.restLocal[i].p); b.quaternion.copy(this.restLocal[i].q); b.scale.copy(this.restLocal[i].s); });
    this.mover?.skirt?.rest();
    this.mover?.dangle?.rest();
    this.mover?.wings?.rest();
  }

  /** The way from the world into the skeleton's space (its parents' placing must be set; their matrices are brought up to date). */
  into(): THREE.Matrix4 { this.space.updateWorldMatrix(true, false); return this.space.matrixWorld.clone().invert(); }

  /** The joints standing at rest, in the world, as the figure is placed now (its parents' matrices must be current). */
  standingWorld(): number[] {
    this.reset();
    this.space.updateWorldMatrix(true, true);
    const out: number[] = [];
    for (const b of this.joint) {
      const w = this.restGlobal[b].p.clone().applyMatrix4(this.space.matrixWorld);
      out.push(w.x, w.y, w.z);
    }
    return out;
  }

  /** The joints as they are posed and placed now, in the world. */
  jointsNow(): number[] {
    this.space.updateWorldMatrix(true, true);
    return this.joint.flatMap((b) => v().setFromMatrixPosition(this.bones[b].matrixWorld).toArray());
  }

  /** How every bone is turned now; and a pose just set eased back towards such turns (w 1: all the way). */
  turns(): THREE.Quaternion[] { return this.bones.map((b) => b.quaternion.clone()); }
  ease(turns: THREE.Quaternion[], w: number): void { this.bones.forEach((b, i) => { b.quaternion.slerp(turns[i], w); }); }

  /** How far each bone is turned from rest, by its name (in the skeleton's space). */
  turnedByName(): Record<string, number[]> { const all = this.globals(); return Object.fromEntries(this.bones.map((b, i) => [plain(b.name), all[i].clone().multiply(this.restGlobal[i].q.clone().invert()).toArray()])); }
  private globals(): THREE.Quaternion[] { const all: THREE.Quaternion[] = []; for (const i of this.order) all[i] = this.parent[i] < 0 ? this.bones[i].quaternion.clone() : all[this.parent[i]].clone().multiply(this.bones[i].quaternion); return all; }

  /** How the body is held now, in terms another hold of the same figure understands (regrip.ts: each rests differently): how every bone is
   *  turned from how the figure's file has it, and where the hips are. */
  body(): Bodily { const all = this.globals(), into = this.into4(); return { turns: new Map(this.bones.map((b, i) => [plain(b.name), all[i].multiply(this.restGlobal[i].q.clone().invert()).multiply(into[i])])), hips: this.bones[this.joint[J.Hips]].position.clone() }; }
  private readonly made: Record<string, number[]> | null;
  private into4(): THREE.Quaternion[] { return this.bones.map((b) => { const t = this.made?.[plain(b.name)]; return t ? new THREE.Quaternion().fromArray(t) : new THREE.Quaternion(); }); }
  /** A pose just set, eased back towards how the body was held in another hold (w 1: all the way). The hands keep what they hold as it lies in them now. */
  easeBody(from: Bodily, w: number): void {
    if (w <= 0) return;
    const now = this.globals(), into = this.into4(), all: THREE.Quaternion[] = [], hands = [this.joint[J.HandL], this.joint[J.HandR]];
    for (const i of this.order) {
      const parent = this.parent[i], was = from.turns.get(plain(this.bones[i].name));
      if (hands.includes(i) || !was) { all[i] = parent < 0 ? now[i] : all[parent].clone().multiply(this.bones[i].quaternion); continue; }
      all[i] = now[i].clone().slerp(was.clone().multiply(into[i].invert()).multiply(this.restGlobal[i].q), w);
      this.bones[i].quaternion.copy(parent < 0 ? all[i] : all[parent].clone().invert().multiply(all[i]));
    }
    this.bones[this.joint[J.Hips]].position.lerp(from.hips, w);
  }

  /** The joints (world) at moment t (0 standing .. 1 at rest) of a fall's frames (frames x 15 x 3 world numbers). */
  static at(frames: number[], t: number): number[] {
    const each = JOINTS * 3, count = Math.floor(frames.length / each), at = Math.min(1, Math.max(0, t)) * (count - 1), i0 = Math.floor(at), i1 = Math.min(count - 1, i0 + 1), k = at - i0;
    return Array.from({ length: each }, (_, j) => frames[i0 * each + j] + (frames[i1 * each + j] - frames[i0 * each + j]) * k);
  }

  /** Poses the skeleton by its joints, given in the world. gone: what a hand has let go of lies there by itself (its grip and its
   *  turn from rest, in the world). */
  poseJoints(joints: number[], gone: ({ p: THREE.Vector3; q: THREE.Quaternion } | null)[] = []): void {
    this.space.updateWorldMatrix(true, false);
    const into = this.space.matrixWorld.clone().invert(), back = this.space.getWorldQuaternion(new THREE.Quaternion()).invert();
    const p: THREE.Vector3[] = [];
    for (let j = 0; j < JOINTS; j++) p.push(v().set(joints[j * 3], joints[j * 3 + 1], joints[j * 3 + 2]).applyMatrix4(into));
    const R = (j: number) => this.restGlobal[this.joint[j]].p;
    const P = (j: number) => p[j];
    // The torso turns as one piece: its frame from up (hips to neck) and across (shoulder to shoulder).
    const frame = (up: THREE.Vector3, side: THREE.Vector3): THREE.Quaternion => {
      const u = up.clone().normalize();
      const x = side.clone().sub(u.clone().multiplyScalar(side.dot(u))).normalize();
      return new THREE.Quaternion().setFromRotationMatrix(new THREE.Matrix4().makeBasis(x, u, x.clone().cross(u)));
    };
    const torso = frame(P(J.Neck).clone().sub(P(J.Hips)), P(J.ShoulderL).clone().sub(P(J.ShoulderR)))
      .multiply(frame(R(J.Neck).clone().sub(R(J.Hips)), R(J.ShoulderL).clone().sub(R(J.ShoulderR))).invert());
    const pose: ({ q: THREE.Quaternion; p: THREE.Vector3 } | null)[] = this.bones.map(() => null);
    const set = (bone: number, turn: THREE.Quaternion, origin: THREE.Vector3) => { pose[bone] = { q: turn.clone().multiply(this.restGlobal[bone].q), p: origin.clone() }; };
    // A limb bone: its parent's turn, then the shortest turn that lays it along its joints.
    const along = (parentTurn: THREE.Quaternion, from: number, to: number, origin: THREE.Vector3, bone: number): THREE.Quaternion => {
      const rest = R(to).clone().sub(R(from)).applyQuaternion(parentTurn);
      const turn = arc(rest, P(to).clone().sub(P(from))).multiply(parentTurn);
      set(bone, turn, origin);
      return turn;
    };
    set(this.joint[J.Hips], torso, P(J.Hips));
    set(this.chest, torso, P(J.Hips).clone().add(this.restGlobal[this.chest].p.clone().sub(R(J.Hips)).applyQuaternion(torso)));
    const head = along(torso, J.Neck, J.HeadTop, P(J.Neck), this.joint[J.Neck]);
    set(this.joint[J.HeadTop], head, P(J.HeadTop));
    const thighs: THREE.Quaternion[] = [], shins: THREE.Quaternion[] = [];
    for (const [shoulder, elbow, hand] of [[J.ShoulderL, J.ElbowL, J.HandL], [J.ShoulderR, J.ElbowR, J.HandR], [J.HipL, J.KneeL, J.FootL], [J.HipR, J.KneeR, J.FootR]]) {
      const upper = along(torso, shoulder, elbow, P(shoulder), this.joint[shoulder]);
      const lower = along(upper, elbow, hand, P(elbow), this.joint[elbow]);
      const loose = hand === J.HandL ? gone[0] : hand === J.HandR ? gone[1] : null;
      const turned = loose ? back.clone().multiply(loose.q) : lower.clone(), held = loose ? loose.p.clone().applyMatrix4(into) : P(hand);
      // (A great paw lies on its palm, whichever way the arm is flung.)
      if (!loose && (hand === J.HandL || hand === J.HandR) && this.mover.build.b.ape) { const up = v().set(0, 1, 0).applyQuaternion(lower); turned.premultiply(new THREE.Quaternion().slerp(arc(up, v().set(0, 1, 0)), 0.8)); }
      set(this.joint[hand], turned, held);
      if (hand === J.HandL || hand === J.HandR) this.hands[hand === J.HandL ? 0 : 1].copy(back).invert().multiply(turned);
      if (hand === J.HandR) this.mover.dangle?.stiff(turned, R(hand), held);
      if (shoulder === J.HipL || shoulder === J.HipR) { thighs.push(upper); shins.push(lower); }
    }
    this.apply(pose);
    this.mover.wings?.limp(torso, P(J.Hips).y - Math.min(...p.map((q) => q.y)));
    this.mover.skirt?.limp(torso, R(J.Hips), P(J.Hips), thighs, shins);
  }

  /** A joint's and the chest's place at rest, in the skeleton's space. */
  jointRest(j: number): THREE.Vector3 { return this.restGlobal[this.joint[j]].p.clone(); }
  chestRest(): THREE.Vector3 { return this.restGlobal[this.chest].p.clone(); }
  get chestBone(): THREE.Bone { return this.bones[this.chest]; }
  get hipsBone(): THREE.Bone { return this.bones[this.joint[J.Hips]]; }

  /** A pose given bone by bone: how far each is turned from rest and where it starts, in the skeleton's space. */
  begin(): void { this.pending = this.bones.map(() => null); }
  put(j: number, turned: THREE.Quaternion, at: THREE.Vector3): void { this.pending[this.joint[j]] = { q: turned.clone().multiply(this.restGlobal[this.joint[j]].q), p: at.clone() }; }
  putChest(turned: THREE.Quaternion, at: THREE.Vector3): void { this.pending[this.chest] = { q: turned.clone().multiply(this.restGlobal[this.chest].q), p: at.clone() }; }
  end(): void { this.apply(this.pending); }

  /** Where a point that is fixed to a joint's bone (given at rest) is now, in the world. */
  carried(j: number, point: THREE.Vector3): THREE.Vector3 {
    const bone = this.bones[this.joint[j]], r = this.restGlobal[this.joint[j]];
    bone.updateWorldMatrix(true, false);
    return point.clone().sub(r.p).applyQuaternion(r.q.clone().invert()).applyMatrix4(bone.matrixWorld);
  }

  // Global poses (in the skeleton's space) to each bone's local transform, parents first; a bone with no pose follows its parent.
  private apply(pose: ({ q: THREE.Quaternion; p: THREE.Vector3 } | null)[]): void {
    const global: { q: THREE.Quaternion; p: THREE.Vector3 }[] = [];
    for (const i of this.order) {
      const parent = this.parent[i] < 0 ? null : global[this.parent[i]];
      const own = pose[i];
      if (own) {
        global[i] = own;
        const inv = parent ? parent.q.clone().invert() : new THREE.Quaternion();
        this.bones[i].quaternion.copy(inv.clone().multiply(own.q));
        this.bones[i].position.copy(parent ? own.p.clone().sub(parent.p).applyQuaternion(inv) : own.p);
        this.bones[i].scale.copy(this.restLocal[i].s);
      } else {
        this.bones[i].position.copy(this.restLocal[i].p);
        this.bones[i].quaternion.copy(this.restLocal[i].q);
        this.bones[i].scale.copy(this.restLocal[i].s);
        global[i] = parent
          ? { q: parent.q.clone().multiply(this.restLocal[i].q), p: this.restLocal[i].p.clone().applyQuaternion(parent.q).add(parent.p) }
          : { q: this.restLocal[i].q.clone(), p: this.restLocal[i].p.clone() };
      }
    }
  }
}

// The shortest turn taking direction a to direction b.
function arc(a: THREE.Vector3, b: THREE.Vector3): THREE.Quaternion {
  if (a.lengthSq() < 1e-12 || b.lengthSq() < 1e-12) return new THREE.Quaternion();
  return new THREE.Quaternion().setFromUnitVectors(a.clone().normalize(), b.clone().normalize());
}
