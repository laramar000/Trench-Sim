import * as THREE from 'three';
import type { Rect, Scene } from './types';
import { Gather, type Kit } from './kit';
import { Site } from './site';
import { between, pick, spread } from './spread';
import { layoutOf, type Theme } from './theme';

// The land round the table, all of it off the table and none of it in the rules: a shelled town, a cathedral, windmills,
// wrecks, graveyards, gun lines and wire. It stands tall behind and at the sides and stays low in front, so the camera's
// view is open. Joined into one mesh from the kit. Which landmarks a table gets, and where, comes from its layout.

const PANEL = 1.5, STOREY = 2, CROWN = 1, THICK = 0.16;

interface Style { near: string[]; blank: string; door: string | null; far: string[]; farBlank: string; crowns: string[]; pier: boolean; tint: number }
const CROWNS = ['crown_window', 'crown_slope', 'crown_peak', 'crown_notch', 'crown_low'];
const STYLES: Record<'brick' | 'stone' | 'framed' | 'concrete', Style> = {
  brick: { near: ['storey_window', 'storey_window', 'storey_boarded', 'storey_blank', 'storey_hole'], blank: 'storey_blank', door: 'storey_door', far: ['far_window', 'far_window', 'far_boarded', 'far_blank', 'far_hole'], farBlank: 'far_blank', crowns: CROWNS, pier: true, tint: 0.92 },
  stone: { near: ['ashlar_window', 'ashlar_window', 'ashlar_blank'], blank: 'ashlar_blank', door: null, far: ['far_lancet', 'far_lancet', 'far_ashlar'], farBlank: 'far_ashlar', crowns: ['ashlar_crown_0', 'ashlar_crown_1', 'ashlar_crown_2', 'ashlar_gable'], pier: true, tint: 0.9 },
  framed: { near: ['frame_window', 'frame_blank'], blank: 'frame_blank', door: null, far: ['far_framed', 'far_frame'], farBlank: 'far_frame', crowns: ['frame_crown_0', 'frame_crown_1'], pier: false, tint: 0.95 },
  concrete: { near: ['concrete_slit', 'concrete_blank'], blank: 'concrete_blank', door: null, far: ['far_concrete'], farBlank: 'far_concrete', crowns: ['concrete_crown_0', 'concrete_crown_1'], pier: false, tint: 0.85 },
};

/** A gutted building of wall panels; far ones are flat pictures of the same walls. */
function house(g: Gather, roll: () => number, r: Rect, height: number, style: Style, size: number, far: boolean, whole = false): void {
  const floors = Math.max(0, Math.round((height / size - CROWN) / STOREY)), up = height / (floors * STOREY + CROWN), tint = style.tint * between(roll, 0.85, 1.1), set = 0.14 * size;
  let lowest = floors, door = far || !style.door;
  for (let side = 0; side < 4; side++) {
    const yaw = side * Math.PI / 2, long = side % 2 ? r.depth : r.width, out = (side % 2 ? r.width : r.depth) / 2, run = long - 2 * set, n = Math.max(1, Math.round(run / (PANEL * size))), each = run / n;
    const at = (a: number): [number, number] => [r.centreX + Math.cos(yaw) * a + Math.sin(yaw) * (out - set), r.centreY - Math.sin(yaw) * a + Math.cos(yaw) * (out - set)];
    const doorAt = door ? -1 : Math.floor(roll() * n);
    door = true;
    for (let i = 0; i < n; i++) {
      const [x, z] = at(-run / 2 + (i + 0.5) * each), stand = whole ? floors : floors - (floors > 1 && roll() < 0.34 ? 1 + Math.floor(roll() * Math.min(3, floors - 1)) : 0), wide = each / PANEL;
      lowest = Math.min(lowest, stand);
      for (let k = 0; k < stand; k++) g.put(k === 0 && i === doorAt ? style.door! : pick(roll, far ? style.far : style.near), x, k * STOREY * up, z, { yaw, scale: [wide, up, size], tint, under: k ? 0 : 0.7 * size });
      if (!whole) g.put(pick(roll, style.crowns), x, stand * STOREY * up, z, { yaw, scale: [roll() < 0.5 ? -wide : wide, up, size], tint });
    }
    if (!far && style.pier) {
      const [x, z] = [r.centreX + (side % 3 ? 1 : -1) * (r.width / 2 - 0.17 * size), r.centreY + (side < 2 ? 1 : -1) * (r.depth / 2 - 0.17 * size)];
      for (let k = 0; k < floors; k++) g.put('pier', x, k * STOREY * up, z, { scale: [size, up, size], tint, under: k ? 0 : 0.7 });
      g.put('pier_broken', x, floors * STOREY * up, z, { scale: [size, up * between(roll, 0.4, 1), size], yaw: Math.floor(roll() * 4) * Math.PI / 2, tint });
    }
  }
  if (whole) return;
  const w = r.width - 2 * (set + THICK * size), d = r.depth - 2 * (set + THICK * size);
  g.put('heap', r.centreX, Math.max(0, lowest - 0.45) * STOREY * up, r.centreY, { scale: [w, 1.2 * size, d], tint: 0.8 });
  if (!far && floors > 0) for (let i = 0; i < 3; i++) g.put('beam_torn', r.centreX + (i - 1) * w * 0.3, lowest * STOREY * up - 0.1, r.centreY, { yaw: Math.PI / 2 + (roll() < 0.5 ? Math.PI : 0), roll: -0.08, scale: [d * between(roll, 0.6, 1), size, size], tint: 0.8 });
}

export function scenery(kit: Kit, scene: Scene, theme: Theme): THREE.Group {
  const group = new THREE.Group(), g = new Gather(kit), roll = spread(`scenery ${layoutOf(scene)}`), W = scene.width, D = scene.depth;
  g.tone = theme.tone.clone().multiplyScalar(0.72);
  g.coat = theme.coat;
  const taken: { x: number; z: number; r: number }[] = [];
  const b = (lo: number, hi: number) => between(roll, lo, hi);
  /** A free place `near`..`far` inches off the table behind it, at a side, or in front of it. */
  const place = (radius: number, near: number, far: number, sides: string = 'nnew'): { x: number; z: number } | null => {
    for (let i = 0; i < 24; i++) {
      const side = sides[Math.floor(roll() * sides.length)], off = radius + b(near, far);
      const x = side === 'w' ? -off : side === 'e' ? W + off : b(-far * 0.8, W + far * 0.8), z = side === 'n' ? -off : side === 's' ? D + off : b(-far * 0.35, D + 4);
      if (taken.some((t) => Math.hypot(t.x - x, t.z - z) < t.r + radius)) continue;
      taken.push({ x, z, r: radius });
      return { x, z };
    }
    return null;
  };
  const turn = () => roll() * Math.PI * 2;
  const box = (x: number, z: number, w: number, d: number): Rect => ({ x0: x - w / 2, x1: x + w / 2, y0: z - d / 2, y1: z + d / 2, width: w, depth: d, centreX: x, centreY: z });
  /** Puts kit shapes about a landmark, in its own turned frame. */
  const about = (x: number, z: number, yaw: number, size = 1) => (name: string, u: number, y: number, v: number, p: Parameters<Gather['put']>[4] = {}) =>
    g.put(name, x + (Math.cos(yaw) * u + Math.sin(yaw) * v) * size, y * size, z + (-Math.sin(yaw) * u + Math.cos(yaw) * v) * size, { ...p, yaw: yaw + (p.yaw ?? 0), scale: Array.isArray(p.scale) ? [p.scale[0] * size, p.scale[1] * size, p.scale[2] * size] : (p.scale ?? 1) * size });

  // ---- landmarks: big, few, different on every table ----
  const cathedral = (x: number, z: number) => {
    // Nave, transept stump and a tower with what is left of its spire; the west gable faces the table.
    house(g, roll, box(x, z - 11, 9, 16), 10, STYLES.stone, 2, false);
    house(g, roll, box(x - 7.5, z - 13, 5, 6), 7.5, STYLES.stone, 1.9, true);
    house(g, roll, box(x + 7.5, z - 13, 5, 6), 6, STYLES.stone, 1.9, true);
    house(g, roll, box(x, z, 5.6, 5.6), 20, STYLES.stone, 2, false, true);
    g.put('spire', x, 20, z, { scale: [2.8, 1.8, 2.8], roll: 0.05 });
    for (const s of [-1, 1]) for (let i = 0; i < 5; i++) g.put('buttress', x + s * 4.4, 0, z - 4.6 - i * 3.2, { yaw: s * Math.PI / 2, scale: [2.4, 2.7, 4] });
    g.put('saint', x - 4.4, 0, z + 2.4, { scale: 2.6, yaw: 0.3 }); g.put('angel', x + 4.6, 0, z + 2.2, { scale: 2.8, yaw: -0.4 });
  };
  const windmill = (x: number, z: number) => {
    const size = 1.6;
    for (let k = 0; k < 8; k++) { const a = k * Math.PI / 4, r = 2.05; for (let y = 0; y < 3; y++) g.put(y === 1 && k % 3 === 0 ? 'storey_window' : 'storey_blank', x + Math.sin(a) * (r - y * 0.12), y * 3.2, z + Math.cos(a) * (r - y * 0.12), { yaw: a, scale: [(r - y * 0.12) * 0.83 / PANEL, 1.6, size], pitch: -0.035, tint: 1.05, under: y ? 0 : 1 }); }
    g.put('sails', x, 9.5, z, { scale: 3, yaw: b(-0.5, 0.5) });
  };
  const colossus = (x: number, z: number) => {
    const put = about(x, z, b(-0.5, 0.5));
    if (roll() < 0.55) { put('pile', 0, 0, 0, { scale: [6, 2, 5] }); put('saint', 0, 1.2, 0, { scale: 9, roll: b(-0.12, 0.12) }); }
    else { put('saint_fallen', 0, 0.9, 0, { scale: 9 }); put('steps', -5, 0, 2, { scale: 3 }); }
    for (let i = 0; i < 6; i++) { const q = b(1.5, 3.4), flat = roll() < 0.6; put(flat ? 'pile' : 'slab_fallen', b(-5, 5), 0, b(1, 5), { yaw: turn(), scale: flat ? [q, q * 0.3, q] : q * 0.6 }); };
  };
  const crash = (x: number, z: number) => { const put = about(x, z, turn(), 1.7); put('crater', 0.9, 0, 0, { scale: [2.2, 0.5, 2.2] }); put('biplane', 0, 0, 0); for (let i = 0; i < 4; i++) put(pick(roll, ['beam_torn', 'wheel', 'plank_torn']), b(-3, 3), 0.1, b(-2.4, 2.4), { yaw: turn() }); };
  const tank = (x: number, z: number) => { g.put('tank', x, 0, z, { scale: 2.5, yaw: turn() }); g.put('pile', x + 3, 0, z + 2, { scale: [3, 1.4, 3] }); };
  const works = (x: number, z: number) => {
    house(g, roll, box(x, z, 13, 7), 9, STYLES.brick, 1.9, false);
    for (const [u, h] of [[-9, 21], [9.5, b(9, 15)]]) { for (let y = 0; y < h; y += 4) g.put('chimney', x + u, y, z - 1, { scale: [5.2, y + 4 >= h ? 1.7 : 2.35, 5.2] }); }
  };
  const viaduct = (x: number, z: number) => {
    const put = about(x, z, b(-0.35, 0.35)), n = 6, gone = 1 + Math.floor(roll() * 3);
    for (let i = 0; i <= n; i++) {
      const u = (i - n / 2) * 6, h = i === gone + 1 ? 4.5 : 9;
      for (const side of [0, 1, 2, 3]) for (let y = 0; y < h; y += 3) put('ashlar_blank', u + [0, 1.1, 0, -1.1][side], y, [1.6, 0, -1.6, 0][side], { yaw: side * Math.PI / 2, scale: [side % 2 ? 2.1 : 1.45, 1.5, 1.4] });
      if (i === n || i === gone || i === gone + 1) continue;
      put('band', u + 3, 9.2, 1.7, { scale: [6, 7, 4] }); put('band', u + 3, 9.2, -1.7, { yaw: Math.PI, scale: [6, 7, 4] });
      for (let k = 0; k < 4; k++) put('deck', u + 0.75 + k * 1.5, 9.5, 0, { scale: [1.5, 2, 3.6] });
      for (const v of [1.5, -1.5]) for (const k of [1.2, 3, 4.8]) put('far_ashlar', u + k, 7.6, v, { yaw: v < 0 ? Math.PI : 0, scale: [1.2, 0.8, 1] });
    }
    put('rails', (gone - n / 2) * 6 + 2.4, 7.4, 0, { roll: -0.7, scale: [6, 3, 3] });
    put('pile', (gone - n / 2) * 6 + 3, 0, 0, { scale: [6, 2.4, 5] });
  };
  const line = (n: number) => {
    // Telegraph poles marching off behind the table, some down.
    const x0 = b(-20, W * 0.4), z0 = -b(9, 16), way = b(-0.12, 0.12);
    for (let i = 0; i < n; i++) g.put('pole', x0 + i * 9, 0, z0 - Math.sin(way) * i * 9, { scale: 1.75, yaw: way + b(-0.1, 0.1), roll: roll() < 0.25 ? b(-0.5, 0.5) : b(-0.09, 0.09) });
  };
  const all: [(x: number, z: number) => void, number, number, number, string][] = [
    [cathedral, 11, 16, 40, 'n'], [windmill, 6, 8, 34, 'nnew'], [colossus, 7, 6, 22, 'nnew'], [crash, 6, 3, 14, 'nnew'], [tank, 4, 5, 26, 'nnew'], [works, 12, 14, 46, 'nnew'], [viaduct, 19, 14, 40, 'n'],
  ];
  for (const { q: [make, radius, near, far, sides] } of all.map((q) => ({ q, at: roll() })).sort((p, q) => p.at - q.at).slice(0, 5)) { const at = place(radius, near, far, sides); if (at) make(at.x, at.z); }
  line(7);

  // ---- the front line right behind the table's edge: all low, some of it in front as well ----
  const yard = (x: number, z: number) => { const put = about(x, z, b(-0.3, 0.3), 1.5); for (let i = 0; i < 3; i++) for (let k = 0; k < 5; k++) if (roll() < 0.8) { put('mound', (k - 2) * 0.72, 0, (i - 1) * 1.4 + 0.3, { tint: 0.95 }); put(pick(roll, ['grave_0', 'grave_1', 'grave_cross', 'grave_wood', 'grave_cross']), (k - 2) * 0.72, 0, (i - 1) * 1.4 - 0.2, { roll: b(-0.16, 0.16), pitch: b(-0.1, 0.1) }); } put('tomb', 2.6, 0, 0, { yaw: b(-0.3, 0.3) }); put('cross_wayside', -2.6, 0, -1.2, { scale: 1.6 }); };
  const battery = (x: number, z: number) => { const put = about(x, z, turn(), 1.6); put('fieldgun', 0, 0, 0); put('shells', -1.6, 0, 0.9); put('crate', -1.9, 0, 0.2, { yaw: 0.4 }); for (let k = -2; k <= 2; k++) put('edge_gabions', k * 0.98 + 0.9, 0, -0.9 - Math.cos(k * 0.6) * 0.5, { yaw: k * -0.25, scale: [1, 0.8, 1] }); };
  const hulk = (x: number, z: number) => { const put = about(x, z, turn(), 1.55); put('landship', 0, -0.12, 0, { roll: b(-0.12, 0.12), pitch: b(-0.08, 0.08) }); put('crater', 2.6, 0, 1.2, { scale: [1.3, 0.35, 1.3] }); for (let i = 0; i < 4; i++) put(pick(roll, ['bricks_1', 'wheel', 'shells', 'beam_torn']), b(-2.8, 2.8), 0.05, b(1.7, 2.4), { yaw: turn(), scale: 0.7 }); };
  const camp = (x: number, z: number) => { const put = about(x, z, turn(), 1.7); for (let i = 0; i < 3; i++) put('tent', (i - 1) * 1.3, 0, Math.abs(i - 1) * 0.4, { yaw: Math.PI / 2 + b(-0.2, 0.2) }); put('brazier', 0, 0, 1.3); put(pick(roll, ['cart', 'well']), 1.7, 0, 1.8, { yaw: turn() }); put('logpile', -1.6, 0, 1.4, { yaw: 0.5 }); put('banner', -0.7, 0, 0.9); };
  const belt = (x: number, z: number, side: boolean) => { const put = about(x, z, (side ? Math.PI / 2 : 0) + b(-0.2, 0.2), 1.6); for (let i = -3; i <= 3; i++) { if (roll() < 0.12) continue; put(roll() < 0.75 ? 'wire' : 'cheval', i, 0, Math.sin(i * 1.4) * 0.15, { yaw: Math.cos(i) * 0.1 }); if (i % 2) put('picket', i, 0, 0, { scale: 1.3 }); } };
  const gallows = (x: number, z: number) => { const put = about(x, z, b(-0.6, 0.6), 2.6); for (let i = 0; i < 3; i++) put('gibbet', (i - 1) * 1.1, 0, b(-0.2, 0.2), { yaw: b(-0.4, 0.4), roll: b(-0.06, 0.06) }); put('mound', 0.4, 0, 0.7, { yaw: 1.2 }); };
  const pits: [number, number][] = group.userData.pits = [];   // where they smoke (weather.ts)
  const pit = (x: number, z: number) => { const s = b(2, 4); if (pits.length < 6) pits.push([x, z]); g.put('crater', x, 0, z, { yaw: turn(), scale: [s, 0.7, s] }); };
  const dump = (x: number, z: number) => { const put = about(x, z, turn(), 1.5); for (let i = 0; i < 6; i++) put(pick(roll, ['crate', 'barrel', 'shells', 'tarpaulin', 'cart', 'logpile', 'searchlight']), b(-1.9, 1.9), 0, b(-1.3, 1.3), { yaw: turn() }); };
  const post = (x: number, z: number) => {
    // A pillbox under bags and turf.
    const r = box(x, z, 5, 4), s = new Site(g, roll, { id: 'p', area: r, parts: [r], ladders: [] } as never, r, [r], 2.2, theme);
    for (const e of s.edges) { for (let i = 0; i < 2; i++) { const n = e.len / 2, [u, w] = e.at((i - 0.5) * n, 0.2); g.put(roll() < 0.6 ? 'concrete_slit' : 'concrete_blank', u, 0, w, { yaw: e.yaw, scale: [n / PANEL, 1.1, 1.2], under: 0.8 }); } s.row(e, ['edge_gabions'], 2.15, 0.5, 0.25, {}); }
    s.floor('top_turf', 2.2, 0, 0.9);
  };
  const near: [(x: number, z: number) => void, number, string][] = [[yard, 4, 'nnews'], [battery, 3, 'nnews'], [hulk, 4.4, 'nnew'], [camp, 3.4, 'nnew'], [gallows, 3.6, 'nnew'], [dump, 3, 'nnews'], [post, 3.6, 'nnew'], [pit, 3, 'nnewss'], [pit, 3, 'nnewss']];
  for (let i = 0; i < 26; i++) { const [make, radius, sides] = near[i % near.length], at = place(radius, 1, 18, sides); if (at) make(at.x, at.z); }
  for (let i = 0; i < 12; i++) { const side = i % 3 === 0, x = side ? (roll() < 0.5 ? -b(2, 12) : W + b(2, 12)) : b(-10, W + 10), z = side ? b(0, D) : i % 3 === 1 ? -b(2, 14) : D + b(3, 12); if (!taken.some((t) => Math.hypot(t.x - x, t.z - z) < t.r + 2)) belt(x, z, side); }

  // ---- the town, tall behind and at the sides, broken off low in front ----
  const town = (count: number, sides: string, near2: number, far: number, tall: [number, number]) => {
    for (let i = 0; i < count; i++) {
      const w = b(4, 11), d = b(4, 9), at = place(Math.max(w, d) * 0.62, near2, far, sides);
      if (!at) continue;
      const q = roll(), away = Math.max(-at.x, at.x - W, -at.z, at.z - D), h = b(...tall) * (away > 34 ? 1.35 : 1);
      house(g, roll, box(at.x, at.z, w, d), h, q < 0.62 ? STYLES.brick : q < 0.76 ? STYLES.stone : q < 0.92 ? STYLES.framed : STYLES.concrete, Math.min(b(1.5, 1.9), Math.max(1, h / 1.6)), away > 20);
    }
  };
  town(8, 'nnew', 5, 18, [4, 9]);
  town(26, 'nnnew', 18, 48, [5, 15]);
  town(22, 'nnnew', 48, 88, [7, 19]);
  town(7, 's', 9, 40, [1.2, 2.6]);
  for (let i = 0; i < 5; i++) { const at = place(3, 34, 80, 'nnnew'); if (at) { const h = b(12, 24); for (let y = 0; y < h; y += 4) g.put('chimney', at.x, y, at.z, { scale: [5, y + 4 >= h ? 1.7 : 2.35, 5] }); } }
  for (let i = 0; i < 4; i++) { const at = place(4, 40, 84, 'nnnew'); if (at) { house(g, roll, box(at.x, at.z, 5, 5), 14, STYLES.stone, 2, true, true); g.put('spire', at.x, 14, at.z, { scale: [2.5, b(1.2, 2), 2.5] }); } }

  // ---- trees, stumps, and what lies about ----
  for (let i = 0; i < 22; i++) {
    const at = place(1.1, 1.5, 30, 'nnnewew');
    if (at) { const kind = Math.floor(roll() * 3); g.put(`tree_${kind}`, at.x, 0, at.z, { yaw: turn(), scale: b(3.6, 8) / [5.2, 4, 2.6][kind], tint: theme.land === 'scorched' ? 0.5 : 0.95 }); }
  }
  for (let i = 0; i < 60; i++) {
    const side = 'nnewss'[Math.floor(roll() * 6)], off = 0.8 + 16 * roll() * roll(), x = side === 'w' ? -off : side === 'e' ? W + off : b(-14, W + 14), z = side === 'n' ? -off : side === 's' ? D + off : b(-8, D + 8);
    const what = pick(roll, ['stump', 'bricks_1', 'bricks_0', 'hedgehog', 'trunk', 'bones', 'slab_fallen', 'grave_wood', 'pile', 'pile', 'beam_torn']), q = b(0.9, 1.7);
    g.put(what, x, 0, z, { yaw: turn(), scale: what === 'pile' ? [q * 1.7, q * 0.45, q * 1.7] : q });
  }
  // The south side too, for a view turned round (board.ts trims whatever stands on the camera's side of the table).
  town(14, 's', 16, 48, [5, 14]);
  town(14, 's', 48, 88, [7, 18]);
  const mesh = g.mesh();
  if (mesh) group.add(mesh);
  return group;
}

let land: { key: string; group: THREE.Group } | null = null;

/** The land round the table, built once for a layout and handed out again on every redraw. Without the kit, only the ground runs on. */
export function surroundings(kit: Kit | null, scene: Scene, theme: Theme, mud: (() => THREE.Material) | null, high: boolean): THREE.Group {
  const key = `${theme.name} ${layoutOf(scene)}${high ? ' high' : ''}${kit ? ' kit' : ''}`;
  if (land?.key !== key) {
    land?.group.traverse((o) => { if (o instanceof THREE.Mesh) o.geometry.dispose(); });
    const group = kit ? scenery(kit, scene, theme) : new THREE.Group(), W = scene.width, D = scene.depth, far = 210, at: number[] = [], uv: number[] = [];
    // The table's own mud carried on, one tile every 32 inches, with the table left out: its trenches are cut below this ground.
    for (const [x0, z0, x1, z1] of [[-far, -far, W + far, 0], [-far, D, W + far, D + far], [-far, 0, 0, D], [W, 0, W + far, D]]) {
      for (const [x, z] of [[x0, z0], [x0, z1], [x1, z1], [x0, z0], [x1, z1], [x1, z0]]) { at.push(x, -0.06, z); uv.push(x / 32, -z / 32); }
    }
    const plane = new THREE.BufferGeometry();
    plane.setAttribute('position', new THREE.Float32BufferAttribute(at, 3));
    plane.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2));
    plane.computeVertexNormals();
    const apron = new THREE.Mesh<THREE.BufferGeometry, THREE.Material>(plane, mud?.() ?? new THREE.MeshLambertMaterial({ color: 0x4a3a2a }));
    apron.userData.ground = true;
    group.add(apron);
    group.traverse((o) => { o.userData.shared = true; });
    land = { key, group };
  }
  return land.group.clone();
}
