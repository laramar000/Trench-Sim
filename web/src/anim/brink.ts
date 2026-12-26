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
