import * as THREE from 'three';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import type { Rect, Terrain } from './types';
import { Gather, type Kit } from './kit';

// What the terrain is dressed with (2026-12-19, Jason: "tall buildings, ladders etc ... make it look good"). Decoration only, like the
// Godot client's TerrainDress: the rules still use each piece's footprint and height, and every dressing part stays inside the
// footprint and under the piece's height (a tower's deck and rail are the one exception, as before). The parts depend only on the
// piece (its id, rectangles, profile and height), so every player and every redraw gets the same ones.
// Since 2026-12-23 the pieces are modelled (the kit, kit.ts; from "modelled" below); the boxes here are what is drawn without it.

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
  private readonly palettes: Palette[] = [];
  /** Multiplies every colour (the scenery round the table is darker and duller than the pieces on it). */
  tone = 1;
  /** With the kit's repeating textures (`painted`), shapes keep texture coordinates in inches and are grouped by texture. */
  constructor(private readonly roll: () => number, private readonly painted: Kit | null = null) {}

  private take(geometry: THREE.BufferGeometry, palette: Palette, at: THREE.Matrix4): void {
    if (this.painted) { this.takePainted(geometry, palette, at); return; }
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

  private takePainted(made: THREE.BufferGeometry, palette: Palette, at: THREE.Matrix4): void {
    const geometry = made.index ? made.toNonIndexed() : made;
    if (made !== geometry) made.dispose();
    geometry.computeVertexNormals();
    const shade = (0.84 + this.roll() * 0.3) * this.tone * (palette === 'dark' ? 0.14 : palette === 'rust' ? 1.1 : 1);
    const p = geometry.getAttribute('position'), n = geometry.getAttribute('normal'), uv = new Float32Array(p.count * 2), colour = new Float32Array(p.count * 3).fill(shade);
    const du = this.roll(), dv = this.roll();
    for (let i = 0; i < p.count; i++) {
      const ax = Math.abs(n.getX(i)), ay = Math.abs(n.getY(i)), az = Math.abs(n.getZ(i));
      const [u, v] = ay >= ax && ay >= az ? [p.getX(i), p.getZ(i)] : ax >= az ? [p.getZ(i), p.getY(i)] : [p.getX(i), p.getY(i)];
      uv[i * 2] = u / 4 + du; uv[i * 2 + 1] = v / 4 + dv;
    }
    geometry.setAttribute('uv', new THREE.BufferAttribute(uv, 2));
    geometry.setAttribute('color', new THREE.BufferAttribute(colour, 3));
    geometry.applyMatrix4(at);
    this.parts.push(geometry);
    this.palettes.push(palette);
  }

  /** One mesh for each painted texture used. */
  meshes(): THREE.Mesh[] {
    const kit = this.painted;
    if (!kit) { const one = this.mesh(); return one ? [one] : []; }
    const tile: Record<Palette, string> = { brick: 'brick', stone: 'stone', timber: 'timber', plank: 'timber', dark: 'iron', bag: 'concrete', rubble: 'stone', rust: 'iron', concrete: 'concrete', tarp: 'concrete', wire: 'iron', mud: 'concrete' };
    const out: THREE.Mesh[] = [];
    for (const name of new Set(this.palettes.map((x) => tile[x]))) {
      const mine = this.parts.filter((_, i) => tile[this.palettes[i]] === name), merged = mergeGeometries(mine, false);
      for (const g of mine) g.dispose();
      if (merged) out.push(new THREE.Mesh(merged, new THREE.MeshLambertMaterial({ map: kit.tiles.get(name) ?? null, vertexColors: true })));
    }
    return out;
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

/** The solid box behind a ruined building: how high it is and how far in from the footprint (what a click lands on). */
export function ruinBody(r: Rect, height: number): { core: number; inset: number } {
  return { core: Math.max(0.1, height - Math.min(height * 0.22, height >= 2 ? 0.55 : 0.25)), inset: Math.min(0.2, r.width / 6, r.depth / 6) };
}

/** A ruined building (a Wall piece): plinth, corner piers, windows in storeys, a door, floor ledges, a broken crown and rubble. Returns the height of the solid core. */
export function ruin(p: Pieces, roll: () => number, r: Rect, height: number): { core: number; inset: number } {
  const { core, inset } = ruinBody(r, height);
  const jag = Math.min(height * 0.22, height >= 2 ? 0.55 : 0.25);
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

// ---- modelled: the same pieces built from the kit ----

const PANEL = 1.5, STOREY = 2, CROWN = 1, THICK = 0.16;
const CROWNS = ['crown_window', 'crown_slope', 'crown_peak', 'crown_notch', 'crown_low'];

interface House { scale?: number; far?: boolean; tint?: number; gutted?: number }

/** A gutted building: storeys of wall panels round the footprint, a broken crown on each, corner piers, fallen floors within.
 *  Everything lies inside `r` and under `height`. */
function house(g: Gather, roll: () => number, r: Rect, height: number, how: House = {}): void {
  const size = how.scale ?? 1, floors = Math.max(0, Math.round((height / size - CROWN) / STOREY));
  const up = height / (floors * STOREY + CROWN), tint = (how.tint ?? 1) * between(roll, 0.92, 1.06);   // the panels' own height, stretched to fit
  const set = Math.min(0.14 * size, r.width / 7, r.depth / 7), thick = Math.min(size, r.width / 3 / THICK, r.depth / 3 / THICK);
  const wall = new THREE.Color(tint, tint, tint);
  let door = floors < 1 || !!how.far;
  let lowest = floors;
  for (const [side, long, out] of [[0, r.width, r.depth / 2], [2, r.width, r.depth / 2], [1, r.depth, r.width / 2], [3, r.depth, r.width / 2]] as const) {
    const yaw = side * Math.PI / 2, run = long - 2 * set, n = Math.max(1, Math.round(run / (PANEL * size))), each = run / n;
    const at = (along: number, depth: number): [number, number] => [r.centreX + Math.cos(yaw) * along + Math.sin(yaw) * depth, r.centreY - Math.sin(yaw) * along + Math.cos(yaw) * depth];
    const narrow = each < PANEL * size * 0.62;       // a window squeezed this much would look wrong
    const doorAt = !door && !narrow ? Math.floor(roll() * n) : -1;
    if (doorAt >= 0) door = true;
    for (let i = 0; i < n; i++) {
      const along = -run / 2 + (i + 0.5) * each, [x, z] = at(along, out - set);
      const stand = floors - (floors > 1 && roll() < (how.gutted ?? 0) ? 1 + Math.floor(roll() * Math.min(2, floors - 1)) : 0);
      lowest = Math.min(lowest, stand);
      const scale = (flip: boolean): [number, number, number] => [(flip ? -1 : 1) * each / PANEL, up, thick];
      for (let k = 0; k < stand; k++) {
        const pick = roll();
        let kind = narrow ? 'blank' : k === 0 && i === doorAt ? 'door' : pick < 0.42 ? 'window' : pick < 0.66 ? 'boarded' : pick < 0.8 ? 'hole' : 'blank';
        if (kind === 'hole' && !how.far && k > 0 && size === 1) kind = 'window';
        g.put(`${how.far ? 'far' : 'storey'}_${kind}`, x, k * STOREY * up, z, { yaw, scale: scale(kind !== 'door' && roll() < 0.5), tint: wall, under: k === 0 ? 0.7 * size : 0 });
      }
      const c = narrow ? CROWNS[1 + Math.floor(roll() * 4)] : CROWNS[Math.min(4, Math.floor(roll() * 4.5))];
      g.put(c, x, stand * STOREY * up, z, { yaw, scale: scale(roll() < 0.5), tint: wall });
    }
    if (!how.far) {
      const m = Math.max(1, Math.round(run / size));
      for (let i = 0; i < m; i++) {
        const [x, z] = at(-run / 2 + (i + 0.5) * run / m, out - set), long1 = run / m;
        g.put('footing', x, 0, z, { yaw, scale: [long1, size, Math.min(1, set / 0.14)], tint: wall });
        for (let k = 1; k <= floors; k++) if (k <= lowest) g.put('band', x, k * STOREY * up, z, { yaw, scale: [long1, size, Math.min(1, set / 0.05)], tint: wall });
      }
    }
  }
  if (!how.far) {
    const wide = 0.175 * Math.min(size, (set / 0.14) * size);
    for (const sx of [-1, 1]) for (const sz of [-1, 1]) {
      const x = r.centreX + sx * (r.width / 2 - wide), z = r.centreY + sz * (r.depth / 2 - wide), s = wide / 0.175, turn = Math.floor(roll() * 2) * Math.PI;
      for (let k = 0; k < Math.max(floors, 0); k++) g.put('pier', x, k * STOREY * up, z, { scale: [s, up, s], yaw: turn, tint: wall, under: k === 0 ? 0.7 : 0 });
      const stub = between(roll, 0.35, 0.95);
      g.put('pier_broken', x, floors * STOREY * up, z, { scale: [s, up * stub, s], yaw: turn + (roll() < 0.5 ? Math.PI : 0), tint: wall });
    }
  }
  // Inside: the floors came down in a heap, with the ends of the joists still in the walls.
  const iw = r.width - 2 * (set + THICK * thick), id = r.depth - 2 * (set + THICK * thick);
  if (iw <= 0.05 || id <= 0.05) return;
  const base = how.far || size > 1 ? Math.max(0, lowest - 0.45) * STOREY * up : 0;
  const cells = how.far ? 1 : Math.max(1, Math.round(Math.max(iw, id) / (1.4 * size))), alongX = iw >= id;
  for (let i = 0; i < cells; i++) {
    const off = (i + 0.5) / cells - 0.5, deep = size === 1 ? between(roll, 0.8, 1.4) * Math.min(1, height / 3) : 0.9 * size;
    g.put('heap', r.centreX + (alongX ? off * iw : 0), base, r.centreY + (alongX ? 0 : off * id), { scale: [alongX ? iw / cells : iw, deep, alongX ? id : id / cells], tint: 0.85 });
  }
  if (floors < 1 || how.far) return;
  const joists = Math.max(2, Math.round(Math.max(iw, id) / (0.55 * size))), y = floors * STOREY * up - 0.12 * size;
  for (let i = 0; i < joists; i++) {
    if (roll() < 0.3) continue;
    const off = ((i + 0.5) / joists - 0.5) * (alongX ? iw : id), broken = roll() < 0.55, span = alongX ? id : iw;
    const long = broken ? span * between(roll, 0.3, 0.65) : span, from = roll() < 0.5 ? 1 : -1, mid = broken ? from * (span - long) / 2 : 0;
    const drop = broken ? between(roll, 0, 0.16) : 0, yaw = (alongX ? Math.PI / 2 : 0) + (from > 0 ? Math.PI : 0);
    g.put(broken ? 'beam_torn' : 'beam', r.centreX + (alongX ? off : -mid * (alongX ? 0 : -1)), y - drop * long * 0.5, r.centreY + (alongX ? mid : 0), { yaw: alongX ? (from > 0 ? Math.PI / 2 : -Math.PI / 2) : yaw, roll: -drop, scale: [long, size, size], tint: 0.9 });
  }
  if (size === 1 && Math.min(iw, id) > 0.3) {        // a corner of floor still hangs in some
    const across = Math.min(iw, id), b = Math.min(1, Math.max(iw, id) / 3), end = roll() < 0.5 ? 1 : -1, off = end * (Math.max(iw, id) / 2 - b / 2);
    g.put('deck', r.centreX + (alongX ? off : 0), y + 0.05, r.centreY + (alongX ? 0 : off), { scale: [alongX ? b : across, 1, alongX ? across : b], tint: 0.7 });
  }
}

/** Fallen brick and stone along the foot of a wall, inside the footprint. */
function litter(g: Gather, roll: () => number, r: Rect, reach: number, count: number, highest: number): void {
  for (let i = 0; i < count; i++) {
    const side = Math.floor(roll() * 4), s = Math.min(between(roll, 0.14, 0.34), highest * 2.2, reach * 2), m = s * 0.5;
    const across = between(roll, m, Math.max(m, reach)), along = (len: number) => between(roll, m, Math.max(m, len - m));
    const x = side < 2 ? r.x0 + along(r.width) : side === 2 ? r.x0 + across : r.x1 - across, z = side < 2 ? (side ? r.y0 + across : r.y1 - across) : r.y0 + along(r.depth);
    if (roll() < 0.4) g.put(`bricks_${Math.floor(roll() * 2)}`, x, 0, z, { yaw: roll() * 6.28, scale: Math.min(0.9, s * 2.4), tint: between(roll, 0.75, 1.1) });
    else g.put(`stone_${Math.floor(roll() * 3)}`, x, 0, z, { yaw: roll() * 6.28, scale: [s, Math.min(s, highest / 0.62), s], tint: between(roll, 0.75, 1.1) });
  }
}

/** A sandbagged post: walls of bags round trodden ground, open to the sky, with what a crew leaves in the corners. */
function post(g: Gather, roll: () => number, r: Rect, height: number, bags: THREE.Matrix4[][]): void {
  const courses = Math.max(1, Math.round(height / 0.25)), high = height / courses, deep = Math.min(0.3, r.width / 3, r.depth / 3), long = 0.56;
  for (let c = 0; c < courses; c++) {
    const y = high * (c + 0.5), lean = c * 0.018;                            // each course a little further in
    const row = (len: number, place: (along: number) => [number, number], yaw: number) => {
      const n = Math.max(1, Math.round(len / long)), each = len / n, odd = c % 2 === 1;
      for (let i = 0; i < n + (odd ? 1 : 0); i++) {
        const half = odd && (i === 0 || i === n), along = odd ? (i === 0 ? each / 4 : i === n ? len - each / 4 : i * each) : (i + 0.5) * each;
        if (c === courses - 1 && courses > 1 && roll() < 0.1) continue;      // one has slid off the top
        const [x, z] = place(along - len / 2);
        const settle = c === courses - 1 ? between(roll, -0.05, -0.03) : 0;
        const m = new THREE.Matrix4().compose(new THREE.Vector3(x, y + settle, z), new THREE.Quaternion().setFromEuler(new THREE.Euler(between(roll, -0.06, 0.06), yaw + (roll() < 0.5 ? Math.PI : 0) + between(roll, -0.05, 0.05), between(roll, -0.04, 0.04), 'YXZ')),
          new THREE.Vector3((half ? 0.52 : 1) * each / 0.6 * 1.05, high / 0.225, deep / 0.31));
        bags[Math.floor(roll() * 2)].push(m);
      }
    };
    const z0 = r.y0 + deep / 2 + lean + 0.02, z1 = r.y1 - deep / 2 - lean - 0.02, x0 = r.x0 + deep / 2 + lean + 0.02, x1 = r.x1 - deep / 2 - lean - 0.02;
    row(r.width - 2 * lean - 0.1, (a) => [r.centreX + a, z0], 0);
    row(r.width - 2 * lean - 0.1, (a) => [r.centreX + a, z1], 0);
    const inner = r.depth - 2 * deep - 2 * lean;
    if (inner > 0.25) { row(inner, (a) => [x0, r.centreY + a], Math.PI / 2); row(inner, (a) => [x1, r.centreY + a], Math.PI / 2); }
  }
  const w = r.width - 2 * deep, d = r.depth - 2 * deep;
  if (w < 0.9 || d < 0.6) {                                                   // too small to stand in: filled with earth
    if (w > 0.1 && d > 0.1) g.put('heap', r.centreX, 0, r.centreY, { scale: [w + 0.1, height * 0.95, d + 0.1], tint: 0.8 });
    return;
  }
  // Duckboards across the middle, and stores against the wall. Nothing stands over the bags.
  const alongX = w >= d, lanes = Math.max(1, Math.floor((alongX ? d : w) / 1.3)), each = Math.max(1, Math.floor((alongX ? w : d) / 1.26));
  for (let k = 0; k < lanes; k++) for (let i = 0; i < each; i++) {
    if (roll() < 0.12) continue;
    const a = (i + 0.5 - each / 2) * 1.24, b = ((k + 0.5) / lanes - 0.5) * (alongX ? d : w);
    g.put('duckboard', r.centreX + (alongX ? a : b), 0.004, r.centreY + (alongX ? b : a), { yaw: (alongX ? 0 : Math.PI / 2) + between(roll, -0.05, 0.05), tint: between(roll, 0.75, 1) });
  }
  const corners = [[-1, -1], [1, -1], [1, 1], [-1, 1]].sort(() => roll() - 0.5), stores = Math.min(4, Math.round(w * d / 3.5) + 1);
  for (let i = 0; i < stores; i++) {
    const [sx, sz] = corners[i], cx = r.centreX + sx * (w / 2 - 0.36), cz = r.centreY + sz * (d / 2 - 0.34), s = Math.min(1, height / 0.6);
    if (i % 2 === 0) {
      g.put('crate', cx, 0, cz, { yaw: between(roll, -0.25, 0.25), scale: s, tint: between(roll, 0.85, 1.05), under: 0.2 });
      if (height >= 0.7 && roll() < 0.5) g.put('crate', cx - sx * 0.5, 0, cz + sz * 0.02, { yaw: between(roll, -0.3, 0.3), scale: s * 0.8, tint: 0.95, under: 0.2 });
    } else {
      g.put('barrel', cx, 0, cz, { yaw: roll() * 6, scale: s, under: 0.2 });
      if (roll() < 0.6) g.put('barrel', cx - sx * 0.36, 0, cz + sz * 0.03, { yaw: roll() * 6, scale: s * 0.96, tint: 0.85, under: 0.2 });
    }
  }
  litter(g, roll, { ...r, x0: r.x0 + deep, x1: r.x1 - deep, y0: r.y0 + deep, y1: r.y1 - deep, width: w, depth: d }, 0.5, Math.round(w * d * 0.35), 0.08);
}

/** Broken ground: rubble trodden into the mud, loose brick, splintered planks, and wire on its pickets along the middle. */
function broken(g: Gather, roll: () => number, r: Rect, height: number): void {
  const nx = Math.max(1, Math.round(r.width / 1.8)), nz = Math.max(1, Math.round(r.depth / 1.8)), w = r.width / nx, d = r.depth / nz;
  for (let i = 0; i < nx; i++) for (let j = 0; j < nz; j++) {
    const turned = Math.floor(roll() * 4);
    g.put(`rough_${Math.floor(roll() * 2)}`, r.x0 + (i + 0.5) * w, 0.012, r.y0 + (j + 0.5) * d, { yaw: turned * Math.PI / 2, scale: turned % 2 ? [d / 2, 1, w / 2] : [w / 2, 1, d / 2], tint: between(roll, 1.12, 1.3) });
    // Another across each join, so the torn edges only show at the rim.
    if (i) g.put(`rough_${Math.floor(roll() * 2)}`, r.x0 + i * w, 0.02, r.y0 + (j + 0.5) * d, { scale: [w * 0.42, 1, d / 2 * 0.98], tint: between(roll, 1.12, 1.3) });
    if (j) g.put(`rough_${Math.floor(roll() * 2)}`, r.x0 + (i + 0.5) * w, 0.028, r.y0 + j * d, { scale: [w / 2 * 0.98, 1, d * 0.42], tint: between(roll, 1.12, 1.3) });
    if (i && j) g.put('rough_0', r.x0 + i * w, 0.036, r.y0 + j * d, { scale: [w * 0.4, 1, d * 0.4], tint: 1.2 });
  }
  const top = Math.max(0.12, height), spotX = (m: number) => between(roll, r.x0 + m, Math.max(r.x0 + m, r.x1 - m)), spotZ = (m: number) => between(roll, r.y0 + m, Math.max(r.y0 + m, r.y1 - m));
  for (let i = 0; i < Math.round(r.width * r.depth * 0.22) + 1; i++) {
    const s = Math.min(between(roll, 0.6, 1.3), r.width - 0.1, r.depth - 0.1);
    g.put('pile', spotX(s / 2), 0, spotZ(s / 2), { yaw: Math.floor(roll() * 4) * Math.PI / 2, scale: [s, top * between(roll, 0.45, 0.88), s], tint: between(roll, 1.1, 1.3) });
  }
  for (let i = 0; i < Math.round(r.width * r.depth * 1.3) + 3; i++) {
    const s = between(roll, 0.14, 0.38);
    if (roll() < 0.45) g.put(`bricks_${Math.floor(roll() * 2)}`, spotX(0.28), 0.03, spotZ(0.28), { yaw: roll() * 6.28, tint: between(roll, 1, 1.5) });
    else g.put(`stone_${Math.floor(roll() * 3)}`, spotX(s / 2), 0, spotZ(s / 2), { yaw: roll() * 6.28, scale: [s, Math.min(s, top / 0.62), s], tint: between(roll, 1, 1.45) });
  }
  for (let i = 0; i < Math.round(r.width * r.depth * 0.16) + 1; i++) {
    const long = Math.min(between(roll, 0.5, 1.2), r.width - 0.1, r.depth - 0.1);
    g.put(roll() < 0.7 ? 'plank_torn' : 'beam_torn', spotX(long / 2), 0.09, spotZ(long / 2), { yaw: roll() * 6.28, roll: between(roll, -0.07, 0.07), scale: [long, 1, 1], tint: between(roll, 1, 1.4) });
  }
  // Wire, no higher than it always was.
  const alongX = r.width >= r.depth, long = Math.floor(Math.max(r.width, r.depth) - 0.7), side = Math.min(r.width, r.depth);
  if (long < 1 || side < 1) return;
  const rad = Math.min(0.2, Math.max(0.1, height + 0.12)) / 0.2, off = between(roll, -side / 6, side / 6);
  const at = (a: number, b: number): [number, number] => alongX ? [r.centreX + a, r.centreY + b] : [r.centreX + b, r.centreY + a];
  let gap = Math.floor(roll() * (long + 2));                                   // cut through at one place, in some
  if (long < 4) gap = -1;
  for (let i = 0; i < long; i++) {
    if (i === gap) continue;
    const [x, z] = at(i + 0.5 - long / 2, off + Math.sin(i * 1.3) * 0.05);
    g.put('wire', x, 0.02, z, { yaw: (alongX ? 0 : Math.PI / 2) + Math.cos(i * 1.3) * 0.06, scale: [1, rad, rad], tint: 1 });
  }
  for (let i = 0; i <= long; i += 2) { const [x, z] = at(i - long / 2, off + 0.02); g.put('picket', x, 0, z, { yaw: roll() * 6, scale: [1.3, rad, 1.3], roll: between(roll, -0.1, 0.1) }); }
}

/** A timber tower: boarded sides behind a braced frame, a plank deck at the height models stand at, and ladders where the rules climb. */
function towerFrame(g: Gather, roll: () => number, r: Rect, height: number, ladders: { at: { x: number; y: number } }[]): void {
  const v = (x: number, y: number, z: number) => new THREE.Vector3(x, y, z), rows = Math.max(1, Math.round(height)), hy = height / rows;
  const sides = [[0, r.width, r.depth / 2], [2, r.width, r.depth / 2], [1, r.depth, r.width / 2], [3, r.depth, r.width / 2]] as const;
  for (const [side, long, out] of sides) {
    const yaw = side * Math.PI / 2, run = long - 0.2, n = Math.max(1, Math.round(run)), panels = Math.max(1, Math.round(height / 2)), ph = height / panels;
    const at = (along: number, y: number, depth: number) => v(r.centreX + Math.cos(yaw) * along + Math.sin(yaw) * depth, y, r.centreY - Math.sin(yaw) * along + Math.cos(yaw) * depth);
    for (let i = 0; i < n; i++) for (let k = 0; k < rows; k++) {
      const p = at(-run / 2 + (i + 0.5) * run / n, k * hy, out - 0.1);
      g.put('boarding', p.x, p.y, p.z, { yaw, scale: [(roll() < 0.5 ? -1 : 1) * run / n, hy, 1], tint: between(roll, 0.7, 0.95), under: k === 0 ? 0.6 : 0 });
    }
    const half = long / 2 - 0.12;
    for (let k = 0; k < panels; k++) {
      const flip = (k + side) % 2 ? -1 : 1;
      g.span('beam', at(-half * flip, k * ph + 0.12, out - 0.05), at(half * flip, (k + 1) * ph - 0.12, out - 0.05), 1, 1.05, 0.8);
      g.span('beam', at(-half, (k + 1) * ph - 0.07, out - 0.045), at(half, (k + 1) * ph - 0.07, out - 0.045), 1.2, 0.95, 0.8);
    }
  }
  for (const sx of [-1, 1]) for (const sz of [-1, 1]) {
    const x = r.centreX + sx * (r.width / 2 - 0.1), z = r.centreY + sz * (r.depth / 2 - 0.1);
    for (let y = 0; y < height - 0.01; y += 2) { const top = Math.min(height - 0.02, y + 2); g.span('beam', v(x, y, z), v(x, top, z), 1.9, between(roll, 0.8, 0.95)); }
  }
  const nx = Math.max(1, Math.round(r.width)), nz = Math.max(1, Math.round(r.depth));
  for (let i = 0; i < nx; i++) for (let j = 0; j < nz; j++) g.put('deck', r.x0 + (i + 0.5) * r.width / nx, height - 0.045, r.y0 + (j + 0.5) * r.depth / nz, { scale: [r.width / nx, 1, r.depth / nz], tint: between(roll, 0.85, 1.05) });
  // A rail on the sides without a ladder, as high as it was.
  const sideOf = (l: { at: { x: number; y: number } }) => Math.abs(l.at.x - r.centreX) / Math.max(r.width / 2, 0.01) > Math.abs(l.at.y - r.centreY) / Math.max(r.depth / 2, 0.01) ? (l.at.x > r.centreX ? 1 : 3) : (l.at.y > r.centreY ? 0 : 2);
  const open = ladders.map(sideOf);
  for (const [side, long, out] of sides) {
    if (open.includes(side)) continue;
    const yaw = side * Math.PI / 2, half = long / 2 - 0.05, n = Math.max(1, Math.round(long / 1.4));
    const at = (along: number, y: number) => v(r.centreX + Math.cos(yaw) * along + Math.sin(yaw) * (out - 0.05), y, r.centreY - Math.sin(yaw) * along + Math.cos(yaw) * (out - 0.05));
    g.span('beam', at(-half, height + 0.42), at(half, height + 0.42 - between(roll, 0, 0.05)), 0.6, 1);
    g.span('beam', at(-half, height + 0.22), at(half, height + 0.22), 0.5, 0.9);
    for (let i = 0; i <= n; i++) g.span('beam', at(-half + 2 * half * i / n, height), at(-half + 2 * half * i / n, height + 0.44), 0.7, 0.9);
  }
  for (const l of ladders) {
    const yaw = sideOf(l) * Math.PI / 2, top = height + 0.4, n = Math.max(1, Math.round(top)), x = l.at.x + Math.sin(yaw) * 0.12, z = l.at.y + Math.cos(yaw) * 0.12;
    for (let i = 0; i < n; i++) g.put('ladder', x, i * top / n, z, { yaw, scale: [1, top / n, 1], tint: 1.1 });
  }
}

const kept = new Map<string, THREE.Group>();

/** A terrain piece built from the kit (kept, so a redraw costs nothing): one painted mesh, and the sandbags as copies of two shapes. */
export function modelled(kit: Kit, t: Terrain, top: number): THREE.Group {
  const key = JSON.stringify([t.id, t.profile, top, t.parts, t.ladders]);
  let group = kept.get(key);
  if (!group) {
    if (kept.size > 120) kept.clear();
    group = new THREE.Group();
    const roll = spread(t.id), g = new Gather(kit), bags: THREE.Matrix4[][] = [[], []];
    for (const r of t.parts) {
      if (t.ladders.length) towerFrame(g, roll, r, top, t.ladders);
      else if (t.profile === 'wall') { house(g, roll, r, top, { tint: 1.28 }); litter(g, roll, r, 0.14, Math.round((r.width + r.depth) * 1.1), 0.16); }
      else if (t.profile === 'cover') post(g, roll, r, top, bags);
      else broken(g, roll, r, top);
    }
    const mesh = g.mesh();
    if (mesh) {
      // Nothing may stand outside the piece: what rolled a hair over its edge is drawn in at it (a tower's rail and ladder and the wire rise as they did).
      const at = mesh.geometry.getAttribute('position') as THREE.BufferAttribute;
      if (!t.ladders.length) for (let i = 0; i < at.count; i++) {
        at.setXYZ(i, Math.min(t.area.x1, Math.max(t.area.x0, at.getX(i))), t.profile === 'low' ? at.getY(i) : Math.min(top, at.getY(i)), Math.min(t.area.y1, Math.max(t.area.y0, at.getZ(i))));
      }
      group.add(mesh);
    }
    bags.forEach((list, kind) => {
      if (!list.length) return;
      const lumps = new THREE.InstancedMesh(kit.geometry(`bag_${kind}`), kit.material(), list.length), tint = new THREE.Color();
      list.forEach((m, i) => { lumps.setMatrixAt(i, m); lumps.setColorAt(i, tint.setScalar(between(roll, 0.62, 0.95))); });
      group!.add(lumps);
    });
    group.traverse((o) => { o.userData.shared = true; });
    kept.set(key, group);
  }
  return group.clone();
}

let land: { key: string; group: THREE.Group } | null = null;

/** The land and ruins round the table, built once for a table and handed out again on every redraw. */
export function surroundings(kit: Kit | null, width: number, depth: number, mud: (() => THREE.Material) | null): THREE.Group {
  const key = `${width}x${depth}${mud ? ' high' : ''}${kit ? ' kit' : ''}`;
  if (land?.key !== key) {
    land?.group.traverse((o) => { if (o instanceof THREE.Mesh) o.geometry.dispose(); });
    const group = scenery(width, depth, mud ? mud() : null, kit);
    group.traverse((o) => { o.userData.shared = true; });
    land = { key, group };
  }
  return land.group.clone();
}

/** The land and ruins round the table: a mud apron, broken buildings with lit windows in the haze, dead trees and posts. Decoration only, off the table. */
export function scenery(width: number, depth: number, land: THREE.Material | null = null, kit: Kit | null = null): THREE.Group {
  const group = new THREE.Group();
  const roll = spread(`scenery-${width}-${depth}`);
  const apron = new THREE.Mesh<THREE.PlaneGeometry, THREE.Material>(new THREE.PlaneGeometry(width + 420, depth + 420), new THREE.MeshLambertMaterial({ color: 0x4a3a2a }));
  apron.rotation.x = -Math.PI / 2;
  apron.position.set(width / 2, -0.06, depth / 2);
  if (land) {
    // The same mud carried on, one tile every 32 inches.
    apron.material = land;
    const uv = apron.geometry.getAttribute('uv');
    for (let i = 0; i < uv.count; i++) uv.setXY(i, uv.getX(i) * (width + 420) / 32, uv.getY(i) * (depth + 420) / 32);
    apron.userData.ground = true;
  }
  group.add(apron);
  const p = new Pieces(roll, kit), g = kit ? new Gather(kit) : null;
  p.tone = kit ? 0.8 : 0.62;
  if (g) g.tone = 0.86;
  const margin = 3.5;
  const buildings: { x: number; z: number }[] = [];
  const tryBuilding = (x: number, z: number, w: number, d: number, h: number) => {
    if (buildings.some((b) => Math.hypot(b.x - x, b.z - z) < Math.max(w, d) * 0.85 + 1.8)) return;
    buildings.push({ x, z });
    const r: Rect = { x0: x - w / 2, x1: x + w / 2, y0: z - d / 2, y1: z + d / 2, width: w, depth: d, centreX: x, centreY: z };
    if (g) {
      // Close to the table they are built in full; further off the panels are flat pictures of the same walls.
      const away = Math.hypot(Math.max(0, r.x0 - width, -r.x1), Math.max(0, r.y0 - depth, -r.y1));
      house(g, roll, r, h, { scale: Math.min(between(roll, 1.5, 1.9), Math.max(1, h / 1.6)), far: away > 24, gutted: 0.3, tint: between(roll, 0.8, 1.05) });
      return;
    }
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
    if (g) { const kind = Math.floor(roll() * 3); g.put(`tree_${kind}`, x, 0, z, { yaw: roll() * 6.28, scale: h / [5.2, 4, 2.6][kind] }); return; }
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
  const chunk = (w: number, h: number, d: number, x: number, y: number, z: number): void => {
    if (g) g.put(`stone_${Math.floor(roll() * 3)}`, x, 0, z, { yaw: roll() * 6.28, scale: [w * 1.2, h * 1.5, d * 1.2] }); else p.lump('rubble', w, h, d, x, y, z);
  };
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
    for (let i = 0; i < 9; i++) { const q = at(-w / 2 + 0.5 + i * (w - 1) / 8, h + 0.5, between(roll, -d / 4, d / 4)); if (g) g.put(`bag_${i % 2}`, q.x, q.y - 0.02, q.z, { yaw: yaw + (i % 3) * 0.2, scale: 1.9, tint: between(roll, 0.7, 0.9) }); else p.lump('bag', 1.1, 0.45, 0.7, q.x, q.y, q.z, yaw); }
    for (let i = 0; i < 6; i++) { const q = at(between(roll, -w, w), 0.2, d / 2 + between(roll, 0.5, 2)); chunk(between(roll, 0.4, 1), between(roll, 0.25, 0.5), between(roll, 0.4, 0.9), q.x, q.y, q.z); }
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
    for (let i = 0; i < 8; i++) { const q = at(between(roll, -5, 5), 0.2, between(roll, -wd / 2, wd / 2)); chunk(between(roll, 0.6, 1.5), between(roll, 0.4, 0.9), between(roll, 0.6, 1.3), q.x, q.y, q.z); }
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
    for (let i = 0; i < 5; i++) { const q = at(between(roll, -4, 4), 0.2, between(roll, -2.6, 2.6)); chunk(between(roll, 0.5, 1.2), between(roll, 0.3, 0.7), between(roll, 0.5, 1.1), q.x, q.y, q.z); }
  };
  const turn = (): number => roll() * Math.PI * 2;
  for (const [make, radius] of [
    [(x: number, z: number) => bunker(x, z, turn()), 6], [(x: number, z: number) => bunker(x, z, turn()), 6],
    [(x: number, z: number) => waterTower(x, z), 5], [(x: number, z: number) => waterTower(x, z), 5],
    [(x: number, z: number) => bridge(x, z, turn()), 10], [(x: number, z: number) => bridge(x, z, turn()), 10],
    [(x: number, z: number) => fieldGun(x, z, turn()), 4], [(x: number, z: number) => fieldGun(x, z, turn()), 4], [(x: number, z: number) => fieldGun(x, z, turn()), 4],
    [(x: number, z: number) => tankHulk(x, z, turn()), 7], [(x: number, z: number) => tankHulk(x, z, turn()), 7],
  ] as const) { const at = spot(radius); if (at) make(at.x, at.z); }
  for (const mesh of p.meshes()) group.add(mesh);
  const built = g?.mesh();
  if (built) group.add(built);
  return group;
}
