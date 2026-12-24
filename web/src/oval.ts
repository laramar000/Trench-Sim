import * as THREE from 'three';

/** An oval base as the rules measure it (Client.Core OvalShape): everything within `cap` of the line from (-x, -y) to (x, y) about its centre. */
export interface Oval { cap: number; x: number; y: number }

type Based = { radius: number; oval?: Oval | null };

/** The base's outline, `grow` further out, counter-clockwise, `n` steps round each end. */
function outline(o: Oval, grow: number, n = 14): THREE.Vector2[] {
  const r = o.cap + grow, a = Math.atan2(o.y, o.x), points: THREE.Vector2[] = [];
  for (const end of [1, -1]) {
    for (let i = 0; i <= n; i++) {
      const t = a + (end > 0 ? -Math.PI / 2 : Math.PI / 2) + (Math.PI * i) / n;
      points.push(new THREE.Vector2(end * o.x + r * Math.cos(t), end * o.y + r * Math.sin(t)));
    }
  }
  return points;
}

/** A flat ring round the base from `inner` to `outer` beyond its edge, to be laid down with rotation.x = -90 degrees. */
export function ringRound(b: Based, inner: number, outer: number, segments = 32): THREE.BufferGeometry {
  if (!b.oval) return new THREE.RingGeometry(Math.max(b.radius + inner, 0.01), b.radius + outer, segments);
  const flipped = { cap: b.oval.cap, x: b.oval.x, y: -b.oval.y };
  const shape = new THREE.Shape(outline(flipped, outer));
  shape.holes.push(new THREE.Path(outline(flipped, inner)));
  return new THREE.ShapeGeometry(shape);
}

/** The base itself, `height` thick about its middle. */
export function slab(b: Based, height: number, segments = 28): THREE.BufferGeometry {
  if (!b.oval) return new THREE.CylinderGeometry(b.radius, b.radius, height, segments);
  const shape = new THREE.Shape(outline({ cap: b.oval.cap, x: b.oval.x, y: -b.oval.y }, 0));
  return new THREE.ExtrudeGeometry(shape, { depth: height, bevelEnabled: false }).rotateX(-Math.PI / 2).translate(0, -height / 2, 0);
}

/** An open wall round the base, `grow` beyond its edge, `height` tall about its middle. */
export function wallRound(b: Based, grow: number, height: number): THREE.BufferGeometry {
  if (!b.oval) return new THREE.CylinderGeometry(b.radius + grow, b.radius + grow, height, 20, 1, true);
  const edge = outline(b.oval, grow, 10), strip = new THREE.PlaneGeometry(1, 1, edge.length, 1), at = strip.getAttribute('position');
  for (let i = 0; i < at.count; i++) { const p = edge[(i % (edge.length + 1)) % edge.length]!; at.setXYZ(i, p.x, i <= edge.length ? height / 2 : -height / 2, p.y); }
  return strip;
}

/** How far a point is beyond the base's edge (negative on it), the point given from the base's centre. */
export function beyond(b: Based, dx: number, dy: number): number {
  const o = b.oval;
  if (!o) return Math.hypot(dx, dy) - b.radius;
  const t = Math.max(-1, Math.min(1, (dx * o.x + dy * o.y) / (o.x * o.x + o.y * o.y)));
  return Math.hypot(dx - t * o.x, dy - t * o.y) - o.cap;
}

/** The way an oval base points, as the figures' yaw (0 faces south, down the table). */
export const yawOf = (o: Oval): number => Math.atan2(o.x, o.y);

/** The same base pointing at yaw 0, to be turned by its holder. */
export const ahead = (o: Oval): Oval => ({ cap: o.cap, x: 0, y: Math.hypot(o.x, o.y) });
