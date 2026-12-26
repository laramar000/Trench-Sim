import * as THREE from 'three';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { clone as cloneSkinned } from 'three/examples/jsm/utils/SkeletonUtils.js';
import { psxMaterial } from '../src/psx';
import { Rig, J } from '../src/rig';
import { Animator, type Unit } from '../src/anim/animator';
import { loadHost } from '../src/host';
import { chestOf, loadOf, modelsOf, type Load } from '../src/anim/loadout';
import { regrip, thrown } from '../src/anim/regrip';
import { SCENES, type Staged } from './scenes';

// The animation bench (tools/web/anim-bench.mjs drives it; not part of the built page): one figure and another, the staged
// motions of scenes.ts, a made-up clock. sheet() draws the frames side by side; measure() puts numbers on them: how far a
// planted foot slides and how far the skin is pulled out of shape; record() writes every bone down, to compare two builds.
const FIGURE_SCALE = 1.3;
const renderer = new THREE.WebGLRenderer({ antialias: true, preserveDrawingBuffer: true });
document.body.append(renderer.domElement);
renderer.setPixelRatio(1);
const scene = new THREE.Scene();
scene.background = new THREE.Color(0x6a655c);
const grid = new THREE.GridHelper(80, 160, 0x222222, 0x4a463f);   // a line every half inch
grid.position.y = 0.06;
const floor = new THREE.Mesh(new THREE.PlaneGeometry(80, 80).rotateX(-Math.PI / 2), new THREE.MeshBasicMaterial({ color: 0x8a8272 }));
floor.position.y = 0.03;
const props = new THREE.Group();
scene.add(grid, floor, props);
let clock = 100;
const animator = new Animator(scene, () => clock);
const loader = new GLTFLoader();
const camera = new THREE.PerspectiveCamera(24, 1, 0.1, 200);
let unit: Unit, target: Unit, shown: THREE.Object3D;
interface Model { root: THREE.Group; box: THREE.Box3; file: string; height: number; load?: Load; roots?: THREE.Group[]; armoury?: Map<string, THREE.Mesh> }
const models = new Map<string, Model>();
let figure: Model, other: Model;
let next: Staged['then'] | null = null, due = 0, watch: 'a' | 'b' = 'a';

/** arms: the kit it carries (ids of the roster); its file's own weapon when that has no models yet. */
async function model(file: string, height: number, arms?: string[]): Promise<Model> {
  const load = loadOf(file, height, arms);
  if (load) {
    const had = models.get(load.key);
    if (had) return had;
    const own = await model(load.file, load.height, ['file']), armoury = new Map<string, THREE.Mesh>();
    for (const f of new Set(modelsOf(load).map(chestOf))) (await model(f, 1)).root.traverse((o) => { if (o instanceof THREE.Mesh) armoury.set(o.name, o); });
    const roots = load.holds.map((_, i) => regrip(own.root, load, i, armoury)), made = { ...own, root: roots[0], file: load.file, height: load.height, load, roots, armoury };
    models.set(load.key, made);
    return made;
  }
  const known = models.get(file);
  if (known) return known;
  const root = (await loader.loadAsync(`/assets/${file}`)).scene;
  root.traverse((o) => {
    if (!(o instanceof THREE.Mesh)) return;
    const source = o.material as THREE.MeshStandardMaterial;
    const material = psxMaterial({ texture: source.map, shaded: !!o.geometry.getAttribute('color') });
    if (!o.name) o.name = o.parent?.name ?? '';
    if (o.name.startsWith('Accent') || o.parent?.name.startsWith('Accent')) (material.uniforms.albedo_colour.value as THREE.Vector4).set(0.45, 0.1, 0.09, 1);
    o.material = material; o.frustumCulled = false;
  });
  root.updateMatrixWorld(true);
  root.traverse((o) => { if ((o as THREE.SkinnedMesh).isSkinnedMesh) (o as THREE.SkinnedMesh).skeleton.update(); });
  const made = { root, box: new THREE.Box3().setFromObject(root), file, height };
  root.userData.box = { sizeY: made.box.max.y - made.box.min.y };
  models.set(file, made);
  return made;
}

/** A fresh copy of a figure on the table, as every redraw of the page makes one. */
function make(id: string, { root, box, file, height, load, roots, armoury }: Model, x: number, y: number, yaw: number): Unit {
  const size = box.getSize(new THREE.Vector3()), tall = height * FIGURE_SCALE, k = tall / size.y;
  const group = new THREE.Group(), pivot = new THREE.Group(), copy = cloneSkinned(root);
  group.position.set(x, 0, y); pivot.position.y = 0.06; pivot.rotation.y = yaw; copy.scale.setScalar(k); copy.position.y = -box.min.y * k;
  group.add(pivot); pivot.add(copy); scene.add(group);
  const bodies = [{ copy, rig: Rig.of(copy, file) }], holds = load && { load, now: 0, thrown: thrown(load, load.throws, armoury!, tall), hurled: thrown(load, load.hurls, armoury!, tall), body: (i: number) => bodies[i] ??= (() => { const other = cloneSkinned(roots![i]); other.scale.copy(copy.scale); other.visible = false; pivot.add(other); return { copy: other as THREE.Group, rig: Rig.of(other, file) }; })() };
  return { id, group, pivot, copy, holds, x, y, standing: 0, yaw, lying: false, standY: -box.min.y * k, lyingY: 0.2, lyingZ: tall * 0.45, tall, rig: bodies[0].rig, fallen: false };
}

async function load(file: string, height: number, arms?: string[]): Promise<{ rigged: boolean; gun: boolean }> {
  if (unit) { scene.remove(unit.group, target.group); }
  animator.reset();
  figure = await model(file, height, arms); other = await model('units/rifleman.glb', 1.19);
  unit = make('a', figure, 0, 0, 0);
  target = make('b', other, 0, 6, Math.PI);
  shown = unit.group;
  animator.bind(new Map([['a', unit], ['b', target]]));
  return { rigged: !!unit.rig, gun: !!unit.rig?.mover.gun };
}

/** Stages a motion; returns its length in seconds. */
function begin(what: string, scale: number): number {
  const staged = SCENES[what]?.();
  if (!staged) throw new Error(`No motion called ${what}.`);
  animator.reset(); clock = 100;   // (always the same moment, so a breath is always at the same point)
  (animator as unknown as { turnOf: number }).turnOf = 0;   // (and the figures take their turns to breathe in the same order)
  unit.rig?.reset(); target.rig?.reset();
  const { a, b } = staged;
  unit.x = a?.x ?? 0; unit.y = a?.y ?? 0; unit.yaw = 0; target.x = b?.x ?? 0; target.y = b?.y ?? 5; target.yaw = b?.x ? Math.atan2(-b.x, -(b.y ?? 0)) : (b?.y ?? 5) < 0 ? 0 : Math.PI; target.lying = !!b?.lying;
  unit.standing = a?.up ?? 0; unit.lying = !!a?.lying; unit.fallen = !!a?.fallen; unit.hurt = a?.hurt ?? 0; unit.hidden = !!a?.hidden; unit.side = 'one';
  // What it goes over: blocks as high as the ground along the way, and the floor as low as it gets.
  props.clear();
  for (const b of staged.beats) if (b.heights) {
    const low = Math.min(0, ...b.heights.map((h) => h.y)), way = [b.from!, ...b.path!];
    for (const o of [floor, grid]) o.userData.y ??= o.position.y;
    floor.position.y = floor.userData.y + low; grid.position.y = grid.userData.y + low;
    b.heights.forEach((h, i, all) => {
      if (i === 0) return;
      const was = all[i - 1], parts = Math.abs(h.y - was.y) > 0.01 && h.x - was.x > 0.2 ? 12 : 1;
      for (let j = 0; j < parts; j++) { const a = was.x + (h.x - was.x) * j / parts, e = was.x + (h.x - was.x) * (j + 1) / parts + (i === all.length - 1 && j === parts - 1 ? 1.5 : 0), a0 = i === 1 && j === 0 ? a - 1.5 : a, top = was.y + (h.y - was.y) * (j + 1) / parts;
        if (top - low < 0.02 || Math.abs(h.y - was.y) > (h.x - was.x) * 1.5) continue;
        const box = new THREE.Mesh(new THREE.BoxGeometry(3, top - low, e - a0), new THREE.MeshBasicMaterial({ color: 0x776f60 })), mid = (a0 + e) / 2;
        box.position.set(way[0].x, (top + low) / 2 + 0.055, way[0].y + mid); props.add(box); }
    });
  } else { floor.position.y = floor.userData.y ?? floor.position.y; grid.position.y = grid.userData.y ?? grid.position.y; }
  watch = staged.who ?? 'a'; shown = (watch === 'b' ? target : unit).group;
  next = staged.then ?? null; due = clock + (next?.at ?? 0) * scale;
  animator.timeScale = scale; animator.idle = true;
  target.side = staged.friend ? 'one' : 'two';
  if (staged.seen) {
    const { lying } = target;
    target.lying = target.fallen = false; animator.bind(new Map([['a', unit], ['b', target]]));
    // (As they stood when the beats came.)
    animator.schedule({ skip: false, length: staged.length, beats: staged.beats.map((x) => ({ ...x })) }); target.lying = lying; target.fallen = !!b?.fallen;
    animator.bind(new Map([['a', unit], ['b', target]]));
    return staged.length * scale;
  }
  if (staged.from) {
    // It stands there first.
    const { x, y, up } = staged.from, end = { x: unit.x, y: unit.y, standing: unit.standing, lying: unit.lying, fallen: unit.fallen };
    Object.assign(unit, { x, y, standing: up, lying: false, fallen: false });
    animator.bind(new Map([['a', unit], ['b', target]]));
    animator.schedule({ skip: false, length: staged.length, beats: staged.beats.map((x) => ({ ...x })) });
    Object.assign(unit = make('a', figure, end.x, end.y, unit.pivot.rotation.y), end, { hurt: 0, side: 'one' });
    scene.remove(shown); shown = unit.group;
    animator.bind(new Map([['a', unit], ['b', target]]));
    return staged.length * scale;
  }
  animator.schedule({ skip: false, length: staged.length, beats: staged.beats.map((x) => ({ ...x })) });
  animator.bind(new Map([['a', unit], ['b', target]]));
  return staged.length * scale;
}

/** One frame of the page at a moment; when the staged motion has a second update, it comes as the page takes it: what still
 *  plays is cut if a command brought it, its beats are planned and the whole table is drawn anew. */
function tick(t: number): void {
  clock = t;
  if (next && t >= due) {
    const { a, beats, length, cut } = next; next = null;
    if (cut) animator.finish();
    animator.schedule({ skip: false, length, beats: beats.map((x) => ({ ...x })) });
    scene.remove(unit.group);
    const was = unit;
    unit = make('a', figure, a?.x ?? was.x, a?.y ?? was.y, was.pivot.rotation.y);
    unit.lying = !!a?.lying; unit.fallen = !!a?.fallen; unit.hurt = a?.hurt ?? was.hurt; unit.hidden = a ? !!a.hidden : was.hidden; unit.side = 'one';
    if (watch === 'a') shown = unit.group;
    animator.bind(new Map([['a', unit], ['b', target]]));
  }
  animator.frame();
}

/** Frames of a motion side by side; view: degrees round the figure (0 from its front, 90 from its left). */
function sheet(what: string, o: { scale?: number; frames?: number; view?: number; cell?: number; wide?: number; from?: number; to?: number; pitch?: number; follow?: boolean; columns?: number; props?: boolean } = {}): void {
  const n = o.frames ?? 8, cell = o.cell ?? 230, columns = o.columns ?? n, rows = Math.ceil(n / columns), length = begin(what, o.scale ?? 2), t0 = clock;
  props.visible = o.props !== false;
  renderer.setSize(cell * columns, cell * rows); renderer.setScissorTest(true);
  const from = (o.from ?? 0) * length, to = (o.to ?? 1) * length, turn = (o.view ?? 60) * Math.PI / 180, pitch = (o.pitch ?? 12) * Math.PI / 180;
  // Real time in between, so whatever is left over from the frame before is as it would be.
  let t = 0;
  for (let i = 0; i < n; i++) {
    const until = from + (to - from) * (n === 1 ? 0 : i / (n - 1));
    for (; t < until; t += 1 / 60) tick(t0 + t);
    tick(t0 + until);
    const p = shown.position, r = unit.tall * (o.wide ?? 1.7), d = r / 2 / Math.tan(12 * Math.PI / 180);
    const look = new THREE.Vector3(o.follow === false ? 0 : p.x, unit.tall * 0.52 + p.y, o.follow === false ? 1 : p.z);
    camera.position.set(look.x + Math.sin(turn) * Math.cos(pitch) * d, look.y + Math.sin(pitch) * d, look.z + Math.cos(turn) * Math.cos(pitch) * d);
    camera.lookAt(look); camera.updateProjectionMatrix();
    const x = (i % columns) * cell, y = (rows - 1 - Math.floor(i / columns)) * cell;
    renderer.setViewport(x, y, cell, cell); renderer.setScissor(x, y, cell, cell);
    scene.updateMatrixWorld(true);
    renderer.render(scene, camera);
  }
}

interface Skin { mesh: THREE.SkinnedMesh; name: string; ends: Uint32Array; rest: Float32Array; at: THREE.Vector3[]; feet: [number[], number[]] }
function skins(): Skin[] {
  const list: Skin[] = [];
  unit.rig!.reset(); unit.group.updateMatrixWorld(true);
  const joints = unit.rig!.standingWorld();
  unit.copy.traverse((o) => {
    const mesh = o as THREE.SkinnedMesh;
    if (!mesh.isSkinnedMesh) return;
    mesh.skeleton.update();
    const g = mesh.geometry, n = g.getAttribute('position').count, seen = new Set<number>(), ends: number[] = [], idx = g.index!;
    for (let i = 0; i < idx.count; i += 3) for (let e = 0; e < 3; e++) { const a = idx.getX(i + e), b = idx.getX(i + (e + 1) % 3), k = Math.min(a, b) * n + Math.max(a, b); if (!seen.has(k)) { seen.add(k); ends.push(a, b); } }
    const at = place(mesh, Array.from({ length: n }, () => new THREE.Vector3())), rest = new Float32Array(ends.length / 2);
    for (let i = 0; i < rest.length; i++) rest[i] = at[ends[i * 2]].distanceTo(at[ends[i * 2 + 1]]);
    const feet: [number[], number[]] = [[], []], name = mesh.name + '/' + (mesh.parent?.name ?? '');
    if (/Body/.test(name)) for (const s of [0, 1]) at.forEach((p, i) => { const j = (J.FootL + s) * 3; if (p.y < unit.standing + 0.06 + 0.035 * unit.tall && Math.hypot(p.x - joints[j], p.z - joints[j + 2]) < Math.min(0.16 * unit.tall, Math.hypot(p.x - joints[(J.FootR - s) * 3], p.z - joints[(J.FootR - s) * 3 + 2]))) feet[s].push(i); });
    list.push({ mesh, name, ends: Uint32Array.from(ends), rest, at, feet });
  });
  return list;
}
function place(mesh: THREE.SkinnedMesh, into: THREE.Vector3[]): THREE.Vector3[] {
  const p = mesh.geometry.getAttribute('position') as THREE.BufferAttribute;
  for (let i = 0; i < into.length; i++) mesh.applyBoneTransform(i, into[i].fromBufferAttribute(p, i)).applyMatrix4(mesh.matrixWorld);
  return into;
}

/** Over the whole motion at 60 pictures a second: the furthest an edge is pulled out (inches), how many by more than a
 *  sixteenth of the figure's height, the slide of a sole that is down (its speed as a share of the body's), and how deep a sole goes under. */
function measure(what: string, o: { scale?: number } = {}): { pull: number; where: string; torn: number; slide: number; sink: number; worst: number; down: number } {
  const list = skins(), length = begin(what, o.scale ?? 2), t0 = clock, under = groundOf(what);
  const r = { pull: 0, where: '', torn: 0, slide: 0, sink: 0, worst: 0, down: 0 };
  let slid = 0, moved = 0; const last: (THREE.Vector3 | null)[] = [null, null]; let was: THREE.Vector3 | null = null;
  for (let t = 0; t <= length; t += 1 / 60) {
    tick(t0 + t); unit.group.updateMatrixWorld(true);
    let torn = 0;
    for (const s of list) {
      s.mesh.skeleton.update(); place(s.mesh, s.at);
      for (let i = 0; i < s.rest.length; i++) { const pull = s.at[s.ends[i * 2]].distanceTo(s.at[s.ends[i * 2 + 1]]) - s.rest[i]; if (pull > unit.tall / 16) torn++; if (pull > r.pull) { r.pull = pull; r.where = `${s.name}@${(t / length).toFixed(2)}`; } }
      for (const side of [0, 1]) if (s.feet[side].length > 0) {
        let low = Infinity; const mid = new THREE.Vector3();
        for (const i of s.feet[side]) { low = Math.min(low, s.at[i].y); mid.add(s.at[i]); }
        mid.divideScalar(s.feet[side].length);
        const ground = under(mid.z);
        if (ground === null) { last[side] = null; continue; }
        r.sink = Math.max(r.sink, ground - low);
        const down = low < ground + 0.012 * unit.tall;
        if (down) r.down++;
        if (down && last[side] && was) { const d = Math.hypot(mid.x - last[side]!.x, mid.z - last[side]!.z); slid += d; r.worst = Math.max(r.worst, d); moved += Math.hypot(unit.group.position.x - was.x, unit.group.position.z - was.z); }
        last[side] = down ? mid : null;
      }
    }
    was = unit.group.position.clone();
    r.torn = Math.max(r.torn, torn);
  }
  r.slide = moved > 0.05 ? slid / moved : slid;
  return r;
}

/** The most pulled edges at one moment (0..1): where their ends are at rest and what they hang on. */
function worst(what: string, at: number, o: { scale?: number; n?: number } = {}): string[] {
  const list = skins(), length = begin(what, o.scale ?? 2), t0 = clock, found: [number, string][] = [];
  for (let t = 0; t <= at * length; t += 1 / 60) tick(t0 + t);
  unit.group.updateMatrixWorld(true);
  for (const s of list) {
    s.mesh.skeleton.update(); place(s.mesh, s.at);
    const g = s.mesh.geometry, P = g.getAttribute('position'), I = g.getAttribute('skinIndex'), W = g.getAttribute('skinWeight');
    const say = (i: number) => `(${P.getX(i).toFixed(2)} ${P.getY(i).toFixed(2)} ${P.getZ(i).toFixed(2)}) ` + [0, 1, 2, 3].filter((c) => W.getComponent(i, c) > 0.01).map((c) => `${s.mesh.skeleton.bones[I.getComponent(i, c)].name}:${W.getComponent(i, c).toFixed(2)}`).join('+');
    for (let i = 0; i < s.rest.length; i++) { const a = s.ends[i * 2], b = s.ends[i * 2 + 1], pull = s.at[a].distanceTo(s.at[b]) - s.rest[i]; if (pull > 0.08) found.push([pull, `${pull.toFixed(2)} ${s.name} ${say(a)}  |  ${say(b)}`]); }
  }
  return found.sort((a, b) => b[0] - a[0]).slice(0, o.n ?? 12).map((f) => f[1]);
}

/** The least room (inches) between what is held (the Weapon parts; perched: what sits on it, as an owl) and the head, at rest and over a motion, and when. */
function clear(what: string, perched = false): { rest: number; least: number; at: number } | null {
  const list = skins(), head: [Skin, number][] = [], held: [Skin, number][] = [];
  for (const s of list) {
    const I = s.mesh.geometry.getAttribute('skinIndex'), W = s.mesh.geometry.getAttribute('skinWeight');
    for (let i = 0; i < s.at.length; i++) {
      let most = 0; for (let c = 1; c < 4; c++) if (W.getComponent(i, c) > W.getComponent(i, most)) most = c;
      const bone = s.mesh.skeleton.bones[I.getComponent(i, most)].name;
      if (/^head/.test(bone)) head.push([s, i]); else if (perched ? bone === 'perched' : /Weapon/.test(s.name) && /^hand/.test(bone)) held.push([s, i]);
    }
  }
  if (head.length === 0 || held.length === 0) return null;
  const least = () => { let d = Infinity; for (const [s, i] of head) for (const [w, j] of held) d = Math.min(d, s.at[i].distanceToSquared(w.at[j])); return Math.sqrt(d); };
  const r = { rest: least(), least: Infinity, at: 0 }, length = begin(what, 2), t0 = clock;
  for (let t = 0; t <= length; t += 1 / 30) {
    tick(t0 + t); unit.group.updateMatrixWorld(true);
    for (const s of list) { s.mesh.skeleton.update(); place(s.mesh, s.at); }
    const d = least(); if (d < r.least) { r.least = d; r.at = t / length; }
  }
  return r;
}

/** What can be seen of a figure's arms and of each thing it carries, standing (what '') or over a motion, from all round and from above:
 *  the best view's share of its outline that nothing covers, and how large that is (thousandths of the figure's height squared); how far
 *  off the body what is hung on it is, and off the weapon a second hand is (thousandths of its height). Of a motion: the worst moment. */
interface Seen { part: string; share: number; size: number; off: number | null; at: number }
function kit(what = '', step = 0.12): Seen[] {
  const worst = new Map<string, Seen>(), holds = unit.holds ? unit.holds.load.holds.length : 1;
  const take = (tag: string, at: number, only?: RegExp) => { for (const s of seen(unit.copy, what ? 90 : 45)) { if (only && !only.test(s.part)) continue; const k = tag + s.part, w = worst.get(k); if (!w || s.share < w.share) worst.set(k, { ...s, part: k, at }); } };
  if (!what) {
    for (let i = 0; i < holds; i++) { const b = unit.holds ? unit.holds.body(i) : unit; b.rig!.reset(); const was = unit.copy, rig = unit.rig, now = unit.holds?.now ?? 0; was.visible = false; b.copy.visible = true; unit.copy = b.copy; unit.rig = b.rig; if (unit.holds) unit.holds.now = i; unit.group.updateMatrixWorld(true); take(`${i}:`, 0); b.copy.visible = false; was.visible = true; unit.copy = was; unit.rig = rig; if (unit.holds) unit.holds.now = now; }
    return [...worst.values()];
  }
  const length = begin(what, 2), t0 = clock; let next = 0;
  for (let t = 0; t <= length; t += 1 / 60) { tick(t0 + t); if (t < next) continue; next += step; unit.group.updateMatrixWorld(true); take('', t / length); }
  return [...worst.values()];
}
const SIDE = 220, target2 = new THREE.WebGLRenderTarget(SIDE, SIDE), pixels = new Uint8Array(SIDE * SIDE * 4), flat = new THREE.MeshBasicMaterial({ vertexColors: true, side: THREE.DoubleSide, toneMapped: false });
function seen(copy: THREE.Object3D, apart: number): Seen[] {
  const stage = new THREE.Scene(), eye = new THREE.OrthographicCamera(), all: THREE.SkinnedMesh[] = [], things: string[] = [], out: Seen[] = [], T = unit.tall;
  copy.traverse((o) => { if ((o as THREE.SkinnedMesh).isSkinnedMesh && o.visible && o.name !== 'Strap') all.push(o as THREE.SkinnedMesh); });
  // Everything as it stands now, flat: red the left arm, green the right (bright below the elbow), blue the things it carries.
  const trunk: THREE.Vector3[][] = [], held: THREE.Vector3[][] = [], own = new Map<string, THREE.Vector3[]>(), whole: THREE.Mesh[] = [], alone = new Map<string, THREE.Mesh[]>();
  const put = (k: string, m: THREE.Mesh) => { (alone.get(k) ?? alone.set(k, []).get(k)!).push(m); };
  for (const m of all) {
    m.skeleton.update();
    const g = m.geometry, n = g.getAttribute('position').count, at = place(m, Array.from({ length: n }, () => new THREE.Vector3())), colour = new Float32Array(n * 3), I = g.getAttribute('skinIndex'), W = g.getAttribute('skinWeight'), thing = /^(Weapon|Shield|Gear|Kept)/.exec(m.name)?.[0] ? m.name : null, idx = g.index ? Array.from(g.index.array) : Array.from({ length: n }, (_, i) => i);
    const kind = at.map((_, i) => { let c = 0; for (let k = 1; k < 4; k++) if (W.getComponent(i, k) > W.getComponent(i, c)) c = k; const b = m.skeleton.bones[I.getComponent(i, c)]?.name ?? ''; return /^(lowerarm|hand)/.test(b) ? (/L$/.test(b) ? 1 : 2) : /^upperarm/.test(b) ? 3 : 0; });
    if (thing) { things.push(thing); own.set(thing, at); }
    for (let i = 0; i < n; i++) if (thing) colour[i * 3 + 2] = things.length * 24 / 255; else if (kind[i] === 1) colour[i * 3] = 1; else if (kind[i] === 2) colour[i * 3 + 1] = 1;
    const shape = new THREE.BufferGeometry(); shape.setAttribute('position', new THREE.BufferAttribute(Float32Array.from(at.flatMap((p) => p.toArray())), 3)); shape.setAttribute('color', new THREE.BufferAttribute(colour, 3)); shape.setIndex(idx);
    whole.push(new THREE.Mesh(shape, flat));
    if (thing) put(thing, new THREE.Mesh(shape, flat));
    for (let i = 0; i < idx.length; i += 3) { const t = [idx[i], idx[i + 1], idx[i + 2]]; if (thing) { if (/^(Weapon|Shield)/.test(thing)) held.push(t.map((v) => at[v])); } else if (t.every((v) => kind[v] === 0)) trunk.push(t.map((v) => at[v])); }
    if (!thing) for (const s of [1, 2]) { const part = idx.filter((_, i) => { const t = i - i % 3; return [0, 1, 2].every((o) => kind[idx[t + o]] === s); }); if (part.length > 0) { const only = shape.clone(); only.setIndex(part); put(s === 1 ? 'armL' : 'armR', new THREE.Mesh(only, flat)); } }
  }
  const best = new Map<string, { share: number; size: number }>(), mid = unit.group.position.clone().setY(unit.group.position.y + 0.06 + T * 0.55), r = T * 1.05;
  Object.assign(eye, { left: -r, right: r, top: r, bottom: -r, near: 0.1, far: 40 }); eye.updateProjectionMatrix();
  const count = (): Map<string, number> => {
    renderer.setRenderTarget(target2); renderer.setScissorTest(false); renderer.setViewport(0, 0, SIDE, SIDE); renderer.clear(); renderer.render(stage, eye); renderer.readRenderTargetPixels(target2, 0, 0, SIDE, SIDE, pixels); renderer.setRenderTarget(null);
    const c = new Map<string, number>(), add = (k: string) => c.set(k, (c.get(k) ?? 0) + 1);
    for (let i = 0; i < pixels.length; i += 4) { if (pixels[i + 2] > 12) add(things[Math.round(pixels[i + 2] / 24) - 1]); else if (pixels[i] > 128) add('armL'); else if (pixels[i + 1] > 128) add('armR'); }
    return c;
  };
  for (const pitch of [12, 48]) for (let yaw = 0; yaw < 360; yaw += apart) {
    const a = yaw * Math.PI / 180 + unit.pivot.rotation.y, p = pitch * Math.PI / 180;
    eye.position.set(mid.x + Math.sin(a) * Math.cos(p) * 15, mid.y + Math.sin(p) * 15, mid.z + Math.cos(a) * Math.cos(p) * 15); eye.lookAt(mid);
    stage.clear(); stage.add(...whole); const shown = count();
    for (const [k, meshes] of alone) { stage.clear(); stage.add(...meshes); const full = count().get(k) ?? 0, part = shown.get(k) ?? 0, size = part * (2 * r / SIDE) ** 2 / (T * T) * 1000, had = best.get(k); if (full > 3) { const share = Math.min(1, part / full); if (!had || share * Math.sqrt(size) > had.share * Math.sqrt(had.size)) best.set(k, { share, size }); } }
  }
  const near = (points: THREE.Vector3[], tris: THREE.Vector3[][]): number => { const tri = new THREE.Triangle(), q = new THREE.Vector3(); let d = Infinity; const step = Math.max(1, Math.floor(points.length / 400)); for (let i = 0; i < points.length; i += step) for (const [a, b, c] of tris) { if (a.distanceTo(points[i]) > d + 0.3) continue; tri.set(a, b, c).closestPointToPoint(points[i], q); d = Math.min(d, q.distanceTo(points[i])); } return d / T * 1000; };
  for (const [k, b] of best) out.push({ part: k, ...b, off: /^(Gear|Kept)/.test(k) ? near(own.get(k)!, trunk) : null, at: 0 });
  // The off hand on a weapon in both.
  if (unit.rig!.mover.profile.carriage.two && held.length > 0) for (const k of ['armL', 'armR']) { const o = out.find((x) => x.part === k), tips = alone.get(k); if (o && tips) { const j = unit.rig!.mover.pointing(k === 'armL' ? 0 : 1).at; o.off = near([j], held); } }
  for (const m of whole) m.geometry.dispose(); for (const l of alone.values()) for (const m of l) m.geometry.dispose();
  return out;
}

const bonesOf = (u: Unit): THREE.Object3D[] => { const all: THREE.Object3D[] = []; u.copy.traverse((o) => { if ((o as THREE.Bone).isBone) all.push(o); }); return all; };

/** The worst jump of a motion: how far (inches) a bone is from where the frames on either side of it would have it, at 60 a
 *  second, and when. A quick blow stays under a tenth of the figure's height; a pose that pops does not. */
function snap(what: string, scale = 2): { by: number; bone: string; at: number } {
  const length = begin(what, scale), t0 = clock, r = { by: 0, bone: '', at: 0 };
  let one: THREE.Vector3[] = [], two: THREE.Vector3[] = [];
  for (let t = 0; t <= length + 0.3; t += 1 / 60) {
    tick(t0 + t); unit.group.updateMatrixWorld(true);
    const bones = bonesOf(unit).filter((b) => !/^(skirt|loose)/.test(b.name)), now = bones.map((b) => new THREE.Vector3().setFromMatrixPosition(b.matrixWorld));
    if (two.length > 0) now.forEach((p, i) => { const by = p.clone().add(two[i]).multiplyScalar(0.5).distanceTo(one[i]); if (by > r.by) { r.by = by; r.bone = bones[i].name; r.at = t / length; } });
    two = one; one = now;
  }
  return r;
}

/** The ground at a place of a scene (those with heights go straight up the table); null by a wall or an edge. */
function groundOf(what: string): (z: number) => number | null {
  const beat = SCENES[what]().beats.find((b) => b.heights), h = beat?.heights;
  if (!beat || !h) return () => 0.06;
  return (z) => {
    const d = z - beat.from!.y;
    for (let i = 1; i < h.length; i++) if (Math.abs(h[i].y - h[i - 1].y) > (h[i].x - h[i - 1].x) * 1.5 && d > h[i - 1].x - 0.5 && d < h[i].x + 0.5) return null;
    for (let i = 1; i < h.length; i++) if (d <= h[i].x) return 0.06 + h[i - 1].y + (h[i].y - h[i - 1].y) * Math.max(0, (d - h[i - 1].x) / (h[i].x - h[i - 1].x));
    return 0.06 + h[h.length - 1].y;
  };
}

/** The faults an animator looks for, on the pose as it is played, 60 times a second:
 *  seam: the largest jump of a bone as the motion begins and as it gives way to standing (inches);
 *  hover, below: a foot (or a forepaw) that stands still while the body goes on, how far over the ground (the middle one of
 *  those moments) and how far under it (the worst); planted: in how many moments one was seen standing;
 *  twin: how alike the hands move as mirror images (1: the same at the same moment; null: they hardly move);
 *  spread: between the first and the last of hips, chest, head and hands to be at its quickest (frames of 1/60 s; 0: all in step);
 *  steps: how many times a second a foot comes down. */
function audit(what: string): { seam: number; hover: number; below: number; planted: number; twin: number | null; spread: number; steps: number } {
  const list = skins(), stood = unit.group.position.y, ground = groundOf(what), fours = unit.rig!.mover.build.b.gait === 'fours';
  const ends = fours ? ['footL', 'footR', 'handL', 'handR'] : ['footL', 'footR'], parts = ['hips', 'chest', 'head', 'handL', 'handR'];
  // The soles: of what hangs mostly on the bone, the lowest part at rest.
  const soles = ends.map((name) => {
    const found: [Skin, number][] = [];
    for (const s of list) { if (/Weapon|Gear/.test(s.name)) continue; const I = s.mesh.geometry.getAttribute('skinIndex'), W = s.mesh.geometry.getAttribute('skinWeight'); for (let i = 0; i < s.at.length; i++) for (let c = 0; c < 4; c++) if (W.getComponent(i, c) > 0.5 && s.mesh.skeleton.bones[I.getComponent(i, c)].name === name) found.push([s, i]); }
    const low = Math.min(...found.map(([s, i]) => s.at[i].y));
    return { found: found.filter(([s, i]) => s.at[i].y < low + 0.03 * unit.tall), rest: low };
  });
  const length = begin(what, 2), t0 = clock;
  const bones = bonesOf(unit), track: Record<string, THREE.Vector3[]> = {}, feet: { x: number; z: number; low: number }[][] = ends.map(() => []), body: THREE.Vector3[] = [], all: THREE.Vector3[][] = [];
  const watched = bones.filter((b) => !/^(skirt|loose)/.test(b.name));
  for (let t = 0; t <= length + 0.4; t += 1 / 60) {
    tick(t0 + t); unit.group.updateMatrixWorld(true);
    body.push(unit.group.position.clone()); all.push(watched.map((b) => new THREE.Vector3().setFromMatrixPosition(b.matrixWorld)));
    for (const n of parts) { const b = bones.find((x) => x.name === n); if (b) (track[n] ??= []).push(unit.pivot.worldToLocal(new THREE.Vector3().setFromMatrixPosition(b.matrixWorld))); }
    for (const s of list) { s.mesh.skeleton.update(); place(s.mesh, s.at); }
    soles.forEach((f, k) => { let x = 0, z = 0, low = Infinity; for (const [s, i] of f.found) { const p = s.at[i]; x += p.x; z += p.z; low = Math.min(low, p.y); } feet[k].push({ x: x / f.found.length, z: z / f.found.length, low }); });
  }
  const staged = SCENES[what]().beats, glide = staged.find((b) => b.kind === 'Glide'), beats = glide ? [glide] : staged, from = Math.min(...beats.map((b) => b.start), Infinity) * 2, till = Math.max(...beats.map((b) => b.start + b.seconds), -Infinity) * 2;
  let seam = 0;
  for (let i = 1; i < all.length - 1; i++) if (Math.min(Math.abs(i / 60 - from), Math.abs(i / 60 - till)) < 0.05) all[i].forEach((p, k) => { seam = Math.max(seam, all[i - 1][k].clone().add(all[i + 1][k]).multiplyScalar(0.5).distanceTo(p)); });
  const over: number[] = []; let below = 0, downs = 0;
  feet.forEach((f, k) => { let was = false; for (let i = 1; i < f.length; i++) {
    const g = ground(f[i].z); if (g === null || !isFinite(f[i].low)) { was = false; continue; }
    const at = f[i].low - g - (soles[k].rest - stood - 0.06), go = Math.hypot(body[i].x - body[i - 1].x, body[i].z - body[i - 1].z), own = Math.hypot(f[i].x - f[i - 1].x, f[i].z - f[i - 1].z);
    below = Math.max(below, -at);
    const stands = go > 0.02 && own < go * 0.25; if (stands) { over.push(at); if (!was) downs++; } was = stands;
  } });
  over.sort((a, b) => a - b);
  const speeds = (v: THREE.Vector3[] | undefined) => (v ?? []).slice(1).map((p, i) => p.distanceTo(v![i])), l = track.handL ?? [], r = track.handR ?? [];
  // Mirror images: the step each takes, one of them turned over.
  let same = 0, ll = 0, rr = 0;
  for (let i = 1; i < Math.min(l.length, r.length); i++) { const a = l[i].clone().sub(l[i - 1]), b = r[i].clone().sub(r[i - 1]); b.x = -b.x; same += a.dot(b); ll += a.lengthSq(); rr += b.lengthSq(); }
  const peaks = parts.map((n) => speeds(track[n])).filter((v) => v.length > 0 && Math.max(...v) > 0.002).map((v) => v.indexOf(Math.max(...v)));
  return { seam, hover: over.length ? over[over.length >> 1] : 0, below, planted: over.length, twin: ll > 1e-4 && rr > 1e-4 ? same / Math.sqrt(ll * rr) : null, spread: peaks.length > 1 ? Math.max(...peaks) - Math.min(...peaks) : 0, steps: isFinite(till) ? downs / (ends.length / 2) / (till - from) : 0 };
}

/** Every bone of the figure at 30 moments a second: place and turn in the world, rounded; and the group's own place. */
function record(what: string, scale = 2): number[] {
  const length = begin(what, scale), t0 = clock, out: number[] = [], p = new THREE.Vector3(), q = new THREE.Quaternion(), s = new THREE.Vector3();
  const n = Math.ceil(length * 30);
  for (let i = 0; i <= n + 8; i++) {   // (a little past the end: it has to come to rest)
    tick(t0 + i / 30); unit.group.updateMatrixWorld(true);
    for (const b of bonesOf(unit)) { b.matrixWorld.decompose(p, q, s); out.push(...[p.x, p.y, p.z, q.x, q.y, q.z, q.w].map((v) => Math.round(v * 1e4) / 1e4)); }
  }
  return out;
}

/** The falls need the rules engine's solver. */
async function host(): Promise<void> {
  const h = await loadHost(new URL('/', location.href).href, () => {});
  const table = await h.GameStart('ranged', 1);   // a body falls on a table
  if (table !== 'ok') throw new Error(table);
  animator.simulate = (model, joints, ground, push, height, hit, down) => { const text = h.RagdollFall(model, joints, ground, push[0], push[1], push[2], height, hit, down); return !text || text.startsWith('ERROR') ? null : JSON.parse(text) as number[]; };
}

/** Thousandths of a second of script a posed figure costs in one frame of a motion (no drawing). */
function cost(what: string): number {
  const length = begin(what, 2), t0 = clock; let n = 0;
  const start = performance.now();
  for (let r = 0; r < 4; r++) { for (let t = 0; t < length; t += 1 / 60, n++) tick(t0 + t); begin(what, 2); }
  return (performance.now() - start) / n;
}

Object.assign(window, { bench: { kit, clear, worst, load, sheet, measure, audit, snap, record, host, cost, animator, scenes: Object.keys(SCENES), get unit() { return unit; }, png: () => renderer.domElement.toDataURL('image/png') } });
