import * as THREE from 'three';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import type { Rect } from './types';
import type { Kit } from './kit';
import { between } from './spread';

// What the terrain is dressed with (2026-12-19, Jason: "tall buildings, ladders etc ... make it look good"). Decoration only, like the
// Godot client's TerrainDress: the rules still use each piece's footprint and height, and every dressing part stays inside the
// footprint and under the piece's height (a tower's deck and rail are the one exception, as before). The parts depend only on the
// piece (its id, rectangles, profile and height), so every player and every redraw gets the same ones.
// Since 2026-12-23 the pieces are modelled (sets.ts, from the kit); the boxes here are what is drawn if the kit does not load.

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
