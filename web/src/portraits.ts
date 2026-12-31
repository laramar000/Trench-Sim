import * as THREE from 'three';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { chestOf, loadOf, modelsOf } from './anim/loadout';
import { regrip } from './anim/regrip';
import { psxMaterial } from './psx';

// A still picture of each figure with what it carries for the roster builder, drawn once from the same files and shader as the table.
const base = new URL(import.meta.env.BASE_URL, document.baseURI).href;
const made = new Map<string, Promise<string | null>>();
let renderer: THREE.WebGLRenderer | null = null;
let catalog: Promise<Record<string, { file?: string; height?: number } | string>> | null = null;
const chests = new Map<string, Promise<THREE.Group>>();
let queue: Promise<unknown> = Promise.resolve();

async function file(name: string): Promise<THREE.Group> {
  const root = (await new GLTFLoader().loadAsync(`${base}assets/${name}`)).scene;
  root.traverse((o) => {
    if (!(o instanceof THREE.Mesh)) return;
    const source = o.material as THREE.MeshStandardMaterial;
    const material = psxMaterial({ texture: source.map, shaded: !!o.geometry.getAttribute('color') });
    if (!o.name) o.name = o.parent?.name ?? '';
    if (o.name.startsWith('Accent') || o.parent?.name.startsWith('Accent')) (material.uniforms.albedo_colour.value as THREE.Vector4).set(0.33, 0.09, 0.08, 1);
    o.material = material;
    o.frustumCulled = false;
  });
  root.updateMatrixWorld(true);
  root.traverse((o) => { if ((o as THREE.SkinnedMesh).isSkinnedMesh) (o as THREE.SkinnedMesh).skeleton.update(); });
  const box = new THREE.Box3().setFromObject(root), size = box.getSize(new THREE.Vector3());
  root.userData.box = { minY: box.min.y, sizeY: size.y, sizeZ: size.z };
  return root;
}

async function draw(unit: string, arms: string[]): Promise<string | null> {
  catalog ??= fetch(`${base}assets/catalog.json`).then(async (r) => (await r.json()).entries);
  const entries = await catalog!;
  const entry = entries[`unit:${unit}`] ?? entries['unit:default'];
  if (typeof entry !== 'object' || !entry.file) return null;
  const load = loadOf(entry.file, entry.height ?? 1.1, arms);
  let root = await file(load?.file ?? entry.file);
  if (load) {   // (its weapons in its hands, as on the table)
    const armoury = new Map<string, THREE.Mesh>();
    for (const f of new Set(modelsOf(load).map(chestOf))) (await (chests.get(f) ?? chests.set(f, file(f)).get(f)!)).traverse((o) => { if (o instanceof THREE.Mesh) armoury.set(o.name, o); });
    root = regrip(root, load, 0, armoury);
  }
  renderer ??= new THREE.WebGLRenderer({ antialias: true, alpha: true, preserveDrawingBuffer: true });
  renderer.setSize(360, 480, false);
  const scene = new THREE.Scene();
  scene.add(root);
  root.updateMatrixWorld(true);
  const camera = new THREE.OrthographicCamera(-1, 1, 1, -1, -40, 40);
  camera.position.set(1.7, 0.9, 4.6);
  camera.lookAt(0, 0, 0);
  camera.updateMatrixWorld();
  // Framed by what is seen of it from there: a long gun held towards the eye takes little room.
  const seen = new THREE.Box3(), v = new THREE.Vector3();
  root.traverse((o) => {
    if (!(o instanceof THREE.Mesh)) return;
    for (let i = 0; i < o.geometry.getAttribute('position').count; i++) seen.expandByPoint(o.getVertexPosition(i, v).applyMatrix4(o.matrixWorld).applyMatrix4(camera.matrixWorldInverse));
  });
  const size = seen.getSize(new THREE.Vector3()), mid = seen.getCenter(new THREE.Vector3()); let half = Math.max(size.y * 0.52, size.x * 0.52 * (4 / 3));
  // A long low hound is shown by its head: the card's window would otherwise hold only its ribs.
  const head = entry.file === 'units/plague-hound.glb' ? root.getObjectByName('Helmet') : undefined;
  if (head instanceof THREE.Mesh) {
    const face = new THREE.Box3();
    for (let i = 0; i < head.geometry.getAttribute('position').count; i++) face.expandByPoint(head.getVertexPosition(i, v).applyMatrix4(head.matrixWorld).applyMatrix4(camera.matrixWorldInverse));
    half = face.getSize(v).y * 0.95; face.getCenter(mid); mid.y -= half * 0.35;
  }
  camera.left = mid.x - half * 0.75; camera.right = mid.x + half * 0.75; camera.top = mid.y + half; camera.bottom = mid.y - half;
  camera.updateProjectionMatrix();
  renderer.render(scene, camera);
  return renderer.domElement.toDataURL('image/png');
}

// One at a time: the figures share one hidden canvas.
export function portrait(unit: string, arms: string[]): Promise<string | null> {
  const key = [unit, ...arms].join(' ');
  let p = made.get(key);
  if (!p) {
    p = queue.then(() => draw(unit, arms)).catch(() => null);
    queue = p;
    made.set(key, p);
  }
  return p;
}
