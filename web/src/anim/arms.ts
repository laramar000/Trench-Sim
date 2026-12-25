import * as THREE from 'three';
import { psxMaterial } from '../psx';

// The small things a shot or a throw needs that no figure's file has: the flash at a muzzle, a bullet's streak, a spent case,
// a shell in flight, a grenade, and a plain gun for one who fires one its figure does not show. All point along +z.

const shapes = new Map<string, THREE.BufferGeometry>(), looks = new Map<string, THREE.Material>();
const shape = (name: string, make: () => THREE.BufferGeometry): THREE.BufferGeometry => { let g = shapes.get(name); if (!g) shapes.set(name, g = make()); return g; };
const plain = (colour: number): THREE.Material => { const k = `c${colour}`; let m = looks.get(k); if (!m) looks.set(k, m = psxMaterial({ colour: new THREE.Color(colour), texture: null, shaded: false })); return m; };

/** Painted texels: the flash's tongue (long, ragged, white at its root) seen from the side, and its star seen from ahead. */
function paint(w: number, h: number, at: (x: number, y: number, i: number) => [number, number]): THREE.DataTexture {
  const data = new Uint8Array(w * h * 4);
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const [on, hot] = at((x + 0.5) / w, (y + 0.5) / h * 2 - 1, x * 7 + y * 3);
    data.set([255, 150 + 100 * hot, 50 + 170 * hot, 255 * on], (y * w + x) * 4);
  }
  const t = new THREE.DataTexture(data, w, h, THREE.RGBAFormat);
  t.colorSpace = THREE.SRGBColorSpace; t.needsUpdate = true;
  return t;
}
const flare = (map: THREE.Texture): THREE.MeshBasicMaterial => new THREE.MeshBasicMaterial({ map, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, side: THREE.DoubleSide });
let tongue: THREE.DataTexture | null = null, star: THREE.DataTexture | null = null;

/** A flash one inch long, its root at the origin: two crossed tongues and a star across them. Its own materials (it fades). */
export function flash(turn: number): THREE.Group {
  tongue ??= paint(24, 12, (x, y, i) => { const d = Math.abs(y), width = Math.sin(Math.PI * Math.min(1, 0.14 + x * 0.9)) * (0.85 - x * 0.45) + (i % 5 === 0 ? 0.14 : 0); return [d < width ? 1 - x * 0.35 : 0, d < width * 0.45 && x < 0.6 ? 1 : d < width * 0.75 ? 0.4 : 0]; });
  star ??= paint(16, 16, (x, y, i) => { const u = x * 2 - 1, r = Math.hypot(u, y), a = Math.atan2(y, u), reach = 0.34 + 0.6 * Math.pow(Math.abs(Math.cos(a * 2.5 + 0.4)), 6) + (i % 7 === 0 ? 0.08 : 0); return [r < reach ? 1 - r * 0.5 : 0, r < reach * 0.45 ? 1 : 0.25]; });
  const g = new THREE.Group(), side = flare(tongue), front = flare(star);
  for (const i of [0, 1]) { const m = new THREE.Mesh(shape('tongue', () => new THREE.PlaneGeometry(1, 0.42).translate(0.5, 0, 0).rotateY(-Math.PI / 2)), side); m.rotation.z = turn + i * Math.PI / 2; g.add(m); }
  const m = new THREE.Mesh(shape('star', () => new THREE.PlaneGeometry(0.62, 0.62)), front); m.position.z = 0.1; m.rotation.z = turn; g.add(m);
  return g;
}
export function fade(o: THREE.Object3D, k: number): void {
  o.traverse((c) => { const m = (c as THREE.Mesh).material as THREE.MeshBasicMaterial | undefined; if (m && 'opacity' in m) m.opacity = k; });
}

/** A bullet's streak along y, bright at its head (+y) and gone at its tail, one inch long. */
export function streak(): THREE.Mesh {
  const made = new THREE.Mesh(shape('streak', () => {
    const g = new THREE.CylinderGeometry(0.022, 0.004, 1, 5, 4), at = g.getAttribute('position'), c = new Float32Array(at.count * 3);
    for (let i = 0; i < at.count; i++) { const k = Math.pow(at.getY(i) + 0.5, 1.6); c.set([k, k * 0.86, k * 0.55], i * 3); }
    g.setAttribute('color', new THREE.BufferAttribute(c, 3));
    return g;
  }), looks.get('streak') ?? new THREE.MeshBasicMaterial({ vertexColors: true, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending }));
  looks.set('streak', made.material as THREE.Material);
  made.visible = false;
  return made;
}

export const spent = (hull: boolean): THREE.Object3D => new THREE.Mesh(shape(hull ? 'hull' : 'brass', () => new THREE.CylinderGeometry(hull ? 0.016 : 0.011, hull ? 0.016 : 0.013, hull ? 0.06 : 0.055, 5).rotateX(Math.PI / 2)), plain(hull ? 0x7a2a20 : 0xa8843c));

const box = (w: number, h: number, l: number, y: number, z: number, colour: number): THREE.Mesh => { const m = new THREE.Mesh(shape(`${w},${h},${l}`, () => new THREE.BoxGeometry(w, h, l)), plain(colour)); m.position.set(0, y, z); return m; };
export function shell(): THREE.Group {
  const g = new THREE.Group(), body = new THREE.Mesh(shape('shell', () => new THREE.CylinderGeometry(0.045, 0.045, 0.16, 6).rotateX(Math.PI / 2)), plain(0x3a3c34)), nose = new THREE.Mesh(shape('nose', () => new THREE.ConeGeometry(0.045, 0.08, 6).rotateX(Math.PI / 2)), plain(0x6a5a34));
  nose.position.z = 0.12; g.add(body, nose);
  return g;
}
/** A stick grenade, held at the middle of its handle. */
export function grenade(): THREE.Group {
  const g = new THREE.Group(), stick = new THREE.Mesh(shape('stick', () => new THREE.CylinderGeometry(0.014, 0.017, 0.2, 5).rotateX(Math.PI / 2)), plain(0x6a5236)), head = new THREE.Mesh(shape('can', () => new THREE.CylinderGeometry(0.045, 0.045, 0.1, 7).rotateX(Math.PI / 2)), plain(0x34362c));
  head.position.z = 0.13; g.add(stick, head);
  return g;
}
/** A barbed dart with the chain it is thrown by running out behind it. */
export function dart(): THREE.Group {
  const g = new THREE.Group(), point = new THREE.Mesh(shape('dart', () => new THREE.ConeGeometry(0.05, 0.2, 4).rotateX(Math.PI / 2)), plain(0x55585a));
  point.position.z = 0.1; g.add(point);
  for (let i = 0; i < 14; i++) { const l = new THREE.Mesh(shape('link', () => new THREE.BoxGeometry(0.03, 0.012, 0.05)), plain(0x44474a)); l.position.z = -0.03 - i * 0.055; l.rotation.z = (i % 2) * Math.PI / 2; g.add(l); }
  return g;
}
/** An arrow in flight, its point along +z: shaft, barbed head and two crossed flights. */
export function arrow(): THREE.Group {
  const g = new THREE.Group(), part = (name: string, make: () => THREE.BufferGeometry, colour: number, z: number): THREE.Mesh => { const m = new THREE.Mesh(shape(name, make), plain(colour)); m.position.z = z; g.add(m); return m; };
  part('shaft', () => new THREE.BoxGeometry(0.018, 0.018, 0.5), 0x8a7048, 0);
  part('head', () => new THREE.ConeGeometry(0.035, 0.11, 4).rotateX(Math.PI / 2), 0xb9b6ac, 0.3);
  part('flight', () => new THREE.BoxGeometry(0.07, 0.006, 0.12), 0x7a2a20, -0.21);
  part('flight-up', () => new THREE.BoxGeometry(0.006, 0.07, 0.12), 0x7a2a20, -0.21);
  g.userData.arrow = true;
  return g;
}
export const stone = (): THREE.Object3D => new THREE.Mesh(shape('stone', () => new THREE.DodecahedronGeometry(0.07)), plain(0x57504a));

/** How long the plain guns are, from the hand to the muzzle. */
export const GUN = { short: 0.2, long: 0.42 };
/** A plain gun held by its grip: a service pistol, or something longer with a stock cut short. */
export function sideGun(long: boolean): THREE.Group {
  const g = new THREE.Group(), end = long ? GUN.long : GUN.short;
  g.add(box(0.034, 0.045, end + 0.03, 0.035, end / 2 - 0.015, 0x35373a), box(0.034, 0.1, 0.045, -0.02, -0.01, 0x4a3524));
  if (long) g.add(box(0.044, 0.045, 0.16, 0.005, 0.2, 0x54402a), box(0.04, 0.06, 0.12, 0.015, -0.08, 0x54402a));
  return g;
}
