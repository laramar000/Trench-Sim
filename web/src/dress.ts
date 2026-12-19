import * as THREE from 'three';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import type { Rect } from './types';

// What the terrain is dressed with (2026-12-19, Jason: "tall buildings, ladders etc ... make it look good"). Decoration only, like the
// Godot client's TerrainDress: the rules still use each piece's footprint and height, and every dressing part stays inside the
// footprint and under the piece's height (a tower's deck and rail are the one exception, as before). The parts depend only on the
// piece (its id, rectangles, profile and height), so every player and every redraw gets the same ones.

/** A seeded stream of numbers in [0, 1) from a piece's id (the same piece always looks the same). */
export function spread(seed: string): () => number {
  let h = 1779033703 ^ seed.length;
  for (let i = 0; i < seed.length; i++) { h = Math.imul(h ^ seed.charCodeAt(i), 3432918353); h = (h << 13) | (h >>> 19); }
  let a = h >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

const COLOUR = {
  brick: [0x80705e, 0x76654f, 0x8a7a66, 0x6d5d4a],
  stone: [0x8d8878, 0x817c6c, 0x77725f],
  timber: [0x5c4630, 0x6a5238, 0x4f3c28],
  plank: [0x7e6644, 0x735c3e, 0x8a7350],
  dark: [0x1a1511],
  bag: [0x8e7f58, 0x7f7050, 0x93855f, 0x76694a],
  rubble: [0x77705f, 0x6b6453, 0x837b69],
  rust: [0x6e4b33, 0x5d4030],
  concrete: [0x7d7b73, 0x73716a, 0x86837a],
  tarp: [0x4b4f3a, 0x42462f],
  wire: [0x2f2f2f],
  mud: [0x3b2e21, 0x45372a],
};
type Palette = keyof typeof COLOUR;

/** Gathers boxes, lumps and rods of many colours and merges them into one mesh (one draw call a piece). */
export class Pieces {
  private readonly parts: THREE.BufferGeometry[] = [];
  /** Multiplies every colour (the scenery round the table is darker and duller than the pieces on it). */
  tone = 1;
  constructor(private readonly roll: () => number) {}

  private take(geometry: THREE.BufferGeometry, palette: Palette, at: THREE.Matrix4): void {
    const list = COLOUR[palette];
    const colour = new THREE.Color(list[Math.floor(this.roll() * list.length)]).multiplyScalar((0.86 + this.roll() * 0.28) * this.tone);
    geometry.applyMatrix4(at);
    const n = geometry.getAttribute('position').count;
    const data = new Float32Array(n * 3);
    for (let i = 0; i < n; i++) { data[i * 3] = colour.r; data[i * 3 + 1] = colour.g; data[i * 3 + 2] = colour.b; }
    geometry.setAttribute('color', new THREE.BufferAttribute(data, 3));
    geometry.deleteAttribute('uv');
    this.parts.push(geometry);
  }

  private static matrix(x: number, y: number, z: number, yaw = 0, tilt = 0, roll = 0): THREE.Matrix4 {
    return new THREE.Matrix4().compose(new THREE.Vector3(x, y, z), new THREE.Quaternion().setFromEuler(new THREE.Euler(roll, yaw, tilt, 'YXZ')), new THREE.Vector3(1, 1, 1));
  }

  /** A box centred on (x, y, z), turned about the vertical (yaw) and tilted about Z (tilt) or X (roll). */
  box(palette: Palette, w: number, h: number, d: number, x: number, y: number, z: number, yaw = 0, tilt = 0, roll = 0): void {
    if (w <= 0 || h <= 0 || d <= 0) return;
    this.take(new THREE.BoxGeometry(w, h, d), palette, Pieces.matrix(x, y, z, yaw, tilt, roll));
  }

  /** A squashed round lump (a sandbag, a stone). */
  lump(palette: Palette, w: number, h: number, d: number, x: number, y: number, z: number, yaw = 0): void {
    const g = new THREE.SphereGeometry(0.5, 7, 5);
    g.scale(w, h, d);
    this.take(g, palette, Pieces.matrix(x, y, z, yaw));
  }

  /** An upright or lying rod (a barrel, a post, a pipe): axis 'y' stands, 'x' lies along X, 'z' along Z. */
  rod(palette: Palette, radius: number, length: number, x: number, y: number, z: number, axis: 'x' | 'y' | 'z' = 'y', sides = 8): void {
    const g = new THREE.CylinderGeometry(radius, radius, length, sides);
    if (axis === 'x') g.rotateZ(Math.PI / 2); else if (axis === 'z') g.rotateX(Math.PI / 2);
    this.take(g, palette, Pieces.matrix(x, y, z));
  }

  /** A ready-made geometry (a spire), placed and coloured. */
  cone(palette: Palette, g: THREE.BufferGeometry, x: number, y: number, z: number, yaw = 0): void {
    this.take(g, palette, Pieces.matrix(x, y, z, yaw));
  }

  /** A ring (a coil of barbed wire seen end on), its axis along X. */
  ring(palette: Palette, radius: number, tube: number, x: number, y: number, z: number): void {
    const g = new THREE.TorusGeometry(radius, tube, 4, 10);
    g.rotateY(Math.PI / 2);
    this.take(g, palette, Pieces.matrix(x, y, z));
  }

  mesh(): THREE.Mesh | null {
    if (!this.parts.length) return null;
    const merged = mergeGeometries(this.parts, false);
    for (const g of this.parts) g.dispose();
    if (!merged) return null;
    merged.computeVertexNormals();
    return new THREE.Mesh(merged, new THREE.MeshLambertMaterial({ vertexColors: true }));
  }
}

const between = (roll: () => number, lo: number, hi: number): number => lo + roll() * (hi - lo);

/** A ruined building (a Wall piece): plinth, corner piers, windows in storeys, a door, floor ledges, a broken crown and rubble. Returns the height of the solid core. */
export function ruin(p: Pieces, roll: () => number, r: Rect, height: number): { core: number; inset: number } {
  const inset = Math.min(0.2, r.width / 6, r.depth / 6);
  const jag = Math.min(height * 0.22, height >= 2 ? 0.55 : 0.25);
  const core = Math.max(0.1, height - jag);
  const w = r.width - 2 * inset, d = r.depth - 2 * inset;
  const cx = r.centreX, cz = r.centreY;
  // Plinth: a stone footing round the whole footprint.
  p.box('stone', r.width, Math.min(0.14, core), r.depth, cx, Math.min(0.14, core) / 2, cz);
  // Corner piers, a little prouder than the wall and taller than it.
  const pier = inset * 2;
  for (const sx of [-1, 1]) for (const sz of [-1, 1]) {
    const ph = core + jag * between(roll, 0.35, 0.9);
    p.box('brick', pier, ph, pier, cx + sx * (r.width / 2 - pier / 2), ph / 2, cz + sz * (r.depth / 2 - pier / 2));
  }
  // Storeys: a ledge between floors, windows in rows on each long face.
  const storeys = Math.max(1, Math.floor(core / 1.5));
  const band = core / storeys;
  for (let k = 1; k < storeys; k++) p.box('stone', w + 0.08, 0.07, d + 0.08, cx, k * band, cz);
  const faces: { along: 'x' | 'z'; length: number; offset: number; sign: number }[] = [
    { along: 'x', length: w, offset: d / 2, sign: 1 }, { along: 'x', length: w, offset: d / 2, sign: -1 },
    { along: 'z', length: d, offset: w / 2, sign: 1 }, { along: 'z', length: d, offset: w / 2, sign: -1 },
  ];
  let doorDone = false;
  for (const f of faces) {
    if (f.length < 1.3) continue;
    const slots = Math.max(1, Math.floor(f.length / 1.6));
    for (let s = 0; s < slots; s++) {
      const along = -f.length / 2 + (s + 0.5) * (f.length / slots);
      const at = (y: number, depth: number, dx = 0, dy = 0) => f.along === 'x'
        ? { x: cx + along + dx, y: y + dy, z: cz + f.sign * (f.offset + depth) }
        : { x: cx + f.sign * (f.offset + depth), y: y + dy, z: cz + along + dx };
      const turn = f.along === 'x' ? 0 : Math.PI / 2;
      for (let k = 0; k < storeys; k++) {
        const isDoor = !doorDone && k === 0 && f.sign === 1 && f.along === 'x' && core >= 0.9;
        if (isDoor) {
          doorDone = true;
          const dh = Math.min(1.15, band * 0.75), a = at(dh / 2, 0.02);
          p.box('dark', 0.62, dh, 0.1, a.x, a.y, a.z, turn);
          const t = at(dh, 0.02); p.rod('dark', 0.31, 0.1, t.x, t.y, t.z, f.along === 'x' ? 'z' : 'x', 10);
          continue;
        }
        if (roll() < 0.22) continue; // bricked up or blind
        const wh = Math.min(0.78, band * 0.5), y = k * band + band * 0.55;
        if (y + wh / 2 > core) continue;
        const a = at(y, 0.02);
        p.box('dark', 0.46, wh, 0.1, a.x, a.y, a.z, turn);
        p.box('timber', 0.58, 0.05, 0.12, a.x, a.y - wh / 2 - 0.02, a.z, turn);
        p.box('stone', 0.58, 0.06, 0.12, a.x, a.y + wh / 2 + 0.03, a.z, turn);
      }
    }
  }
  // The broken crown: stubs of brick along the edges at different heights.
  const stubs = Math.max(4, Math.round((w + d) * 1.6));
  for (let i = 0; i < stubs; i++) {
    const onX = roll() < w / (w + d);
    const sw = between(roll, 0.22, 0.6), sh = between(roll, 0.06, jag);
    const x = onX ? cx + between(roll, -w / 2, w / 2) : cx + (roll() < 0.5 ? -1 : 1) * (w / 2 - 0.12);
    const z = onX ? cz + (roll() < 0.5 ? -1 : 1) * (d / 2 - 0.12) : cz + between(roll, -d / 2, d / 2);
    p.box('brick', onX ? sw : 0.26, sh, onX ? 0.26 : sw, x, core + sh / 2, z);
  }
  // Rafters left in the shell (slanted timbers across the top), then fallen brick and rubble.
  if (height >= 1.2) {
    const beams = Math.min(3, Math.floor(w / 1.4));
    for (let i = 0; i < beams; i++) {
      const bx = cx - w / 2 + (i + 1) * (w / (beams + 1)), len = Math.max(0.3, d - 0.2);
      p.box('timber', 0.1, 0.1, len, bx, core + Math.min(jag * 0.5, 0.2), cz, 0, 0, between(roll, -0.12, 0.12));
    }
  }
  const heaps = Math.max(5, Math.round((r.width + r.depth) * 1.4));
  for (let i = 0; i < heaps; i++) {
    const side = Math.floor(roll() * 4);
    const along = side < 2 ? between(roll, -r.width / 2 + 0.1, r.width / 2 - 0.1) : between(roll, -r.depth / 2 + 0.1, r.depth / 2 - 0.1);
    const edge = (side % 2 ? -1 : 1) * (side < 2 ? r.depth / 2 - inset * 0.5 : r.width / 2 - inset * 0.5);
    const s = between(roll, 0.1, Math.min(0.34, inset * 1.8 + 0.1)), hh = Math.min(between(roll, 0.06, 0.2), height);
    p.lump('rubble', s * 1.4, hh, s, side < 2 ? cx + along : cx + edge, hh / 2, side < 2 ? cz + edge : cz + along, roll() * Math.PI);
  }
  // Debris on the top, as if the roof fell in.
  const debris = Math.round(w * d * 0.35) + 3;
  for (let i = 0; i < debris; i++) {
    const s = between(roll, 0.1, 0.26), hh = between(roll, 0.04, 0.12);
    p.lump('rubble', s * 1.3, hh, s, cx + between(roll, -w / 2 + 0.1, w / 2 - 0.1), core + hh / 2, cz + between(roll, -d / 2 + 0.1, d / 2 - 0.1), roll() * Math.PI);
  }
  return { core, inset };
}

/** A sandbag position (a Cover piece): rings of bags in staggered courses round a core, with a crate or a barrel on bigger ones. */
export function sandbags(p: Pieces, roll: () => number, r: Rect, height: number, bags: THREE.Matrix4[]): number {
  const inset = Math.min(0.3, r.width / 4, r.depth / 4);
  const courses = Math.max(1, Math.round(height / 0.22));
  const high = height / courses;
  const length = 0.6, depth = 0.3;
  const place = (x: number, y: number, z: number, yaw: number) => {
    const m = new THREE.Matrix4().compose(new THREE.Vector3(x, y, z), new THREE.Quaternion().setFromEuler(new THREE.Euler(0, yaw + (roll() - 0.5) * 0.18, 0)), new THREE.Vector3(length * between(roll, 0.9, 1.05), high * 1.05, depth * between(roll, 0.9, 1.1)));
    bags.push(m);
  };
  for (let c = 0; c < courses; c++) {
    const y = high * (c + 0.5), shift = c % 2 ? length / 2 : 0;
    // The two long sides, then the two short ones between them.
    const longN = Math.max(1, Math.round((r.width - depth) / length));
    for (let i = 0; i < longN; i++) {
      const x = r.x0 + depth / 2 + ((i + 0.5) * (r.width - depth)) / longN + (shift ? (c % 2 ? 0.1 : 0) : 0);
      for (const z of [r.y0 + depth / 2, r.y1 - depth / 2]) place(Math.min(r.x1 - depth / 2, x), y, z, 0);
    }
    const shortN = Math.max(0, Math.round((r.depth - 2 * depth) / length));
    for (let i = 0; i < shortN; i++) {
      const z = r.y0 + depth + ((i + 0.5) * (r.depth - 2 * depth)) / shortN;
      for (const x of [r.x0 + depth / 2, r.x1 - depth / 2]) place(x, y, z, Math.PI / 2);
    }
  }
  // The fill between the bags, so the position reads as one mass.
  if (r.width > 2 * inset + 0.2 && r.depth > 2 * inset + 0.2) p.box('mud', r.width - 2 * depth, Math.max(0.05, height - 0.06), r.depth - 2 * depth, r.centreX, Math.max(0.05, height - 0.06) / 2, r.centreY);
  // A crate or a barrel on the top of a bigger position.
  if (r.width > 1.6 && r.depth > 1.0 && height >= 0.4) {
    const x = r.centreX + between(roll, -r.width / 4, r.width / 4), z = r.centreY + between(roll, -r.depth / 6, r.depth / 6);
    if (roll() < 0.5) {
      const s = Math.min(0.32, height * 0.8);
      if (s > 0.12) { p.box('plank', s, s, s, x, Math.max(0.05, height - 0.06) + s / 2 - 0.01, z, roll() * Math.PI); }
    } else {
      const s = Math.min(0.36, height * 0.9);
      if (s > 0.14) { p.rod('rust', 0.12, s, x, Math.max(0.05, height - 0.06) + s / 2 - 0.01, z); }
    }
  }
  return height;
}

/** Difficult ground (a Low piece): stones, a few broken planks and a coil of barbed wire. */
export function rough(p: Pieces, roll: () => number, r: Rect, height: number): void {
  const top = Math.max(height, 0.06);
  const n = Math.max(6, Math.round(r.width * r.depth * 1.2));
  for (let i = 0; i < n; i++) {
    const s = between(roll, 0.12, 0.36), hh = Math.min(between(roll, 0.06, 0.2), Math.max(0.1, top + 0.1));
    p.lump('rubble', s * 1.3, hh, s, r.x0 + 0.2 + roll() * Math.max(0.01, r.width - 0.4), hh / 2, r.y0 + 0.2 + roll() * Math.max(0.01, r.depth - 0.4), roll() * Math.PI);
  }
  const planks = Math.round(r.width * r.depth * 0.22);
  for (let i = 0; i < planks; i++) {
    const len = between(roll, 0.5, 1.1);
    p.box('plank', len, 0.05, 0.14, r.x0 + 0.3 + roll() * Math.max(0.01, r.width - 0.6), top + 0.02, r.y0 + 0.3 + roll() * Math.max(0.01, r.depth - 0.6), roll() * Math.PI, 0, between(roll, -0.1, 0.1));
  }
  if (r.width >= 2) {
    // A coil of wire along X with two stakes, in the middle third.
    const z = r.centreY + between(roll, -r.depth / 6, r.depth / 6), len = Math.min(r.width - 0.8, 2.4), x0 = r.centreX - len / 2;
    const rad = Math.min(0.2, Math.max(0.1, height + 0.12));
    for (let i = 0; i <= len / 0.13; i++) p.ring('wire', rad, 0.014, x0 + i * 0.13, rad + 0.02, z);
    for (const x of [x0 - 0.05, x0 + len + 0.05]) p.rod('timber', 0.03, rad * 2.4, x, rad * 1.2, z, 'y', 5);
  }
}

/** A tower: corner posts, cross-braces on every face, a deck with a low rail and a real ladder. */
export function tower(p: Pieces, roll: () => number, r: Rect, height: number, ladders: { at: { x: number; y: number } }[]): void {
  const post = Math.min(0.2, r.width / 5, r.depth / 5);
  for (const sx of [-1, 1]) for (const sz of [-1, 1]) {
    p.box('timber', post, height, post, r.centreX + sx * (r.width / 2 - post / 2), height / 2, r.centreY + sz * (r.depth / 2 - post / 2));
  }
  // Diagonal braces in each face, between the posts, up the height in panels of about 2".
  const panels = Math.max(1, Math.round(height / 2));
  const panel = height / panels;
  for (let k = 0; k < panels; k++) {
    const y = (k + 0.5) * panel;
    for (const [length, sign, along] of [[r.width, 1, 'x'], [r.width, -1, 'x'], [r.depth, 1, 'z'], [r.depth, -1, 'z']] as const) {
      const span = Math.max(0.2, length - 2 * post), len = Math.hypot(span, panel), tilt = Math.atan2(panel, span) * (k % 2 ? -1 : 1);
      if (along === 'x') p.box('timber', len, 0.09, 0.09, r.centreX, y, r.centreY + sign * (r.depth / 2 - 0.1), 0, tilt);
      else p.box('timber', len, 0.09, 0.09, r.centreX + sign * (r.width / 2 - 0.1), y, r.centreY, Math.PI / 2, tilt);
    }
    if (k > 0) p.box('timber', r.width - 0.1, 0.07, r.depth - 0.1, r.centreX, k * panel, r.centreY);
  }
  // The deck (the rules put a model's feet at the height; the deck is a hair above it) and a low rail on the sides without a ladder.
  const ladderSides: string[] = ladders.map((l) => Math.abs(l.at.x - r.centreX) / Math.max(r.width / 2, 0.01) > Math.abs(l.at.y - r.centreY) / Math.max(r.depth / 2, 0.01)
    ? (l.at.x > r.centreX ? 'e' : 'w') : (l.at.y > r.centreY ? 's' : 'n'));
  const rail = 0.34;
  const edges = [
    { side: 'n', x: r.centreX, z: r.y0 + 0.04, w: r.width, d: 0.05 }, { side: 's', x: r.centreX, z: r.y1 - 0.04, w: r.width, d: 0.05 },
    { side: 'w', x: r.x0 + 0.04, z: r.centreY, w: 0.05, d: r.depth }, { side: 'e', x: r.x1 - 0.04, z: r.centreY, w: 0.05, d: r.depth },
  ];
  for (const e of edges) {
    if (ladderSides.includes(e.side)) continue;
    p.box('plank', e.w, 0.05, e.d, e.x, height + 0.12 + rail, e.z);
    p.box('plank', e.w, 0.05, e.d, e.x, height + 0.12 + rail / 2, e.z);
  }
  for (const sx of [-1, 1]) for (const sz of [-1, 1]) p.box('timber', 0.07, rail + 0.06, 0.07, r.centreX + sx * (r.width / 2 - 0.05), height + 0.12 + rail / 2, r.centreY + sz * (r.depth / 2 - 0.05));
  void roll;
}

/** A ladder up the side the rules climb at: two rails and rungs, standing out from the face a little and rising above the deck. */
export function ladder(p: Pieces, r: Rect, at: { x: number; y: number }, height: number): void {
  const alongX = Math.abs(at.x - r.centreX) / Math.max(r.width / 2, 0.01) > Math.abs(at.y - r.centreY) / Math.max(r.depth / 2, 0.01);
  const sign = alongX ? Math.sign(at.x - r.centreX) || 1 : Math.sign(at.y - r.centreY) || 1;
  const out = 0.12, spacing = 0.2, top = height + 0.4;
  const pos = (across: number, y: number, depth = 0) => alongX
    ? { x: at.x + sign * (out + depth), y, z: at.y + across } : { x: at.x + across, y, z: at.y + sign * (out + depth) };
  for (const across of [-0.2, 0.2]) {
    const a = pos(across, top / 2);
    p.box('plank', alongX ? 0.06 : 0.06, top, alongX ? 0.06 : 0.06, a.x, a.y, a.z);
  }
  for (let y = 0.2; y < top - 0.1; y += spacing) {
    const a = pos(0, y);
    p.box('plank', alongX ? 0.05 : 0.46, 0.05, alongX ? 0.46 : 0.05, a.x, a.y, a.z);
  }
}

/** The land and ruins round the table: a mud apron, broken buildings with lit windows in the haze, dead trees and posts. Decoration only, off the table. */
export function scenery(width: number, depth: number): THREE.Group {
  const group = new THREE.Group();
  const roll = spread(`scenery-${width}-${depth}`);
  const apron = new THREE.Mesh(new THREE.PlaneGeometry(width + 420, depth + 420), new THREE.MeshLambertMaterial({ color: 0x4a3a2a }));
  apron.rotation.x = -Math.PI / 2;
  apron.position.set(width / 2, -0.06, depth / 2);
  group.add(apron);
  const p = new Pieces(roll);
  p.tone = 0.62;
  const margin = 3.5;
  const buildings: { x: number; z: number }[] = [];
  const tryBuilding = (x: number, z: number, w: number, d: number, h: number) => {
    if (buildings.some((b) => Math.hypot(b.x - x, b.z - z) < Math.max(w, d) * 0.85 + 1.8)) return;
    buildings.push({ x, z });
    const r: Rect = { x0: x - w / 2, x1: x + w / 2, y0: z - d / 2, y1: z + d / 2, width: w, depth: d, centreX: x, centreY: z };
    const { core, inset } = ruin(p, roll, r, h);
    // The solid core, drawn as a mass the detail sits on.
    p.box('brick', w - 2 * inset, core, d - 2 * inset, x, core / 2, z);
  };
  // Behind the table (north) and on both sides the ruins stand tall and close together, a whole shelled town; in front (south) only low walls, so the camera's view stays open.
  for (let i = 0; i < 30; i++) tryBuilding(between(roll, -60, width + 60), -margin - between(roll, 3, 60), between(roll, 4, 12), between(roll, 4, 9), between(roll, 5, 19));
  for (let i = 0; i < 16; i++) tryBuilding(-margin - between(roll, 3, 50), between(roll, -30, depth + 30), between(roll, 4, 9), between(roll, 4, 11), between(roll, 4, 16));
  for (let i = 0; i < 16; i++) tryBuilding(width + margin + between(roll, 3, 50), between(roll, -30, depth + 30), between(roll, 4, 9), between(roll, 4, 11), between(roll, 4, 16));
  for (let i = 0; i < 8; i++) tryBuilding(between(roll, -40, width + 40), depth + margin + between(roll, 6, 50), between(roll, 4, 8), between(roll, 3, 6), between(roll, 1.2, 2.8));
  // A shelled church behind the table: a nave with lancet windows and a gable, a tower and a broken spire; and two factory chimneys.
  const church = (x: number, z: number) => {
    const w = 7, d = 15, h = 8;
    p.box('stone', w, h, d, x, h / 2, z);
    for (const side of [-1, 1]) for (let i = 0; i < 4; i++) p.box('dark', 0.55, 2.6, 0.12, x + side * (w / 2 + 0.02), 4.6, z - d / 2 + 2.2 + i * 3.4);
    p.box('dark', 2.2, 3.4, 0.12, x, 4.4, z + d / 2 + 0.02);
    p.rod('dark', 1.1, 0.12, x, 6.6, z + d / 2 + 0.02, 'z', 12);
    for (let i = 0; i < 6; i++) p.box('stone', 0.6, between(roll, 0.4, 2.2), 0.7, x - w / 2 + 0.4 + i * (w - 0.8) / 5, h + 0.5, z - d / 2 + 0.4);
    const tx = x, tz = z + d / 2 + 2, th = 17;
    p.box('stone', 4, th, 4, tx, th / 2, tz);
    p.box('dark', 0.9, 2.8, 0.12, tx, th - 3, tz + 2.02);
    p.box('dark', 0.9, 2.8, 0.12, tx, th - 3, tz - 2.02);
    const spire = new THREE.CylinderGeometry(0.15, 2.9, 5.5, 4);
    spire.rotateY(Math.PI / 4);
    p.cone('brick', spire, tx, th + 2.7, tz, 0.14);
  };
  const chimney = (x: number, z: number, h: number) => { p.box('brick', 1.3, h, 1.3, x, h / 2, z); p.box('stone', 1.6, 0.3, 1.6, x, h - 0.15, z); };
  const nx = between(roll, width * 0.1, width * 0.9);
  church(nx, -margin - 26);
  chimney(between(roll, -26, -6), -margin - between(roll, 8, 24), between(roll, 14, 22));
  chimney(width + between(roll, 6, 26), -margin - between(roll, 8, 24), between(roll, 12, 20));
  // Dead trees, fence posts and a telegraph line.
  const tree = (x: number, z: number, h: number) => {
    p.rod('timber', 0.14, h, x, h / 2, z, 'y', 6);
    for (let i = 0; i < 4; i++) {
      const bh = h * between(roll, 0.45, 0.95), a = roll() * Math.PI * 2, len = between(roll, 0.8, 1.8);
      p.box('timber', len, 0.07, 0.07, x + Math.cos(a) * len * 0.45, bh, z + Math.sin(a) * len * 0.45, -a, between(roll, -0.5, 0.5));
    }
  };
  for (let i = 0; i < 14; i++) {
    const side = Math.floor(roll() * 4);
    const x = side < 2 ? between(roll, -30, width + 30) : side === 2 ? -margin - between(roll, 2, 22) : width + margin + between(roll, 2, 22);
    const z = side === 0 ? -margin - between(roll, 2, 22) : side === 1 ? depth + margin + between(roll, 4, 24) : between(roll, -4, depth + 14);
    tree(x, z, between(roll, 3.5, 7.5));
  }

  // More landmarks (decoration only): a concrete bunker, a water tower, a collapsed bridge, a wrecked field gun and a burnt-out tank hulk.
  const free = (x: number, z: number, radius: number): boolean => !buildings.some((b) => Math.hypot(b.x - x, b.z - z) < radius + 1.5);
  const spot = (radius: number, tries = 30): { x: number; z: number } | null => {
    for (let i = 0; i < tries; i++) {
      const side = Math.floor(roll() * 3);
      const x = side === 0 ? between(roll, -30, width + 30) : side === 1 ? -margin - between(roll, 5, 26) : width + margin + between(roll, 5, 26);
      const z = side === 0 ? -margin - between(roll, 6, 30) : between(roll, -4, depth + 10);
      if (free(x, z, radius)) { buildings.push({ x, z }); return { x, z }; }
    }
    return null;
  };
  const bunker = (x: number, z: number, yaw: number) => {
    const w = 8, d = 5, h = 2.4;
    const at = (lx: number, ly: number, lz: number) => ({ x: x + Math.cos(yaw) * lx + Math.sin(yaw) * lz, y: ly, z: z - Math.sin(yaw) * lx + Math.cos(yaw) * lz });
    const put = (pal: Palette, bw: number, bh: number, bd: number, lx: number, ly: number, lz: number, tilt = 0) => { const q = at(lx, ly, lz); p.box(pal, bw, bh, bd, q.x, q.y, q.z, yaw, tilt); };
    put('concrete', w, h, d, 0, h / 2, 0);
    put('concrete', w + 0.5, 0.35, d + 0.5, 0, h + 0.1, 0);
    put('dark', 3.2, 0.45, 0.14, 0, h * 0.62, d / 2 + 0.04);          // firing slit
    put('dark', 1.2, 1.7, 0.14, w / 2 - 1.3, 0.85, d / 2 + 0.04);      // door
    put('rust', 1.3, 1.8, 0.1, w / 2 - 1.3, 0.9, d / 2 + 0.12, 0.2);  // door leaf hanging open
    for (let i = 0; i < 9; i++) { const q = at(-w / 2 + 0.5 + i * (w - 1) / 8, h + 0.5, between(roll, -d / 4, d / 4)); p.lump('bag', 1.1, 0.45, 0.7, q.x, q.y, q.z, yaw); }
    for (let i = 0; i < 6; i++) { const q = at(between(roll, -w, w), 0.2, d / 2 + between(roll, 0.5, 2)); p.lump('rubble', between(roll, 0.4, 1), between(roll, 0.25, 0.5), between(roll, 0.4, 0.9), q.x, q.y, q.z); }
    put('concrete', 0.3, 0.5, d, -w / 2 + 0.2, h + 0.5, 0, 0.25);      // a cracked corner
  };
  const waterTower = (x: number, z: number) => {
    const h = 11, r = 2.2;
    for (const [dx, dz] of [[-1, -1], [1, -1], [-1, 1], [1, 1]] as const) p.rod('timber', 0.22, h, x + dx * 1.6, h / 2, z + dz * 1.6, 'y', 6);
    for (const y of [3.2, 6.6, 9.6]) for (const [dx, dz, ax] of [[0, -1.6, 'x'], [0, 1.6, 'x'], [-1.6, 0, 'z'], [1.6, 0, 'z']] as const) p.rod('timber', 0.1, 3.4, x + dx, y, z + dz, ax, 5);
    p.rod('rust', r, 3.4, x, h + 1.7, z, 'y', 12);
    for (const y of [h + 0.7, h + 2.7]) { const g = new THREE.TorusGeometry(r + 0.05, 0.08, 4, 14); g.rotateX(Math.PI / 2); p.cone('dark', g, x, y, z); }
    const roof = new THREE.ConeGeometry(r + 0.5, 1.6, 12);
    p.cone('timber', roof, x, h + 4.2, z, 0);
    p.box('dark', 0.5, 1.4, 0.1, x + r - 0.1, h + 1.0, z, 0, 0.5);       // a torn hole
    p.rod('rust', 0.12, 4.5, x + 2.6, h - 1, z, 'y', 5);                  // the spout pipe
    p.box('plank', 0.35, h - 1, 0.12, x + 1.9, (h - 1) / 2 + 0.3, z - 1.8, 0.3);   // a ladder strip
  };
  const bridge = (x: number, z: number, yaw: number) => {
    const span = 16, wd = 4;
    const at = (lx: number, ly: number, lz: number) => ({ x: x + Math.cos(yaw) * lx + Math.sin(yaw) * lz, y: ly, z: z - Math.sin(yaw) * lx + Math.cos(yaw) * lz });
    const put = (pal: Palette, bw: number, bh: number, bd: number, lx: number, ly: number, lz: number, tilt = 0, roll2 = 0) => { const q = at(lx, ly, lz); p.box(pal, bw, bh, bd, q.x, q.y, q.z, yaw, tilt, roll2); };
    for (const side of [-1, 1]) {
      put('stone', 3.2, 4.6, wd + 0.6, side * (span / 2), 2.3, 0);
      put('stone', 3.6, 0.4, wd + 1, side * (span / 2), 4.8, 0);
    }
    put('stone', 5.5, 0.5, wd, -span / 2 + 3.6, 4.5, 0, 0.0);
    put('stone', 4.2, 0.5, wd, span / 2 - 3.2, 3.6, 0, -0.55);             // a deck slab dropped to the water side
    put('stone', 3.6, 0.5, wd, 0.6, 1.1, 0, 0.35, 0.1);                    // a slab fallen in the gap
    for (const lz of [-wd / 2, wd / 2]) {
      put('rust', 7, 0.28, 0.28, -2.5, 4.9, lz, 0.2);                      // twisted girders
      put('rust', 5.5, 0.28, 0.28, 3.5, 3.3, lz, -0.65);
    }
    for (let i = 0; i < 8; i++) { const q = at(between(roll, -5, 5), 0.2, between(roll, -wd / 2, wd / 2)); p.lump('rubble', between(roll, 0.6, 1.5), between(roll, 0.4, 0.9), between(roll, 0.6, 1.3), q.x, q.y, q.z); }
  };
  const fieldGun = (x: number, z: number, yaw: number) => {
    p.rod('timber', 0.9, 0.16, x - 0.9, 0.9, z, 'z', 10);                  // a wheel
    p.rod('timber', 0.9, 0.16, x + 0.9, 0.9, z, 'z', 10);
    p.rod('dark', 0.1, 1.9, x, 0.9, z, 'x', 5);
    p.box('rust', 0.5, 0.5, 1.3, x, 1.2, z, yaw);
    p.rod('rust', 0.22, 4.2, x + Math.sin(yaw) * 2.2, 1.5, z + Math.cos(yaw) * 2.2, 'z', 8);     // the barrel
    p.box('rust', 2.4, 0.3, 0.1, x, 1.6, z - 0.7, yaw, 0.2);               // a bent shield
    for (let i = 0; i < 5; i++) p.rod('rust', 0.11, 0.55, x + between(roll, 1.2, 3), 0.28, z + between(roll, -1.5, 1.5), 'y', 6);   // spent shells
  };
  const tankHulk = (x: number, z: number, yaw: number) => {
    const at = (lx: number, ly: number, lz: number) => ({ x: x + Math.cos(yaw) * lx + Math.sin(yaw) * lz, y: ly, z: z - Math.sin(yaw) * lx + Math.cos(yaw) * lz });
    const put = (pal: Palette, bw: number, bh: number, bd: number, lx: number, ly: number, lz: number, tilt = 0) => { const q = at(lx, ly, lz); p.box(pal, bw, bh, bd, q.x, q.y, q.z, yaw, tilt); };
    put('rust', 7.5, 1.7, 3.6, 0, 1.4, 0);                                  // the hull
    for (const side of [-1, 1]) { put('dark', 8.6, 0.9, 0.9, 0, 0.9, side * 2.0, side * 0.04); put('rust', 8.6, 0.2, 0.9, 0, 1.55, side * 2.0, 0.06); }
    put('rust', 3.4, 1.2, 3, -1.2, 2.7, 0, 0.12);                           // a turret knocked askew
    put('dark', 2.2, 0.35, 0.12, -1.2, 2.8, 1.55);                          // its scorched hatch
    p.rod('rust', 0.16, 3.6, at(1.6, 2.9, 0).x, 2.9, at(1.6, 2.9, 0).z, 'x', 6);   // a bent gun
    for (let i = 0; i < 5; i++) { const q = at(between(roll, -4, 4), 0.2, between(roll, -2.6, 2.6)); p.lump('rubble', between(roll, 0.5, 1.2), between(roll, 0.3, 0.7), between(roll, 0.5, 1.1), q.x, q.y, q.z); }
  };
  const turn = (): number => roll() * Math.PI * 2;
  for (const [make, radius] of [
    [(x: number, z: number) => bunker(x, z, turn()), 6], [(x: number, z: number) => bunker(x, z, turn()), 6],
    [(x: number, z: number) => waterTower(x, z), 5], [(x: number, z: number) => waterTower(x, z), 5],
    [(x: number, z: number) => bridge(x, z, turn()), 10], [(x: number, z: number) => bridge(x, z, turn()), 10],
    [(x: number, z: number) => fieldGun(x, z, turn()), 4], [(x: number, z: number) => fieldGun(x, z, turn()), 4], [(x: number, z: number) => fieldGun(x, z, turn()), 4],
    [(x: number, z: number) => tankHulk(x, z, turn()), 7], [(x: number, z: number) => tankHulk(x, z, turn()), 7],
  ] as const) { const at = spot(radius); if (at) make(at.x, at.z); }
  const mesh = p.mesh();
  if (mesh) group.add(mesh);
  return group;
}
