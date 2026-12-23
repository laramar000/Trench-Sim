import * as THREE from 'three';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { psxMaterial } from './psx';

// A still picture of each figure for the roster builder, drawn once from the same file and shader as the table.
const base = new URL(import.meta.env.BASE_URL, document.baseURI).href;
const made = new Map<string, Promise<string | null>>();
let renderer: THREE.WebGLRenderer | null = null;
let catalog: Promise<Record<string, { file?: string } | string>> | null = null;
let queue: Promise<unknown> = Promise.resolve();

async function draw(unit: string): Promise<string | null> {
  catalog ??= fetch(`${base}assets/catalog.json`).then(async (r) => (await r.json()).entries);
  const entries = await catalog!;
  const entry = entries[`unit:${unit}`] ?? entries['unit:default'];
  if (typeof entry !== 'object' || !entry.file) return null;
  const root = (await new GLTFLoader().loadAsync(`${base}assets/${entry.file}`)).scene;
  root.traverse((o) => {
    if (!(o instanceof THREE.Mesh)) return;
    const source = o.material as THREE.MeshStandardMaterial;
    const material = psxMaterial({ texture: source.map, shaded: !!o.geometry.getAttribute('color') });
    if (o.name.startsWith('Accent') || o.parent?.name.startsWith('Accent')) (material.uniforms.albedo_colour.value as THREE.Vector4).set(0.33, 0.09, 0.08, 1);
    o.material = material;
    o.frustumCulled = false;
  });
  renderer ??= new THREE.WebGLRenderer({ antialias: true, alpha: true, preserveDrawingBuffer: true });
  renderer.setSize(360, 480, false);
  const scene = new THREE.Scene();
  scene.add(root);
  root.updateMatrixWorld(true);
  const box = new THREE.Box3().setFromObject(root), size = box.getSize(new THREE.Vector3()), mid = box.getCenter(new THREE.Vector3());
  const half = Math.max(size.y * 0.54, Math.max(size.x, size.z) * 0.54 * (4 / 3));
  const camera = new THREE.OrthographicCamera(-half * 0.75, half * 0.75, half, -half, 0.01, 40);
  camera.position.set(mid.x + 1.7, mid.y + 0.9, mid.z + 4.6);
  camera.lookAt(mid);
  renderer.render(scene, camera);
  return renderer.domElement.toDataURL('image/png');
}

// One at a time: the figures share one hidden canvas.
export function portrait(unit: string): Promise<string | null> {
  let p = made.get(unit);
  if (!p) {
    p = queue.then(() => draw(unit)).catch(() => null);
    queue = p;
    made.set(unit, p);
  }
  return p;
}
