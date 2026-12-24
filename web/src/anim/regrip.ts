import * as THREE from 'three';
import { clone as cloneSkinned } from 'three/examples/jsm/utils/SkeletonUtils.js';
import { J, Rig } from '../rig';
import { Q, V, arc, smooth, turn } from './maths';
import { out, type Side } from './pose';
import { freeArms, type Axis } from './skin';
import type { Load } from './loadout';
import type { Carriage } from './profile';

// A figure given other weapons than its file has. Its own are taken off, it is bent once into a stance that holds the new ones
// (its skin moved, its skeleton's rest moved with it), and they are put in its hands and on its belt. What comes out is a figure
// like any other: every motion works from how a figure stands, so all of them work from this. Done once for a figure and a load.

/** What a figure made here tells the body that moves it (body.ts), carried on its root. */
export interface Armed { carriage: Carriage; axis: ([number[], number, number, number[]] | null)[] }
export const armedOf = (figure: THREE.Object3D): Armed | null => (figure.userData.armed as Armed | undefined) ?? null;
export const axesOf = (a: Armed): (Axis | null)[] => a.axis.map((x) => x && { dir: V(...x[0] as [number, number, number]), back: x[1], front: x[2], tip: V(...x[3] as [number, number, number]) });

const HELD = /Weapon|Shield/;
/** The joint at a hand is a little beyond its fist (make_figures.py: 0.35 of the forearm past the wrist, the fist's middle 0.045 m). */
const FIST = 0.043;
const same = (a: string, b: string) => a.replace('.', '') === b.replace('.', '');
const skins = (o: THREE.Object3D): THREE.SkinnedMesh[] => { const all: THREE.SkinnedMesh[] = []; o.traverse((c) => { if ((c as THREE.SkinnedMesh).isSkinnedMesh) all.push(c as THREE.SkinnedMesh); }); return all; };
const partOf = (m: THREE.Object3D) => `${m.name} ${m.parent?.name ?? ''}`;

/** A copy without its own weapons, its shapes its own. */
function bare(root: THREE.Object3D): THREE.Object3D {
  const copy = cloneSkinned(root);
  for (const m of skins(copy)) if (HELD.test(partOf(m))) m.removeFromParent(); else { m.geometry = m.geometry.clone(); m.geometry.userData = {}; }
  return copy;
}

/** A hood is one piece with its cloak, on the back; what is over the neck turns with the head, or the face comes through it. */
function hooded(figure: THREE.Object3D, name: string, neck: number, metre: number): void {
  if (name !== 'blind-marksman') return;
  for (const m of skins(figure)) if (/Back/.test(partOf(m))) {
    const at = m.geometry.getAttribute('position'), index = m.geometry.getAttribute('skinIndex'), weight = m.geometry.getAttribute('skinWeight'), bone = (n: string) => m.skeleton.bones.findIndex((b) => b.name === n);
    for (let i = 0; i < at.count; i++) { const w = smooth((at.getY(i) - neck) / (0.09 * metre)); index.setXYZW(i, bone('chest'), bone('head'), 0, 0); weight.setXYZW(i, 1 - w, w, 0, 0); }
  }
}

/** root: the bare figure (load.file) as loaded; armoury: the weapons by name. */
export function regrip(root: THREE.Object3D, load: Load, armoury: Map<string, THREE.Mesh>): THREE.Group {
  const { file } = load, metre = 1.2 * 0.7 / load.height;   // a figure's file is 1.2 high; a man is drawn 0.7 inches to the metre
  const from = bare(root), made = bare(root) as THREE.Group, rig = Rig.of(from, file)!, mover = rig.mover, { stance } = load;
  const R = (j: number) => rig.jointRest(j), chestRest = rig.chestRest(), pelvis = R(J.Hips);
  // The skin of what is made is bound as the moving figure's is, before that has hung its skirts and stood its feet: those come again.
  freeArms(made, R, chestRest, mover.profile.name, !!mover.build.b.bare);
  for (const o of [from, made]) hooded(o, mover.profile.name, R(J.Neck).y, metre);

  // ---- the pose ----
  const hip = pelvis.clone(), chestQ = turn(...stance.chest), knees: THREE.Vector3[] = [], ankles: THREE.Vector3[] = [];
  const legs = ([0, 1] as Side[]).map((i) => { const [h, k] = i === 0 ? [J.HipL, J.KneeL] : [J.HipR, J.KneeR], sole = mover.soles[i], rh = R(h), rk = R(k); return { h, k, f: i === 0 ? J.FootL : J.FootR, sole, rh, rk, l1: rh.distanceTo(rk), l2: rk.distanceTo(sole.ankle) }; });
  if (stance.kneels) hip.y += legs[1].l1 * 0.985 + 0.055 * metre - legs[1].rh.y;
  else hip.y += Math.min(...legs.map((l) => (l.l1 + l.l2) * 0.965 + l.sole.high - l.rh.y));
  rig.begin();
  rig.put(J.Hips, Q(), hip);
  const chest = chestRest.clone().sub(pelvis).add(hip), byChest = (p: THREE.Vector3) => p.clone().sub(chestRest).applyQuaternion(chestQ).add(chest);
  rig.putChest(chestQ, chest);
  const headQ = chestQ.clone().multiply(turn(...stance.head)), neck = byChest(R(J.Neck));
  rig.put(J.Neck, headQ, neck); rig.put(J.HeadTop, headQ, R(J.HeadTop).sub(R(J.Neck)).applyQuaternion(headQ).add(neck));

  /** Two bones from a point to a point, the middle joint towards a pole. */
  const limb = (a: number, m: number, start: THREE.Vector3, to: THREE.Vector3, l1: number, l2: number, pole: THREE.Vector3, base: THREE.Quaternion, end: THREE.Vector3): { mid: THREE.Vector3; at: THREE.Vector3; lower: THREE.Quaternion } => {
    const way = to.clone().sub(start), d = Math.min(way.length(), (l1 + l2) * 0.999), dir = way.normalize(), side = pole.clone().addScaledVector(dir, -pole.dot(dir)).normalize();
    const x = (l1 * l1 - l2 * l2 + d * d) / (2 * d), y = Math.sqrt(Math.max(0, l1 * l1 - x * x)), mid = start.clone().addScaledVector(dir, x).addScaledVector(side, y), at = start.clone().addScaledVector(dir, d);
    const upper = arc(R(m).sub(R(a)).applyQuaternion(base), mid.clone().sub(start)).multiply(base), lower = arc(end.clone().sub(R(m)).applyQuaternion(upper), at.clone().sub(mid)).multiply(upper);
    rig.put(a, upper, start); rig.put(m, lower, mid);
    return { mid, at, lower };
  };

  // The arms: each fist to its place, what it holds laid through it.
  const arms = ([0, 1] as Side[]).map((i) => { const [s, e, h] = i === 0 ? [J.ShoulderL, J.ElbowL, J.HandL] : [J.ShoulderR, J.ElbowR, J.HandR], l1 = R(s).distanceTo(R(e)), l2 = R(e).distanceTo(R(h)) - FIST * metre; return { s, e, h, l1, l2, shoulder: byChest(R(s)), fist: R(h).lerp(R(e), FIST * metre / R(e).distanceTo(R(h))) }; });
  const spot = (i: Side, g: { at: number[] }) => arms[i].shoulder.clone().add(V(g.at[0] * out(i), g.at[1], g.at[2]).multiplyScalar(arms[i].l1 + arms[i].l2));
  const facing = (way: number[], i: Side) => { const z = V(way[0] * out(i), way[1], way[2]).normalize(), up = Math.abs(z.y) > 0.8 ? V(0, 0, -1) : V(0, 1, 0), x = up.cross(z).normalize(); return Q().setFromRotationMatrix(new THREE.Matrix4().makeBasis(x, z.clone().cross(x), z)); };
  const placed: { model: string; bone: string; at: THREE.Vector3; q: THREE.Quaternion; name: string }[] = [];
  const fists: (THREE.Vector3 | null)[] = [null, null];
  for (const i of [1, 0] as Side[]) {
    const g = stance.hand[i], model = load.held[i];
    if (!g) continue;
    const at = fists[i] = spot(i, g);
    if (model) placed.push({ model, bone: i === 0 ? 'hand.L' : 'hand.R', at, q: facing(g.way, i), name: placed.length === 0 ? 'Weapon' : 'Weapon2' });
  }
  for (const i of [0, 1] as Side[]) {
    const other = placed[0], off = other && armoury.get(other.model)?.userData.off as [number, number, number] | undefined, a = arms[i];
    const to = fists[i] ?? (off ? V(...off).multiplyScalar(metre).applyQuaternion(other.q).add(other.at) : a.fist);
    const { lower, at, mid } = limb(a.s, a.e, a.shoulder, to, a.l1, a.l2, V(0.55 * out(i), -0.8, -0.25), chestQ, a.fist);
    rig.put(a.h, lower, at.clone().addScaledVector(at.clone().sub(mid).normalize(), FIST * metre));
  }

  // The legs: standing, a foot a little ahead and both flat; or the right knee and shin on the ground, the left foot planted ahead.
  for (const i of [0, 1] as Side[]) {
    const l = legs[i], start = l.rh.clone().sub(pelvis).add(hip), L = l.l1 + l.l2, flat = Q().setFromAxisAngle(V(0, 1, 0), -Math.atan2(l.sole.toe.x, l.sole.toe.z)).multiply(l.sole.flat);
    const down = stance.kneels && i === 1, foot = down ? turn(168, 8).multiply(flat) : turn(0, out(i) * (stance.kneels ? 4 : 13)).multiply(flat);
    const to = down ? V(start.x + 0.02 * L * out(i), 0.07 * metre, start.z + 0.045 * L - l.l2 * 0.985)
      : V(start.x + out(i) * 0.05 * L, l.sole.high, start.z + (stance.kneels ? 0.47 : i === 0 ? 0.1 : -0.11) * L);
    const { mid, at } = limb(l.h, l.k, start, to, l.l1, l.l2, down ? V(0, -1, 0.6) : V(0.12 * out(i), stance.kneels ? 1 : 0, 1), Q(), l.sole.ankle);
    rig.put(l.f, foot, R(l.f).sub(l.sole.ankle).applyQuaternion(foot).add(at));
    knees.push(mid); ankles.push(at);
  }
  rig.end();
  mover.skirt?.hang(Q(), pelvis, hip, knees, ankles, V());

  // ---- the skin and the skeleton's rest, moved into it ----
  from.updateMatrixWorld(true); made.updateMatrixWorld(true);
  const posed = skins(from), p = V(), n = V();
  skins(made).forEach((mesh, k) => {
    const g = mesh.geometry, at = g.getAttribute('position') as THREE.BufferAttribute, normal = g.getAttribute('normal') as THREE.BufferAttribute, was = posed[k], pos = was.geometry.getAttribute('position') as THREE.BufferAttribute;
    const moved = new Float32Array(at.count * 3), turned = new Float32Array(at.count * 3);
    for (let i = 0; i < at.count; i++) {
      p.fromBufferAttribute(pos, i); n.fromBufferAttribute(normal, i).multiplyScalar(1e-3).add(p);
      was.applyBoneTransform(i, p); was.applyBoneTransform(i, n);
      p.toArray(moved, i * 3); n.sub(p).normalize().toArray(turned, i * 3);
    }
    g.setAttribute('position', new THREE.BufferAttribute(moved, 3)); g.setAttribute('normal', new THREE.BufferAttribute(turned, 3));
    g.computeBoundingBox(); g.computeBoundingSphere();
  });
  const bones = skins(made)[0].skeleton.bones, ends = skins(from)[0].skeleton.bones;
  // What each bone's inverse is of its place: the same for all, and it stays.
  const first = new Map(skins(made).map((m) => [m, m.skeleton.bones.map((b, i) => b.matrixWorld.clone().multiply(m.skeleton.boneInverses[i]))]));
  const sorted = [...bones].sort((a, b) => depth(a) - depth(b));
  for (const b of sorted) {
    const end = V().setFromMatrixPosition(ends.find((e) => e.name === b.name)!.matrixWorld);
    const foot = same(b.name, 'foot.L') ? 0 : same(b.name, 'foot.R') ? 1 : -1;
    if (foot >= 0) end.copy(ankles[foot]).setY(0);   // (the file has the ground under the ankle)
    b.position.copy(b.parent!.worldToLocal(end));
    b.updateMatrixWorld(true);
  }
  const bound = new Map<THREE.Skeleton, THREE.Skeleton>();
  for (const m of skins(made)) {
    let own = bound.get(m.skeleton);
    if (!own) bound.set(m.skeleton, own = new THREE.Skeleton(m.skeleton.bones, m.skeleton.bones.map((b, i) => b.matrixWorld.clone().invert().multiply(first.get(m)![i]))));
    m.bind(own, m.bindMatrix);
  }

  // ---- the weapons ----
  const body = skins(made).find((m) => /Body/.test(partOf(m))) ?? skins(made)[0];
  // On the belt: haft down, clear of the body along all of it (rays outward from the middle of the hips; the arms are not in the way).
  const solid = skins(made).filter((m) => !/Accent/.test(partOf(m))).map((m) => {
    const at = m.geometry.getAttribute('position'), index = m.geometry.getIndex(), bone = m.geometry.getAttribute('skinIndex'), arm = m.skeleton.bones.map((b) => /arm|hand/.test(b.name)), count = index ? index.count : at.count, tris: THREE.Vector3[][] = [];
    for (let i = 0; i < count; i += 3) { const t = [0, 1, 2].map((o) => (index ? index.getX(i + o) : i + o)); if (!t.some((v) => arm[bone.getX(v)])) tris.push(t.map((v) => V().fromBufferAttribute(at, v))); }
    return tris;
  }).flat();
  load.belt.forEach((model, k) => {
    const y = hip.y + 0.03 * metre, a = (k === 0 ? -98 : 98) * Math.PI / 180, way = V(Math.sin(a), 0, Math.cos(a)), ray = new THREE.Ray(), hit = V(); let far = 0;
    const z = V(way.x * 0.06, 1, -0.16).normalize(), x = z.clone().cross(way).normalize(), q = Q().setFromRotationMatrix(new THREE.Matrix4().makeBasis(x, z.clone().cross(x), z));
    for (let down = -0.04; down < 0.42; down += 0.03) for (const beside of [-0.02, 0.02]) {
      const haft = z.clone().multiplyScalar(-down * metre / z.y), off = haft.dot(way);
      ray.set(hip.clone().setY(y).add(haft).addScaledVector(way, -off).add(V(-way.z, 0, way.x).multiplyScalar(beside * metre)), way);
      for (const [a, b, c] of solid) if (ray.intersectTriangle(a, b, c, false, hit)) { const d = hit.distanceTo(ray.origin); if (d < 0.32 * metre) far = Math.max(far, d - off); }
    }
    const slung = V(...(armoury.get(model)?.userData.slung as [number, number, number] | undefined ?? [0, 0, 0])).multiplyScalar(metre).applyQuaternion(q);
    placed.push({ model, bone: 'pelvis', at: hip.clone().setY(y).addScaledVector(way, far + 0.018 * metre).sub(slung), q, name: `Gear${k}` });
  });
  const axis: Armed['axis'] = [null, null], hands = [J.HandL, J.HandR].map((j) => V().setFromMatrixPosition(ends.find((e) => same(e.name, j === J.HandL ? 'hand.L' : 'hand.R'))!.matrixWorld));
  for (const w of placed) {
    const source = armoury.get(w.model)!, g = source.geometry.clone(), count = g.getAttribute('position').count, bone = body.skeleton.bones.findIndex((b) => same(b.name, w.bone));
    g.userData = {};
    g.applyMatrix4(new THREE.Matrix4().compose(w.at, w.q, V(metre, metre, metre)));
    g.setAttribute('skinIndex', new THREE.BufferAttribute(new Uint16Array(count * 4).map((_, i) => (i % 4 === 0 ? bone : 0)), 4));
    g.setAttribute('skinWeight', new THREE.BufferAttribute(new Float32Array(count * 4).map((_, i) => (i % 4 === 0 ? 1 : 0)), 4));
    const mesh = new THREE.SkinnedMesh(g, source.material);
    mesh.name = w.name; mesh.castShadow = source.castShadow; mesh.receiveShadow = source.receiveShadow; mesh.frustumCulled = false; mesh.userData.shared = true;
    body.parent!.add(mesh); mesh.updateMatrixWorld(true);
    mesh.bind(body.skeleton, body.bindMatrix);
    const side = w.bone === 'hand.L' ? 0 : w.bone === 'hand.R' ? 1 : -1;
    if (side < 0) continue;
    const dir = V(0, 0, 1).applyQuaternion(w.q), muzzle = V(...(source.userData.muzzle as [number, number, number])).multiplyScalar(metre).applyQuaternion(w.q).add(w.at), at = g.getAttribute('position') as THREE.BufferAttribute;
    let back = Infinity, front = -Infinity;
    for (let i = 0; i < count; i++) { const d = p.fromBufferAttribute(at, i).sub(hands[side]).dot(dir); back = Math.min(back, d); front = Math.max(front, d); }
    axis[side] = [dir.toArray(), back, front, muzzle.toArray()];
    if (load.carriage.two) axis[1 - side] = [dir.toArray(), back + hands[side].clone().sub(hands[1 - side]).dot(dir), front + hands[side].clone().sub(hands[1 - side]).dot(dir), muzzle.toArray()];
  }
  made.userData = { ...root.userData, armed: { carriage: load.carriage, axis } satisfies Armed };
  return made;
}

const depth = (b: THREE.Object3D): number => ((b.parent as THREE.Bone | null)?.isBone ? 1 + depth(b.parent!) : 0);
