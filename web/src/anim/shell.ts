import * as THREE from 'three';
import { V, smooth } from './maths';

// The body of a figure as a wall for its arms: how far forward it comes at each place (its chest with what it wears, which turns, and its hips with
// their skirts, which stay), seen from the front as two grids of depths. The stance it is bent into (regrip.ts) and every motion after it (body.ts) keep
// the arms and what they hold before it. Display only.

type Deep = [back: number, front: number];
const NOT = /arm|hand|head|neck|shin|foot|lowerleg/;
const at = (cell: number, x: number, y: number) => Math.round(x / cell) * 4096 + Math.round(y / cell);

export class Shell {
  private readonly chest = new Map<number, Deep>();
  private readonly hips = new Map<number, Deep>();
  private readonly cell: number;

  /** metre: how long one is for the figure, in its own space. */
  constructor(meshes: THREE.SkinnedMesh[], private readonly metre: number) {
    const cell = this.cell = 0.016 * metre, p = V();
    for (const m of meshes) {
      if (/Weapon|Shield|Gear|Kept|Strap/.test(`${m.name} ${m.parent?.name ?? ''}`)) continue;
      const place = m.geometry.getAttribute('position'), index = m.geometry.getIndex(), bone = m.geometry.getAttribute('skinIndex'), count = index ? index.count : place.count;
      const of = m.skeleton.bones.map((b) => (NOT.test(b.name) ? null : /chest/.test(b.name) ? this.chest : this.hips));
      for (let i = 0; i < count; i += 3) {
        const t = [0, 1, 2].map((o) => (index ? index.getX(i + o) : i + o)), g = of[bone.getX(t[0])]; if (!g || !t.every((v) => of[bone.getX(v)])) continue;
        const [a, b, c] = t.map((v) => V().fromBufferAttribute(place, v)), n = Math.max(1, Math.ceil(Math.max(a.distanceTo(b), b.distanceTo(c), c.distanceTo(a)) / cell));
        for (let u = 0; u <= n; u++) for (let v = 0; v <= n - u; v++) { p.copy(a).multiplyScalar(n - u - v).addScaledVector(b, u).addScaledVector(c, v).divideScalar(n); const k = at(cell, p.x, p.y), had = g.get(k); if (!had) g.set(k, [p.z, p.z]); else { had[0] = Math.min(had[0], p.z); had[1] = Math.max(had[1], p.z); } }
      }
    }
  }

  /** Whether a point (as at rest, by the chest or by the hips) is in the body or less than `room` metres before it. */
  within(which: 'chest' | 'hips', p: THREE.Vector3, room: number): boolean { const d = this[which].get(at(this.cell, p.x, p.y)); return !!d && p.z > d[0] && p.z < d[1] + room * this.metre; }

  /** How far a point has to come forward to be `room` metres before the body: 0 clear of it, less towards its edges and for what goes round behind it, so
   *  that it grows and goes without a jump. */
  forward(which: 'chest' | 'hips', p: THREE.Vector3, room: number): number {
    const g = this[which], c = this.cell; let sum = 0;
    for (let i = -2; i <= 2; i++) for (let j = -2; j <= 2; j++) {
      const d = g.get(at(c, p.x + i * c, p.y + j * c)); if (!d) continue;
      const front = d[1] + room * this.metre, deep = front - p.z; if (deep <= 0) continue;
      sum += deep * smooth((p.z - d[0]) / Math.max(front - d[0], 1e-6) / 0.35);
    }
    return sum / 25;
  }
}
