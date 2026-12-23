import * as THREE from 'three';
import type { Rect, Terrain } from './types';
import type { Gather, Place } from './kit';
import type { Theme } from './theme';
import { between } from './spread';

// The bench the terrain sets (sets.ts) are built on: one part of a terrain piece, its open sides, and ways to put kit
// shapes down so that they fit inside it and under the height the rules give the piece.

const EPS = 0.02;

/** One open side of a part: `len` long, its middle at (x, z) on the footprint's edge, facing out by `yaw` (0 south, then east, north, west). */
export class Edge {
  constructor(readonly side: number, readonly len: number, readonly x: number, readonly z: number, readonly start: Corner, readonly end: Corner) {}
  get yaw(): number { return this.side * Math.PI / 2; }
  /** A place `along` the side from its middle and `inward` from it. */
  at(along: number, inward = 0): [number, number] {
    const c = Math.cos(this.yaw), s = Math.sin(this.yaw);
    return [this.x + c * along - s * inward, this.z - s * along - c * inward];
  }
  /** The stretch a wall standing `set` inside the edge covers: drawn in by `outer` at an outer corner, carried on at an inner one. */
  run(set: number, outer = set): { from: number; to: number } {
    const by = (c: Corner) => c < 0 ? -outer : c * set;
    return { from: -this.len / 2 - by(this.start), to: this.len / 2 + by(this.end) };
  }
  /** As `run`, for walls that meet at a corner without a pier: the south and north ones go through, the others stop against them. */
  butt(set: number): { from: number; to: number } { return this.run(set, this.side % 2 ? set * 1.7 : 0.01); }
}
/** -1 an outer corner, 0 the side runs on into the next part, 1 an inner corner. */
export type Corner = -1 | 0 | 1;

function edgesOf(r: Rect, parts: Rect[]): Edge[] {
  const others = parts.filter((p) => p !== r), held = (x: number, z: number) => others.some((p) => x > p.x0 && x < p.x1 && z > p.y0 && z < p.y1);
  const out: Edge[] = [];
  for (let side = 0; side < 4; side++) {
    const flat = side % 2 === 0, len = flat ? r.width : r.depth, whole = new Edge(side, len, r.centreX + (flat ? 0 : (side === 1 ? 1 : -1) * r.width / 2), r.centreY + (flat ? (side === 0 ? 1 : -1) * r.depth / 2 : 0), -1, -1);
    // Cut the side where another part starts or stops beside it, and keep the stretches with nothing next to them.
    const cuts = [-len / 2, len / 2];
    for (const p of others) for (const [x, z] of [[p.x0, p.y0], [p.x1, p.y1]]) {
      const a = (x - whole.x) * Math.cos(whole.yaw) - (z - whole.z) * Math.sin(whole.yaw);
      if (a > -len / 2 && a < len / 2) cuts.push(a);
    }
    cuts.sort((a, b) => a - b);
    let from: number | null = null;
    const corner = (a: number, way: number): Corner => held(...whole.at(a + way * EPS, -EPS)) ? 1 : held(...whole.at(a + way * EPS, EPS)) ? 0 : -1;
    const close = (to: number) => {
      if (from !== null && to - from > 0.05) { const [x, z] = whole.at((from + to) / 2); out.push(new Edge(side, to - from, x, z, corner(from, -1), corner(to, 1))); }
      from = null;
    };
    for (let i = 0; i + 1 < cuts.length; i++) {
      if (cuts[i + 1] - cuts[i] < 1e-6) continue;
      if (held(...whole.at((cuts[i] + cuts[i + 1]) / 2, -EPS))) close(cuts[i]); else from ??= cuts[i];
    }
    close(len / 2);
  }
  return out;
}

export interface Put extends Place { }

export class Site {
  readonly edges: Edge[];
  /** Where things already stand on the floor, so the next ones keep off them. */
  private readonly taken: { x: number; z: number; r: number }[] = [];
  /** Standing water, laid as one wet sheet with its own shine: x, z, half sizes, turn, height. */
  readonly pools: { x: number; z: number; w: number; d: number; yaw: number; y: number }[] = [];
  readonly bags: THREE.Matrix4[] = [];

  constructor(readonly g: Gather, readonly roll: () => number, readonly t: Terrain, readonly r: Rect, readonly parts: Rect[], readonly height: number, readonly theme: Theme) {
    this.edges = edgesOf(r, parts);
  }

  get small(): number { return Math.min(this.r.width, this.r.depth); }
  get long(): number { return Math.max(this.r.width, this.r.depth); }
  /** Whether the part is longer from west to east. */
  get lies(): boolean { return this.r.width >= this.r.depth; }
  chance(p: number): boolean { return this.roll() < p; }
  between(a: number, b: number): number { return between(this.roll, a, b); }
  shade(a = 0.88, b = 1.08): number { return between(this.roll, a, b); }

  put(name: string, x: number, y: number, z: number, p: Put = {}): void { this.g.put(name, x, y, z, p); }

  /** How far a shape reaches from its origin when turned: the half sizes and the middle of the box it fills, and its top. */
  private reach(name: string, yaw: number, size: number): { w: number; d: number; cx: number; cz: number; top: number } {
    const s = this.g.kit.shape(name), c = Math.cos(yaw), n = Math.sin(yaw);
    let x0 = Infinity, x1 = -Infinity, z0 = Infinity, z1 = -Infinity;
    for (const x of [s.low.x, s.high.x]) for (const z of [s.low.z, s.high.z]) {
      const u = (x * c + z * n) * size, v = (-x * n + z * c) * size;
      x0 = Math.min(x0, u); x1 = Math.max(x1, u); z0 = Math.min(z0, v); z1 = Math.max(z1, v);
    }
    return { w: (x1 - x0) / 2, d: (z1 - z0) / 2, cx: (x0 + x1) / 2, cz: (z0 + z1) / 2, top: s.high.y * size };
  }

  /** Puts a whole thing down near (x, z), shrunk if it stands too high or is too big, and nudged so all of it is inside.
   *  `keep` holds it off the edge; with `clear` it is left out when something already stands there. Returns whether it was put. */
  thing(name: string, x: number, z: number, p: { yaw?: number; size?: number; y?: number; keep?: number; clear?: boolean; least?: number; tint?: number; top?: number; roll?: number; pitch?: number; under?: number } = {}): boolean {
    const keep = p.keep ?? 0.04, y = p.y ?? 0, top = (p.top ?? this.height) - 0.005, yaw = p.yaw ?? this.roll() * Math.PI * 2;
    let size = p.size ?? 1, at = this.reach(name, yaw, size);
    const w = this.r.width / 2 - keep, d = this.r.depth / 2 - keep, fit = Math.min(1, w / at.w, d / at.d, (top - y) / at.top);
    if (fit < 1) { size *= fit; at = this.reach(name, yaw, size); }
    if (size < (p.least ?? 0.55) * (p.size ?? 1)) return false;
    const mx = Math.min(this.r.centreX + w - at.w, Math.max(this.r.centreX - w + at.w, x + at.cx)), mz = Math.min(this.r.centreY + d - at.d, Math.max(this.r.centreY - d + at.d, z + at.cz));
    const round = Math.max(at.w, at.d) * 0.85;
    if (p.clear && this.taken.some((q) => Math.hypot(q.x - mx, q.z - mz) < q.r + round)) return false;
    this.taken.push({ x: mx, z: mz, r: round });
    this.put(name, mx - at.cx, y, mz - at.cz, { yaw, scale: size, tint: p.tint ?? this.shade(), under: p.under, roll: p.roll, pitch: p.pitch });
    return true;
  }

  /** Tries some places on the floor, `keep` from the edges, for a thing that stands clear of the others. */
  somewhere(name: string, p: Parameters<Site['thing']>[3] = {}, tries = 6): boolean {
    for (let i = 0; i < tries; i++) {
      const k = (p.keep ?? 0.1) + 0.1;
      if (this.thing(name, this.between(this.r.x0 + k, this.r.x1 - k), this.between(this.r.y0 + k, this.r.y1 - k), { ...p, clear: true })) return true;
    }
    return false;
  }

  /** Lays a square covering over the part, a tile an inch or so, each turned its own way unless the pattern must run on. */
  floor(name: string, y: number, inset = 0, tint = 1, size = 1, turn = true): void {
    // Drawn in from the open sides only: where another part lies beside, the floor runs on into it.
    const [w0, e0, n0, s0] = [3, 1, 2, 0].map((side) => this.edges.some((e) => e.side === side && e.len > (side % 2 ? this.r.depth : this.r.width) * 0.6) ? inset : 0);
    const x0 = this.r.x0 + w0, z0 = this.r.y0 + n0, w = this.r.x1 - e0 - x0, d = this.r.y1 - s0 - z0;
    if (w <= 0.05 || d <= 0.05) return;
    const nx = Math.max(1, Math.round(w / size)), nz = Math.max(1, Math.round(d / size));
    for (let i = 0; i < nx; i++) for (let j = 0; j < nz; j++) {
      const q = turn ? Math.floor(this.roll() * 4) : 0, a = w / nx, b = d / nz;
      this.put(name, x0 + (i + 0.5) * a, y, z0 + (j + 0.5) * b, { yaw: q * Math.PI / 2, scale: q % 2 ? [b, 1, a] : [a, 1, b], tint: tint * this.shade(0.94, 1.05) });
    }
    if (!this.theme.coat || /snow|ash|soot/.test(name)) return;
    // What the sky laid on it, in torn drifts that keep inside the floor.
    const drift = this.theme.coat.tile.replace('top_', 'drift_');
    for (let i = 0; i < Math.ceil(w * d / 2.2 * (1 - this.theme.coat.bare)); i++) {
      const a = Math.min(w / 2, this.between(0.35, 1.1)), b = Math.min(d / 2, this.between(0.35, 1.1));
      this.put(drift, this.between(x0 + a, x0 + w - a), y + (/flags|churned|deck/.test(name) ? 0.045 : 0.012) + 0.002 * (i % 5), this.between(z0 + b, z0 + d - b), { yaw: Math.floor(this.roll() * 2) * Math.PI, scale: [a, 0.12, b], tint: 0.95 });
    }
  }

  /** Stands 1" shapes shoulder to shoulder along an open side, `inward` from it, `high` inches high from `y`. */
  row(e: Edge, names: readonly string[], y: number, high: number, inward: number, p: { deep?: number; back?: boolean; skip?: number; tint?: number; under?: number; set?: number; from?: number; to?: number } = {}): void {
    const run = p.set === undefined ? e.butt(inward) : e.run(p.set), from = p.from ?? run.from, to = p.to ?? run.to, n = Math.max(1, Math.round(to - from)), each = (to - from) / n;
    if (each <= 0.03) return;
    for (let i = 0; i < n; i++) {
      if (p.skip && n > 1 && this.roll() < p.skip) continue;
      const [x, z] = e.at(from + (i + 0.5) * each, inward), flip = !p.back && this.roll() < 0.5 ? -1 : 1;
      this.put(names[Math.floor(this.roll() * names.length)], x, y, z, { yaw: e.yaw + (p.back ? Math.PI : 0), scale: [each * flip, high, p.deep ?? 1], tint: (p.tint ?? 1) * this.shade(0.9, 1.06), under: p.under });
    }
  }

  /** Courses of sandbags along an open side. */
  bagRow(e: Edge, y: number, courses: number, high: number, deep: number, inward: number, gaps = 0.08): void {
    const run = e.butt(inward + deep * 0.1);
    for (let c = 0; c < courses; c++) {
      const len = run.to - run.from - c * 0.02, n = Math.max(1, Math.round(len / 0.56)), each = len / n, odd = c % 2 === 1;
      for (let i = 0; i < n + (odd ? 1 : 0); i++) {
        const half = odd && (i === 0 || i === n), along = odd ? (i === 0 ? each / 4 : i === n ? len - each / 4 : i * each) : (i + 0.5) * each;
        if (c === courses - 1 && this.roll() < gaps) continue;             // one has slid off the top
        const [x, z] = e.at(run.from + c * 0.01 + along, inward + c * 0.016), settle = c === courses - 1 ? -0.03 : 0;
        this.bags.push(new THREE.Matrix4().compose(new THREE.Vector3(x, y + high * (c + 0.5) + settle * this.roll(), z),
          new THREE.Quaternion().setFromEuler(new THREE.Euler(this.between(-0.05, 0.05), e.yaw + (this.roll() < 0.5 ? Math.PI : 0) + this.between(-0.04, 0.04), this.between(-0.03, 0.03), 'YXZ')),
          new THREE.Vector3((half ? 0.52 : 1) * each / 0.6 * 1.04, high / 0.225, deep / 0.31)));
      }
    }
  }

  /** Loose brick and stone over the part. */
  litter(count: number, most: number, highest: number, inset = 0.05, y = 0): void {
    for (let i = 0; i < count; i++) {
      const s = Math.min(between(this.roll, 0.12, most), highest * 2, this.small * 0.6), m = Math.min(this.small / 2, inset + s * 0.5);
      const x = this.between(this.r.x0 + m, this.r.x1 - m), z = this.between(this.r.y0 + m, this.r.y1 - m);
      if (this.roll() < 0.45 && highest > 0.1) this.put(`bricks_${Math.floor(this.roll() * 2)}`, x, y, z, { yaw: this.roll() * 6.28, scale: Math.min(1, s * 2.6, highest / 0.17), tint: this.shade(0.75, 1.1) });
      else this.put(`stone_${Math.floor(this.roll() * 3)}`, x, y, z, { yaw: this.roll() * 6.28, scale: [s, Math.min(s, highest / 0.62), s], tint: this.shade(0.75, 1.1) });
    }
  }

  pool(x: number, z: number, w: number, d: number, y: number): void {
    const half = [Math.min(w, x - this.r.x0, this.r.x1 - x), Math.min(d, z - this.r.y0, this.r.y1 - z)];
    if (Math.min(...half) > 0.08) this.pools.push({ x, z, w: half[0], d: half[1], yaw: Math.floor(this.roll() * 2) * Math.PI, y });
  }
}
