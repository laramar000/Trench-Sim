import * as THREE from 'three';
import { J } from '../rig';
import { Q, V, arc, clamp01, smooth } from './maths';
import type { Carriage } from './profile';
import type { Side } from './pose';

// What a hand lets go of. In the files a weapon or a shield hangs on the bone of the hand that holds it (skin.ts), and nothing
// else does, so that bone can leave the hand: the thing falls by itself, turns on to its flat side and lies there.

/** A thing held, in the figure's rest space: where it is gripped, its middle (from there), its thinnest way and half its
 *  thickness that way, and how far it reaches from its middle. */
export interface Thing { side: Side; grip: THREE.Vector3; mid: THREE.Vector3; thin: THREE.Vector3; half: number; reach: number; long: THREE.Vector3; /** A broad thing (a shield): half its breadth, across its longest and its thinnest way; else 0. */ broad: number }
/** Where a thing is: its grip and how it is turned from rest, in the world. */
export interface Lies { p: THREE.Vector3; q: THREE.Quaternion }

const known = new WeakMap<object, (Thing | null)[]>();

/** What each hand of a figure can drop. Worked out once per figure file. */
export function thingsOf(figure: THREE.Object3D, R: (j: number) => THREE.Vector3, b: Carriage): (Thing | null)[] {
  let first: object | null = null;
  figure.traverse((o) => { if (!first && (o as THREE.SkinnedMesh).isSkinnedMesh) first = (o as THREE.SkinnedMesh).geometry; });
  if (!first) return [null, null];
  const was = known.get(first);
  if (was) return was;
  const made = ([0, 1] as Side[]).map((s) => (b.bare || b.wheels || b.grown ? null : thing(figure, s, R(s === 0 ? J.HandL : J.HandR))));
  known.set(first, made);
  return made;
}

function thing(figure: THREE.Object3D, side: Side, grip: THREE.Vector3): Thing | null {
  const all: THREE.Vector3[] = [], name = side === 0 ? 'handL' : 'handR';
  figure.traverse((o) => {
    const mesh = o as THREE.SkinnedMesh;
    if (!mesh.isSkinnedMesh || mesh.userData.grown) return;   // (an arm is not let go of)
    const at = mesh.geometry.getAttribute('position') as THREE.BufferAttribute, index = mesh.geometry.getAttribute('skinIndex'), weight = mesh.geometry.getAttribute('skinWeight');
    for (let i = 0; i < at.count; i++) if (weight.getX(i) > 0.9 && mesh.skeleton.bones[index.getX(i)]?.name === name) all.push(V().fromBufferAttribute(at, i));
  });
  if (all.length < 8) return null;
  // Its longest way, then the thinnest across that.
  const mean = all.reduce((a, x) => a.add(x), V()).divideScalar(all.length);
  let long = all.reduce((a, x) => (x.distanceToSquared(mean) > a.distanceToSquared(mean) ? x : a), all[0]).clone().sub(mean).normalize();
  for (let k = 0; k < 12; k++) { const n = V(); for (const x of all) { const d = x.clone().sub(mean); n.addScaledVector(d, d.dot(long)); } long = n.normalize(); }
  const across = Math.abs(long.y) < 0.9 ? V(0, 1, 0).cross(long).normalize() : V(1, 0, 0).cross(long).normalize(), other = long.clone().cross(across);
  let thin = across, half = Infinity, middle = 0;
  for (let k = 0; k < 36; k++) {
    const w = across.clone().multiplyScalar(Math.cos(k * Math.PI / 36)).addScaledVector(other, Math.sin(k * Math.PI / 36));
    let lo = Infinity, hi = -Infinity;
    for (const x of all) { const d = x.dot(w); lo = Math.min(lo, d); hi = Math.max(hi, d); }
    if ((hi - lo) / 2 < half) { half = (hi - lo) / 2; thin = w; middle = (hi + lo) / 2; }
  }
  let lo = Infinity, hi = -Infinity;
  for (const x of all) { const d = x.dot(long); lo = Math.min(lo, d); hi = Math.max(hi, d); }
  const mid = mean.clone().addScaledVector(thin, middle - mean.dot(thin)).addScaledVector(long, (lo + hi) / 2 - mean.dot(long));
  const over = long.clone().cross(thin), reach = (hi - lo) / 2;
  let from = Infinity, to = -Infinity;
  for (const x of all) { const d = x.dot(over); from = Math.min(from, d); to = Math.max(to, d); }
  const breadth = (to - from) / 2;
  return { side, grip: grip.clone(), mid: mid.sub(grip), thin, half, reach, broad: breadth > reach * 0.35 ? breadth : 0, long };
}

/** A thing's way from the hand to the ground: when it is let go, where it was, how fast it went and where it comes to lie. */
export interface Drop { t0: number; from: Lies; mid0: THREE.Vector3; rise: number; g: number; seconds: number; to: THREE.Quaternion; mid1: THREE.Vector3; spin: THREE.Vector3; thing: Thing; scale: number }

/** Lets it go at t0. body: the line of the trunk where it will lie (hips, neck), which it does not fall into (thick: how far off);
 *  near: where one who is Down has a hand, so that he can reach it. beside: laid along the trunk instead, so far off it, its head toward his. lays: it is laid along the trunk, on that side of it. */
export function letGo(thing: Thing, scale: number, from: Lies, speed: THREE.Vector3, t0: number, level: number, tall: number, body: [THREE.Vector3, THREE.Vector3], thick: number, near: THREE.Vector3 | null, beside = 0, lays: THREE.Vector3 | null = null): Drop {
  const g = 9.81 * tall / 1.75, middle = (l: Lies) => thing.mid.clone().multiplyScalar(scale).applyQuaternion(l.q).add(l.p), mid0 = middle(from);
  const up = thing.thin.clone().applyQuaternion(from.q), to = arc(up, V(0, up.y < 0 ? -1 : 1, 0)).multiply(from.q);
  const y1 = level + thing.half * scale, rise = Math.max(-tall, Math.min(speed.y, tall)), seconds = Math.max(0.08, (rise + Math.sqrt(rise * rise + 2 * g * Math.max(0, mid0.y - y1))) / g);
  const mid1 = V(mid0.x + speed.x * seconds * 0.6, y1, mid0.z + speed.z * seconds * 0.6);
  if (near) { const wide = V(mid1.x - near.x, 0, mid1.z - near.z), over = wide.length() - tall * 0.1 - thing.reach * scale * 0.4; if (over > 0) mid1.addScaledVector(wide.normalize(), -over); }
  // Clear of the body: moved off to the side it falls on.
  const [a, b] = body.map((p) => p.clone().setY(0)), ab = b.clone().sub(a), flat = mid1.clone().setY(0), n = clamp01(flat.clone().sub(a).dot(ab) / Math.max(ab.lengthSq(), 1e-6)), off = flat.clone().sub(a.clone().addScaledVector(ab, n));
  const need = thick + Math.max(thing.half, thing.broad * 0.9) * scale;   // (a shield is not lain on)
  if (off.length() < need) { const way = off.lengthSq() > 1e-6 ? off.clone().normalize() : V(ab.z, 0, -ab.x).normalize(); mid1.addScaledVector(way, need - off.length()); }
  if (beside > 0 && ab.lengthSq() > 1e-6) {
    const way = off.lengthSq() > 1e-6 ? off.clone().addScaledVector(ab, -off.dot(ab) / ab.lengthSq()) : V(); if (way.lengthSq() < 1e-6) way.set(ab.z, 0, -ab.x);
    mid1.copy(a).addScaledVector(ab, 0.6).addScaledVector(way.normalize(), beside).setY(y1);
    const lies = thing.mid.clone().applyQuaternion(to).setY(0); if (lies.lengthSq() > 1e-6) to.premultiply(arc(lies.normalize(), ab.clone().normalize()));
  }
  if (lays && ab.lengthSq() > 1e-6) {
    const along = ab.clone().normalize(), lies = thing.long.clone().applyQuaternion(to).setY(0), away = lays.clone().setY(0).addScaledVector(along, -lays.dot(along)).normalize();
    if (lies.lengthSq() > 0.1 && away.lengthSq() > 0.5) {
      to.premultiply(arc(lies.normalize(), lies.dot(along) < 0 ? along.clone().negate() : along.clone()));
      const m = thing.mid.clone().multiplyScalar(scale).applyQuaternion(to), at = Math.max(ab.length() * 0.3, Math.min(ab.length() * 0.7, (near ?? from.p).clone().setY(0).sub(a).dot(along)));
      const c = a.clone().addScaledVector(along, at + m.dot(along) * 0.6).addScaledVector(away, thick + tall * 0.13); mid1.set(c.x, y1, c.z);
    }
  }
  const long = V(0, 1, 0).cross(thing.thin.clone().applyQuaternion(to)).normalize();
  return { t0, from: { p: from.p.clone(), q: from.q.clone() }, mid0, rise, g, seconds, to, mid1, spin: long.lengthSq() > 0.5 ? long : V(1, 0, 0), thing, scale };
}

/** A long thing comes to lie beside the body, along it: only its middle is kept off (letGo), and the rest could go through the trunk. */
export function alongside(d: Drop, [a, b]: [THREE.Vector3, THREE.Vector3], thick: number): Drop {
  const way = V(b.x - a.x, 0, b.z - a.z), long = d.thing.mid.clone().applyQuaternion(d.to).setY(0);   // (from its grip to its middle)
  if (way.lengthSq() < 1e-6 || long.lengthSq() < 1e-6) return d;
  way.normalize(); if (way.dot(long) < 0) way.negate();   // the shorter turn
  const turn = Math.atan2(way.x, way.z) - Math.atan2(long.x, long.z), side = V(way.z, 0, -way.x), off = V(d.mid1.x - a.x, 0, d.mid1.z - a.z).dot(side), need = thick + d.thing.reach * d.scale * 0.7;
  d.to.premultiply(Q().setFromAxisAngle(V(0, 1, 0), turn));
  if (Math.abs(off) < need) d.mid1.addScaledVector(side, (off < 0 ? -need : need) - off);
  return d;
}

/** Where it is at moment t. */
export function fallen(d: Drop, t: number): Lies {
  const s = Math.max(0, t - d.t0), p = clamp01(s / d.seconds), after = s - d.seconds;
  const mid = V(d.mid0.x + (d.mid1.x - d.mid0.x) * p, p < 1 ? Math.max(d.mid1.y, d.mid0.y + d.rise * s - d.g * s * s / 2) : d.mid1.y, d.mid0.z + (d.mid1.z - d.mid0.z) * p);
  const q = d.from.q.clone().slerp(d.to, smooth(p * p));
  // It strikes on one end and claps down.
  if (after > 0 && after < 0.22) { const k = Math.sin(Math.PI * after / 0.22) * (1 - after / 0.22); q.premultiply(Q().setFromAxisAngle(d.spin, 0.16 * k)); mid.y += Math.sin(0.16 * k) * d.thing.reach * d.scale * 0.5; }
  return { p: mid.sub(d.thing.mid.clone().multiplyScalar(d.scale).applyQuaternion(q)), q };
}
