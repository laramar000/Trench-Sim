import * as THREE from 'three';
import type { Terrain } from './types';
import type { Site } from './site';
import { pick } from './spread';

// The sets a terrain piece can be built as (docs/rendering.md, Terrain kit). Each class of piece has its own list; a set
// is put together from kit shapes to fit any footprint. Looks only: a set may never tell the player something the rules do
// not say, so a wall stands closed and full height, a cover piece has a parapet or things of its own height and a floor a
// model stands on, low open ground is flat, and rough ground is heaped, holed or wired so that it cannot be missed.

export interface TerrainSet {
  name: string;
  /** How likely, for this piece (0: never). `small` is the least width of its parts, `long` the greatest length. */
  fits: (t: Terrain, small: number, long: number) => number;
  build: (s: Site) => void;
}

const V = (x: number, y: number, z: number) => new THREE.Vector3(x, y, z);
const PANEL = 1.5, STOREY = 2, CROWN = 1, THICK = 0.16;
const named = (t: Terrain, words: RegExp, yes: number, no: number) => words.test(t.id) ? yes : no;

// ---- walls ----

interface Shell { panels: (roll: () => number, narrow: boolean, first: boolean) => string; crowns: string[]; narrowCrowns: string[]; pier: string | null; foot: boolean; door?: string; band?: boolean; tint?: number | THREE.Color; out?: number }

/** Panels of wall on every open side with a broken crown on top, and what fell inside. */
function shell(s: Site, how: Shell, inside: (s: Site, inner: number) => void): void {
  const height = s.height, floors = Math.max(0, Math.round((height - CROWN) / STOREY)), up = height / (floors * STOREY + CROWN);
  const set = Math.min(how.out ?? 0.14, s.small / 6), thick = Math.min(1, s.small / 3 / THICK), tint = new THREE.Color(1, 1, 1).multiplyScalar(s.shade(0.92, 1.05));
  if (how.tint !== undefined) tint.multiply(how.tint instanceof THREE.Color ? how.tint : new THREE.Color(how.tint, how.tint, how.tint));
  const longest = s.edges.reduce((a, b) => b.len > a.len ? b : a, s.edges[0]);
  for (const e of s.edges) {
    const run = e.run(set), len = run.to - run.from, n = Math.max(1, Math.round(len / PANEL)), each = len / n, narrow = each < PANEL * 0.62;
    if (len < 0.05) continue;
    const doorAt = how.door && e === longest && !narrow && s.r === s.parts[0] ? Math.floor(s.roll() * n) : -1;
    for (let i = 0; i < n; i++) {
      const [x, z] = e.at(run.from + (i + 0.5) * each, set), scale = (flip: boolean): [number, number, number] => [(flip ? -1 : 1) * each / PANEL, up, thick];
      for (let k = 0; k < floors; k++) {
        const door = k === 0 && i === doorAt, kind = door ? how.door! : how.panels(s.roll, narrow, k === 0);
        s.put(kind, x, k * STOREY * up, z, { yaw: e.yaw, scale: scale(!door && s.chance(0.5)), tint, under: k === 0 ? 0.7 : 0 });
      }
      s.put(pick(s.roll, narrow ? how.narrowCrowns : how.crowns), x, floors * STOREY * up, z, { yaw: e.yaw, scale: scale(s.chance(0.5)), tint });
    }
    if (how.foot || how.band) {
      const m = Math.max(1, Math.round(len));
      for (let i = 0; i < m; i++) {
        const [x, z] = e.at(run.from + (i + 0.5) * len / m, set);
        if (how.foot) s.put('footing', x, 0, z, { yaw: e.yaw, scale: [len / m, 1, set / 0.14], tint });
        if (how.band) for (let k = 1; k <= floors; k++) s.put('band', x, k * STOREY * up, z, { yaw: e.yaw, scale: [len / m, 1, Math.min(1, set / 0.05)], tint });
      }
    }
    if (how.pier && e.start < 0) {
      // One at the start corner of every side is one at every outer corner.
      const q = Math.min(1, s.small / 0.36 / 2, set / 0.14 * 0.99), [x, z] = e.at(-e.len / 2 + 0.176 * q, 0.176 * q);
      for (let k = 0; k < floors; k++) s.put(how.pier, x, k * STOREY * up, z, { scale: [q, up, q], yaw: Math.floor(s.roll() * 4) * Math.PI / 2, tint, under: k === 0 ? 0.7 : 0 });
      s.put('pier_broken', x, floors * STOREY * up, z, { scale: [q, up * s.between(0.4, 0.98), q], yaw: Math.floor(s.roll() * 4) * Math.PI / 2, tint });
    }
  }
  const inner = set + THICK * thick;
  if (s.small - 2 * inner > 0.05) inside(s, inner);
  s.litter(Math.round((s.r.width + s.r.depth) * 0.7), 0.3, 0.16, 0.02);
}

/** What fell inside a gutted building: rubble, the ends of its joists, and by chance a chimney, a tree, part of the roof. */
function gutted(s: Site, inner: number): void {
  const w = s.r.width - 2 * inner, d = s.r.depth - 2 * inner, cells = Math.max(1, Math.round(Math.max(w, d) / 1.4));
  for (let i = 0; i < cells; i++) {
    const off = (i + 0.5) / cells - 0.5;
    s.put('heap', s.r.centreX + (s.lies ? off * w : 0), 0, s.r.centreY + (s.lies ? 0 : off * d), { scale: [s.lies ? w / cells : w, s.between(0.7, 1.25) * Math.min(1, s.height / 3), s.lies ? d : d / cells], tint: 0.9 });
  }
  const span = Math.min(w, d), long = Math.max(w, d), y = STOREY * s.height / 3 - 0.1, n = Math.max(2, Math.round(long / 0.6));
  for (let i = 0; i < n; i++) {
    if (s.chance(0.35)) continue;
    const off = ((i + 0.5) / n - 0.5) * long, torn = s.chance(0.6), l = torn ? span * s.between(0.3, 0.65) : span, way = s.chance(0.5) ? 1 : -1, across = way * (span - l) / 2, drop = torn ? s.between(0, 0.14) : 0;
    s.put(torn ? 'beam_torn' : 'beam', s.r.centreX + (s.lies ? off : across), y - drop * l * 0.5, s.r.centreY + (s.lies ? across : off), { yaw: (s.lies ? Math.PI / 2 : 0) + (way * (s.lies ? -1 : 1) > 0 ? Math.PI : 0), roll: -drop, scale: [l, 1, 1], tint: 0.9 });
  }
  if (span < 1.1) return;
  const at = (k: number): [number, number] => [s.r.centreX + (s.lies ? k * long / 2 : 0), s.r.centreY + (s.lies ? 0 : k * long / 2)];
  const what = s.roll(), end = s.chance(0.5) ? 0.75 : -0.75;
  if (what < 0.3) s.thing('chimney', ...at(end), { yaw: s.lies ? 0 : Math.PI / 2, size: 1.3, keep: inner });
  else if (what < 0.55) s.thing('roof_fallen', ...at(end), { yaw: Math.floor(s.roll() * 4) * Math.PI / 2, size: Math.min(1.5, span), y: 0.55, keep: inner, pitch: -0.2 });
  else if (what < 0.72) s.thing('tree_2', ...at(end * 0.6), { size: 0.75, y: 0.4, keep: inner });
  else { const b = Math.min(1.2, long / 3); s.put('deck', at(end)[0], y + 0.06, at(end)[1], { scale: s.lies ? [b, 1, span] : [span, 1, b], tint: 0.75 }); }
}

const BRICKS = [new THREE.Color(1, 1, 1), new THREE.Color(1.06, 0.96, 0.88), new THREE.Color(0.86, 0.9, 0.95), new THREE.Color(1.12, 1.06, 0.92)];

/** A nave laid open: broken pews toward an altar, and whoever still watches over it. */
function nave(s: Site, inner: number): void {
  const w = s.r.width - 2 * inner, d = s.r.depth - 2 * inner, span = Math.min(w, d), long = Math.max(w, d);
  if (span < 1.1) { gutted(s, inner); return; }
  s.floor('top_mosaic', 0.04, inner);
  const end = s.chance(0.5) ? 1 : -1, at = (k: number, o = 0): [number, number] => [s.r.centreX + (s.lies ? k : o), s.r.centreY + (s.lies ? o : k)], face = (s.lies ? Math.PI / 2 : 0) + (end > 0 ? Math.PI : 0);
  s.thing('altar', ...at(end * (long / 2 - 0.35)), { yaw: face, size: Math.min(1.4, span / 1.2), y: 0.04, keep: inner });
  s.thing(s.chance(0.6) ? 'saint' : 'angel', ...at(end * (long / 2 - 0.12)), { yaw: face, size: 1.35, y: 0.45, keep: inner });
  s.thing('candles', ...at(end * (long / 2 - 0.4), span * 0.3), { size: 1.2, y: 0.04, keep: inner });
  for (let k = long / 2 - 1.3, i = 0; k > -long / 2 + 0.3; k -= 0.55, i++) for (const side of span > 1.9 ? [-1, 1] : [0]) {
    if (s.chance(0.3)) { s.put('bricks_1', ...spread3(at(end * k, side * span / 4), 0.04), { yaw: s.roll() * 6 }); continue; }
    s.thing('pew', ...at(end * k, side * span / 4), { yaw: face + s.between(-0.2, 0.2), y: 0.04, keep: inner, roll: s.chance(0.2) ? 0.3 : 0 });
  }
}
const spread3 = ([x, z]: [number, number], y: number): [number, number, number] => [x, y, z];

const earthen = (s: Site, inner: number) => {
  s.floor('top_churned', 0.06, inner);
  if (s.small > 1.6) { s.somewhere('tarpaulin', { size: 1.2, keep: inner }); s.somewhere('crate', { keep: inner }); s.somewhere('brazier', { size: 1.2, keep: inner }); s.somewhere('logpile', { keep: inner }); }
};

/** A bank of earth held up by its facing, turf or bags along the top. Solid: nothing can stand in it. */
function rampart(s: Site, face: string, crest: 'bags' | 'stakes' | 'stones', tint = 1): void {
  const lip = crest === 'stakes' ? 0.55 : crest === 'bags' ? 0.4 : 0.32, body = s.height - lip, rows = Math.max(1, Math.round(body)), lean = Math.min(0.05, s.small / 12);
  for (const e of s.edges) {
    for (let k = 0; k < rows; k++) s.row(e, [face], k * body / rows, body / rows, 0.02 + k * lean, { tint, under: k ? 0 : 0.7, set: 0.02 + k * lean });
    s.row(e, ['footing'], 0, 0.8, 0.12, { deep: 0.7, set: 0.02 });
    const n = Math.max(1, Math.round(e.len / 1.6));
    for (let i = 0; i <= n; i++) {                                            // posts that hold the facing
      const [x, z] = e.at((i / n - 0.5) * (e.len - 0.16), 0.055);
      s.g.span('beam', V(x, 0, z), V(x, body + 0.08, z), 1, s.shade(0.75, 0.95));
    }
  }
  const top = lean * (rows - 1) + 0.03;
  s.floor(s.chance(0.5) ? 'top_turf' : 'top_earth', body, top);
  if (crest === 'bags') for (const e of s.edges) s.bagRow(e, body - 0.02, s.small < 0.8 ? 1 : 2, s.small < 0.8 ? 0.3 : 0.2, Math.min(0.3, s.small / 2.4), top + Math.min(0.15, s.small / 5));
  else if (crest === 'stones') for (const e of s.edges) s.row(e, ['edge_rocks_0', 'edge_rocks_1'], body - 0.02, lip * 0.95, top + 0.16, { deep: Math.min(1, s.small / 0.8) });
  else for (const e of s.edges) for (let a = -e.len / 2 + 0.2; a < e.len / 2 - 0.1; a += s.between(0.26, 0.4)) { const [x, z] = e.at(a, 0.16), [u, w] = e.at(a + s.between(-0.05, 0.05), 0.06); s.g.span('beam_torn', V(x, body - 0.05, z), V(u, body + lip * s.between(0.7, 0.98), w), 0.8, s.shade(0.8, 1.05)); }
  if (s.small > 1.3 && s.height > 2) { s.somewhere('stump', { y: body, size: 0.6, keep: 0.4 }); s.somewhere('skull', { y: body, keep: 0.4 }); }
}

/** Poured concrete: slits on every side, a roof slab with a broken rim. */
function blockhouse(s: Site, tint = 1): void {
  const lip = 0.3, body = s.height - lip, set = 0.12;
  for (const e of s.edges) {
    const run = e.butt(set), len = run.to - run.from, n = Math.max(1, Math.round(len / PANEL));
    for (let i = 0; i < n; i++) {
      const [x, z] = e.at(run.from + (i + 0.5) * len / n, set);
      s.put(s.chance(0.55) && len / n > 1 ? 'concrete_slit' : 'concrete_blank', x, 0, z, { yaw: e.yaw, scale: [len / n / PANEL * (s.chance(0.5) ? -1 : 1), body / STOREY, 1], tint: tint * s.shade(0.92, 1.04), under: 0.7 });
    }
    s.row(e, ['footing'], 0, 1.2, set, { deep: 0.8 });
    s.row(e, ['edge_concrete'], body - 0.02, lip, 0.15, { tint });
  }
  s.floor('top_slab', body, 0.06, 0.9 * tint);
  if (s.small > 1.6) { s.somewhere('pile', { y: body - 0.12, size: 0.6, keep: 0.35 }); s.somewhere('crate', { y: body, size: 0.6, keep: 0.35 }); s.somewhere('brazier', { y: body, size: 0.7, keep: 0.35 }); }
}

const brick = (roll: () => number, narrow: boolean) => { const q = roll(); return `storey_${narrow ? 'blank' : q < 0.42 ? 'window' : q < 0.66 ? 'boarded' : q < 0.8 ? 'hole' : 'blank'}`; };
const CROWNS = ['crown_window', 'crown_window', 'crown_slope', 'crown_peak', 'crown_notch', 'crown_low'], NARROW = ['crown_slope', 'crown_peak', 'crown_notch', 'crown_low'];
const built = /wall|house|corner|ruin|shell/, banked = /rampart|works|redoubt|bank/;

export const WALLS: TerrainSet[] = [
  { name: 'brick', fits: (t) => named(t, built, 3, named(t, banked, 0.2, 2)), build: (s) => shell(s, { panels: brick, crowns: CROWNS, narrowCrowns: NARROW, pier: 'pier', foot: true, band: true, door: 'storey_door', tint: pick(s.roll, BRICKS) }, gutted) },
  { name: 'chapel', fits: (t) => named(t, banked, 0.15, 1.3), build: (s) => {
    shell(s, { panels: (r, narrow) => { const q = r(); return narrow ? 'ashlar_blank' : q < 0.55 ? 'ashlar_window' : q < 0.75 ? 'ashlar_niche' : 'ashlar_blank'; }, crowns: ['ashlar_crown_0', 'ashlar_crown_1', 'ashlar_crown_2', 'ashlar_gable'], narrowCrowns: ['ashlar_crown_0', 'ashlar_crown_1'], pier: null, foot: false, out: 0.2 }, nave);
    if (s.small > 0.9) for (const e of s.edges) {
      const n = Math.max(1, Math.round(e.len / 1.5)), run = e.run(0.2);
      for (let i = 0; i <= n; i++) { const [x, z] = e.at(run.from + (run.to - run.from) * i / n, 0.2); s.put('buttress', x, 0, z, { yaw: e.yaw, scale: [0.8, s.height / 3, 0.58], tint: s.shade(), under: 0.7 }); }
    }
  } },
  { name: 'timbered', fits: (t) => named(t, banked, 0.15, 1.3), build: (s) => shell(s, { panels: (r, narrow) => !narrow && r() < 0.5 ? 'frame_window' : 'frame_blank', crowns: ['frame_crown_0', 'frame_crown_1'], narrowCrowns: ['frame_crown_0', 'frame_crown_1'], pier: null, foot: true, out: 0.1 }, gutted) },
  { name: 'concrete', fits: (_t, small) => small >= 2 ? 0.7 : 1.1, build: (s) => shell(s, { panels: (r, narrow) => !narrow && r() < 0.45 ? 'concrete_slit' : 'concrete_blank', crowns: ['concrete_crown_0', 'concrete_crown_1'], narrowCrowns: ['concrete_crown_0', 'concrete_crown_1'], pier: null, foot: true }, gutted) },
  { name: 'ossuary', fits: (t) => named(t, banked, 0.5, 0.8), build: (s) => shell(s, { panels: () => 'bones_blank', crowns: ['bones_crown_0', 'bones_crown_1'], narrowCrowns: ['bones_crown_0', 'bones_crown_1'], pier: 'pier', foot: true, out: 0.16 }, (q, inner) => { gutted(q, inner); if (q.small > 1.4) { q.somewhere('bone_heap', { y: 0.5, size: 1.3, keep: inner }); q.somewhere('candles', { y: 0.7, keep: inner }); } }) },
  { name: 'tin', fits: (t, small) => named(t, /house|corner/, 0.4, small < 2 ? 1 : 0.6), build: (s) => shell(s, { panels: () => 'tin_blank', crowns: ['tin_crown_0', 'tin_crown_1'], narrowCrowns: ['tin_crown_0', 'tin_crown_1'], pier: null, foot: false, out: 0.08 }, earthen) },
  { name: 'palisade', fits: (t, small) => named(t, /house|corner/, 0.3, small < 2 ? 1.2 : 0.7), build: (s) => shell(s, { panels: () => 'stakes_blank', crowns: ['stakes_crown_0', 'stakes_crown_1'], narrowCrowns: ['stakes_crown_0', 'stakes_crown_1'], pier: null, foot: false, out: 0.12 }, earthen) },
  { name: 'earthwork', fits: (t, small) => named(t, banked, 3, named(t, built, 0.4, small <= 2 ? 1 : 0.4)), build: (s) => rampart(s, 'face_earth', 'bags', 1.05) },
  { name: 'wattle bank', fits: (t, small) => named(t, banked, 3, named(t, built, 0.3, small <= 2 ? 0.9 : 0.4)), build: (s) => rampart(s, 'face_wattle', 'stakes') },
  { name: 'stone bank', fits: (t, small) => named(t, banked, 2.5, named(t, built, 0.3, small <= 2 ? 0.8 : 0.4)), build: (s) => rampart(s, 'face_ashlar', 'stones') },
  { name: 'blockhouse', fits: (t, small) => small >= 1.5 ? named(t, /house|corner/, 0.4, 1) : 0, build: (s) => blockhouse(s) },
];

// ---- cover ----

/** What a crew leaves about, clear of each other. */
function stores(s: Site, keep: number, count: number, from: readonly string[] = ['crate', 'barrel', 'shells', 'crate', 'barrel', 'logpile', 'coffin', 'brazier']): void {
  for (let i = 0; i < count; i++) s.somewhere(pick(s.roll, from), { keep, size: s.between(0.85, 1.05), under: 0.2, yaw: Math.floor(s.roll() * 4) * Math.PI / 2 + s.between(-0.25, 0.25) });
}

function boards(s: Site, y: number, inset: number, odds = 0.88): void {
  const w = s.r.width - 2 * inset, d = s.r.depth - 2 * inset, long = Math.max(w, d), across = Math.min(w, d);
  if (long < 0.7 || across < 0.45) return;
  const lanes = Math.max(1, Math.floor(across / 1.2)), each = Math.max(1, Math.round(long / 1.22)), step = long / each, wide = Math.min(1, across / lanes / 0.52);
  for (let k = 0; k < lanes; k++) for (let i = 0; i < each; i++) {
    if (!s.chance(odds)) continue;
    const a = (i + 0.5) * step - long / 2, b = ((k + 0.5) / lanes - 0.5) * across;
    s.put('duckboard', s.r.centreX + (s.lies ? a : b), y, s.r.centreY + (s.lies ? b : a), { yaw: (s.lies ? 0 : Math.PI / 2) + s.between(-0.04, 0.04), scale: [Math.min(1.05, step / 1.24), 1, wide], tint: s.shade(0.85, 1.1) });
  }
}

/** Ground inside a parapet: a floor, and the earth banked up against the inside of it, so it reads as a place and not a box. */
function floorIn(s: Site, floor: string, deep: number, banks = true): number {
  s.floor(floor, 0.035, Math.min(0.06, deep / 2));
  const inner = s.small - 2 * deep;
  if (banks && inner > 1) for (const e of s.edges) s.row(e, ['bank'], 0.02, s.height * s.between(0.35, 0.55), deep * 0.8, { back: true, deep: Math.min(0.5, inner / 4), set: deep * 0.8 });
  return deep + (banks && inner > 1 ? Math.min(0.32, inner / 6) : 0.04);
}

/** Too small to stand in: the parapet is filled. */
function filled(s: Site, deep: number, with_ = 'heap'): boolean {
  const w = s.r.width - 2 * deep, d = s.r.depth - 2 * deep;
  if (Math.min(w, d) >= 0.75) return false;
  if (w > 0.05 && d > 0.05) s.put(with_, s.r.centreX, 0, s.r.centreY, { scale: [w + deep * 0.6, s.height * 0.92, d + deep * 0.6], tint: 0.95 });
  return true;
}

/** A parapet of one kind of edge shape round a floor, with things inside. */
function parapet(edges: string[], floor: string, deep: number, inside: (s: Site, keep: number) => void, how: { banks?: boolean; skip?: number; fill?: string } = {}): (s: Site) => void {
  return (s) => {
    const half = Math.min(deep / 2, s.small / 4);
    for (const e of s.edges) s.row(e, edges, 0, s.height, half, { deep: half * 2 / deep, skip: 0, under: 0.35 });
    if (filled(s, half * 2, how.fill)) return;
    inside(s, floorIn(s, floor, half * 2, how.banks ?? true));
    s.litter(Math.round(s.r.width * s.r.depth * 0.3), 0.2, 0.1, half * 2 + 0.05, 0.03);
  };
}

/** Open ground of its own kind with things standing on it as high as the piece, and stones round the border. */
function yard(floor: string, kerb: string[], inside: (s: Site) => void): (s: Site) => void {
  return (s) => {
    s.floor(floor, 0.035, 0.03);
    for (const e of s.edges) s.row(e, kerb, 0, 0.2, 0.09, { deep: 0.5, skip: 0.12 });
    inside(s);
  };
}

function graves(s: Site): void {
  const across = s.lies ? s.r.depth : s.r.width, long = s.lies ? s.r.width : s.r.depth, rows = Math.max(1, Math.floor((across - 0.1) / 1.15)), n = Math.max(1, Math.floor((long - 0.1) / 0.62));
  const deepest = across / rows, each = long / n;
  for (let j = 0; j < rows; j++) for (let i = 0; i < n; i++) {
    const a = (i + 0.5 - n / 2) * each, b = (j + 0.5 - rows / 2) * deepest, at = (o: number): [number, number] => s.lies ? [s.r.centreX + a, s.r.centreY + b + o] : [s.r.centreX + b + o, s.r.centreY + a], yaw = s.lies ? 0 : Math.PI / 2;
    const q = s.roll();
    if (q < 0.12 && deepest > 1) { s.thing('tomb', ...at(0), { yaw: yaw + (s.chance(0.5) ? Math.PI : 0), size: 0.95 }); continue; }
    if (q < 0.2 && deepest > 0.95) { s.thing(s.chance(0.5) ? 'coffin' : 'shroud', ...at(0.05), { yaw: yaw + s.between(-0.3, 0.3), y: 0.04 }); continue; }
    if (deepest > 0.95) s.thing('mound', ...at(0.08), { yaw, tint: s.shade(0.9, 1.1), least: 0.4 });
    s.thing(q > 0.93 ? 'angel' : pick(s.roll, ['grave_0', 'grave_1', 'grave_cross', 'grave_wood', 'grave_0', 'grave_cross']), ...at(-Math.min(0.42, deepest / 2 - 0.14)), { yaw: yaw + s.between(-0.12, 0.12), size: s.between(1.1, 1.3), roll: s.between(-0.12, 0.12), pitch: s.between(-0.08, 0.05), least: 0.4 });
  }
}

/** Fits as many of these big things as the ground takes, along its length. */
function along(s: Site, names: readonly string[], step: number, p: { y?: number; size?: number; skew?: number } = {}): void {
  const long = s.long, n = Math.max(1, Math.round(long / step)), lanes = Math.max(1, Math.floor(s.small / (step * 0.8)));
  for (let j = 0; j < lanes; j++) for (let i = 0; i < n; i++) {
    const a = ((i + 0.5) / n - 0.5) * long, b = ((j + 0.5) / lanes - 0.5) * s.small;
    s.thing(pick(s.roll, names), s.r.centreX + (s.lies ? a : b), s.r.centreY + (s.lies ? b : a), { yaw: (s.lies ? 0 : Math.PI / 2) + (s.chance(0.5) ? Math.PI : 0) + s.between(-1, 1) * (p.skew ?? 0.15), size: p.size, y: p.y, least: 0.2 });
  }
}

const works = /works|bunker|redoubt|sandbag|emplace|post/, grave = /grave|church|tomb/, wrecked = /wreck|hulk/, ruined = /ruin|house|village|foundation/;
const roomy = (small: number, most: number) => small >= most ? 1 : 0;

export const COVERS: TerrainSet[] = [
  { name: 'sandbags', fits: (t) => named(t, /sandbag/, 6, named(t, works, 2.5, named(t, grave, 0.1, named(t, ruined, 0.3, 1.8)))), build: (s) => {
    const deep = Math.min(0.31, s.small / 3), courses = Math.max(1, Math.round(s.height / 0.2));
    for (const e of s.edges) s.bagRow(e, 0, courses, s.height / courses, deep, deep / 2 + 0.01);
    if (filled(s, deep)) return;
    const keep = floorIn(s, 'top_churned', deep, false);
    boards(s, 0.05, deep + 0.05);
    stores(s, keep, Math.min(5, Math.round(s.r.width * s.r.depth / 3)));
  } },
  { name: 'gabions', fits: (t) => named(t, works, 2.5, named(t, grave, 0.1, 1)), build: parapet(['edge_gabions'], 'top_churned', 0.36, (s, keep) => { if (s.small > 2.2) s.somewhere(pick(s.roll, ['mortar', 'machinegun', 'fieldgun']), { keep, size: 1 }); stores(s, keep, Math.round(s.r.width * s.r.depth / 4)); }) },
  { name: 'log breastwork', fits: (t) => named(t, works, 1.5, 1), build: parapet(['edge_logs'], 'top_turf', 0.34, (s, keep) => { stores(s, keep, Math.round(s.r.width * s.r.depth / 4), ['logpile', 'stump', 'crate', 'brazier', 'tent']); }) },
  { name: 'boarded breastwork', fits: (t) => named(t, works, 1.5, named(t, ruined, 0.3, 0.9)), build: parapet(['edge_boards'], 'deck', 0.14, (s, keep) => stores(s, keep, Math.round(s.r.width * s.r.depth / 3.5), ['crate', 'barrel', 'bedstead', 'shells'])) },
  { name: 'dry stone fold', fits: (t) => named(t, works, 0.4, 1.2), build: parapet(['edge_rocks_0', 'edge_rocks_1'], 'top_turf', 0.32, (s, keep) => { if (s.small > 2) s.somewhere(pick(s.roll, ['well', 'cart', 'shrine', 'tent']), { keep, size: 1 }); stores(s, keep, Math.round(s.r.width * s.r.depth / 5), ['bones', 'stump', 'logpile', 'barrel']); }, { fill: 'pile' }) },
  { name: 'cellar walls', fits: (t) => named(t, ruined, 3, named(t, works, 0.3, 1.2)), build: parapet(['edge_brick_0', 'edge_brick_1'], 'top_flags', 0.24, (s, keep) => {
    if (s.small > 1.6) s.somewhere('roof_fallen', { keep, size: 1.3, yaw: Math.floor(s.roll() * 4) * Math.PI / 2, least: 0.4 });
    s.somewhere('bedstead', { keep, yaw: Math.floor(s.roll() * 4) * Math.PI / 2 });
    s.somewhere('pile', { keep, size: 0.9, least: 0.3 });
    stores(s, keep, Math.round(s.r.width * s.r.depth / 6), ['crate', 'barrel', 'steps']);
  }, { banks: false, fill: 'pile' }) },
  { name: 'chapel footings', fits: (t) => named(t, ruined, 2, named(t, grave, 2, named(t, works, 0.2, 1.1))), build: parapet(['edge_ashlar_0', 'edge_ashlar_1'], 'top_mosaic', 0.28, (s, keep) => {
    const end = s.chance(0.5) ? 1 : -1, face = (s.lies ? Math.PI / 2 : 0) + (end > 0 ? Math.PI : 0), at = (k: number, o = 0): [number, number] => [s.r.centreX + (s.lies ? k : o), s.r.centreY + (s.lies ? o : k)];
    if (s.small > 1.5) { s.thing('altar', ...at(end * s.long / 2), { yaw: face, keep, y: 0.03 }); s.thing('candles', ...at(end * s.long / 2, s.small * 0.3), { keep, y: 0.03 }); }
    for (let k = s.long / 2 - keep - 0.95; k > -s.long / 2 + keep + 0.2; k -= 0.6) if (s.chance(0.6)) s.thing('pew', ...at(end * k, s.small > 2.6 ? s.small * (s.chance(0.5) ? 0.2 : -0.2) : 0), { yaw: face + s.between(-0.25, 0.25), keep, y: 0.03 });
    s.somewhere(pick(s.roll, ['saint_fallen', 'angel', 'bell', 'slab_fallen']), { keep, size: 1 });
  }, { banks: false, fill: 'pile' }) },
  { name: 'concrete emplacement', fits: (t) => named(t, /works|bunker/, 3, named(t, ruined, 0.3, 0.8)), build: parapet(['edge_concrete'], 'top_slab', 0.3, (s, keep) => { if (s.small > 2) s.thing(pick(s.roll, ['machinegun', 'mortar', 'fieldgun', 'searchlight']), s.r.centreX, s.r.centreY, { keep, size: s.small > 2.6 ? 1.4 : 1.1 }); stores(s, keep, Math.round(s.r.width * s.r.depth / 4), ['shells', 'crate', 'shells', 'barrel']); }, { banks: false }) },
  { name: 'barricade', fits: (t, small) => named(t, grave, 0.1, small < 2.2 ? 1.2 : 0.7), build: parapet(['edge_rails', 'edge_tin'], 'top_earth', 0.16, (s, keep) => stores(s, keep, Math.round(s.r.width * s.r.depth / 3), ['barrel', 'crate', 'wheel', 'hedgehog', 'bedstead'])) },
  { name: 'graveyard', fits: (t) => named(t, grave, 9, named(t, works, 0, 1)), build: yard('top_turf', ['edge_rocks_0', 'edge_rocks_1'], graves) },
  { name: 'stores dump', fits: (t) => named(t, works, 0.6, named(t, grave, 0, 1)), build: yard('top_churned', ['edge_boards'], (s) => { along(s, ['tarpaulin', 'cart', 'tarpaulin', 'logpile', 'tent'], 1.4, { skew: 0.4 }); stores(s, 0.15, Math.round(s.r.width * s.r.depth * 0.7), ['crate', 'barrel', 'crate', 'shells', 'coffin']); }) },
  { name: 'sunk landship', fits: (t, small, long) => named(t, wrecked, 5, 0.7) * roomy(small, 1.4) * (long < 6 ? 1 : 0.3), build: yard('top_churned', ['edge_rocks_1'], (s) => { along(s, ['landship'], 2.6, { y: -0.32, skew: 0.2 }); s.somewhere('wheel', { roll: 1.2 }); s.litter(4, 0.3, 0.2, 0.1); }) },
  { name: 'wrecked guns', fits: (t, small) => named(t, wrecked, 4, 0.8) * roomy(small, 1), build: yard('top_churned', ['edge_rocks_0', 'edge_boards'], (s) => { along(s, ['fieldgun', 'cart', 'fieldgun'], 2, { skew: 0.35 }); stores(s, 0.12, 1 + Math.round(s.r.width * s.r.depth / 3), ['shells', 'wheel', 'crate', 'bones']); }) },
  { name: 'fallen saints', fits: (t) => named(t, grave, 1.5, named(t, ruined, 1, named(t, works, 0, 0.7))), build: yard('top_mosaic', ['edge_ashlar_0'], (s) => { along(s, ['saint_fallen', 'slab_fallen', 'altar', 'saint_fallen'], 1.3, { skew: 0.6 }); for (let i = 0; i < Math.round(s.r.width * s.r.depth * 0.6); i++) s.somewhere(pick(s.roll, ['pile', 'angel', 'candles', 'bell', 'slab_fallen']), { size: 0.75, least: 0.3 }); }) },
  { name: 'charnel ground', fits: (t) => named(t, grave, 1.5, named(t, works, 0, 0.6)), build: yard('top_earth', ['edge_rocks_1'], (s) => { along(s, ['bone_heap', 'bone_heap', 'cross_wayside'], 1.1, { size: 1.5, skew: 1 }); for (let i = 0; i < Math.round(s.r.width * s.r.depth * 0.7); i++) s.somewhere(pick(s.roll, ['shroud', 'bones', 'gibbet', 'skull', 'candles', 'grave_wood']), { size: 1.1, least: 0.4 }); }) },
];

// ---- low, open ground: flat enough to walk over ----

function flat(floor: string, kerb: string[] | null, bits: readonly string[], y = 0.04): (s: Site) => void {
  return (s) => {
    s.floor(floor, y, kerb ? 0.1 : 0.03);
    if (kerb) for (const e of s.edges) s.row(e, kerb, 0, 0.16, 0.08, { deep: 0.45, skip: 0.08 });
    for (let i = 0; i < Math.round(s.r.width * s.r.depth / 4); i++) s.somewhere(pick(s.roll, bits), { size: 0.8, y: 0.03, least: 0.3, keep: 0.2 });
  };
}

export const LOWS: TerrainSet[] = [
  { name: 'flagstones', fits: () => 1, build: flat('top_flags', ['edge_ashlar_0'], ['bricks_0', 'bricks_1', 'skull']) },
  { name: 'chapel floor', fits: () => 1, build: flat('top_mosaic', ['edge_ashlar_1'], ['bricks_1', 'candles', 'skull', 'bricks_0']) },
  { name: 'cobbled yard', fits: () => 1, build: flat('top_cobbles', ['edge_rocks_0'], ['bricks_0', 'wheel', 'bones']) },
  { name: 'boardwalk', fits: () => 1, build: (s) => { s.floor('top_earth', 0.02, 0.03); boards(s, 0.045, 0.08, 1); for (const e of s.edges) s.row(e, ['edge_logs'], 0, 0.14, 0.07, { deep: 0.35 }); } },
  { name: 'trampled turf', fits: () => 1, build: flat('top_turf', ['edge_rocks_1'], ['bones', 'skull', 'bricks_1', 'candles']) },
  { name: 'steel plates', fits: () => 0.8, build: flat('top_plate', ['edge_rails'], ['bricks_0', 'bones']) },
  { name: 'cast slab', fits: () => 0.8, build: flat('top_slab', ['edge_concrete'], ['bricks_1', 'bricks_0', 'bones']) },
  { name: 'dug earth', fits: () => 0.8, build: flat('top_earth', ['edge_gabions'], ['shroud', 'coffin', 'bones', 'skull']) },
];

// ---- rough ground ----

/** Torn ground over the whole part, its joins hidden, and a broken rim all round so its limits can be seen. */
function torn(s: Site, patch: 'rough' | 'torn', tint = 1.1, rim: 'stones' | 'pickets' | 'none' = 'stones'): void {
  const nx = Math.max(1, Math.round(s.r.width / 1.8)), nz = Math.max(1, Math.round(s.r.depth / 1.8)), w = s.r.width / nx, d = s.r.depth / nz, name = () => `${patch}_${s.chance(0.5) ? 0 : 1}`;
  for (let i = 0; i < nx; i++) for (let j = 0; j < nz; j++) {
    const q = Math.floor(s.roll() * 4), x = s.r.x0 + (i + 0.5) * w, z = s.r.y0 + (j + 0.5) * d, t = tint * s.shade(0.95, 1.08);
    s.put(name(), x, 0.012, z, { yaw: q * Math.PI / 2, scale: q % 2 ? [d / 2, 1.4, w / 2] : [w / 2, 1.4, d / 2], tint: t });
    if (i) s.put(name(), s.r.x0 + i * w, 0.02, z, { scale: [w * 0.42, 1.4, d / 2 * 0.98], tint: t });
    if (j) s.put(name(), x, 0.028, s.r.y0 + j * d, { scale: [w / 2 * 0.98, 1.4, d * 0.42], tint: t });
    if (i && j) s.put(name(), s.r.x0 + i * w, 0.036, s.r.y0 + j * d, { scale: [w * 0.4, 1.4, d * 0.4], tint: t });
  }
  if (rim === 'none') return;
  for (const e of s.edges) for (let a = -e.len / 2 + 0.1; a < e.len / 2 - 0.05; a += s.between(0.18, 0.5)) {
    const q = s.between(0.16, 0.34), [x, z] = e.at(a, q * 0.5 + s.between(0, 0.08));
    if (rim === 'stones' || s.chance(0.6)) s.put(`stone_${Math.floor(s.roll() * 3)}`, x, 0, z, { yaw: s.roll() * 6.28, scale: [q, Math.min(q, 0.24 / 0.55), q], tint: s.shade(1, 1.3) });
  }
}

/** A lane of wire on its pickets, as high as wire always stood. */
function wire(s: Site, off: number, tint = 1): void {
  const long = Math.max(1, Math.round(s.long - 0.15)), each = (s.long - 0.1) / long, at = (a: number, b: number): [number, number] => s.lies ? [s.r.centreX + a, s.r.centreY + b] : [s.r.centreX + b, s.r.centreY + a];
  for (let i = 0; i < long; i++) { const [x, z] = at((i + 0.5) * each - s.long / 2 + 0.05, off + Math.sin(i * 1.3 + off) * 0.04); s.put('wire', x, 0.02, z, { yaw: (s.lies ? 0 : Math.PI / 2) + Math.cos(i * 1.3) * 0.05, scale: [each * 0.98, 1, Math.min(1, s.small / 0.5)], tint }); }
  for (let i = 0; i <= long; i += 2) { const [x, z] = at(i * each - s.long / 2 + 0.05, off); s.put('picket', x, 0, z, { yaw: s.roll() * 6, scale: [1.3, 1, 1.3], roll: s.between(-0.08, 0.08) }); }
}

/** Shell holes over the part, big ones first, none across another. */
function holes(s: Site, wet: number): void {
  const done: [number, number, number][] = [];
  const dig = (x: number, z: number, w: number, d: number) => {
    done.push([x, z, Math.max(w, d) / 2]);
    s.put('crater', x, 0.0, z, { yaw: Math.floor(s.roll() * 4) * Math.PI / 2 * (Math.abs(w - d) < 0.05 ? 1 : 0), scale: [w / 1.87, 0.24, d / 1.8], tint: s.shade(1, 1.15) });
    if (s.chance(wet)) s.pool(x, z, w * 0.3, d * 0.3, 0.075);
  };
  if (s.small < 2.2) {
    const n = Math.max(1, Math.round(s.long / s.small)), each = s.long / n;
    for (let i = 0; i < n; i++) { const a = (i + 0.5) * each - s.long / 2, q = s.small - 0.02, e = Math.min(each, s.small * 1.35) - 0.02; dig(s.r.centreX + (s.lies ? a : 0), s.r.centreY + (s.lies ? 0 : a), s.lies ? e : q, s.lies ? q : e); }
    return;
  }
  for (const size of [Math.min(3, s.small * 0.62), 1.9, 1.5, 1.1, 0.8]) for (let i = 0; i < 14; i++) {
    const x = s.between(s.r.x0 + size / 2, s.r.x1 - size / 2), z = s.between(s.r.y0 + size / 2, s.r.y1 - size / 2);
    if (size > s.small || done.some(([a, b, r]) => Math.hypot(a - x, b - z) < r + size / 2 - 0.12)) continue;
    dig(x, z, size, size);
  }
}

const things = (s: Site, count: number, names: readonly string[], size: number, p: { top?: number; y?: number; least?: number } = {}) => { for (let i = 0; i < count; i++) s.somewhere(pick(s.roll, names), { size: size * s.between(0.8, 1.15), keep: 0.05, least: p.least ?? 0.25, top: p.top, y: p.y }); };
/** Low heaps as wide as they like and as high as rough ground may be. */
const heaps = (s: Site, name: string, count: number, wide: [number, number]) => {
  const tall = { pile: 1.06, roof_fallen: 0.5, bone_heap: 0.39 }[name] ?? 1;
  for (let i = 0; i < count; i++) {
    const w = Math.min(s.between(...wide), s.small - 0.04), q = Math.floor(s.roll() * 4), m = w * 0.55;
    s.put(name, s.between(s.r.x0 + m, Math.max(s.r.x0 + m, s.r.x1 - m)), 0.01, s.between(s.r.y0 + m, Math.max(s.r.y0 + m, s.r.y1 - m)), { yaw: q * Math.PI / 2 + s.between(-0.12, 0.12), scale: [w, 0.235 / tall * s.between(0.75, 1), w], tint: s.shade(1.05, 1.25) });
  }
};
const area = (s: Site) => s.r.width * s.r.depth;
const holed = /hole|crater|pit|shell/, rubbled = /rubble|ruin/, wired = /wire/;

export const ROUGHS: TerrainSet[] = [
  { name: 'shell holes', fits: (t) => named(t, holed, 5, named(t, /rubble|wire/, 0, 1.2)), build: (s) => { torn(s, 'torn', 1.1, 'none'); holes(s, s.theme.name === 'flooded' ? 1 : 0.25); things(s, Math.round(area(s) / 4), ['bones', 'skull', 'wheel', 'crate'], 0.6); } },
  { name: 'drowned holes', fits: (t) => named(t, holed, 3, named(t, /rubble|wire/, 0, 0.8)), build: (s) => { torn(s, 'torn', 0.95, 'none'); holes(s, 1); things(s, Math.round(area(s) / 4), ['duckboard', 'beam_torn', 'shroud', 'skull'], 0.8); } },
  { name: 'rubble', fits: (t) => named(t, rubbled, 6, named(t, /hole|wire/, 0, 1.4)), build: (s) => {
    torn(s, 'rough', 1.2);
    heaps(s, 'pile', Math.round(area(s) * 0.45) + 1, [0.8, 1.7]);
    s.litter(Math.round(area(s) * 1.6) + 4, 0.42, 0.24);
    things(s, Math.round(area(s) * 0.25), ['plank_torn', 'beam_torn', 'slab_fallen'], 0.9, { y: 0.06 });
  } },
  { name: 'fallen roof', fits: (t, small) => named(t, rubbled, 3, named(t, /hole|wire/, 0, 0.9)) * (small >= 1 ? 1 : 0.2), build: (s) => { torn(s, 'rough', 1.15); heaps(s, 'pile', Math.round(area(s) * 0.2), [0.8, 1.4]); heaps(s, 'roof_fallen', Math.round(area(s) * 0.28) + 1, [1.2, 1.9]); s.litter(Math.round(area(s) * 1.1) + 3, 0.36, 0.22); things(s, Math.round(area(s) * 0.5), ['beam_torn', 'plank_torn', 'beam'], 1.1, { y: 0.09 }); } },
  { name: 'wire belt', fits: (t) => named(t, wired, 6, named(t, /hole|rubble/, 0, 1)), build: (s) => {
    torn(s, 'torn', 1.05, 'pickets');
    const lanes = Math.max(1, Math.floor(s.small / 0.62));
    for (let k = 0; k < lanes; k++) wire(s, ((k + 0.5) / lanes - 0.5) * s.small);
    things(s, Math.round(area(s) / 5), ['shroud', 'skull', 'bones'], 0.8);
  } },
  { name: 'barbed trestles', fits: (t) => named(t, wired, 4, named(t, /hole|rubble/, 0, 0.9)), build: (s) => {
    torn(s, 'torn', 1.05, 'pickets');
    const lanes = Math.max(1, Math.floor(s.small / 0.85)), n = Math.max(1, Math.round(s.long / 1.08));
    for (let k = 0; k < lanes; k++) for (let i = 0; i < n; i++) {
      const a = ((i + 0.5) / n - 0.5) * s.long, b = ((k + 0.5) / lanes - 0.5) * s.small;
      s.thing(s.chance(0.72) ? 'cheval' : 'hedgehog', s.r.centreX + (s.lies ? a : b), s.r.centreY + (s.lies ? b : a), { yaw: (s.lies ? 0 : Math.PI / 2) + s.between(-0.2, 0.2), size: 0.95, top: 0.44, least: 0.3 });
    }
  } },
  { name: 'shattered wood', fits: (t) => named(t, /hole|rubble|wire/, 0, 1.2), build: (s) => { torn(s, 'torn', 1, 'stones'); things(s, Math.round(area(s) * 0.4) + 1, ['trunk'], 1.3, { least: 0.3 }); things(s, Math.round(area(s) * 0.6) + 1, ['stump'], 0.75, { top: 0.42, least: 0.3 }); things(s, Math.round(area(s) * 0.4), ['beam_torn', 'plank_torn'], 0.8, { y: 0.06 }); } },
  { name: 'bog', fits: (t) => named(t, /rubble|wire/, 0, named(t, holed, 1, 1)), build: (s) => {
    torn(s, 'torn', 0.85, 'stones');
    const n = Math.max(1, Math.round(area(s) / 2.4));
    for (let i = 0; i < n; i++) s.pool(s.between(s.r.x0 + 0.3, s.r.x1 - 0.3), s.between(s.r.y0 + 0.3, s.r.y1 - 0.3), s.between(0.4, 0.95), s.between(0.35, 0.8), 0.115);
    things(s, Math.round(area(s) * 0.35) + 1, ['duckboard', 'trunk', 'beam_torn', 'shroud', 'wheel'], 0.95, { least: 0.3, y: 0.05 });
  } },
  { name: 'bone field', fits: (t) => named(t, /hole|wire/, 0.2, named(t, /rubble/, 0.5, 0.8)), build: (s) => { torn(s, 'torn', 1.05); heaps(s, 'bone_heap', Math.round(area(s) * 0.4) + 1, [0.9, 1.5]); things(s, Math.round(area(s) * 0.8) + 1, ['bones', 'skull', 'bones', 'shroud'], 1); } },
  { name: 'torn railway', fits: (t, small, long) => named(t, /hole|wire/, 0.1, 0.8) * (small >= 0.8 && long >= 2 ? 1 : 0), build: (s) => {
    torn(s, 'rough', 1.05);
    const lanes = Math.max(1, Math.floor(s.small / 1.5)), n = Math.max(1, Math.round(s.long));
    for (let k = 0; k < lanes; k++) for (let i = 0; i < n; i++) {
      if (s.chance(0.16)) { holeAt(s, i, n, k, lanes); continue; }
      const a = ((i + 0.5) / n - 0.5) * s.long, b = ((k + 0.5) / lanes - 0.5) * s.small, bent = s.chance(0.2);
      s.put('rails', s.r.centreX + (s.lies ? a : b), 0.07, s.r.centreY + (s.lies ? b : a), { yaw: (s.lies ? 0 : Math.PI / 2) + (bent ? s.between(-0.25, 0.25) : 0), roll: bent ? s.between(-0.12, 0.12) : 0, scale: [s.long / n, 1, 1], tint: 1.2 });
    }
    s.litter(Math.round(area(s)) + 2, 0.3, 0.22);
    things(s, Math.round(area(s) / 4), ['wheel', 'beam_torn', 'barrel'], 0.8);
  } },
];
function holeAt(s: Site, i: number, n: number, k: number, lanes: number): void {
  const a = ((i + 0.5) / n - 0.5) * s.long, b = ((k + 0.5) / lanes - 0.5) * s.small;
  s.thing('pile', s.r.centreX + (s.lies ? a : b), s.r.centreY + (s.lies ? b : a), { size: 0.9, least: 0.3 });
}

// ---- trenches: the pit is cut into the ground; this lines it ----

/** Lines the sides of a pit with rows of a facing, its good side to the inside; the top course is let into the ground's edge. */
function lined(face: string[], deep: number, floor: string, more: (s: Site, depth: number) => void, lip: 'bags' | 'beam' | 'none' = 'beam', whole = false): (s: Site) => void {
  return (s) => {
    const depth = s.t.depth, rows = whole ? 1 : Math.max(1, Math.round(depth));
    for (const e of s.edges) {
      for (let k = 0; k < rows; k++) s.row(e, face, -depth + k * depth / rows, depth / rows * (whole ? 0.97 : 1), deep, { back: true, under: 0, tint: 0.95, deep: whole ? 0.6 : 1, set: 0.02 });
      const n = Math.max(1, Math.round(e.len / 1.3));
      if (lip !== 'none') for (let i = 0; i <= n; i++) { const [x, z] = e.at((i / n - 0.5) * (e.len - 0.12), deep + 0.05); s.put('prop', x, -depth, z, { yaw: e.yaw + Math.PI, scale: [1, depth * 0.96, 1], tint: s.shade() }); }
      if (lip === 'bags') s.bagRow(e, -0.2, 1, 0.2, 0.26, 0.14, 0.05);
      if (lip === 'beam') { const run = e.butt(deep), [x, z] = e.at((run.from + run.to) / 2, deep + 0.05); s.put('beam', x, -0.07, z, { yaw: e.yaw, scale: [run.to - run.from, 1, 1], tint: s.shade(0.9, 1.1) }); }
    }
    s.floor(floor, -depth + 0.03, 0.02, 0.85);
    more(s, depth);
    if (s.theme.name === 'flooded') s.pools.push({ x: s.r.centreX, z: s.r.centreY, w: s.r.width / 2 - 0.02, d: s.r.depth / 2 - 0.02, yaw: 0, y: -depth + 0.1 });
  };
}
/** Duckboards, a way down, a dugout, and what is kept in a trench. */
function lived(s: Site, depth: number, bits: readonly string[] = ['crate', 'shells', 'barrel', 'candles', 'brazier', 'skull', 'crate']): void {
  const y = -depth + (s.theme.name === 'flooded' ? 0.13 : 0.05);
  boards(s, y, 0.2, 0.92);
  const long = s.edges.filter((e) => e.len > 1.6);
  if (long.length) {
    const e = pick(s.roll, long), a = s.between(-0.3, 0.3) * e.len, [x, z] = e.at(a, 0.08);
    if (s.chance(0.65)) s.put('dugout', x, -depth, z, { yaw: e.yaw + Math.PI, scale: [1, depth, 1] });
    const f = pick(s.roll, long), [u, w] = f.at((s.chance(0.5) ? 0.38 : -0.38) * f.len, 0.16);
    s.put('ladder', u, -depth, w, { yaw: f.yaw, pitch: 0.12, scale: [0.9, depth * 0.98, 1], tint: 1.1 });
  }
  for (let i = 0; i < Math.round(area(s) / 5) + 1; i++) s.somewhere(pick(s.roll, bits), { y: -depth + 0.03, keep: 0.22, size: 0.85, least: 0.4 });
}

export const TRENCHES: TerrainSet[] = [
  { name: 'wattle trench', fits: () => 1.3, build: lined(['face_wattle'], 0.05, 'top_churned', (s, d) => lived(s, d)) },
  { name: 'boarded trench', fits: () => 1.2, build: lined(['edge_boards'], 0.05, 'top_churned', (s, d) => lived(s, d), 'beam', true) },
  { name: 'tin trench', fits: () => 1, build: lined(['face_tin'], 0.06, 'top_churned', (s, d) => lived(s, d)) },
  { name: 'bagged trench', fits: () => 1.2, build: (s) => {
    const d = s.t.depth, courses = Math.max(3, Math.round(d / 0.2));
    for (const e of s.edges) s.bagRow(e, -d, courses, d / courses, 0.26, 0.13, 0);
    s.floor('top_churned', -d + 0.03, 0.02, 0.85); lived(s, d);
    if (s.theme.name === 'flooded') s.pools.push({ x: s.r.centreX, z: s.r.centreY, w: s.r.width / 2 - 0.1, d: s.r.depth / 2 - 0.1, yaw: 0, y: -d + 0.1 });
  } },
  { name: 'crypt trench', fits: () => 0.8, build: lined(['face_ashlar', 'face_ashlar', 'face_bones'], 0.05, 'top_flags', (s, d) => lived(s, d, ['coffin', 'skull', 'candles', 'bones', 'shroud']), 'none') },
  { name: 'raw trench', fits: () => 0.9, build: lined(['face_earth'], 0.06, 'top_churned', (s, d) => lived(s, d, ['shroud', 'bones', 'crate', 'skull', 'shells']), 'bags') },
  { name: 'log trench', fits: () => 1, build: lined(['edge_logs'], 0.11, 'top_earth', (s, d) => lived(s, d), 'none', true) },
];

// ---- towers and platforms: the top is where models stand ----

const sideOf = (t: Terrain, l: { at: { x: number; y: number } }) => {
  const a = t.area, u = (l.at.x - a.centreX) / Math.max(a.width / 2, 0.01), v = (l.at.y - a.centreY) / Math.max(a.depth / 2, 0.01);
  return Math.abs(u) > Math.abs(v) ? (u > 0 ? 1 : 3) : v > 0 ? 0 : 2;
};

/** Ladders where the rules climb, and a rail on the sides without one. They rise above the deck, as they always did. */
function climb(s: Site, rail: 'timber' | 'iron' | 'stones' | 'bags'): void {
  const open: number[] = s.t.ladders.map((l) => sideOf(s.t, l)), h = s.height;
  for (const e of s.edges) {
    if (open.includes(e.side)) continue;
    if (rail === 'stones') { s.row(e, ['edge_rocks_0', 'edge_ashlar_1'], h, 0.34, 0.12, { deep: 0.7, skip: 0.2 }); continue; }
    if (rail === 'bags') { s.bagRow(e, h, 2, 0.17, 0.24, 0.13, 0.2); continue; }
    const half = e.len / 2 - 0.05, n = Math.max(1, Math.round(e.len / 1.4)), at = (a: number, y: number) => { const [x, z] = e.at(a, 0.05); return V(x, y, z); }, thick = rail === 'iron' ? 0.4 : 0.6;
    s.g.span('beam', at(-half, h + 0.42), at(half, h + 0.42 - s.between(0, 0.05)), thick, 1);
    s.g.span('beam', at(-half, h + 0.22), at(half, h + 0.22), thick * 0.85, 0.9);
    for (let i = 0; i <= n; i++) s.g.span('beam', at(-half + 2 * half * i / n, h), at(-half + 2 * half * i / n, h + 0.44), thick * 1.1, 0.9);
  }
  for (const l of s.t.ladders) {
    // Just outside the wall's face, but within the piece.
    const side = sideOf(s.t, l), yaw = side * Math.PI / 2, top = h + 0.4, n = Math.max(1, Math.round(top)), x = l.at.x - Math.sin(yaw) * 0.04, z = l.at.y - Math.cos(yaw) * 0.04;
    if (x < s.r.x0 - 0.1 || x > s.r.x1 + 0.1 || z < s.r.y0 - 0.1 || z > s.r.y1 + 0.1) continue;
    for (let i = 0; i < n; i++) s.put('ladder', x, i * top / n, z, { yaw, scale: [1, top / n, 1], tint: 1.15 });
  }
}

/** A tower of wall panels up to its deck. */
function keep(panels: (roll: () => number, narrow: boolean, low: boolean) => string, how: { pier?: string; deck: string; rail: Parameters<typeof climb>[1]; band?: boolean; set?: number; foot?: boolean; door?: string }): (s: Site) => void {
  return (s) => {
    const set = Math.min(how.set ?? 0.16, s.small / 6), h = s.height - (how.deck === 'deck' ? 0.05 : 0.01), rows = Math.max(1, Math.round(h / STOREY)), ph = h / rows, ladder: number[] = s.t.ladders.map((l) => sideOf(s.t, l));
    s.edges.forEach((e) => {
      const run = how.pier ? e.run(set) : e.butt(set), len = run.to - run.from, n = Math.max(1, Math.round(len / PANEL)), each = len / n, narrow = each < PANEL * 0.62, doorAt = how.door && !narrow && !ladder.includes(e.side) && e.side === 0 ? Math.floor(s.roll() * n) : -1;
      for (let k = 0; k < rows; k++) for (let i = 0; i < n; i++) {
        const [x, z] = e.at(run.from + (i + 0.5) * each, set), door = k === 0 && i === doorAt;
        s.put(door ? how.door! : panels(s.roll, narrow, k === 0), x, k * ph, z, { yaw: e.yaw, scale: [each / PANEL * (s.chance(0.5) && !door ? -1 : 1), ph / STOREY, 1], tint: s.shade(0.94, 1.04), under: k ? 0 : 0.7 });
      }
      const m = Math.max(1, Math.round(len));
      for (let i = 0; i < m; i++) {
        const [x, z] = e.at(run.from + (i + 0.5) * len / m, set);
        if (how.foot !== false) s.put('footing', x, 0, z, { yaw: e.yaw, scale: [len / m, 1, Math.min(1, set / 0.14)] });
        if (how.band) for (let k = 1; k <= rows; k++) s.put('band', x, Math.min(s.height - 0.055, k * ph), z, { yaw: e.yaw, scale: [len / m, 1, 1] });
      }
      if (how.pier && e.start < 0) { const [x, z] = e.at(-e.len / 2 + 0.18, 0.18); for (let k = 0; k < rows; k++) s.put(how.pier, x, k * ph, z, { scale: [1, ph / STOREY, 1], yaw: Math.floor(s.roll() * 4) * Math.PI / 2, under: k ? 0 : 0.7 }); }
    });
    deck(s, how.deck);
    climb(s, how.rail);
  };
}
function deck(s: Site, name: string): void { s.floor(name, s.height - (name === 'deck' ? 0.05 : name === 'top_flags' ? 0.045 : 0.005), 0, 1, 1, name !== 'deck'); }

/** A braced timber frame, boarded in or left open to its bracing. */
function framed(s: Site, clad: string | null): void {
  const h = s.height, rows = Math.max(1, Math.round(h));
  for (const e of s.edges) {
    const levels = Math.max(1, Math.round(h / 2)), ph = h / levels, half = e.len / 2 - 0.12, at = (a: number, y: number, inward: number) => { const [x, z] = e.at(a, inward); return V(x, y, z); };
    if (clad) for (let k = 0; k < rows; k++) s.row(e, [clad], k * h / rows, h / rows, 0.1, { tint: 0.88, under: k ? 0 : 0.6, set: 0.1 });
    for (let k = 0; k < levels; k++) {
      const flip = (k + e.side) % 2 ? -1 : 1;
      s.g.span('beam', at(-half * flip, k * ph + 0.12, 0.05), at(half * flip, (k + 1) * ph - 0.12, 0.05), 1, 1.05, 0.8);
      if (!clad) s.g.span('beam', at(half * flip, k * ph + 0.12, 0.09), at(-half * flip, (k + 1) * ph - 0.12, 0.09), 1, 0.9, 0.8);
      s.g.span('beam', at(-half, (k + 1) * ph - 0.11, 0.045), at(half, (k + 1) * ph - 0.11, 0.045), 1.2, 0.95, 0.8);
    }
    const posts = clad ? 1 : Math.max(1, Math.round(e.len / 2)), corner = (a: number) => { const p = at(a, 0, 0.1); s.g.span('beam', p, V(p.x, h - 0.05, p.z), 1.9, s.shade(0.85, 1)); };
    for (let i = 0; i < posts; i++) corner(-e.len / 2 + 0.1 + i * (e.len - 0.2) / posts);
  }
  if (!clad) { s.floor('top_churned', 0.02, 0.1); stores(s, 0.4, Math.round(area(s) / 3), ['crate', 'barrel', 'tarpaulin', 'shells', 'logpile']); }
}

const wagoned = /wagon|train|carriage/;
/** A railway wagon: wheels on its axles, a plated or boarded body, buffers at its ends. */
function wagon(s: Site): void {
  const low = Math.min(0.55, s.height * 0.3), long = s.long, plated = s.chance(0.5), at = (a: number, b: number): [number, number] => s.lies ? [s.r.centreX + a, s.r.centreY + b] : [s.r.centreX + b, s.r.centreY + a], yaw = s.lies ? 0 : Math.PI / 2;
  for (let i = 0; i < Math.round(long); i++) s.put('rails', ...spread3(at((i + 0.5) / Math.round(long) * long - long / 2, 0), 0), { yaw, scale: [long / Math.round(long), 1, (s.small - 0.5) / 0.6] });
  for (const k of long > 5 ? [-0.36, -0.22, 0.22, 0.36] : [-0.3, 0.3]) s.put('bogie', ...spread3(at(k * long, 0), 0.08), { yaw, scale: [1, low / 0.55, (s.small - 0.35) / 1.38], tint: 1.1 });
  for (const e of s.edges) {
    const rows = Math.max(1, Math.round(s.height - low));
    for (let k = 0; k < rows; k++) s.row(e, [plated ? 'face_plate' : 'boarding'], low + k * (s.height - low) / rows, (s.height - low) / rows, 0.09, { tint: plated ? 1.1 : 0.95, set: 0.09 });
    const n = Math.max(1, Math.round(e.len / 1.5));
    for (let i = 0; i <= n; i++) { const [x, z] = e.at((i / n - 0.5) * (e.len - 0.14), 0.055); s.g.span('beam', V(x, low - 0.08, z), V(x, s.height - 0.06, z), 0.9, 0.8); }
    const [a, b] = e.at(-e.len / 2 + 0.04, 0.06), [c, d] = e.at(e.len / 2 - 0.04, 0.06);
    s.g.span('beam', V(a, low, b), V(c, low, d), 1.6, 0.7);
  }
  for (const end of [-1, 1]) for (const side of [-0.27, 0.27]) { const [x, z] = at(end * (long / 2 - 0.05), side * s.small), [u, w] = at(end * (long / 2 - 0.35), side * s.small); s.g.span('beam', V(u, low + 0.02, w), V(x, low + 0.02, z), 2, 0.6); }
  deck(s, plated ? 'top_plate' : 'deck');
  if (s.t.ladders.length) climb(s, plated ? 'iron' : 'timber');
}

export const TOWERS: TerrainSet[] = [
  { name: 'wagon', fits: (t) => named(t, wagoned, 100, 0), build: wagon },
  { name: 'timber tower', fits: () => 1.2, build: (s) => { framed(s, 'boarding'); deck(s, 'deck'); climb(s, 'timber'); } },
  { name: 'open trestle', fits: () => 0.9, build: (s) => { framed(s, null); deck(s, 'deck'); climb(s, 'timber'); } },
  { name: 'belfry', fits: () => 1.2, build: keep((r, narrow, low) => narrow ? 'ashlar_blank' : !low && r() < 0.8 ? 'ashlar_window' : r() < 0.3 ? 'ashlar_niche' : 'ashlar_blank', { deck: 'top_flags', rail: 'stones', band: true, foot: true, set: 0.2 }) },
  { name: 'brick keep', fits: () => 1.1, build: keep((r, narrow) => { const k = brick(r, narrow); return k === 'storey_hole' ? 'storey_blank' : k; }, { pier: 'pier', deck: 'deck', rail: 'bags', band: true, door: 'storey_door' }) },
  { name: 'flak tower', fits: () => 0.9, build: keep((r, narrow, low) => !narrow && !low && r() < 0.6 ? 'concrete_slit' : 'concrete_blank', { deck: 'top_slab', rail: 'iron', band: true, set: 0.15 }) },
  { name: 'ossuary tower', fits: () => 0.8, build: keep(() => 'bones_blank', { pier: 'pier', deck: 'top_flags', rail: 'stones', band: true, set: 0.17 }) },
  { name: 'gatehouse', fits: () => 0.9, build: keep((r, narrow) => !narrow && r() < 0.5 ? 'frame_window' : 'frame_blank', { deck: 'deck', rail: 'timber', set: 0.1 }) },
  { name: 'iron tower', fits: () => 0.8, build: (s) => { framed(s, 'face_plate'); deck(s, 'top_plate'); climb(s, 'iron'); } },
];

/** A raised floor without a ladder: a solid block, faced and paved. */
function block(face: string, top: string, rim: string | null = null): (s: Site) => void {
  return (s) => {
    const h = s.height - 0.01, rows = Math.max(1, Math.round(h));
    for (const e of s.edges) {
      for (let k = 0; k < rows; k++) s.row(e, [face], k * h / rows, h / rows, 0.03, { set: 0.03, under: k ? 0 : 0.6 });
      if (rim) { const m = Math.max(1, Math.round(e.len)); for (let i = 0; i < m; i++) { const [x, z] = e.at((i + 0.5) / m * e.len - e.len / 2, 0.05); s.put(rim, x, h - 0.05, z, { yaw: e.yaw, scale: [e.len / m, 1, 1] }); } }
      if (s.height > 0.6) s.row(e, ['footing'], 0, 0.8, 0.12, { deep: 0.8, set: 0.02 });
    }
    deck(s, top);
  };
}
export const PLATFORMS: TerrainSet[] = [
  { name: 'wagon', fits: (t) => named(t, wagoned, 100, 0), build: wagon },
  { name: 'stage', fits: () => 1, build: (s) => { for (const e of s.edges) { const rows = Math.max(1, Math.round(s.height)); for (let k = 0; k < rows; k++) s.row(e, ['boarding'], k * s.height / rows, s.height / rows - 0.02, 0.08, { set: 0.08, tint: 0.9 }); for (let i = 0; i <= Math.round(e.len); i++) { const [x, z] = e.at((i / Math.max(1, Math.round(e.len)) - 0.5) * (e.len - 0.12), 0.06); s.g.span('beam', V(x, 0, z), V(x, s.height - 0.05, z), 1.1, 0.9); } } deck(s, 'deck'); } },
  { name: 'plinth', fits: () => 1, build: block('face_ashlar', 'top_flags', 'band') },
  { name: 'cast platform', fits: () => 1, build: block('face_concrete', 'top_slab', 'band') },
  { name: 'gun platform', fits: () => 0.8, build: block('face_plate', 'top_plate') },
  { name: 'brick terrace', fits: () => 1, build: block('face_brick', 'top_cobbles', 'band') },
  { name: 'earth mound', fits: () => 0.9, build: block('face_wattle', 'top_turf') },
  { name: 'crypt roof', fits: () => 0.7, build: block('face_bones', 'top_mosaic', 'band') },
];

// ---- smoke: what burns; the cloud itself is drawn by build.ts ----

const source = (names: readonly string[], patch: 'rough' | 'torn') => (s: Site) => { torn(s, patch, 0.8, 'none'); for (let i = 0; i < Math.max(1, Math.round(area(s) / 3)); i++) s.somewhere(pick(s.roll, names), { size: 1, top: 0.5, least: 0.3, keep: 0.2 }); };
export const SMOKES: (TerrainSet & { colours: number[] })[] = [
  { name: 'brazier smoke', fits: () => 1, colours: [0x9a948a, 0x847d73, 0xb0a99d], build: source(['brazier', 'logpile'], 'torn') },
  { name: 'oil smoke', fits: () => 1, colours: [0x3a3632, 0x4c4742, 0x2c2926], build: source(['barrel', 'tarpaulin', 'barrel'], 'torn') },
  { name: 'screen', fits: () => 1, colours: [0xc4c2bc, 0xaeaca6, 0xd2d0ca], build: source(['shells', 'crate'], 'torn') },
  { name: 'pyre', fits: () => 0.9, colours: [0x6e5a4a, 0x57463a, 0x86705c], build: source(['bone_heap', 'shroud', 'brazier'], 'torn') },
  { name: 'burning rubble', fits: () => 1, colours: [0x6a645c, 0x57524b, 0x7e766a], build: source(['pile', 'brazier', 'beam_torn'], 'rough') },
  { name: 'incense', fits: () => 0.8, colours: [0xb0a894, 0x9c917a, 0xc4bba4], build: source(['candles', 'shrine', 'candles'], 'rough') },
];
