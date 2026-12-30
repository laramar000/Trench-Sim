import type { Point } from './maths';
import type { Brink } from '../trench';

// The rules let a model stand with its middle right at the side of a trench, above or below. Its base is drawn there; the figure stands on the
// part of it that is clear, so that no foot is in the earth or out over the edge. Display only.

/** How far off an edge a figure's middle is kept, and how high an edge it does not just step over. */
export const roomOf = (tall: number): number => Math.min(0.6, Math.max(0.3, 0.27 * tall));
export const steepOf = (tall: number): number => Math.min(0.33 * tall, 0.9);

const AROUND: readonly Point[] = [0, 2, 4, 6, 1, 3, 5, 7].map((i) => ({ x: Math.cos(i * Math.PI / 4), y: Math.sin(i * Math.PI / 4) }));

/** How far aside of a place a figure stands on it. h: how high it stands there, for a middle right on the line belongs to either side. Changes little from one place to the next one, but for across an edge. */
export function aside(brinks: readonly Brink[], x: number, y: number, tall: number, h: number, level: (x: number, y: number) => number): Point {
  const room = roomOf(tall), steep = steepOf(tall);
  let px = x, py = y;
  if (Math.abs(level(x, y) - h) > steep) {
    const NEAR = 0.06, side = AROUND.find((a) => Math.abs(level(x + a.x * NEAR, y + a.y * NEAR) - h) <= steep);
    if (side) { px += side.x * NEAR; py += side.y * NEAR; }
  }
  for (let k = 0; k < 4; k++) {
    let best = room - 1e-3, nx = 0, ny = 0;
    for (const b of brinks) {
      if (b.by <= steep) continue;
      const qx = Math.min(b.x1, Math.max(b.x0, px)), qy = Math.min(b.y1, Math.max(b.y0, py)), d = Math.hypot(px - qx, py - qy);
      if (d < best && d > 1e-4) { best = d; nx = (px - qx) / d; ny = (py - qy) / d; }
    }
    if (nx === 0 && ny === 0) break;
    px += nx * (room - best); py += ny * (room - best);
  }
  return { x: px - x, y: py - y };
}

/** How high what a figure holds has to be at each place, to be out of the earth and off the sandbags on an edge: over a trench's side, and more and
 *  more so towards it from below, so that a weapon is up before it gets there. null: no edge is near enough to matter. */
export function overEdges(brinks: readonly Brink[], x: number, y: number, tall: number, level: (x: number, y: number) => number): ((x: number, y: number) => number) | null {
  const LIP = 0.1, STEEP = 1.3, FADE = 0.4;
  const near = brinks.filter((b) => Math.hypot(Math.max(b.x0 - x, 0, x - b.x1), Math.max(b.y0 - y, 0, y - b.y1)) < 1.6 * tall);
  if (near.length === 0) return null;
  return (px, py) => {
    const own = level(px, py);
    let most = own;
    for (const b of near) {
      const d = Math.hypot(Math.max(b.x0 - px, 0, px - b.x1), Math.max(b.y0 - py, 0, py - b.y1));
      if (own > b.top - 0.05 ? d < FADE : d < b.by / STEEP) most = Math.max(most, own > b.top - 0.05 ? b.top + LIP * (1 - d / FADE) : b.top + LIP - STEEP * d);
    }
    return most;
  };
}

/** How high a line from one place must be as it comes to another, to go over the ground between them. */
export function clears(from: { x: number; y: number; z: number }, to: { x: number; z: number }, level: (x: number, y: number) => number): number {
  const n = Math.ceil(Math.hypot(to.x - from.x, to.z - from.z) / 0.1);
  let most = -Infinity;
  for (let i = 1; i < n; i++) { const k = i / n; most = Math.max(most, from.y + (level(from.x + (to.x - from.x) * k, from.z + (to.z - from.z) * k) + 0.08 - from.y) / k); }
  return most;
}
