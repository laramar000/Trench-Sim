import * as THREE from 'three';
import type { Rect, Scene, Terrain } from './types';
import { Gather, type Kit } from './kit';
import { Site } from './site';
import { spread } from './spread';
import { digs, networks, works, FLUSH, type Laid } from './trench';
import { COLLAPSES, COVERS, LOWS, PARAPETS, PLATFORMS, ROUGHS, SMOKES, TOWERS, WALLS, type TerrainSet } from './sets';
import { layoutOf, themeOf, type Sky, type Theme } from './theme';
import { FLAME, PUFF, particles, points, type Spray } from './effects';

// Dresses a whole table's terrain from the kit (decoration only). Which set a piece gets comes from its id, its shape and
// the table's layout, so every redraw and both players see the same table and another layout looks different. All of it is
// joined into one mesh, the sandbags are copies of one shape, and all standing water is one more mesh.

/** What stands in a piece may rise this far over its height: see-through wire on rough ground, a tower's rail and ladder. */
export function spare(t: Terrain): number { return t.smoke ? 0.3 : t.ladders.length ? 0.55 : t.profile === 'low' && !t.platform && !t.trench && rough(t) ? 0.22 : 0; }
const rough = (t: Terrain) => /difficult/i.test(t.label);

function listFor(t: Terrain): TerrainSet[] {
  if (t.smoke) return SMOKES;
  if (/^parapet-/.test(t.id)) return PARAPETS;
  if (/^collapse-/.test(t.id)) return COLLAPSES;
  if (t.ladders.length) return TOWERS;
  if (t.platform) return PLATFORMS;
  return t.profile === 'wall' ? WALLS : t.profile === 'cover' ? COVERS : rough(t) ? ROUGHS : LOWS;
}

export interface Choice { t: Terrain; set: TerrainSet; seed: string }

/** Which set every piece gets (trenches are fitted out a whole network at a time: trench.ts). A set already on the table is less likely to come again. */
export function choose(scene: Scene): Choice[] {
  const layout = layoutOf(scene), used = new Map<string, number>();
  const made: Choice[] = [];
  for (const t of scene.terrain) {
    if (t.depth > 0) continue;
    const seed = `${t.id} ${layout}`, roll = spread(`set ${seed}`), sizes = t.parts.map((r) => [Math.min(r.width, r.depth), Math.max(r.width, r.depth)]);
    const small = Math.min(...sizes.map((q) => q[0])), long = Math.max(...sizes.map((q) => q[1])), list = listFor(t), odds = list.map((q) => q.fits(t, small, long) / (1 + 2 * (used.get(q.name) ?? 0)));
    let at = roll() * odds.reduce((a, b) => a + b, 0), i = 0;
    while (i < list.length - 1 && (at -= odds[i]) >= 0) i++;
    while (!odds[i]) i--;
    used.set(list[i].name, (used.get(list[i].name) ?? 0) + 1);
    made.push({ t, set: list[i], seed });
  }
  return made;
}

type Pool = Site['pools'][number];

/** Builds one piece into what is being gathered. */
function lay({ t, set, seed }: Choice, theme: Theme, into: Laid): void {
  const roll = spread(seed), height = Math.max(t.height, 0.05), over = spare(t), parts: Rect[] = t.parts;
  const beside = (r: Rect, side: number) => parts.some((q) => q !== r && q.x0 < r.x1 + 0.1 && q.x1 > r.x0 - 0.1 && q.y0 < r.y1 + 0.1 && q.y1 > r.y0 - 0.1 && (side === 0 ? q.x0 < r.x0 : side === 1 ? q.x1 > r.x1 : side === 2 ? q.y0 < r.y0 : q.y1 > r.y1)) ? 0.25 : 0;
  for (const r of t.parts) {
    const s = new Site(into.g, roll, t, r, parts, height, theme);
    // A ladder is let stand a hair proud of the wall it leans on; everything else is held in the footprint.
    into.g.clip = { x0: r.x0 - beside(r, 0), x1: r.x1 + beside(r, 1), z0: r.y0 - beside(r, 2), z1: r.y1 + beside(r, 3), top: height + over };
    set.build(s);
    into.bags.push(...s.bags);
    into.pools.push(...s.pools);
  }
  into.g.clip = null;
}

function begin(kit: Kit, theme: Theme): Laid {
  const g = new Gather(kit);
  g.tone = theme.tone;
  g.coat = theme.coat;
  return { g, bags: [], pools: [] };
}

function water(kit: Kit, pools: Pool[], theme: Theme): THREE.Mesh | null {
  if (!pools.length) return null;
  const shape = kit.shape('pool'), wide = Math.max(-shape.low.x, shape.high.x), deep = Math.max(-shape.low.z, shape.high.z), at: number[] = [], index: number[] = [];
  for (const p of pools) {
    const from = at.length / 3, long = p.w > 1.2 && p.d > 1.2;
    if (p.yaw === 0 && long) { at.push(p.x - p.w, p.y, p.z - p.d, p.x - p.w, p.y, p.z + p.d, p.x + p.w, p.y, p.z + p.d, p.x + p.w, p.y, p.z - p.d); index.push(from, from + 1, from + 2, from, from + 2, from + 3); continue; }
    const flip = Math.cos(p.yaw);
    for (let i = 0; i < shape.count; i++) at.push(p.x + flip * shape.position[i * 3] / wide * p.w, p.y, p.z + flip * shape.position[i * 3 + 2] / deep * p.d);
    for (const i of shape.index) index.push(from + i);
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(at, 3));
  g.setAttribute('normal', new THREE.Float32BufferAttribute(at.map((_, i) => (i % 3 === 1 ? 1 : 0)), 3));
  g.setIndex(index);
  const [r, gr, b] = theme.water.map((c) => c / 255);
  return new THREE.Mesh(g, new THREE.MeshStandardMaterial({ color: new THREE.Color().setRGB(r, gr, b, THREE.SRGBColorSpace), roughness: Math.max(0.06, theme.gloss), metalness: 0 }));
}

/** The clouds over smoke pieces: puffs that swell, drift up and thin, inside the footprint as far as smoke can be held. */
function clouds(choices: Choice[]): THREE.Points[] {
  const smoke: { spray: Spray; t: Terrain }[] = [], flames: { spray: Spray; t: Terrain }[] = [];
  for (const { t, set } of choices) {
    if (!t.smoke) continue;
    const colours = (SMOKES.find((q) => q.name === set.name) ?? SMOKES[0]).colours, n = Math.min(70, Math.round(16 + t.area.width * t.area.depth * 4)), w = Math.max(0.2, t.area.width - 0.8), d = Math.max(0.2, t.area.depth - 0.8);
    smoke.push({ t, spray: { n, cell: PUFF, colours, alpha: 0.24, size: [0.9, 1.5], grow: 1.9, birth: [0, 7], life: [7, 7], speed: [0, 0.03], up: [0.12, 0.42], spread: [w, 0.4, d] } });
    if (!/screen|incense/.test(set.name)) flames.push({ t, spray: { n: 5, cell: FLAME, colours: [0xff8a1e, 0xffb43c, 0xc83c14], alpha: 0.7, size: [0.18, 0.32], grow: 0.4, birth: [0, 1], life: [0.5, 1], speed: [0, 0.05], up: [0.3, 0.7], spread: [w * 0.5, 0.1, d * 0.5] } });
  }
  const made = (list: typeof smoke, additive: boolean, seed: number, lift: number) => {
    if (!list.length) return [];
    const g = particles(list.map((q) => q.spray), seed), p = g.getAttribute('position');
    let i = 0;
    for (const { spray, t } of list) for (let k = 0; k < spray.n; k++, i++) p.setXYZ(i, p.getX(i) + t.area.centreX, p.getY(i) + lift, p.getZ(i) + t.area.centreY);
    return [points(g, additive, true)];
  };
  return [...made(smoke, false, 11, 0.45), ...made(flames, true, 12, 0.25)];
}

// One entry a ground level: the flat table, and each height of raised ground with pieces on it.
const built = new Map<string, { kit: Kit; group: THREE.Group }>();

/** Every terrain piece of the table, built once for a layout and handed out again on every redraw. */
export function dressTable(kit: Kit, scene: Scene, theme: Theme): THREE.Group {
  const key = `${theme.name} ${layoutOf(scene)}`;
  let kept = built.get(key);
  if (kept?.kit !== kit) {
    // A few levels and the table before this one; older ones are let go.
    for (const [old, { group }] of [...built].slice(0, Math.max(0, built.size - 7))) {
      group.traverse((o) => { if (o instanceof THREE.Mesh || o instanceof THREE.Points) o.geometry.dispose(); });
      built.delete(old);
    }
    const choices = choose(scene), laid = begin(kit, theme), group = new THREE.Group();
    for (const c of choices) lay(c, theme, laid);
    for (const net of networks(digs(scene))) works(net, scene, theme, laid);
    const mesh = laid.g.mesh(), wet = water(kit, laid.pools, theme);
    if (mesh) group.add(mesh);
    if (wet) group.add(wet);
    if (laid.bags.length) {
      const roll = spread(`bags ${key}`), bags = new THREE.InstancedMesh(kit.geometry('bag_2', theme.coat), kit.material(), laid.bags.length), tint = new THREE.Color();
      laid.bags.forEach((m, i) => { bags.setMatrixAt(i, m); bags.setColorAt(i, tint.setScalar(0.78 + 0.34 * roll()).multiply(theme.tone).multiplyScalar(0.82)); });
      group.add(bags);
    }
    for (const c of clouds(choices)) group.add(c);
    group.traverse((o) => { o.userData.shared = true; if (o !== wet) o.userData.sheen = theme.sheen; });
    built.set(key, kept = { kit, group });
  }
  const entry = kept, copy = entry.group.clone();
  // The smoke moves on the graphics chip: a frame only tells it the time.
  copy.traverse((o) => { if (o instanceof THREE.Points) { const before = o.onBeforeRender = (entry.group.children.find((q) => q instanceof THREE.Points && q.geometry === o.geometry) as THREE.Points).onBeforeRender, m = o.material as THREE.ShaderMaterial; o.onBeforeRender = (...a) => { m.uniforms.age.value = 60 + performance.now() / 1000 % 3600; before.apply(o, a); }; } });
  return copy;
}

/** For the terrain check: what each piece was built as, how far it reaches out of its place, and a sum of the whole. */
export function dressReport(kit: Kit, scene: Scene, sky: Sky = 'clear'): { theme: string; pieces: { id: string; set: string; out: number; over: number; triangles: number; squashed: number }[]; sum: number } {
  const theme = themeOf(scene, sky), v = new THREE.Vector3();
  let sum = 0;
  const report = (id: string, parts: Rect[], top: number, build: (laid: Laid) => string, floor: (x: number, z: number) => number = () => top) => {
    const laid = begin(kit, theme), set = build(laid);
    let out = 0, over = 0, triangles = 0;
    const see = () => {
      const gap = Math.min(...parts.map((r) => Math.max(r.x0 - v.x, v.x - r.x1, r.y0 - v.z, v.z - r.y1, 0)));
      out = Math.max(out, gap); over = Math.max(over, v.y - floor(v.x, v.z)); sum = (Math.imul(sum, 31) + Math.round((v.x + v.y * 3 + v.z * 7) * 1000)) | 0;
    };
    const g = laid.g.geometry(), bag = kit.shape('bag_2');
    if (g) { const p = g.getAttribute('position'); triangles += g.index!.count / 3; for (let i = 0; i < p.count; i++) { v.fromBufferAttribute(p as THREE.BufferAttribute, i); see(); } }
    for (const m of laid.bags) { triangles += bag.index.length / 3; for (let i = 0; i < bag.count; i++) { v.fromArray(bag.position, i * 3).applyMatrix4(m); see(); } }
    for (const p of laid.pools) for (const [a, b] of [[-1, -1], [1, 1]]) { v.set(p.x + a * p.w, p.y, p.z + b * p.d); see(); }
    return { id, set, out, over, triangles, squashed: laid.g.drawnIn };
  };
  const pieces = choose(scene).map((c) => report(c.t.id, c.t.parts, Math.max(c.t.height, 0.05) + spare(c.t), (laid) => { lay(c, theme, laid); return c.set.name; }));
  // A network of trenches is one: its lining lies in the ground round it, and only what is flush with that shows outside.
  for (const net of networks(digs(scene))) pieces.push(report(net[0].t.id, net.map((d) => ({ ...d.r, x0: d.r.x0 - 1.8, x1: d.r.x1 + 1.8, y0: d.r.y0 - 1.8, y1: d.r.y1 + 1.8 })), FLUSH, (laid) => works(net, scene, theme, laid),
    (x, z) => { const in_ = net.filter((d) => x > d.r.x0 - 1e-4 && x < d.r.x1 + 1e-4 && z > d.r.y0 - 1e-4 && z < d.r.y1 + 1e-4), at = net.some((d) => x > d.r.x0 + 0.1 && x < d.r.x1 - 0.1 && z > d.r.y0 + 0.1 && z < d.r.y1 - 0.1); return at ? FLUSH - Math.min(...in_.map((d) => d.depth)) : FLUSH; }));
  return { theme: theme.name, pieces, sum };
}
