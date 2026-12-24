import * as THREE from 'three';

// The small sums every motion shares. Angles of `turn` in degrees, everything else in radians.
export const RAD = Math.PI / 180;
export const V = (x = 0, y = 0, z = 0) => new THREE.Vector3(x, y, z);
export const Q = () => new THREE.Quaternion();
export const clamp01 = (p: number) => Math.min(1, Math.max(0, p));
export const smooth = (p: number) => { const c = clamp01(p); return c * c * (3 - 2 * c); };
/** A turn from pitch (positive: forward), yaw (positive: to the figure's left) and roll, in degrees. */
export const turn = (pitch: number, yaw = 0, roll = 0) => Q().setFromEuler(new THREE.Euler(pitch * RAD, yaw * RAD, roll * RAD, 'YXZ'));

/** The shortest turn taking direction a to direction b. */
export function arc(a: THREE.Vector3, b: THREE.Vector3): THREE.Quaternion {
  return a.lengthSq() < 1e-12 || b.lengthSq() < 1e-12 ? Q() : Q().setFromUnitVectors(a.clone().normalize(), b.clone().normalize());
}

export function lerpAngle(a: number, b: number, p: number): number {
  let d = (b - a) % (Math.PI * 2);
  if (d > Math.PI) d -= Math.PI * 2;
  if (d < -Math.PI) d += Math.PI * 2;
  return a + d * p;
}

export interface Point { x: number; y: number }
export function wayLength(way: Point[]): number {
  let length = 0;
  for (let i = 1; i < way.length; i++) length += Math.hypot(way[i].x - way[i - 1].x, way[i].y - way[i - 1].y);
  return length;
}
/** The point at a share p of a way's length. */
export function pointAlong(way: Point[], p: number): Point {
  let left = wayLength(way) * p;
  for (let i = 1; i < way.length; i++) {
    const len = Math.hypot(way[i].x - way[i - 1].x, way[i].y - way[i - 1].y);
    if (left <= len || i === way.length - 1) {
      const f = len > 0 ? Math.min(1, left / len) : 1;
      return { x: way[i - 1].x + (way[i].x - way[i - 1].x) * f, y: way[i - 1].y + (way[i].y - way[i - 1].y) * f };
    }
    left -= len;
  }
  return way[way.length - 1];
}
