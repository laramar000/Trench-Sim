import * as THREE from 'three';
import { clone as cloneSkinned } from 'three/examples/jsm/utils/SkeletonUtils.js';
import { J, Rig } from '../rig';
import { Q, V, arc, smooth, turn } from './maths';
import { out, type Side } from './pose';
import { PLATED } from './plated';
import { LOOSE, freeArms, type Axis } from './skin';
import { KIND, sizeOf, wornIn, type Load, type Ready } from './loadout';
import { Shell } from './shell';
import { weld, type Hung } from '../cloth';
import type { Carriage } from './profile';

// A figure given other weapons than its file has. Its own are taken off, it is bent once into a stance that holds the new ones
// (its skin moved, its skeleton's rest moved with it), and they are put in its hands and on its belt. What comes out is a figure
// like any other: every motion works from how a figure stands, so all of them work from this. Done once for a figure and a load.

/** What a figure made here tells the body that moves it (body.ts), carried on its root. */
export interface Armed {
  carriage: Carriage; /** How long a metre is in its space. */ metre: number; axis: ([number[], number, number, number[]] | null)[];
  /** How each bone (by name) was turned from the file's rest into this one, so that it can pass from one of its holds to the other (rig.ts). */
  turned: Record<string, number[]>;
  /** What hangs from the weapon in its right hand (cloth.ts). */
  hung: { hinge: number[]; way: number[] } | null;
}
export const armedOf = (figure: THREE.Object3D): Armed | null => (figure.userData.armed as Armed | undefined) ?? null;
export const axesOf = (a: Armed): (Axis | null)[] => a.axis.map((x) => x && { dir: V(...x[0] as [number, number, number]), back: x[1], front: x[2], tip: V(...x[3] as [number, number, number]) });

type Three = [number, number, number];
export const hungOf = (a: Armed): Hung | null => a.hung && { bone: LOOSE, hinge: V(...a.hung.hinge as Three), way: V(...a.hung.way as Three) };
const HELD = /Weapon|Shield/;
/** The joint at a hand is a little beyond its fist (make_figures.py: 0.35 of the forearm past the wrist, the fist's middle 0.045 m). */
const FIST = 0.043;
const same = (a: string, b: string) => a.replace('.', '') === b.replace('.', '');
const skins = (o: THREE.Object3D): THREE.SkinnedMesh[] => { const all: THREE.SkinnedMesh[] = []; o.traverse((c) => { if ((c as THREE.SkinnedMesh).isSkinnedMesh) all.push(c as THREE.SkinnedMesh); }); return all; };
const partOf = (m: THREE.Object3D) => `${m.name} ${m.parent?.name ?? ''}`;

/** The points of the whole pieces of a mesh that a test on its name and their middle picks. */
function told(m: THREE.SkinnedMesh, test: NonNullable<Ready['drops']>): Set<number> {
  const { place, members, pieces } = weld(m.geometry), all = new Set<number>(), name = partOf(m);
  for (const piece of pieces) if (test(name, piece.reduce((a, i) => a.add(place[i]), V()).divideScalar(piece.length))) for (const i of piece) for (const k of members[i]) all.add(k);
  return all;
}

/** The triangles whose three corners all pass. */
function corners(g: THREE.BufferGeometry, has: (v: number) => boolean): number[] {
  const index = g.getIndex(), count = index ? index.count : g.getAttribute('position').count, out: number[] = [];
  for (let i = 0; i < count; i += 3) { const t = [0, 1, 2].map((o) => (index ? index.getX(i + o) : i + o)); if (t.every(has)) out.push(...t); }
  return out;
}

/** A copy without its own weapons, its shapes its own. */
function bare(root: THREE.Object3D, { drops, grown }: Ready): THREE.Object3D {
  const copy = cloneSkinned(root);
  for (const m of skins(copy)) if (HELD.test(partOf(m)) && !grown) m.removeFromParent(); else {
    const bound = m.geometry.userData.bound as THREE.BufferAttribute[] | undefined;
    m.geometry = m.geometry.clone(); m.geometry.userData = {};
    if (bound) { m.geometry.setAttribute('skinIndex', bound[0].clone()); m.geometry.setAttribute('skinWeight', bound[1].clone()); }
    if (grown && HELD.test(partOf(m))) {   // (it aims as a hand does, all of it)
      const bone = m.skeleton.bones.findIndex((b) => same(b.name, 'hand.L')), index = m.geometry.getAttribute('skinIndex'), weight = m.geometry.getAttribute('skinWeight');
      for (let i = 0; i < index.count; i++) { index.setXYZW(i, bone, 0, 0, 0); weight.setXYZW(i, 1, 0, 0, 0); }
      m.name = 'Weapon2'; m.userData.grown = true; continue;
    }
    if (!drops) continue;
    // Whole pieces of it that belong to what its file has it hold.
    const gone = told(m, drops);
    if (gone.size > 0) m.geometry.setIndex(corners(m.geometry, (v) => !gone.has(v)));
  }
  return copy;
}

/** A hand modelled apart from its arm goes with the hand it is, all of it (in a file with the fists close together one can be bound to the other). */
function mitts(figure: THREE.Object3D, hands: THREE.Vector3[], metre: number): void {
  for (const m of skins(figure)) if (/Body/.test(partOf(m))) {
    const { place, members, pieces } = weld(m.geometry), index = m.geometry.getAttribute('skinIndex'), weight = m.geometry.getAttribute('skinWeight');
    for (const piece of pieces) {
      const c = piece.reduce((a, i) => a.add(place[i]), V()).divideScalar(piece.length), near = hands.map((h) => h.distanceTo(c)), i = near[0] < near[1] ? 0 : 1;
      if (piece.length > 60 || near[i] > 0.09 * metre) continue;
      const bone = m.skeleton.bones.findIndex((b) => same(b.name, i === 0 ? 'hand.L' : 'hand.R'));
      for (const v of piece) for (const k of members[v]) { index.setXYZW(k, bone, 0, 0, 0); weight.setXYZW(k, 1, 0, 0, 0); }
    }
  }
}

/** A hood is one piece with its cloak, on the back; what is over the neck turns with the head, or the face comes through it. */
function hooded(figure: THREE.Object3D, name: string, neck: number, metre: number): void {
  if (name !== 'blind-marksman') return;
  for (const m of skins(figure)) if (/Back/.test(partOf(m))) {
    const at = m.geometry.getAttribute('position'), index = m.geometry.getAttribute('skinIndex'), weight = m.geometry.getAttribute('skinWeight'), bone = (n: string) => m.skeleton.bones.findIndex((b) => b.name === n);
    for (let i = 0; i < at.count; i++) { const w = smooth((at.getY(i) - neck) / (0.09 * metre)); index.setXYZW(i, bone('chest'), bone('head'), 0, 0); weight.setXYZW(i, 1 - w, w, 0, 0); }
  }
}

/** A living thing on it gets a bone of its own, at its feet, upright as it stands: it can leave its perch (performer.ts). */
function perch(m: THREE.SkinnedMesh, own: THREE.Skeleton, on: string, metre: number): void {
  const bone = new THREE.Bone(), parent = own.bones.find((b) => same(b.name, on))!, g = m.geometry, box = g.boundingBox!, index = g.getAttribute('skinIndex'), weight = g.getAttribute('skinWeight');
  bone.name = 'perched'; parent.add(bone);
  bone.position.copy(parent.worldToLocal(m.localToWorld(V((box.min.x + box.max.x) / 2, box.min.y + TAIL * metre, (box.min.z + box.max.z) / 2))));   // (its tail hangs lower than its feet)
  bone.quaternion.copy(parent.getWorldQuaternion(Q()).invert()); bone.updateMatrixWorld(true);
  for (let i = 0; i < index.count; i++) { index.setXYZW(i, own.bones.length, 0, 0, 0); weight.setXYZW(i, 1, 0, 0, 0); }
  m.bind(new THREE.Skeleton([...own.bones, bone], [...own.boneInverses, bone.matrixWorld.clone().invert().multiply(own.bones[0].matrixWorld).multiply(own.boneInverses[0])]), m.bindMatrix);
}
const TAIL = 0.11;

/** root: the figure (load.file) as loaded, its size measured (userData.box); hold: which of its holds; armoury: the weapons by name. */
export function regrip(root: THREE.Object3D, load: Load, hold: number, armoury: Map<string, THREE.Mesh>): THREE.Group {
  const { file } = load, held = load.holds[hold], { stance } = held, own = !load.ready.bare;   // own: it stands as its file has it
  const metre = 0.7 * (load.ready.big ?? 1) * (root.userData.box as { sizeY: number }).sizeY / load.height;   // a man is drawn 0.7 inches to the metre
  // (What is in its left hand goes when that hand holds something.)
  const { palm } = load.ready, ready: Ready = palm && (held.held[0] || held.carriage.two) ? { ...load.ready, drops: (part, c) => palm.test(part) || !!load.ready.drops?.(part, c) } : load.ready;
  const from = bare(root, ready), made = bare(root, ready) as THREE.Group;
  const { shows } = ready;
  if (shows) for (const o of [from, made]) for (const m of skins(o)) if (!shows(partOf(m), held)) m.removeFromParent();
  const rig = Rig.of(from, file)!, mover = rig.mover;
  const R = (j: number) => rig.jointRest(j), chestRest = rig.chestRest(), pelvis = R(J.Hips);
  // The skin of what is made is bound as the moving figure's is, before that has hung its skirts and stood its feet: those come again.
  if (!PLATED.has(mover.profile.name)) freeArms(made, R, chestRest, mover.profile.name, false);   // (its file binds each plate whole)
  for (const o of [from, made]) hooded(o, mover.profile.name, R(J.Neck).y, metre);

  if (!load.ready.fists) for (const figure of [from, made]) mitts(figure, [R(J.HandL), R(J.HandR)], metre);

  // ---- the pose ----
  const hip = pelvis.clone(), chestQ = Q(), knees: THREE.Vector3[] = [], ankles: THREE.Vector3[] = [];
  const legs = ([0, 1] as Side[]).map((i) => { const [h, k] = i === 0 ? [J.HipL, J.KneeL] : [J.HipR, J.KneeR], sole = mover.soles[i], rh = R(h), rk = R(k); return { h, k, f: i === 0 ? J.FootL : J.FootR, sole, rh, rk, l1: rh.distanceTo(rk), l2: rk.distanceTo(sole.ankle) }; });
  if (own) { /* as its file has it */ } else if (stance.kneels) hip.y += legs[1].l1 * 0.985 + 0.055 * metre - legs[1].rh.y;
  else hip.y += Math.min(...legs.map((l) => (l.l1 + l.l2) * 0.965 + l.sole.high - l.rh.y));
  const chest = chestRest.clone().sub(pelvis).add(hip), byChest = (p: THREE.Vector3) => p.clone().sub(chestRest).applyQuaternion(chestQ).add(chest);

  /** Two bones from a point to a point, the middle joint towards a pole. */
  const limb = (a: number, m: number, start: THREE.Vector3, to: THREE.Vector3, l1: number, l2: number, pole: THREE.Vector3, base: THREE.Quaternion, end: THREE.Vector3): { mid: THREE.Vector3; at: THREE.Vector3; lower: THREE.Quaternion } => {
    const way = to.clone().sub(start), d = Math.min(way.length(), (l1 + l2) * 0.999), dir = way.normalize(), side = pole.clone().addScaledVector(dir, -pole.dot(dir)).normalize();
    const x = (l1 * l1 - l2 * l2 + d * d) / (2 * d), y = Math.sqrt(Math.max(0, l1 * l1 - x * x)), mid = start.clone().addScaledVector(dir, x).addScaledVector(side, y), at = start.clone().addScaledVector(dir, d);
    const upper = arc(R(m).sub(R(a)).applyQuaternion(base), mid.clone().sub(start)).multiply(base), lower = arc(end.clone().sub(R(m)).applyQuaternion(upper), at.clone().sub(mid)).multiply(upper);
    rig.put(a, upper, start); rig.put(m, lower, mid);
    return { mid, at, lower };
  };

  // The arms: each fist to its place, what it holds laid through it.
  const arms = ([0, 1] as Side[]).map((i) => { const [s, e, h] = i === 0 ? [J.ShoulderL, J.ElbowL, J.HandL] : [J.ShoulderR, J.ElbowR, J.HandR], l1 = R(s).distanceTo(R(e)), l2 = R(e).distanceTo(R(h)) - FIST * metre; return { s, e, h, l1, l2, shoulder: V(), fist: R(h).lerp(R(e), FIST * metre / R(e).distanceTo(R(h))) }; });
  /** Turned to its stance's side, or only a part of the way. */
  const twist = (k: number): void => { chestQ.copy(turn(stance.chest[0], stance.chest[1] * k, stance.chest[2])); for (const a of arms) a.shoulder.copy(byChest(R(a.s))); };
  twist(1); let twisted = 1;
  const spot = (i: Side, g: { at: number[] }) => arms[i].shoulder.clone().add(V(g.at[0] * out(i), g.at[1], g.at[2]).multiplyScalar(arms[i].l1 + arms[i].l2));
  const facing = (way: number[], i: Side, flat = false) => { const z = V(way[0] * out(i), way[1], way[2]).normalize(), up = flat ? V(out(i), 0, 0) : Math.abs(z.y) > 0.8 ? V(0, 0, -1) : V(0, 1, 0), x = up.cross(z).normalize(); return Q().setFromRotationMatrix(new THREE.Matrix4().makeBasis(x, z.clone().cross(x), z)); };
  const placed: { model: string; bone: string; at: THREE.Vector3; q: THREE.Quaternion; name: string; size?: THREE.Vector3; /** (Of a holster: where what it holds hangs.) */ with?: THREE.Vector3 }[] = [];
  const fists: (THREE.Vector3 | null)[] = [null, null];
  const sized = (model: string): number => sizeOf(load, model) / (load.ready.big ?? 1);
  for (const i of [1, 0] as Side[]) {
    if (i === 0 && load.ready.grown) { fists[0] = byChest(arms[0].fist); continue; }   // (as it grew)
    const g = stance.hand[i], model = held.held[i];
    if (!g) continue;
    const own = stance.sculpted ? arms.map((a) => byChest(a.fist)) : null, line = own && own[0].clone().sub(own[1]).normalize();
    const at = fists[i] = own ? own[1] : g.still ? byChest(arms[i].fist) : spot(i, g), q = line ? facing([-line.x, line.y, line.z], 1) : facing(g.way, i, g.still), fore = g.by ?? (g.fore && model ? armoury.get(model)?.userData.off as Three | undefined : undefined);
    if (model) placed.push({ model, bone: i === 0 ? 'hand.L' : 'hand.R', at: fore ? at.clone().sub(V(...fore).multiplyScalar(metre * sized(model!)).applyQuaternion(q)) : at, q, name: KIND(model) === 'shield' ? 'Shield' : placed.some((w) => w.name === 'Weapon') ? 'Weapon2' : 'Weapon' });
  }
  const more = load.ready.third;
  if (held.third && more) placed.push({ model: held.third, bone: 'chest', at: byChest(V(...more.at)), q: chestQ.clone().multiply(facing(more.way, 0)), name: 'Weapon3' });
  if (stance.sculpted) {   // (the hand on the fore-end, not over the barrel or under it)
    const w = placed[0], off = armoury.get(w.model)?.userData.off as Three | undefined;
    if (off) { const l = arms[0], to = byChest(l.fist), need = V(...off).multiplyScalar(metre * sized(w.model)), along = Math.min(need.z, Math.max(need.z * 0.5, to.clone().sub(w.at).length())), turnTo = arc(V(need.x, need.y, along).applyQuaternion(w.q), to.clone().sub(w.at)); w.q = turnTo.multiply(w.q); fists[0] = V(need.x, need.y, along).applyQuaternion(w.q).add(w.at); }
  }
  // How much of an arm bent so would lie within the body: between the foremost and the hindmost of it there, the chest with what it wears as it
  // turns and the hips with their skirts as they stay (shell.ts).
  const shell = stance.sculpted ? null : new Shell(skins(from), metre), q0 = V(), q1 = Q(), q2 = V();
  const within = (v: THREE.Vector3, room: number): boolean => !!shell && (shell.within('chest', q0.copy(v).sub(chest).applyQuaternion(q1.copy(chestQ).invert()).add(chestRest), room) || shell.within('hips', q0.copy(v).sub(hip).add(pelvis), room));
  const buried = (i: Side, to: THREE.Vector3, pole: THREE.Vector3): number => {
    const a = arms[i], way = to.clone().sub(a.shoulder), d = Math.min(way.length(), (a.l1 + a.l2) * 0.999), dir = way.normalize(), side = pole.clone().addScaledVector(dir, -pole.dot(dir)).normalize(), x = (a.l1 * a.l1 - a.l2 * a.l2 + d * d) / (2 * d);
    const mid = a.shoulder.clone().addScaledVector(dir, x).addScaledVector(side, Math.sqrt(Math.max(0, a.l1 * a.l1 - x * x))), at = a.shoulder.clone().addScaledVector(dir, d);
    // (Its middle, and its skin on either side, over and under.)
    const deep = (p: THREE.Vector3) => [[0, 0], [0.03, 0], [-0.03, 0], [0, 0.03], [0, -0.03]].reduce((n, [x, y]) => n + (within(q2.set(p.x + x * metre, p.y + y * metre, p.z), 0.03) ? 0.2 : 0), 0);
    return [0.55, 0.75].reduce((sum, k) => sum + deep(a.shoulder.clone().lerp(mid, k)) * 0.7, 0) + [0, 0.2, 0.4, 0.6, 0.8, 1, 1.12].reduce((sum, k) => sum + deep(mid.clone().lerp(at, k)) * (k > 0.9 ? 1.4 : 1), 0);
  };
  // The elbow is down and out; where that would put the arm through the body it comes round to the front.
  const POLES = [[0.55, -0.8, -0.25], [0.8, -0.7, 0.1], [0.9, -0.5, 0.5], [0.7, -0.4, 0.9], [1, 0, 0.4], [1, -0.3, -0.3], [1, 0.25, 0]];
  let slid = 1, short = 0;   // how far along the weapon the second hand is, of where it goes; and how much nearer still it had to come to reach
  const reaches = (i: Side): THREE.Vector3 => {
    const other = placed[0], off = other && armoury.get(other.model)?.userData.off as Three | undefined, a = arms[i];
    let to = fists[i] ?? a.fist;
    // (Too far along the weapon to reach: the hand holds it nearer.)
    if (!fists[i] && off) for (let s = slid; s > 0.4; s -= 0.05) { short = slid - s; to = V(...off).multiplyScalar(metre * s).applyQuaternion(other.q).add(other.at); if (to.distanceTo(a.shoulder) < (a.l1 + a.l2) * 0.97) break; }
    return to;
  };
  const pole = (i: Side, to: THREE.Vector3) => { if (i === 0 && load.ready.grown) return { v: R(J.ElbowL).sub(R(J.ShoulderL).lerp(arms[0].fist, 0.5)).applyQuaternion(chestQ), cost: 0 }; let best = { v: V(), cost: Infinity }; for (let k = 0; k < POLES.length && k * 0.3 < best.cost; k++) { const p = POLES[k], v = V(p[0] * out(i), p[1], p[2]), cost = buried(i, to, v) + k * 0.3; if (cost < best.cost) best = { v, cost }; } return best; };
  // (The foot of a long haft goes by the body, not into it.)
  const tail = (): number => { const w = placed[0], g = w && armoury.get(w.model)?.geometry; if (!g || stance.sculpted) return 0; if (!g.boundingBox) g.computeBoundingBox(); const end = g.boundingBox!.min.z * metre; return [0.4, 0.6, 0.8, 1].filter((k) => within(V(0, 0, end * k).applyQuaternion(w.q).add(w.at), 0.06)).length * 0.6 + (KIND(w.model) === 'hip' ? [0, 0.08, 0.16, 0.24].filter((z) => within(V(0, 0, z * metre).applyQuaternion(w.q).add(w.at), 0.05)).length : 0); };
  const bends = () => ([0, 1] as Side[]).map((i) => pole(i, reaches(i))), far = (i: Side) => reaches(i).distanceTo(arms[i].shoulder) / (arms[i].l1 + arms[i].l2), cost = (b: { cost: number }[]) => b[0].cost + b[1].cost + 60 * Math.max(0, far(0) - 0.97) + short * 5 + tail();
  let bend = bends();
  const both = placed.length === 1 && !stance.sculpted && !fists[0] && armoury.get(placed[0].model)?.userData.off;
  if (both && cost(bend) >= 1) {
    // A weapon in both hands is held further off, further over, higher or steeper, the hands closer together, the chest less turned: whatever of that
    // clears the body with the least change.
    const w = placed[0], q = w.q.clone(), g = stance.hand[1]!, L = arms[1].l1 + arms[1].l2, long = /^(polearm|greataxe|maul|greatsword)$/.test(KIND(w.model));
    const put = (o: typeof best) => { twist(twisted = o.turned); slid = o.slide; w.at.copy(spot(1, g)).add(V(o.across * L, o.up * L, o.ahead * L)); w.q.copy(turn(o.tilt).multiply(q)); fists[1]!.copy(w.at); };
    let best = { cost: cost(bend), across: 0, ahead: 0, up: 0, tilt: 0, turned: 1, slide: 1, bend };
    for (const turned of [1, 0.65, 0.3]) for (const slide of long ? [1, 0.8, 0.62] : KIND(w.model) === 'rifle' || KIND(w.model) === 'sniper' ? [1, 0.85] : [1]) for (const tilt of long ? [0, -12, -24] : [0]) for (const up of [0, 0.09, -0.09]) for (const across of [0, 0.08, 0.16, 0.24, 0.32, -0.1, -0.2]) for (let ahead = -0.35; ahead < 0.41; ahead += 0.05) {
      const move = 2 * Math.hypot(across, up, ahead) - tilt / 60 + (1 - turned) * 1.2 + (1 - slide) * 1.5; if (move >= best.cost) continue;
      const now = { cost: 0, across, ahead, up, tilt, turned, slide, bend }; put(now);
      if (far(1) > 0.97) continue;
      now.bend = bends(); now.cost = cost(now.bend) + move;
      if (now.cost < best.cost) best = now;
    }
    put(best); bend = best.bend;
  } else if (!stance.sculpted) for (const i of [0, 1] as Side[]) {
    // A hand with its own weapon or none: it moves out or ahead until its arm is clear.
    const fist = fists[i], item = placed.find((x) => x.bone === (i === 0 ? 'hand.L' : 'hand.R')); if (!fist || bend[i].cost < 1) continue;
    const start = fist.clone(), held0 = item?.at.clone(), L = arms[i].l1 + arms[i].l2, put = (across: number, ahead: number, up: number) => { const by = V(across * L * out(i), up * L, ahead * L); fist.copy(start).add(by); if (item) item.at.copy(held0!).add(by); };
    let best = { cost: bend[i].cost, across: 0, ahead: 0, up: 0, bend: bend[i] };
    for (const up of item ? [0] : [0, 0.12, 0.24, 0.36]) for (const across of [0, 0.08, 0.16, 0.24, 0.32]) for (const ahead of [0, 0.08, 0.16, 0.24, 0.32, 0.4]) {   // (an empty one up too)
      const move = 2 * Math.hypot(across, ahead, up); if (move >= best.cost) continue;
      put(across, ahead, up); if (far(i) > 0.97) continue;
      const now = pole(i, reaches(i)), sum = now.cost + move; if (sum < best.cost) best = { cost: sum, across, ahead, up, bend: now };
    }
    put(best.across, best.ahead, best.up); bend[i] = best.bend;
  }
  rig.begin();
  rig.put(J.Hips, Q(), hip); rig.putChest(chestQ, chest);
  const headQ = chestQ.clone().multiply(turn(stance.head[0], stance.head[1] * twisted, stance.head[2])), neck = byChest(R(J.Neck));
  rig.put(J.Neck, headQ, neck); rig.put(J.HeadTop, headQ, R(J.HeadTop).sub(R(J.Neck)).applyQuaternion(headQ).add(neck));
  for (const i of [0, 1] as Side[]) {
    if (stance.hand[i]?.still) { for (const j of [arms[i].s, arms[i].e, arms[i].h]) rig.put(j, chestQ, byChest(R(j))); continue; }
    const a = arms[i], { lower, at, mid } = limb(a.s, a.e, a.shoulder, reaches(i), a.l1, a.l2, bend[i].v, chestQ, a.fist);
    rig.put(a.h, lower, at.clone().addScaledVector(at.clone().sub(mid).normalize(), FIST * metre));
  }

  // The legs: standing, a foot a little ahead and both flat; or the right knee and shin on the ground, the left foot planted ahead.
  if (!own) for (const i of [0, 1] as Side[]) {
    const l = legs[i], start = l.rh.clone().sub(pelvis).add(hip), L = l.l1 + l.l2, flat = Q().setFromAxisAngle(V(0, 1, 0), -Math.atan2(l.sole.toe.x, l.sole.toe.z)).multiply(l.sole.flat);
    const down = stance.kneels && i === 1, foot = down ? turn(168, 8).multiply(flat) : turn(0, out(i) * (stance.kneels ? 4 : 13)).multiply(flat);
    const to = down ? V(start.x + 0.02 * L * out(i), 0.07 * metre, start.z + 0.045 * L - l.l2 * 0.985)
      : V(start.x + out(i) * 0.05 * L, l.sole.high, start.z + (stance.kneels ? 0.47 : i === 0 ? 0.1 : -0.11) * L);
    const { mid, at } = limb(l.h, l.k, start, to, l.l1, l.l2, down ? V(0, -1, 0.6) : V(0.12 * out(i), stance.kneels ? 1 : 0, 1), Q(), l.sole.ankle);
    rig.put(l.f, foot, R(l.f).sub(l.sole.ankle).applyQuaternion(foot).add(at));
    knees.push(mid); ankles.push(at);
  }
  rig.end();
  if (!own) mover.skirt?.hang(Q(), pelvis, hip, knees, ankles, V());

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
  const turned = rig.turnedByName(), bones = skins(made)[0].skeleton.bones, ends = skins(from)[0].skeleton.bones;
  // What each bone's inverse is of its place: the same for all, and it stays.
  const first = new Map(skins(made).map((m) => [m, m.skeleton.bones.map((b, i) => b.matrixWorld.clone().multiply(m.skeleton.boneInverses[i]))]));
  const sorted = [...bones].sort((a, b) => depth(a) - depth(b));
  for (const b of sorted) {
    const end = V().setFromMatrixPosition(ends.find((e) => e.name === b.name)!.matrixWorld);
    const foot = same(b.name, 'foot.L') ? 0 : same(b.name, 'foot.R') ? 1 : -1;
    if (foot >= 0 && !own) end.copy(ankles[foot]).setY(0);   // (the file has the ground under the ankle)
    b.position.copy(b.parent!.worldToLocal(end));
    b.updateMatrixWorld(true);
  }
  const bound = new Map<THREE.Skeleton, THREE.Skeleton>();
  for (const m of skins(made)) {
    let own = bound.get(m.skeleton);
    if (!own) bound.set(m.skeleton, own = new THREE.Skeleton(m.skeleton.bones, m.skeleton.bones.map((b, i) => b.matrixWorld.clone().invert().multiply(first.get(m)![i]))));
    m.bind(own, m.bindMatrix);
    if (ready.perches?.test(partOf(m))) perch(m, own, held.held[0] || held.carriage.two ? 'chest' : 'hand.L', metre);
  }

  // ---- the weapons ----
  const body = skins(made).find((m) => /Body/.test(partOf(m))) ?? skins(made)[0];
  // What the body is made of where things hang on it (the arms are not in the way).
  const small: boolean[] = [];   // (of what hangs at its belt or is trimmed on it already)
  const solid = held.belt.length + held.back.length === 0 && !load.ready.keeps ? [] : skins(made).map((m) => {
    const at = m.geometry.getAttribute('position'), index = m.geometry.getIndex(), bone = m.geometry.getAttribute('skinIndex'), arm = m.skeleton.bones.map((b) => /arm|hand/.test(b.name)), count = index ? index.count : at.count, tris: THREE.Vector3[][] = [];
    for (let i = 0; i < count; i += 3) { const t = [0, 1, 2].map((o) => (index ? index.getX(i + o) : i + o)); if (!t.some((v) => arm[bone.getX(v)])) { tris.push(t.map((v) => V().fromBufferAttribute(at, v))); small.push(/Hip|Accent/.test(partOf(m))); } }
    return tris;
  }).flat();
  // (A ball round each triangle: most are passed over without a closer look.)
  const balls = solid.map(([a, b, c]) => { const m = V().add(a).add(b).add(c).divideScalar(3); return [m.x, m.y, m.z, Math.max(m.distanceToSquared(a), m.distanceToSquared(b), m.distanceToSquared(c))]; }), struck = V();
  /** How far along a ray the last (or, for `any`, some) triangle is that it meets within `most`; -1: none. */
  const along = (ray: THREE.Ray, most: number, any: boolean): number => {
    const { origin: o, direction: d } = ray; let far = -1;
    for (let i = 0; i < balls.length; i++) {
      const b = balls[i], x = b[0] - o.x, y = b[1] - o.y, z = b[2] - o.z, t = x * d.x + y * d.y + z * d.z;
      if (x * x + y * y + z * z - t * t > b[3] * 1.0001 + 1e-12) continue;
      if (ray.intersectTriangle(solid[i][0], solid[i][1], solid[i][2], false, struck)) { const n = struck.distanceTo(o); if (n < most) { if (any) return n; far = Math.max(far, n); } }
    }
    return far;
  };
  const local = (model: string) => { const size = metre * sized(model), at = armoury.get(model)!.geometry.getAttribute('position'), step = Math.max(1, Math.floor(at.count / 260)), all: THREE.Vector3[] = []; for (let i = 0; i < at.count; i += step) all.push(V().fromBufferAttribute(at, i).multiplyScalar(size)); return all; };
  /** Laid against the body: turned so (q), its `slung` point out from a point within the body, just far enough to clear what is under it all along. Of the
   *  places to try, the first where it is seen: not under a cloak, a flap or a plate, nor behind what already hangs there. `sink`: the share of it that may
   *  sink into a fold. */
  interface Place { centre: THREE.Vector3; way: THREE.Vector3; q: THREE.Quaternion }
  const hangs: THREE.Vector3[][] = [];
  const lay = (model: string, bone: string, name: string, places: Place[], slung: THREE.Vector3, reach: number, sink: number): void => {
    const shape = local(model), ray = new THREE.Ray(); let found: { cost: number; at: THREE.Vector3; q: THREE.Quaternion; all: THREE.Vector3[] } | null = null;
    for (const [n, { centre, way, q }] of places.entries()) {
      if (found && found.cost <= n * 0.12) break;
      const points = shape.map((v) => v.clone().sub(slung).applyQuaternion(q)), side = V(0, 1, 0).cross(way).normalize(), under: { v: THREE.Vector3; far: number }[] = [];
      for (const v of points) {
        ray.set(centre.clone().add(v).addScaledVector(way, -v.dot(way)), way);
        const far = along(ray, reach, false);
        if (far >= 0) under.push({ v, far });
      }
      // Leaning in or out as the body under it does, so that it lies on it along its length.
      let best = { push: 0, gap: Infinity, lean: Q() };
      if (under.length > 0) for (let d = -14; d <= 30; d += 4) {
        const lean = Q().setFromAxisAngle(side, d * Math.PI / 180), out = under.map(({ v, far }) => far - v.clone().applyQuaternion(lean).dot(way)).sort((a, b) => b - a), push = out[Math.floor(out.length * sink)], gap = out.reduce((sum, o) => sum + Math.abs(push - o), 0) / out.length + Math.abs(d) * 0.0002 * metre;
        if (gap < best.gap) best = { push, gap, lean };
      }
      const turned = best.lean.clone().multiply(q), from = centre.clone().addScaledVector(way, best.push + 0.002 * metre).sub(slung.clone().applyQuaternion(turned)), all = shape.map((v) => v.clone().applyQuaternion(turned).add(from));
      // How much of it cannot be seen from where it faces: nearly level and from above.
      let hidden = 0; const few = all.filter((_, i) => i % 6 === 0);
      for (const v of few) for (const y of [0.25, 0.9]) { ray.set(v, V(way.x, y, way.z).normalize()); ray.origin.addScaledVector(ray.direction, 0.03 * metre); if (along(ray, Infinity, true) >= 0) hidden++; }
      const crowded = few.filter((v) => hangs.some((h) => h.some((o) => o.distanceToSquared(v) < (0.045 * metre) ** 2))).length / few.length;
      const cost = n * 0.12 + 1.5 * hidden / (few.length * 2) + 2 * crowded + (under.length === 0 ? 3 : Math.max(0, best.gap / metre - 0.015) * 12);
      if (!found || cost < found.cost) found = { cost, at: from, q: turned, all };
    }
    hangs.push(found!.all.filter((_, i) => i % 3 === 0));
    placed.push({ model, bone, at: found!.at, q: found!.q, name });
  };
  /** A strap drawn tight round the body: over what stands out, across the hollows. centre, and the way of its plane (x across, y up). */
  const strap = (bone: string, name: string, centre: THREE.Vector3, x: THREE.Vector3, y: THREE.Vector3, most: number, wide: number): void => {
    const leather = armoury.get('strap'), worn = solid.filter((_, i) => !small[i]); if (!leather) return;   // (under a pouch or a bottle, not over it)
    const N = 40, ray = new THREE.Ray(), hit = V(), normal = x.clone().cross(y).normalize(), found: [number, number][] = [];
    for (let i = 0; i < N; i++) {
      const a = i / N * Math.PI * 2, dir = x.clone().multiplyScalar(Math.cos(a)).addScaledVector(y, Math.sin(a)); let far = -1;
      for (const o of [-0.4, 0.4]) { ray.set(centre.clone().addScaledVector(normal, o * wide), dir); for (const [p, q, r] of worn) if (ray.intersectTriangle(p, q, r, false, hit)) { const d = hit.distanceTo(ray.origin); if (d < most) far = Math.max(far, d); } }
      if (far > 0) { far += 0.007 * metre; found.push([Math.cos(a) * far, Math.sin(a) * far]); }
    }
    // (What only sticks out, a wire or a pole, is passed under.)
    const reach = (p: [number, number]) => Math.hypot(...p), kept = found.filter((p, i) => { const by = [-6, -5, -4, 4, 5, 6].map((o) => reach(found[(i + o + found.length) % found.length])).sort((a, b) => a - b); return reach(p) < by[3] * 1.3; });
    if (kept.length < 8) return;
    // Its outline: the hull of those points.
    const sorted = kept.sort((a, b) => a[0] - b[0] || a[1] - b[1]), half = (list: [number, number][]) => { const h: [number, number][] = []; for (const p of list) { while (h.length > 1 && (h[h.length - 1][0] - h[h.length - 2][0]) * (p[1] - h[h.length - 2][1]) - (h[h.length - 1][1] - h[h.length - 2][1]) * (p[0] - h[h.length - 2][0]) <= 0) h.pop(); h.push(p); } return h.slice(0, -1); };
    const ring = [...half(sorted), ...half([...sorted].reverse())], source = leather.geometry, P = source.getAttribute('position'), T = source.getAttribute('uv'), up = source.getAttribute('normal');
    // (Its leather: the broad face of the length of strap in the file.)
    const face = Array.from({ length: P.count }, (_, i) => i).filter((i) => up.getY(i) > 0.9), pick = (sx: number, sz: number) => face.reduce((a, b) => (P.getX(b) * sx * 5 + P.getZ(b) * sz > P.getX(a) * sx * 5 + P.getZ(a) * sz ? b : a)), uv = (i: number) => [T.getX(i), T.getY(i)], u00 = uv(pick(-1, -1)), u10 = uv(pick(1, -1)), u01 = uv(pick(-1, 1));
    const pos: number[] = [], tex: number[] = [], index: number[] = [], long = 0.3; let run = 0;
    const put = (p: [number, number], side: number, deep: number, along: number) => { const n = Math.hypot(...p), k = (n - deep) / n; pos.push(...centre.clone().addScaledVector(x, p[0] * k).addScaledVector(y, p[1] * k).addScaledVector(normal, side * wide / 2).toArray()); const f = 0.08 + 0.84 * (side + 1) / 2, g = 0.05 + 0.9 * along; tex.push(u00[0] + (u10[0] - u00[0]) * f + (u01[0] - u00[0]) * g, u00[1] + (u10[1] - u00[1]) * f + (u01[1] - u00[1]) * g); };
    ring.forEach((p, i) => {
      const next = ring[(i + 1) % ring.length], d = Math.hypot(next[0] - p[0], next[1] - p[1]) / metre, a0 = run % long / long, a1 = Math.min(1, a0 + d / long); run += d;
      const deep = 0.012 * metre, base = pos.length / 3;
      for (const [q, a] of [[p, a0], [next, a1]] as [[number, number], number][]) { put(q, -1, deep, a); put(q, -1, 0, a); put(q, 1, 0, a); put(q, 1, deep, a); }
      for (const k of [0, 1, 2]) index.push(base + k, base + k + 4, base + k + 1, base + k + 1, base + k + 4, base + k + 5);
    });
    let g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(tex, 2)); g.setIndex(index); g = g.toNonIndexed(); g.computeVertexNormals();
    for (const k of Object.keys(source.attributes)) if (!g.getAttribute(k)) g.setAttribute(k, new THREE.BufferAttribute(new Float32Array(g.getAttribute('position').count * source.getAttribute(k).itemSize).fill(1), source.getAttribute(k).itemSize));
    straps.push({ g, bone, name, material: leather.material });
  };
  const straps: { g: THREE.BufferGeometry; bone: string; name: string; material: THREE.Material | THREE.Material[] }[] = [];
  const slungOf = (model: string) => V(...(armoury.get(model)?.userData.slung as Three | undefined ?? [0, 0, 0])).multiplyScalar(metre * sized(model)), basis = (x: THREE.Vector3, z: THREE.Vector3) => Q().setFromRotationMatrix(new THREE.Matrix4().makeBasis(x, z.clone().cross(x), z));
  // What is thrown hangs at the front of the left hip; a weapon for one hand at the right one, then the left, its flat to the body, a gun's muzzle down.
  let hips = 0;
  // What it keeps from its file hangs at the left hip.
  const kept = load.ready.keeps && skins(root).map((m) => ({ m, its: told(m, load.ready.keeps!) })).find((k) => k.its.size > 0), DEG = Math.PI / 180;
  /** The places round the hips to try, the one it is for first: near it, then further round (never the front), a little higher or lower. */
  const round = (a: number, y: number, turnOf: (way: THREE.Vector3) => THREE.Quaternion): Place[] => [[0, 0], [14, 0], [-14, 0], [0, -0.05], [28, 0], [-28, 0], [14, -0.05], [-14, -0.05], [0, 0.05], [42, 0], [-42, 0], [0, -0.1], [56, 0], [56, -0.05]].map(([d, h]) => {
    const to = (a + Math.sign(a) * d) * DEG, way = V(Math.sin(to), 0, Math.cos(to)); return { centre: hip.clone().setY(hip.y + (y + h) * metre), way, q: turnOf(way) };
  });
  if (kept) {
    const whole = kept.m.geometry.clone().setIndex(corners(kept.m.geometry, (v) => kept.its.has(v))), g = whole.toNonIndexed();
    const box = new THREE.Box3().setFromBufferAttribute(g.getAttribute('position') as THREE.BufferAttribute), middle = box.getCenter(V());
    g.translate(-middle.x, -box.max.y, -middle.z).scale(1 / metre, 1 / metre, 1 / metre);
    armoury = new Map(armoury).set('kept', new THREE.Mesh(g, kept.m.material));
    lay('kept', 'pelvis', 'Kept', round(72, 0.07, (way) => Q().setFromAxisAngle(V(0, 1, 0), Math.atan2(way.x, way.z) * 0.8)), V(), (load.ready.girth ?? 0.6) * metre, 0.06);
  }
  held.belt.forEach((model, k) => {
    const kind = KIND(model), thrown = kind === 'grenade' || kind === 'bomb', a = thrown ? (load.ready.keeps ? 30 : 52) : hips++ === 0 ? -98 : 98, bag = model === 'satchel-charge' || model === 'demonic-aura-grenade';
    const down = !thrown && kind !== 'club' && kind !== 'flail' && kind !== 'bomb';
    const how = (way: THREE.Vector3) => { if (kind === 'chain') return basis(way.clone(), way.clone().cross(V(0, 1, 0)));   // (its handle level, the chain hanging)
      const z = bag ? way : V(way.x * (down ? -0.1 : 0.06), down ? -1 : 1, down ? -0.2 : -0.16).normalize(), x = bag ? V(0, 1, 0).cross(way).normalize() : way.clone().addScaledVector(z, -way.dot(z)).normalize(); return basis(x, z); };
    lay(model, 'pelvis', `Gear${k}`, round(a, thrown ? 0.02 : 0.05, how), slungOf(model), (load.ready.girth ?? 0.6) * metre, 0.05);
    const worn = wornIn(model), w = placed[placed.length - 1];
    if (worn && armoury.has(worn.in)) placed.push({ ...w, with: w.at, model: worn.in, name: 'Strap', at: worn.in === 'frog' ? slungOf(model).applyQuaternion(w.q).add(w.at) : w.at, size: V(...worn.size).multiplyScalar(metre * sized(model)) });
  });
  if (load.ready.girdle && held.belt.length > 0) strap('pelvis', 'Strap', hip.clone().setY(hip.y + 0.1 * metre), V(1, 0, 0), V(0, 0, -1), 0.6 * metre, 0.045 * metre);
  // The long things across the back: the first from the left hip to over the right shoulder, the next the other way, a shield flat over them.
  held.back.forEach((model, k) => {
    const way = V(0, 0, -1), kind = KIND(model), all = local(model), lo = Math.min(...all.map((v) => v.z)), hi = Math.max(...all.map((v) => v.z)), s = k % 2 === 0 ? -1 : 1;
    const q = kind === 'shield' ? Q().setFromAxisAngle(V(0, 1, 0), Math.PI) : basis(V(0, 0, -1), V(s * 0.42, 0.9, 0).normalize()), middle = kind === 'shield' ? V() : V(0, 0, (lo + hi) / 2), centre = chest.clone().lerp(neck, 0.3);
    if (k === 0 && !load.ready.mighty) strap('chest', 'Strap', centre.clone().setZ(chest.z), V(0, 0, 1), V(s * 0.6, 0.8, 0), 0.42 * metre, 0.04 * metre);
    lay(model, 'chest', `Gear${held.belt.length + k}`, [{ centre, way, q }], middle, 0.6 * metre, 0.12);
  });
  if (held.bayonet) { const gun = placed.find((w) => armoury.get(w.model)?.userData.lug), lug = gun && armoury.get(gun.model)!.userData.lug as Three; if (gun) placed.push({ model: 'bayonet', bone: gun.bone, at: V(...lug!).multiplyScalar(metre).applyQuaternion(gun.q).add(gun.at), q: gun.q, name: 'Weapon3' }); }
  /** Hung on one bone. */
  const fix = (g: THREE.BufferGeometry, material: THREE.Material | THREE.Material[], name: string, to: string): THREE.SkinnedMesh => {
    const count = g.getAttribute('position').count, bone = body.skeleton.bones.findIndex((b) => same(b.name, to));
    g.setAttribute('skinIndex', new THREE.BufferAttribute(new Uint16Array(count * 4).map((_, i) => (i % 4 === 0 ? bone : 0)), 4));
    g.setAttribute('skinWeight', new THREE.BufferAttribute(new Float32Array(count * 4).map((_, i) => (i % 4 === 0 ? 1 : 0)), 4));
    const mesh = new THREE.SkinnedMesh(g, material); mesh.name = name; mesh.castShadow = mesh.receiveShadow = body.castShadow; mesh.frustumCulled = false; mesh.userData.shared = true;
    body.parent!.add(mesh); mesh.updateMatrixWorld(true); mesh.bind(body.skeleton, body.bindMatrix);
    return mesh;
  };
  for (const w of straps) fix(w.g, w.material, w.name, w.bone);
  let hung: Armed['hung'] = null;
  const axis: Armed['axis'] = [null, null], hands = [J.HandL, J.HandR].map((j) => V().setFromMatrixPosition(ends.find((e) => same(e.name, j === J.HandL ? 'hand.L' : 'hand.R'))!.matrixWorld));
  for (const w of placed) {
    const size = metre * sized(w.model);
    const source = armoury.get(w.model)!, g = source.geometry.clone(), count = g.getAttribute('position').count;
    g.userData = w.bone === 'pelvis' ? { sways: (w.with ?? w.at).toArray() } : {};   // (on a skirt it swings with it: cloth.ts)
    g.applyMatrix4(new THREE.Matrix4().compose(w.at, w.q, w.size ?? V(size, size, size)));
    const mesh = fix(g, source.material, w.name, w.bone); mesh.castShadow = source.castShadow; mesh.receiveShadow = source.receiveShadow;
    const side = w.bone === 'hand.L' ? 0 : w.bone === 'hand.R' ? 1 : -1;
    if (w.name === 'Weapon3' || side < 0) continue;
    const hinge = source.userData.hinge as Three | undefined;
    if (hinge && side === 1) {   // a chain: it swings from the end of its haft
      const at0 = source.geometry.getAttribute('position'), index = g.getAttribute('skinIndex') as THREE.BufferAttribute, sum = V(), h = V(...hinge).multiplyScalar(metre).applyQuaternion(w.q).add(w.at); let n = 0;
      for (let i = 0; i < count; i++) if (at0.getY(i) < hinge[1] - 0.012 && (at0.getZ(i) > hinge[2] - 0.04 || at0.getY(i) < hinge[1] - 0.06)) { sum.add(p.fromBufferAttribute(g.getAttribute('position'), i)); index.setX(i, LOOSE); n++; }
      if (n > 0) hung = { hinge: h.toArray(), way: sum.divideScalar(n).sub(h).toArray() };
    }
    const dir = V(0, 0, 1).applyQuaternion(w.q), muzzle = V(...(source.userData.muzzle as Three)).multiplyScalar(size).applyQuaternion(w.q).add(w.at), at = g.getAttribute('position') as THREE.BufferAttribute;
    let back = Infinity, front = -Infinity;
    for (let i = 0; i < count; i++) { const d = p.fromBufferAttribute(at, i).sub(hands[side]).dot(dir); back = Math.min(back, d); front = Math.max(front, d); }
    axis[side] = [dir.toArray(), back, front, muzzle.toArray()];
    if (held.carriage.two) axis[1 - side] = [dir.toArray(), back + hands[side].clone().sub(hands[1 - side]).dot(dir), front + hands[side].clone().sub(hands[1 - side]).dot(dir), muzzle.toArray()];
  }
  const limbed = load.ready.grown ? skins(made).find((m) => m.userData.grown) : undefined;
  if (limbed) {   // it points as its forearm does, and shoots from the point of its arrow
    const at = limbed.geometry.getAttribute('position'), elbow = V().setFromMatrixPosition(ends.find((e) => same(e.name, 'lowerarm.L'))!.matrixWorld), dir = hands[0].clone().sub(elbow).normalize(), tip = V();
    let back = Infinity, front = -Infinity;
    for (let i = 0; i < at.count; i++) { const d = p.fromBufferAttribute(at, i).sub(hands[0]).dot(dir); back = Math.min(back, d); if (d > front) { front = d; tip.fromBufferAttribute(at, i); } }
    axis[0] = [dir.toArray(), back, front, tip.toArray()];
  }
  made.userData = { ...root.userData, armed: { carriage: held.carriage, metre, axis, turned, hung } satisfies Armed };
  return made;
}

/** One of what it throws, by itself, as big as a figure drawn `tall` has it. */
export function thrown(load: Load, model: string | null, armoury: Map<string, THREE.Mesh>, tall: number): (() => THREE.Object3D) | null {
  const source = model ? armoury.get(model) : undefined;
  return source ? () => { const m = new THREE.Mesh(source.geometry, source.material); m.scale.setScalar(0.7 * sizeOf(load, model!) * tall / load.height); m.userData.shared = true; return m; } : null;
}

const depth = (b: THREE.Object3D): number => ((b.parent as THREE.Bone | null)?.isBone ? 1 + depth(b.parent!) : 0);
