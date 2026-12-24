import * as THREE from 'three';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { clone as cloneSkinned } from 'three/examples/jsm/utils/SkeletonUtils.js';
import { psxMaterial } from '../src/psx';
import { Rig, J } from '../src/rig';
import { Animator, type Unit } from '../src/animation';
import { loadHost } from '../src/host';
import { SCENES } from './scenes';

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
scene.add(grid, floor);
let clock = 100;
const animator = new Animator(scene, () => clock);
const loader = new GLTFLoader();
const camera = new THREE.PerspectiveCamera(24, 1, 0.1, 200);
let unit: Unit, target: Unit, shown: THREE.Object3D;

async function make(id: string, file: string, height: number, x: number, y: number, yaw: number): Promise<Unit> {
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
  const box = new THREE.Box3().setFromObject(root), size = box.getSize(new THREE.Vector3()), tall = height * FIGURE_SCALE, k = tall / size.y;
  const group = new THREE.Group(), pivot = new THREE.Group(), copy = cloneSkinned(root);
  group.position.set(x, 0, y); pivot.position.y = 0.06; pivot.rotation.y = yaw; copy.scale.setScalar(k); copy.position.y = -box.min.y * k;
  group.add(pivot); pivot.add(copy); scene.add(group);
  return { id, group, pivot, copy, x, y, standing: 0, yaw, lying: false, standY: -box.min.y * k, lyingY: 0.2, lyingZ: tall * 0.45, tall, rig: Rig.of(copy, file), frames: null, fallen: false };
}

async function load(file: string, height: number): Promise<{ rigged: boolean; gun: boolean }> {
  if (unit) { scene.remove(unit.group, target.group); }
  animator.reset();
  unit = await make('a', file, height, 0, 0, 0);
  target = await make('b', 'units/rifleman.glb', 1.19, 0, 6, Math.PI);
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
  unit.x = a?.x ?? 0; unit.y = a?.y ?? 0; unit.yaw = 0; target.x = b?.x ?? 0; target.y = b?.y ?? 5; target.yaw = Math.PI;
  unit.lying = !!a?.lying; unit.fallen = !!a?.fallen; unit.frames = null;
  shown = (staged.who === 'b' ? target : unit).group;
  animator.timeScale = scale; animator.idle = true;
  animator.schedule({ skip: false, length: staged.length, beats: staged.beats.map((x) => ({ ...x })) });
  animator.bind(new Map([['a', unit], ['b', target]]));
  return staged.length * scale;
}

/** Frames of a motion side by side; view: degrees round the figure (0 from its front, 90 from its left). */
function sheet(what: string, o: { scale?: number; frames?: number; view?: number; cell?: number; wide?: number; from?: number; to?: number; pitch?: number; follow?: boolean; columns?: number } = {}): void {
  const n = o.frames ?? 8, cell = o.cell ?? 230, columns = o.columns ?? n, rows = Math.ceil(n / columns), length = begin(what, o.scale ?? 2), t0 = clock;
  renderer.setSize(cell * columns, cell * rows); renderer.setScissorTest(true);
  const from = (o.from ?? 0) * length, to = (o.to ?? 1) * length, turn = (o.view ?? 60) * Math.PI / 180, pitch = (o.pitch ?? 12) * Math.PI / 180;
  // Real time in between, so whatever is left over from the frame before is as it would be.
  let t = 0;
  for (let i = 0; i < n; i++) {
    const until = from + (to - from) * (n === 1 ? 0 : i / (n - 1));
    for (; t < until; t += 1 / 60) { clock = t0 + t; animator.frame(); }
    clock = t0 + until; animator.frame();
    const p = shown.position, r = unit.tall * (o.wide ?? 1.7), d = r / 2 / Math.tan(12 * Math.PI / 180);
    const look = new THREE.Vector3(o.follow === false ? 0 : p.x, unit.tall * 0.52, o.follow === false ? 1 : p.z);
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
    if (/Body/.test(name)) for (const s of [0, 1]) at.forEach((p, i) => { const j = (J.FootL + s) * 3; if (p.y < unit.standing + 0.06 + 0.035 * unit.tall && Math.hypot(p.x - joints[j], p.z - joints[j + 2]) < 0.16 * unit.tall) feet[s].push(i); });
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
function measure(what: string, o: { scale?: number } = {}): { pull: number; where: string; torn: number; slide: number; sink: number; worst: number } {
  const list = skins(), length = begin(what, o.scale ?? 2), t0 = clock, ground = unit.standing + 0.06;
  const r = { pull: 0, where: '', torn: 0, slide: 0, sink: 0, worst: 0 };
  let slid = 0, moved = 0; const last: (THREE.Vector3 | null)[] = [null, null]; let was: THREE.Vector3 | null = null;
  for (let t = 0; t <= length; t += 1 / 60) {
    clock = t0 + t; animator.frame(); unit.group.updateMatrixWorld(true);
    let torn = 0;
    for (const s of list) {
      s.mesh.skeleton.update(); place(s.mesh, s.at);
      for (let i = 0; i < s.rest.length; i++) { const pull = s.at[s.ends[i * 2]].distanceTo(s.at[s.ends[i * 2 + 1]]) - s.rest[i]; if (pull > unit.tall / 16) torn++; if (pull > r.pull) { r.pull = pull; r.where = `${s.name}@${(t / length).toFixed(2)}`; } }
      for (const side of [0, 1]) if (s.feet[side].length > 0) {
        let low = Infinity; const mid = new THREE.Vector3();
        for (const i of s.feet[side]) { low = Math.min(low, s.at[i].y); mid.add(s.at[i]); }
        mid.divideScalar(s.feet[side].length);
        r.sink = Math.max(r.sink, ground - low);
        const down = low < ground + 0.012 * unit.tall;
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
  for (let t = 0; t <= at * length; t += 1 / 60) { clock = t0 + t; animator.frame(); }
  unit.group.updateMatrixWorld(true);
  for (const s of list) {
    s.mesh.skeleton.update(); place(s.mesh, s.at);
    const g = s.mesh.geometry, P = g.getAttribute('position'), I = g.getAttribute('skinIndex'), W = g.getAttribute('skinWeight');
    const say = (i: number) => `(${P.getX(i).toFixed(2)} ${P.getY(i).toFixed(2)} ${P.getZ(i).toFixed(2)}) ` + [0, 1, 2, 3].filter((c) => W.getComponent(i, c) > 0.01).map((c) => `${s.mesh.skeleton.bones[I.getComponent(i, c)].name}:${W.getComponent(i, c).toFixed(2)}`).join('+');
    for (let i = 0; i < s.rest.length; i++) { const a = s.ends[i * 2], b = s.ends[i * 2 + 1], pull = s.at[a].distanceTo(s.at[b]) - s.rest[i]; if (pull > 0.08) found.push([pull, `${pull.toFixed(2)} ${s.name} ${say(a)}  |  ${say(b)}`]); }
  }
  return found.sort((a, b) => b[0] - a[0]).slice(0, o.n ?? 12).map((f) => f[1]);
}

/** The least room (inches) between what is held (the Weapon parts) and the head, at rest and over a motion, and when. */
function clear(what: string): { rest: number; least: number; at: number } | null {
  const list = skins(), head: [Skin, number][] = [], held: [Skin, number][] = [];
  for (const s of list) {
    const I = s.mesh.geometry.getAttribute('skinIndex'), W = s.mesh.geometry.getAttribute('skinWeight');
    for (let i = 0; i < s.at.length; i++) {
      let most = 0; for (let c = 1; c < 4; c++) if (W.getComponent(i, c) > W.getComponent(i, most)) most = c;
      const bone = s.mesh.skeleton.bones[I.getComponent(i, most)].name;
      if (/^head/.test(bone)) head.push([s, i]); else if (/Weapon/.test(s.name) && /^hand/.test(bone)) held.push([s, i]);
    }
  }
  if (head.length === 0 || held.length === 0) return null;
  const least = () => { let d = Infinity; for (const [s, i] of head) for (const [w, j] of held) d = Math.min(d, s.at[i].distanceToSquared(w.at[j])); return Math.sqrt(d); };
  const r = { rest: least(), least: Infinity, at: 0 }, length = begin(what, 2), t0 = clock;
  for (let t = 0; t <= length; t += 1 / 30) {
    clock = t0 + t; animator.frame(); unit.group.updateMatrixWorld(true);
    for (const s of list) { s.mesh.skeleton.update(); place(s.mesh, s.at); }
    const d = least(); if (d < r.least) { r.least = d; r.at = t / length; }
  }
  return r;
}

/** Every bone of the figure at 30 moments a second: place and turn in the world, rounded; and the group's own place. */
function record(what: string, scale = 2): number[] {
  const length = begin(what, scale), t0 = clock, out: number[] = [], p = new THREE.Vector3(), q = new THREE.Quaternion(), s = new THREE.Vector3();
  const bones: THREE.Object3D[] = [];
  unit.copy.traverse((o) => { if ((o as THREE.Bone).isBone) bones.push(o); });
  const n = Math.ceil(length * 30);
  for (let i = 0; i <= n + 8; i++) {   // (a little past the end: it has to come to rest)
    clock = t0 + i / 30; animator.frame(); unit.group.updateMatrixWorld(true);
    for (const b of bones) { b.matrixWorld.decompose(p, q, s); out.push(...[p.x, p.y, p.z, q.x, q.y, q.z, q.w].map((v) => Math.round(v * 1e4) / 1e4)); }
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
  for (let r = 0; r < 4; r++) { for (let t = 0; t < length; t += 1 / 60, n++) { clock = t0 + t; animator.frame(); } begin(what, 2); }
  return (performance.now() - start) / n;
}

Object.assign(window, { bench: { clear, worst, load, sheet, measure, record, host, cost, animator, scenes: Object.keys(SCENES), get unit() { return unit; }, png: () => renderer.domElement.toDataURL('image/png') } });
