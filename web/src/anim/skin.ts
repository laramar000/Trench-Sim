import * as THREE from 'three';
import { J } from '../rig';
import { weld, type Hung } from '../cloth';
import { Q, RAD, V, clamp01, smooth } from './maths';
import type { Side } from './pose';
import type { Carriage } from './profile';

// What is put right in a figure's file once, when it is first loaded, so that it can be posed: which bone each patch of skin
// follows, how each foot was sculpted, which way each weapon points and what hangs from it. At rest it is drawn as before.

/** A foot as sculpted: the ankle, the turn that sets it flat on its sole, the way its toes point, and the ball's distance. */
export interface Sole { ankle: THREE.Vector3; flat: THREE.Quaternion; toe: THREE.Vector3; ball: number; high: number }
/** Where a held weapon points at rest, and how far it runs behind and ahead of the hand. */
export interface Axis { dir: THREE.Vector3; back: number; front: number; /** The muzzle, at rest (short of a bayonet). */ tip: THREE.Vector3 }

/** The files bind each point to its nearest bones, so where a hand rests by the body a patch of tunic or skirt is bound to that
 *  forearm and would be dragged along when the arm moves. Such patches (they lie to one side of the forearm; a sleeve goes
 *  round it) are given back to the trunk and legs. Drawn exactly as before at rest. Done once per loaded figure. */
export function freeArms(figure: THREE.Object3D, R: (j: number) => THREE.Vector3, chest: THREE.Vector3, name: string, bare: boolean): void {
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
export const BONES = 16;

/** The same for a beast's forepaws: bound to the forearm in the file, given here to the hand's own bone, so they tread level. */
export function standPaws(figure: THREE.Object3D, R: (j: number) => THREE.Vector3, name: string): void {
  const [low, fade, reach] = name === 'alchemical-lion' ? [0.085, 0.05, 0.36] : name === 'plague-hound' ? [0.09, 0.05, 0.24] : [0.05, 0.04, 0.17];   // (its hands are as long as a man's leg)
  const hands = [R(J.HandL), R(J.HandR)];
  figure.traverse((o) => {
    const mesh = o as THREE.SkinnedMesh;
    if (!mesh.isSkinnedMesh) return;
    const at = mesh.geometry.getAttribute('position'), index = mesh.geometry.getAttribute('skinIndex') as THREE.BufferAttribute, weight = mesh.geometry.getAttribute('skinWeight') as THREE.BufferAttribute;
    const bone = (n: string) => mesh.skeleton.bones.findIndex((x) => x.name === n || x.name === n.replace('.', ''));
    const pairs = [[bone('lowerarm.L'), bone('hand.L')], [bone('lowerarm.R'), bone('hand.R')]];
    for (let i = 0; i < at.count; i++) for (const s of [0, 1] as Side[]) {
      if (index.getX(i) !== pairs[s][0] || weight.getX(i) < 0.99) continue;
      const p = V().fromBufferAttribute(at, i), share = 1 - smooth((p.y - low) / fade);
      if (share <= 0 || Math.hypot(p.x - hands[s].x, p.z - hands[s].z) > reach) continue;
      index.setY(i, pairs[s][1]); weight.setXY(i, 1 - share, share);
    }
    index.needsUpdate = weight.needsUpdate = true;
  });
}

/** The files bind a foot to its shin, so it could only slope with it. Here it goes to the foot's own bone (which carries
 *  nothing else). Done once per loaded figure; returns how each foot was sculpted. */
export function standFeet(figure: THREE.Object3D, R: (j: number) => THREE.Vector3, name: string, stout = false): [Sole, Sole] {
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
    const by = walker || name === 'assault-beast' || name === 'pit-locust' || name === 'alchemical-lion' || name === 'plague-hound' || Math.abs(now - flat) < 6 * RAD ? 0 : flat - now;
    return { ankle, high: by === 0 ? ankle.y : high, toe: ahead, ball: stout || name === 'alchemical-lion' || name === 'plague-hound' ? Math.min(high * 3, Math.max(high * 1.5, 0.8 * Math.max(0, ...points[s].filter((p) => p.y < high * 0.5).map((p) => p.clone().sub(ankle).dot(ahead))))) : high * 1.5, flat: Q().setFromAxisAngle(V(0, 1, 0).cross(ahead), by) };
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
export const LOOSE = BONES + 18;
/** What hangs from the weapon in the right hand: the pieces (by their middle) and where they hang. */
const HANGS: Record<string, { mesh: RegExp; piece: (c: THREE.Vector3) => boolean; hinge: [number, number, number] }> = {
  castigator: { mesh: /Weapon$|Weapon /, piece: (c) => c.x < -0.35, hinge: [-0.325, 1.115, 0.01] },
  'sanctified-giant': { mesh: /Weapon/, piece: (c) => c.y < 1.04 && c.x < -0.25 && c.z > 0.28, hinge: [-0.33, 1.05, 0.355] },
  'barbed-wire-banshee': { mesh: /Accent/, piece: () => true, hinge: [-0.195, 0.86, 0.48] },
};
export function hangLoose(figure: THREE.Object3D, name: string): Hung | null {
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
export function holdWeapons(figure: THREE.Object3D, name: string, hands: [THREE.Vector3, THREE.Vector3], b: Carriage): (Axis | null)[] {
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
    // The muzzle: the middle of the far end; a thin point far out before anything else is a bayonet, and the barrel ends behind it.
    const reach = (x: THREE.Vector3) => x.clone().sub(hands[s]).dot(dir), long = front - back;
    const end = (from: number) => { const slab = all.filter((x) => reach(x) <= from + 1e-6 && reach(x) > from - long * 0.055); return { slab, mid: slab.reduce((a, x) => a.add(x), V()).divideScalar(Math.max(1, slab.length)) }; };
    let tip = end(front);
    if (long > 0.4 && Math.max(...tip.slab.map((x) => x.clone().sub(tip.mid).projectOnPlane(dir).length())) < 0.007) {
      const rest = all.map(reach).filter((d) => d < front - long * 0.06);
      if (rest.length > 0) tip = end(Math.max(...rest));
    }
    return { dir, back, front, tip: tip.mid };
  });
}
