import * as THREE from 'three';

// A figure's 16-bone skeleton, posed from a ragdoll fall or a walk cycle (a port of client/scripts/BoardView.Ragdoll.cs:
// PoseRig and PoseWalk). Display only: the fall's joint frames come from the same Client.Core solver the desktop uses.

// The skeleton's bone for each ragdoll joint (Client.Core.RagdollJoint's order).
const JOINT_BONES = ['pelvis', 'head', 'headtip', 'upperarm.L', 'upperarm.R', 'lowerarm.L', 'lowerarm.R', 'hand.L', 'hand.R',
  'upperleg.L', 'upperleg.R', 'lowerleg.L', 'lowerleg.R', 'foot.L', 'foot.R'];
export const J = { Hips: 0, Neck: 1, HeadTop: 2, ShoulderL: 3, ShoulderR: 4, ElbowL: 5, ElbowR: 6, HandL: 7, HandR: 8, HipL: 9, HipR: 10, KneeL: 11, KneeR: 12, FootL: 13, FootR: 14 } as const;
export const JOINTS = 15;

// three.js drops the characters it reserves from a node's name ("upperarm.L" becomes "upperarmL").
const plain = (name: string) => name.replace(/[.\[\]:/\\]/g, '').replace(/\s+/g, '_');

export const WALK = { swing: 26, knee: 38, sway: 6, stepLength: 0.55, maxStepsPerSecond: 7 };

const v = () => new THREE.Vector3();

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

  private constructor(bones: THREE.Bone[], joint: number[], chest: number) {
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
  }

  /** The rig of a figure (a clone with its bones), or null when it has no ragdoll skeleton. */
  static of(figure: THREE.Object3D): Rig | null {
    const bones: THREE.Bone[] = [];
    figure.traverse((o) => { if ((o as THREE.Bone).isBone) bones.push(o as THREE.Bone); });
    if (bones.length === 0) return null;
    const find = (name: string) => bones.findIndex((b) => plain(b.name) === plain(name));
    const joint = JOINT_BONES.map(find), chest = find('chest');
    return joint.some((i) => i < 0) || chest < 0 ? null : new Rig(bones, joint, chest);
  }

  /** Every bone back at its rest pose. */
  reset(): void {
    this.bones.forEach((b, i) => { b.position.copy(this.restLocal[i].p); b.quaternion.copy(this.restLocal[i].q); b.scale.copy(this.restLocal[i].s); });
  }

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

  /** Poses the skeleton at moment t (0 standing .. 1 at rest) of a fall's frames (frames x 15 x 3 world numbers). */
  poseFrames(frames: number[], t: number): void {
    const count = Math.floor(frames.length / (JOINTS * 3));
    if (count === 0) { this.reset(); return; }
    this.space.updateWorldMatrix(true, false);
    const into = this.space.matrixWorld.clone().invert();
    const at = Math.min(1, Math.max(0, t)) * (count - 1), i0 = Math.floor(at), i1 = Math.min(count - 1, i0 + 1), k = at - i0;
    const p: THREE.Vector3[] = [];
    for (let j = 0; j < JOINTS; j++) {
      const a = (i0 * JOINTS + j) * 3, b = (i1 * JOINTS + j) * 3;
      p.push(v().set(frames[a], frames[a + 1], frames[a + 2]).lerp(v().set(frames[b], frames[b + 1], frames[b + 2]), k).applyMatrix4(into));
    }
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
    for (const [shoulder, elbow, hand] of [[J.ShoulderL, J.ElbowL, J.HandL], [J.ShoulderR, J.ElbowR, J.HandR], [J.HipL, J.KneeL, J.FootL], [J.HipR, J.KneeR, J.FootR]]) {
      const upper = along(torso, shoulder, elbow, P(shoulder), this.joint[shoulder]);
      const lower = along(upper, elbow, hand, P(elbow), this.joint[elbow]);
      set(this.joint[hand], lower, P(hand));
    }
    this.apply(pose);
  }

  /** The walk cycle: each leg swings from the hip, opposite to the other, its knee bending as it comes forward; the chest
   *  twists a little against the stride. phase is the distance walked, weight fades it in and out. */
  poseWalk(phase: number, weight: number): void {
    const pose = this.bones.map((_, i) => ({ q: this.restGlobal[i].q.clone(), p: this.restGlobal[i].p.clone() }));
    const bone = (j: number) => this.joint[j];
    const side = pose[bone(J.HipL)].p.clone().sub(pose[bone(J.HipR)].p);
    if (side.lengthSq() < 1e-10) { this.reset(); return; }
    side.normalize();
    const under = (b: number, top: number) => { for (let i = b; i >= 0; i = this.parent[i]) if (i === top) return true; return false; };
    const turn = (top: number, at: THREE.Vector3, q: THREE.Quaternion) => {
      for (let b = 0; b < this.bones.length; b++) {
        if (!under(b, top)) continue;
        pose[b] = { q: q.clone().multiply(pose[b].q), p: at.clone().add(pose[b].p.clone().sub(at).applyQuaternion(q)) };
      }
    };
    const rad = (d: number) => (d * Math.PI) / 180;
    for (const [hip, knee, offset] of [[J.HipL, J.KneeL, 0], [J.HipR, J.KneeR, Math.PI]]) {
      const ph = phase + offset;
      const swing = rad(WALK.swing) * weight * Math.sin(ph), bend = rad(WALK.knee) * weight * Math.max(0, Math.cos(ph));
      turn(bone(hip), pose[bone(hip)].p.clone(), new THREE.Quaternion().setFromAxisAngle(side, -swing));
      turn(bone(knee), pose[bone(knee)].p.clone(), new THREE.Quaternion().setFromAxisAngle(side, bend));
    }
    turn(this.chest, pose[this.chest].p.clone(), new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0, 1, 0), rad(WALK.sway) * weight * Math.sin(phase)));
    this.apply(pose);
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
