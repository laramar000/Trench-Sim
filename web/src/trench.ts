import * as THREE from 'three';
import type { Rect, Scene, Terrain } from './types';
import type { Gather } from './kit';
import type { Theme, ThemeName } from './theme';
import { Edge, type Corner, type Site } from './site';
import { between, pick, spread } from './spread';
import { layoutOf } from './theme';

// The trenches of a table, drawn as one dug system however many pieces and rectangles they are made of: the earth they are cut
// into (sides, lip, spoil, floor) and the works in it (revetments, posts, sandbags, duckboards, fire steps). Looks only.
//
// What keeps it true to the rules and clear of the figures:
//   - the footprint and the floors (each at its own depth, a fire step's too) are exactly the rules'. The earth and its lining lie OUTSIDE the
//     footprint, let into the ground, so a base against the side never cuts into them;
//   - on the ground beside it nothing is higher than a base is thick (0.06"), so nothing there looks like cover;
//   - the floor holds nothing higher than that either, and nothing spans a trench: figures are never hidden from above.

export interface Dug { t: Terrain; r: Rect; depth: number }
export const digs = (scene: Scene): Dug[] => scene.terrain.filter((t) => t.depth > 0).flatMap((t) => t.parts.map((r) => ({ t, r, depth: t.depth })));

/** The hole in the ground is this much wider than the footprint; the lip covers its edge. */
const WIDER = 0.3;
/** Nothing on the ground or the floor stands higher than this: a base is 0.06" thick. */
export const FLUSH = 0.058;

const touch = (a: Rect, b: Rect) => {
  const x = Math.min(a.x1, b.x1) - Math.max(a.x0, b.x0), z = Math.min(a.y1, b.y1) - Math.max(a.y0, b.y0);
  return x > -0.01 && z > -0.01 && Math.max(x, z) > 0.05;
};
/** Trenches that touch are one, whatever their depths. */
export function networks(dug: Dug[]): Dug[][] {
  const left = [...dug], out: Dug[][] = [];
  while (left.length) {
    const net = [left.shift()!];
    for (const d of net) for (let i = left.length - 1; i >= 0; i--) if (touch(d.r, left[i].r)) net.push(...left.splice(i, 1));
    out.push(net);
  }
  return out;
}

const cuts = (values: number[]) => [...new Set(values.map((v) => Math.round(v * 1e4) / 1e4))].sort((p, q) => p - q);
/** The table cut along every side of the trenches: the lines, and how deep it is between them (0: not dug). */
class Plan {
  readonly xs: number[]; readonly zs: number[]; readonly deep: number[][] = [];
  constructor(dug: Dug[]) {
    this.xs = cuts(dug.flatMap((d) => [d.r.x0, d.r.x1])); this.zs = cuts(dug.flatMap((d) => [d.r.y0, d.r.y1]));
    for (let i = 0; i + 1 < this.xs.length; i++) this.deep.push(this.zs.slice(1).map((z, j) => depthAt(dug, (this.xs[i] + this.xs[i + 1]) / 2, (this.zs[j] + z) / 2)));
  }
  at(i: number, j: number): number { return this.deep[i]?.[j] ?? 0; }
  /** The straight stretches where `here` ends at `there`, each with what kind of corner it runs into. */
  sides(here: (d: number) => boolean, there: (d: number) => boolean): Edge[] {
    const out: Edge[] = [], { xs, zs } = this;
    for (let side = 0; side < 4; side++) {
      const flat = side % 2 === 0, way = side === 0 || side === 1 ? 1 : -1, rows = (flat ? zs : xs).length - 1, n = (flat ? xs : zs).length - 1;
      const get = (k: number, row: number) => (k < 0 || k >= n ? 0 : flat ? this.at(k, row) : this.at(row, k)), open = (k: number, row: number) => here(get(k, row)) && there(get(k, row + way));
      for (let row = 0; row < rows; row++) for (let k = 0; k < n; k++) {
        if (!open(k, row) || (k > 0 && open(k - 1, row))) continue;
        let to = k; while (to + 1 < n && open(to + 1, row)) to++;
        const corner = (q: number): Corner => (!here(get(q, row)) ? -1 : here(get(q, row + way)) ? 1 : 0);
        const line = flat ? xs : zs, a = line[k], b = line[to + 1], edge = (flat ? zs : xs)[way > 0 ? row + 1 : row], c0 = corner(k - 1), c1 = corner(to + 1);
        // Along a side is east on the south one, and on round from there: north on the east side, west on the north one, south on the west one.
        const forth = side === 0 || side === 3;
        out.push(new Edge(side, b - a, flat ? (a + b) / 2 : edge, flat ? edge : (a + b) / 2, forth ? c0 : c1, forth ? c1 : c0));
        k = to;
      }
    }
    return out;
  }
}
const within = (r: Rect, x: number, z: number, by = 0) => x > r.x0 - by && x < r.x1 + by && z > r.y0 - by && z < r.y1 + by;
const depthAt = (dug: Dug[], x: number, z: number) => Math.max(0, ...dug.filter((d) => within(d.r, x, z)).map((d) => d.depth));
const away = (r: Rect, x: number, z: number) => Math.hypot(Math.max(r.x0 - x, 0, x - r.x1), Math.max(r.y0 - z, 0, z - r.y1));

/** Where the ground's height jumps: each side of a trench and each riser of a step, as a line, how much it is and how high its upper side is. */
export interface Brink { x0: number; y0: number; x1: number; y1: number; by: number; top: number }
export function brinks(scene: Scene): Brink[] {
  const out: Brink[] = [];
  for (const net of networks(digs(scene))) {
    const p = new Plan(net), { xs, zs } = p;
    for (let i = 0; i < xs.length; i++) for (let j = 0; j < zs.length; j++) {
      const here = p.at(i, j), west = Math.abs(here - p.at(i - 1, j)), north = Math.abs(here - p.at(i, j - 1));
      if (west > 0.1 && j + 1 < zs.length) out.push({ x0: xs[i], y0: zs[j], x1: xs[i], y1: zs[j + 1], by: west, top: -Math.min(here, p.at(i - 1, j)) });
      if (north > 0.1 && i + 1 < xs.length) out.push({ x0: xs[i], y0: zs[j], x1: xs[i + 1], y1: zs[j], by: north, top: -Math.min(here, p.at(i, j - 1)) });
    }
  }
  return out;
}

/** The low walls on the ground by a trench, as lines in the same way, and how high they are at a place. */
export function parapets(scene: Scene): { brinks: Brink[]; level: (x: number, y: number) => number } | null {
  const walls = scene.terrain.filter((t) => t.depth === 0 && t.height > 0.1 && t.height <= 0.5).flatMap((t) => t.parts.map((r) => ({ r, top: t.height })));
  if (walls.length === 0) return null;
  return {
    brinks: walls.flatMap(({ r: { x0, y0, x1, y1 }, top }) => [{ x0, y0, x1, y1: y0 }, { x0, y0: y1, x1, y1 }, { x0, y0, x1: x0, y1 }, { x0: x1, y0, x1, y1 }].map((q) => ({ ...q, by: top, top }))),
    level: (x, y) => { let high = 0; for (const { r, top } of walls) if (top > high && within(r, x, y)) high = top; return high; },
  };
}

/** The stretch a side covers `out` beyond it: its ends run on round an outer corner and stop short in an inner one, so what is
 *  drawn there meets what the next side has in one mitre. */
const reach = (e: Edge, out: number) => { const a = -e.len / 2 + e.start * out, b = e.len / 2 - e.end * out; return a < b ? { a, b } : { a: (a + b) / 2, b: (a + b) / 2 }; };

/** A level surface over some rectangles, less others: for the ground round the trenches and the marks laid on it. */
export function around(area: { x0: number; y0: number; x1: number; y1: number }, dug: Dug[], wider: number, floor: ((depth: number) => number) | null = null): number[] {
  const hold = (v: number, lo: number, hi: number) => Math.min(hi, Math.max(lo, v)), out: number[] = [];
  const xs = cuts([area.x0, area.x1, ...dug.flatMap((d) => [d.r.x0 - wider, d.r.x1 + wider]).map((v) => hold(v, area.x0, area.x1))]), zs = cuts([area.y0, area.y1, ...dug.flatMap((d) => [d.r.y0 - wider, d.r.y1 + wider]).map((v) => hold(v, area.y0, area.y1))]);
  for (let i = 0; i + 1 < xs.length; i++) for (let j = 0; j + 1 < zs.length; j++) {
    const x = (xs[i] + xs[i + 1]) / 2, z = (zs[j] + zs[j + 1]) / 2, in_ = dug.filter((d) => within(d.r, x, z, wider));
    if (in_.length && !floor) continue;
    const y = in_.length ? floor!(Math.max(...in_.map((d) => d.depth))) : 0, q = [[xs[i], y, zs[j]], [xs[i], y, zs[j + 1]], [xs[i + 1], y, zs[j + 1]], [xs[i + 1], y, zs[j]]];
    for (const k of [0, 1, 2, 0, 2, 3]) out.push(...q[k]);
  }
  return out;
}
/** The ground's own surface, with the holes the trenches need in it. */
export const holed = (scene: Scene, dug: Dug[]): number[] => around({ x0: 0, y0: 0, x1: scene.width, y1: scene.depth }, dug, WIDER);

// ---- the earth ----

/** Even noise 0..1, the same at the same place whatever is drawn there. */
function rough(x: number, z: number, salt = 0): number {
  const at = (i: number, j: number) => { let h = Math.imul(i + 4096, 374761393) ^ Math.imul(j + 4096, 668265263) ^ Math.imul(salt + 1, 2147483629); h = Math.imul(h ^ (h >>> 13), 1274126177); return ((h ^ (h >>> 16)) >>> 0) / 4294967296; };
  const i = Math.floor(x), j = Math.floor(z), u = x - i, v = z - j, s = u * u * (3 - 2 * u), t = v * v * (3 - 2 * v);
  return (at(i, j) * (1 - s) + at(i + 1, j) * s) * (1 - t) + (at(i, j + 1) * (1 - s) + at(i + 1, j + 1) * s) * t;
}
const step = (a: number, b: number, v: number) => { const t = Math.min(1, Math.max(0, (v - a) / (b - a))); return t * t * (3 - 2 * t); };

/** Dug soil, two inches and a half a side: clods, small stones and roots, in square texels. Only light and dark; the hue is each corner's own. */
let soil: THREE.Texture | null = null;
function soilTexture(): THREE.Texture {
  if (soil) return soil;
  const n = 80, c = document.createElement('canvas'), roll = spread('dug soil'), v = new Float32Array(n * n);
  for (const [cells, weight] of [[5, 0.3], [13, 0.34], [31, 0.24], [80, 0.12]]) {
    const own = Float32Array.from({ length: cells * cells }, roll), at = (i: number, j: number) => own[(j % cells) * cells + (i % cells)];
    for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) {
      const a = x / n * cells, b = y / n * cells, i = Math.floor(a), j = Math.floor(b), s = step(0, 1, a - i), t = step(0, 1, b - j);
      v[y * n + x] += weight * ((at(i, j) * (1 - s) + at(i + 1, j) * s) * (1 - t) + (at(i, j + 1) * (1 - s) + at(i + 1, j + 1) * s) * t);
    }
  }
  const spot = (x: number, y: number, by: number) => { const i = ((y + n) % n) * n + (x + n) % n; v[i] = Math.min(1, Math.max(0, v[i] + by)); };
  for (let k = 0; k < 46; k++) { const x = Math.floor(roll() * n), y = Math.floor(roll() * n), w = 1 + Math.floor(roll() * 3); for (let i = 0; i < w; i++) { spot(x + i, y, 0.28); spot(x + i, y + 1, -0.24); if (w > 2) spot(x + i, y - 1, 0.16); } }
  for (let k = 0; k < 9; k++) { let x = roll() * n, y = roll() * n; for (let i = 0; i < 9; i++) { spot(Math.floor(x), Math.floor(y), -0.3); x += roll() * 1.6 - 0.8; y += 1; } }
  c.width = c.height = n;
  const ctx = c.getContext('2d')!, img = ctx.createImageData(n, n);
  for (let i = 0; i < n * n; i++) { const q = Math.round((118 + 137 * step(0.2, 0.8, v[i])) / 9) * 9; img.data.set([Math.min(255, q), Math.min(255, q * 0.975), Math.min(255, q * 0.94), 255], i * 4); }
  ctx.putImageData(img, 0, 0);
  soil = new THREE.CanvasTexture(c);
  soil.wrapS = soil.wrapT = THREE.RepeatWrapping; soil.colorSpace = THREE.SRGBColorSpace; soil.magFilter = THREE.NearestFilter; soil.anisotropy = 8;
  return soil;
}

/** What is dug up, the side's three layers from the top, and the trodden floor. */
interface Earth { spoil: number; top: number; clay: number; deep: number; floor: number }
const EARTH: Record<ThemeName, Earth> = {
  mud: { spoil: 0x9c8466, top: 0x6b5442, clay: 0x90745a, deep: 0x5d4531, floor: 0x5a4532 },
  flooded: { spoil: 0x928266, top: 0x5d5138, clay: 0x867350, deep: 0x4f4632, floor: 0x4b4230 },
  ash: { spoil: 0x84725e, top: 0x5a4c3e, clay: 0x836a4e, deep: 0x52443a, floor: 0x52453a },
  snow: { spoil: 0xaeb4bd, top: 0x86888c, clay: 0x80695a, deep: 0x523f30, floor: 0x7c7d80 },
  scorched: { spoil: 0x866b56, top: 0x4b3c32, clay: 0x7c614c, deep: 0x48372c, floor: 0x4a3a2f },
};

class Skin {
  readonly at: number[] = []; readonly uv: number[] = []; readonly colour: number[] = []; readonly index: number[] = [];
  constructor(readonly clear: boolean) {}
  point(x: number, y: number, z: number, u: number, v: number, c: THREE.Color, shade: number, alpha = 1): number {
    this.at.push(x, y, z); this.uv.push(u / 2.5, v / 2.5); this.colour.push(c.r * shade, c.g * shade, c.b * shade); if (this.clear) this.colour.push(alpha);
    return this.at.length / 3 - 1;
  }
  geometry(): THREE.BufferGeometry {
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(this.at, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(this.uv, 2));
    g.setAttribute('color', new THREE.Float32BufferAttribute(this.colour, this.clear ? 4 : 3)); g.setIndex(this.index); g.computeVertexNormals();
    return g;
  }
}

/** The side from the floor up and over the lip: how far outside the footprint, how high (a share of the depth below the ground,
 *  inches above it), how far the noise may move it, and its shade. */
const PROFILE: [number, number, number, number, keyof Earth][] = [
  [0.15, -1, 0, 0.42, 'deep'], [0.14, -0.72, 0.05, 0.62, 'deep'], [0.13, -0.42, 0.05, 0.85, 'clay'], [0.13, -0.16, 0.04, 1, 'clay'],
  [0.17, -0.045, 0.04, 0.9, 'top'], [0.25, 0.022, 0.03, 1.12, 'spoil'], [0.38, 0.036, 0.05, 1.12, 'spoil'], [0.62, 0.003, 0.1, 1, 'spoil'],
];

function sides(skin: Skin, plan: Plan, earth: Record<keyof Earth, THREE.Color>, deepest: (e: Edge) => number): void {
  for (const e of plan.sides((d) => d > 0, (d) => d === 0)) {
    const n = Math.max(1, Math.round(e.len / 0.42)), depth = deepest(e), first = skin.at.length / 3;
    for (let k = 0; k <= n; k++) {
      const [bx, bz] = e.at((k / n - 0.5) * e.len);
      PROFILE.forEach(([out, y, give, shade, of], r) => {
        const o = Math.max(0.09, out + (rough(bx * 1.7, bz * 1.7, r) - 0.5) * 2 * give), run = reach(e, o), along = run.a + (run.b - run.a) * k / n, [x, z] = e.at(along, -o);
        const h = y < -0.05 ? y * depth : y * (y > 0.01 ? 0.6 + 0.8 * rough(bx * 2.3, bz * 2.3, 9) : 1);
        // (On the flat the picture lies as on the spoil beside it, so the lip runs on into it.)
        const flat = r >= 5;
        skin.point(x, h, z, flat ? x : (e.side % 2 ? bz : bx) + e.side * 0.7, flat ? z : h + (r === 4 ? 0.1 : 0), earth[of], shade * (0.88 + 0.24 * rough(bx * 0.9, bz * 0.9, 20 + r)));
      });
    }
    const m = PROFILE.length;
    for (let k = 0; k < n; k++) for (let r = 0; r + 1 < m; r++) { const a = first + k * m + r, b = a + m; skin.index.push(a, a + 1, b, b, a + 1, b + 1); }
  }
}

/** The floors, trodden and dark along their sides, run on a little under the lining. */
function floors(skin: Skin, dug: Dug[], plan: Plan, earth: Record<keyof Earth, THREE.Color>): void {
  const lap = 0.2, x0 = Math.min(...dug.map((d) => d.r.x0)) - lap, x1 = Math.max(...dug.map((d) => d.r.x1)) + lap, z0 = Math.min(...dug.map((d) => d.r.y0)) - lap, z1 = Math.max(...dug.map((d) => d.r.y1)) + lap;
  const lines = (a: number, b: number, more: number[]) => cuts([...Array.from({ length: Math.ceil((b - a) * 2) }, (_, i) => Math.ceil(a * 2) / 2 + i / 2).filter((v) => v > a && v < b), ...more]);
  const xs = lines(x0, x1, dug.flatMap((d) => [d.r.x0 - lap, d.r.x0, d.r.x1, d.r.x1 + lap])), zs = lines(z0, z1, dug.flatMap((d) => [d.r.y0 - lap, d.r.y0, d.r.y1, d.r.y1 + lap]));
  const walls = plan.sides((d) => d > 0, (d) => d === 0), known = new Map<string, number>();
  const dark = (x: number, z: number) => {
    let near = 9;
    for (const e of walls) { const flat = e.side % 2 === 0, a = Math.max(0, Math.abs(flat ? x - e.x : z - e.z) - e.len / 2); near = Math.min(near, Math.hypot(a, flat ? z - e.z : x - e.x)); }
    return depthAt(dug, x, z) || near < 0.02 ? 0.5 + 0.5 * step(0, 0.75, near) : 0.45;
  };
  const deepest = Math.max(...dug.map((d) => d.depth));
  const corner = (i: number, j: number, level: number) => {
    const key = `${i},${j},${level}`, was = known.get(key);
    if (was !== undefined) return was;
    const x = xs[i], z = zs[j], at = skin.point(x, -level + 0.022 * rough(x * 2.1, z * 2.1, 40), z, x, z, earth.floor, dark(x, z) * (0.8 + 0.4 * rough(x * 0.8, z * 0.8, 41)) * (level < deepest ? 1.2 : 1));
    known.set(key, at);
    return at;
  };
  for (let i = 0; i + 1 < xs.length; i++) for (let j = 0; j + 1 < zs.length; j++) {
    const x = (xs[i] + xs[i + 1]) / 2, z = (zs[j] + zs[j + 1]) / 2, level = depthAt(dug, x, z) || Math.max(0, ...dug.filter((d) => within(d.r, x, z, lap)).map((d) => d.depth));
    if (!level) continue;
    const a = corner(i, j, level), b = corner(i, j + 1, level), c = corner(i + 1, j + 1, level), d = corner(i + 1, j, level);
    skin.index.push(a, b, c, a, c, d);
  }
}

/** What was thrown up in the digging, trodden flat round the trenches and gone ragged at its edge. */
function spoil(skin: Skin, scene: Scene, dug: Dug[], colour: THREE.Color): void {
  const cell = 0.25, known = new Map<number, [number, number]>(), wide = Math.round(scene.width / cell) + 1;
  const far = (x: number, z: number) => { let d = 9; for (const q of dug) d = Math.min(d, away(q.r, x, z)); return d; };
  const corner = (i: number, j: number): [number, number] => {
    const was = known.get(j * wide + i);
    if (was) return was;
    const x = i * cell, z = j * cell, d = far(x, z), n = rough(x * 0.7, z * 0.7, 60) * 0.6 + rough(x * 2.2, z * 2.2, 61) * 0.4, alpha = d > 2.2 ? 0 : 1 - step(0.7, 1.15, d - Math.max(0, n - 0.36) * 1.8);
    const at: [number, number] = [alpha > 0 ? skin.point(x, 0.005, z, x, z, colour, (1 - 0.22 * step(0.5, 1.4, d)) * (0.86 + 0.28 * n), alpha) : skin.point(x, 0.005, z, x, z, colour, 0.8, 0), d < 0.32 ? -1 : alpha];
    known.set(j * wide + i, at);
    return at;
  };
  const seen = new Set<number>();
  for (const { r } of dug) for (let i = Math.max(0, Math.floor((r.x0 - 2) / cell)); i < Math.min(scene.width / cell, (r.x1 + 2) / cell); i++) for (let j = Math.max(0, Math.floor((r.y0 - 2) / cell)); j < Math.min(scene.depth / cell, (r.y1 + 2) / cell); j++) {
    if (seen.has(j * wide + i)) continue;
    seen.add(j * wide + i);
    if (dug.some((d) => within(d.r, (i + 0.5) * cell, (j + 0.5) * cell))) continue;
    const q = [corner(i, j), corner(i, j + 1), corner(i + 1, j + 1), corner(i + 1, j)];
    if (q.some(([, a]) => a < 0) || q.every(([, a]) => a === 0)) continue;
    skin.index.push(q[0][0], q[1][0], q[2][0], q[0][0], q[2][0], q[3][0]);
  }
}

const kept = new Map<string, THREE.Group>();
/** The earth of every trench of the table: one solid mesh, and the spoil round it as another that fades out. Kept for the next redraw. */
export function earthworks(scene: Scene, theme: Theme, high: boolean): THREE.Group {
  const key = `${high} ${theme.name} ${layoutOf(scene)}`;
  let made = kept.get(key);
  if (!made) {
    for (const [old, g] of [...kept].slice(0, Math.max(0, kept.size - 2))) { g.traverse((o) => { if (o instanceof THREE.Mesh) o.geometry.dispose(); }); kept.delete(old); }
    made = new THREE.Group();
    const dug = digs(scene), hues = EARTH[theme.land], earth = Object.fromEntries(Object.entries(hues).map(([k, v]) => [k, new THREE.Color(v).multiplyScalar(theme.sky === 'rain' ? 0.62 : 1)])) as Record<keyof Earth, THREE.Color>;
    if (dug.length) {
      const solid = new Skin(false), loose = new Skin(true);
      for (const net of networks(dug)) { const plan = new Plan(net), depth = Math.max(...net.map((d) => d.depth)); sides(solid, plan, earth, () => depth); floors(solid, net, plan, earth); }
      spoil(loose, scene, dug, earth.spoil);
      made.add(new THREE.Mesh(solid.geometry(), new THREE.MeshLambertMaterial({ map: soilTexture(), vertexColors: true })));
      const how = { map: soilTexture(), vertexColors: true, transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 };
      const thrown = new THREE.Mesh(loose.geometry(), high ? new THREE.MeshStandardMaterial({ ...how, roughness: 1 - theme.sheen * 0.8, metalness: 0 }) : new THREE.MeshLambertMaterial(how));
      thrown.renderOrder = -1;
      made.add(thrown);
    }
    made.traverse((o) => { o.userData.shared = true; o.userData.sheen = theme.sheen; });
    kept.set(key, made);
  }
  return made.clone();
}

// ---- the works in it ----

/** What a trench is lined with: mostly the first, in places another or nothing; and whether a beam runs along its top. */
interface Works { name: string; faces: string[]; beam: number; bagged: number; bare: number; bits: string[] }
const WORKS: Works[] = [
  { name: 'wattle trench', faces: ['face_wattle', 'face_wattle', 'boarding'], beam: 0.5, bagged: 0.14, bare: 0.18, bits: ['shells', 'skull', 'candles'] },
  { name: 'boarded trench', faces: ['boarding', 'boarding', 'face_tin'], beam: 1, bagged: 0.14, bare: 0.12, bits: ['shells', 'candles', 'skull'] },
  { name: 'tin trench', faces: ['face_tin', 'face_tin', 'boarding'], beam: 0.8, bagged: 0.16, bare: 0.16, bits: ['shells', 'skull'] },
  { name: 'bagged trench', faces: ['boarding', 'face_wattle'], beam: 0.4, bagged: 0.5, bare: 0.12, bits: ['shells', 'candles'] },
  { name: 'crypt trench', faces: ['face_ashlar', 'face_ashlar', 'face_bones'], beam: 0, bagged: 0.08, bare: 0.2, bits: ['skull', 'skull', 'candles'] },
  { name: 'raw trench', faces: ['face_wattle', 'boarding'], beam: 0.35, bagged: 0.12, bare: 0.55, bits: ['skull', 'shells'] },
];

export interface Laid { g: Gather; bags: THREE.Matrix4[]; pools: Site['pools'] }

/** Fits out one network of trenches. Returns what it was built as. */
export function works(net: Dug[], scene: Scene, theme: Theme, into: Laid): string {
  const { g } = into, seed = `${net[0].t.id} ${layoutOf(scene)}`, roll = spread(`works ${seed}`), kind = pick(roll, WORKS), plan = new Plan(net), deep = Math.max(...net.map((d) => d.depth));
  const chance = (p: number) => roll() < p, shade = (a = 0.88, b = 1.08) => between(roll, a, b), others = scene.terrain.filter((t) => !(t.depth > 0) && !t.raised).flatMap((t) => t.parts);
  const free = (x: number, z: number, by: number) => x > by && z > by && x < scene.width - by && z < scene.depth - by && !others.some((r) => within(r, x, z, by));
  const dry = (x: number, z: number, by: number) => !scene.terrain.some((t) => t.depth > 0 && t.parts.some((r) => away(r, x, z) < by));
  const bag = (e: Edge, along: number, inward: number, y: number, long: number, high: number, wide: number, yaw = 0) => {
    const [x, z] = e.at(along, inward);
    into.bags.push(new THREE.Matrix4().compose(new THREE.Vector3(x, y, z), new THREE.Quaternion().setFromEuler(new THREE.Euler(between(roll, -0.04, 0.04), e.yaw + yaw + between(roll, -0.05, 0.05), between(roll, -0.03, 0.03), 'YXZ')), new THREE.Vector3(long / 0.58, high / 0.225, wide / 0.29)));
  };
  /** Bags bedded in the lip, their backs no higher than a base is thick. */
  const lipBags = (e: Edge, a: number, b: number, rows: number) => {
    for (let q = 0; q < rows; q++) {
      const n = Math.max(1, Math.round((b - a) / 0.54)), each = (b - a) / n;
      for (let i = 0; i < n; i++) {
        const along = a + (i + 0.5) * each + (q % 2 ? each * 0.3 : 0), o = 0.25 + q * 0.27, [x, z] = e.at(along, -o);
        if (!free(x, z, 0.3) || (q > 0 && !dry(x, z, 0.4)) || chance(0.06)) continue;
        bag(e, along, -o, FLUSH - 0.112 - 0.01 * roll(), each * 1.02, 0.19, 0.28);
      }
    }
  };

  for (const e of plan.sides((d) => d > 0, (d) => d === 0)) {
    // How deep it is just inside: along a fire step the lining is only seen above the step.
    const [ix, iz] = e.at(0, 0.3), here = depthAt(net, ix, iz) || deep, run = reach(e, 0.045), long = run.b - run.a, n = Math.max(1, Math.round(long)), each = long / n;
    const end = e.start < 0 && e.end < 0 && e.len < 3.6, firing = here < deep, notch = e.len > 4.5 && !firing ? Math.floor(between(roll, 0.15, 0.85) * n) : -1, mouth = e.len > 6 && !firing && chance(0.6) ? (notch + Math.ceil(n / 2)) % n : -1;
    let face = pick(roll, kind.faces), left = 0, bagged = false, bare = false;
    const lip: boolean[] = [];
    for (let i = 0; i < n; i++) {
      if (left-- <= 0) { const q = roll(); bagged = q < kind.bagged; bare = !bagged && q < kind.bagged + kind.bare; face = pick(roll, kind.faces); left = Math.floor(between(roll, 1, 4)); }
      const a = run.a + (i + 0.5) * each, way = i === notch, sacks = (bagged || ((end || firing) && !bare)) && !way && i !== mouth;
      lip.push(!way && (sacks || end || firing || chance(0.3)));
      if (sacks) {
        const courses = Math.max(2, Math.round(deep / 0.2)), high = (deep - 0.04) / courses;
        for (let c = 0; c < courses; c++) {
          if (-deep + (c + 1) * high < -here) continue;
          const odd = c % 2 === 1, m = Math.max(1, Math.round(each / 0.52));
          // (Laid in bond, but none past a corner of the ground into the trench round it.)
          const half = each / m * 0.52, lo = e.start > 0 ? half - e.len / 2 : -99, hi = e.end > 0 ? e.len / 2 - half : 99;
          for (let k = 0; k < m; k++) bag(e, Math.max(lo, Math.min(hi, a - each / 2 + (k + 0.5) * each / m + (odd ? each / m * 0.22 : -each / m * 0.22) * (n > 1 ? 1 : 0))), -0.17, -deep + (c + 0.5) * high, each / m * 1.04, high * 1.08, 0.24);
        }
      } else if (!bare || way || i === mouth) {
        const [x, z] = e.at(a, -0.045), lean = chance(0.12) ? between(roll, -0.03, 0.03) : 0;
        g.put(face, x, -deep, z, { yaw: e.yaw + Math.PI, scale: [each * (chance(0.5) && face !== 'boarding' ? -1 : 1), deep * between(roll, 0.93, 0.98), 1], roll: lean, tint: shade(0.86, 1.06) });
      } else if (here === deep && chance(0.5)) {
        // Something kept in the shelter of the bare side, outside the ground a base can stand on.
        const [x, z] = e.at(a, -0.12);
        g.put(pick(roll, kind.bits), x, -deep + 0.01, z, { yaw: e.yaw + Math.PI + between(roll, -0.3, 0.3), scale: 0.7, tint: shade() });
      }
      if (way) { const [x, z] = e.at(a, -0.02); g.put('ladder', x, -here, z, { yaw: e.yaw, scale: [1.15, here + 0.03, 1], tint: 1.2 }); }
      if (i === mouth && here === deep) { const [x, z] = e.at(a, -0.13); g.put('dugout', x, -deep, z, { yaw: e.yaw + Math.PI, scale: [Math.min(1, each * 0.96), deep * 0.94, 1], tint: 1.1 }); }
      // A post where one panel meets the next; the first stands back from a corner, so it never leans out into the trench round it.
      if (!sacks && i !== mouth && (i > 0 || e.start !== 0) && chance(0.85)) { const [x, z] = e.at(a - each / 2 + (i > 0 ? 0 : e.start > 0 ? 0.18 : 0.06), -0.075); g.put('prop', x, -deep, z, { yaw: e.yaw + Math.PI, scale: [1, deep * between(roll, 0.95, 1.02), 1], roll: between(roll, -0.03, 0.03) * (i > 0 ? 1 : 0.3), tint: shade(0.9, 1.15) }); }
      if (!sacks && !bare && !way && chance(kind.beam)) { const [x, z] = e.at(a, -0.09); g.put(chance(0.12) ? 'beam_torn' : 'beam', x, -0.06, z, { yaw: e.yaw, scale: [each * 1.01, 0.9, 0.9], tint: shade(0.9, 1.15) }); }
    }
    // The lip: unbroken where it is held in force, in stretches elsewhere, trodden down where the ladder is.
    for (let i = 0; i < n; i++) if (lip[i]) { let to = i; while (to + 1 < n && lip[to + 1]) to++; lipBags(e, run.a + i * each, run.a + (to + 1) * each, end || firing ? 2 : 1); i = to; }
    // Clods, splinters and stones thrown out, trodden into the spoil.
    for (let i = 0; i < e.len * 1.1; i++) {
      const [x, z] = e.at(between(roll, -0.5, 0.5) * e.len, -between(roll, 0.45, 1.35));
      if (!free(x, z, 0.2) || !dry(x, z, 0.45)) continue;
      if (chance(0.1)) g.put('plank_torn', x, 0.018, z, { yaw: roll() * 6.28, scale: [between(roll, 0.5, 0.9), 0.9, 1], tint: shade(0.8, 1.05) });
      else { const s = between(roll, 0.08, 0.24); g.put(`stone_${Math.floor(roll() * 3)}`, x, 0, z, { yaw: roll() * 6.28, scale: [s, Math.min(s, FLUSH / 0.56), s], tint: shade(0.8, 1.15) }); }
    }
  }

  // Fire steps: boarded up in front, planked on top at exactly the height a model stands at.
  for (const depth of new Set(net.map((d) => d.depth))) for (const e of plan.sides((d) => d > depth, (d) => d === depth)) {
    const [ix, iz] = e.at(0, 0.1), from = depthAt(net, ix, iz), rise = from - depth, n = Math.max(1, Math.round(e.len)), each = e.len / n;
    for (let i = 0; i < n; i++) { const [x, z] = e.at((i + 0.5) * each - e.len / 2, -0.035); g.put('boarding', x, -from, z, { yaw: e.yaw + Math.PI, scale: [each, rise * 0.99, 0.7], tint: shade(1, 1.2) }); }
    for (let i = 0; i <= n; i++) { const [x, z] = e.at(Math.min(e.len / 2 - 0.06, Math.max(0.06 - e.len / 2, i * each - e.len / 2)), -0.045); g.put('prop', x, -from, z, { yaw: e.yaw + Math.PI, scale: [1, rise * 0.98, 0.6], tint: shade(1, 1.2) }); }
    const [x, z] = e.at(0, -0.05); g.put('beam', x, -depth - 0.035, z, { yaw: e.yaw, scale: [e.len, 0.9, 1], tint: 1.35 });
  }
  for (const d of net) if (d.depth < deep) {
    const nx = Math.max(1, Math.round(d.r.width)), nz = Math.max(1, Math.round(d.r.depth)), lies = d.r.width >= d.r.depth, w = d.r.width / nx, h = d.r.depth / nz;
    for (let i = 0; i < nx; i++) for (let j = 0; j < nz; j++) g.put('deck', d.r.x0 + (i + 0.5) * w, -d.depth - 0.012, d.r.y0 + (j + 0.5) * h, { yaw: lies ? Math.PI / 2 : 0, scale: lies ? [h, 1, w] : [w, 1, h], tint: shade(1.05, 1.25) });
  }

  // Duckboards down the middle of every passage, run on into what it opens on, never one over another.
  const boards: Rect[] = [];
  for (const d of [...net].sort((a, b) => Math.max(b.r.width, b.r.depth) - Math.max(a.r.width, a.r.depth))) {
    if (d.depth < deep) continue;
    const r = d.r, lies = r.width >= r.depth, across = lies ? r.depth : r.width, lanes = across > 3.6 ? 2 : 1;
    let a0 = lies ? r.x0 : r.y0, a1 = lies ? r.x1 : r.y1;
    const mid = (lies ? r.centreY : r.centreX), open = (a: number) => { const x = lies ? a : mid, z = lies ? mid : a; return depthAt(net, x, z) === deep; };
    for (let k = 0; k < 6 && open(a0 - 0.3); k++) a0 -= 0.3;
    for (let k = 0; k < 6 && open(a1 + 0.3); k++) a1 += 0.3;
    a0 += 0.12; a1 -= 0.12;
    const n = Math.max(1, Math.round((a1 - a0) / 1.24)), each = (a1 - a0) / n;
    for (let lane = 0; lane < lanes; lane++) for (let i = 0; i < n; i++) {
      const a = a0 + (i + 0.5) * each, b = mid + (lanes > 1 ? (lane - 0.5) * across * 0.5 : 0), x = lies ? a : b, z = lies ? b : a, hw = lies ? each / 2 : 0.29, hd = lies ? 0.29 : each / 2;
      const box = { x0: x - hw, x1: x + hw, y0: z - hd, y1: z + hd } as Rect;
      if (each < 0.7 || boards.some((q) => q.x0 < box.x1 - 0.12 && q.x1 > box.x0 + 0.12 && q.y0 < box.y1 - 0.12 && q.y1 > box.y0 + 0.12)) continue;
      boards.push(box);
      if (chance(0.12)) { if (chance(0.5)) into.pools.push({ x, z, w: hw * 0.55, d: hd * 0.55, yaw: 0, y: -deep + 0.03 }); continue; }   // one is gone: mud and water
      g.put('duckboard', x, -deep + 0.004, z, { yaw: (lies ? 0 : Math.PI / 2) + between(roll, -0.05, 0.05), scale: [Math.min(1.04, each / 1.22), 1.02, 1.12], tint: shade(0.95, 1.25) });
    }
  }
  // Rain gathers on the floor: mud under water between the boards, in every stretch.
  if (theme.sky === 'rain' && theme.land !== 'flooded') {
    const pour = spread(`rain ${seed}`);
    for (const d of net) if (d.depth === deep) for (let i = 0; i < Math.max(2, d.r.width * d.r.depth * 0.4); i++) {
      const lies = d.r.width >= d.r.depth, long = between(pour, 0.5, 1.15), slim = Math.min(Math.min(d.r.width, d.r.depth) / 2 - 0.06, between(pour, 0.3, 0.7)), w = Math.min(lies ? long : slim, d.r.width / 2 - 0.05), h = Math.min(lies ? slim : long, d.r.depth / 2 - 0.05);
      into.pools.push({ x: between(pour, d.r.x0 + w, d.r.x1 - w), z: between(pour, d.r.y0 + h, d.r.y1 - h), w, d: h, yaw: pour() < 0.5 ? 0 : Math.PI, y: -deep + 0.03 + 0.0015 * (i % 4) });
    }
  }
  if (theme.land === 'flooded') for (const d of net) if (d.depth === deep) into.pools.push({ x: d.r.centreX, z: d.r.centreY, w: Math.max(1.21, d.r.width / 2), d: Math.max(1.21, d.r.depth / 2), yaw: 0, y: -deep + 0.03 });
  // Small litter trodden into the floor.
  for (const d of net) if (d.depth === deep) for (let i = 0; i < d.r.width * d.r.depth * 0.5; i++) {
    const x = between(roll, d.r.x0 + 0.15, d.r.x1 - 0.15), z = between(roll, d.r.y0 + 0.15, d.r.y1 - 0.15), s = between(roll, 0.07, 0.17);
    if (boards.some((q) => within(q, x, z, 0.02))) continue;
    if (chance(0.15)) g.put('plank_torn', x, -deep + 0.03, z, { yaw: roll() * 6.28, scale: [between(roll, 0.3, 0.6), 0.9, 0.9], tint: shade(0.8, 1) });
    else g.put(`stone_${Math.floor(roll() * 3)}`, x, -deep, z, { yaw: roll() * 6.28, scale: [s, Math.min(s, FLUSH / 0.56), s], tint: shade(0.7, 1) });
  }
  return kind.name;
}
