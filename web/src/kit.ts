import * as THREE from 'three';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';

// The modelled terrain pieces (client/assets/terrain/kit.glb, made by tools/art/make_terrain.py): walls, crowns, sandbags, trees...
// Each is a named shape, in inches, standing on y = 0. dress.ts places them; this gathers what it places into one mesh with
// one painted texture (one draw call a terrain piece). Decoration only. Without the file, dress.ts draws the plain boxes.

interface Shape { position: Float32Array; normal: Float32Array; uv: Float32Array; shade: Float32Array; index: Uint32Array; count: number; low: THREE.Vector3; high: THREE.Vector3 }
export interface Place { yaw?: number; scale?: number | [number, number, number]; tint?: number | THREE.Color; pitch?: number; roll?: number; under?: number }
/** What nothing placed may leave: what rolls over the edge of a piece is drawn in at it. */
export interface Clip { x0: number; x1: number; z0: number; z1: number; top: number }
/** Snow, ash or soot lying on whatever faces up: which tile of the kit, and how much stays bare (0..1). */
export interface Coat { tile: string; bare: number }

/** These shapes glow, lie wet, are broken ground (which has to stand out), or are floors, which get torn drifts of their own (Site.floor) in place of whole coated squares. */
const CLEAN = /^(pool|candles|brazier|wire|wire_strands|deck|top_.*|drift_.*|face_.*|duckboard|rough_.|torn_.|crater)$/;

export class Kit {
  private constructor(private readonly shapes: Map<string, Shape>, readonly atlas: THREE.Texture, readonly tiles: Map<string, THREE.Texture>) {}

  static async load(url: string): Promise<Kit | null> {
    try {
      const gltf = await new GLTFLoader().loadAsync(url);
      gltf.scene.updateMatrixWorld(true);
      const shapes = new Map<string, Shape>(), tiles = new Map<string, THREE.Texture>();
      let atlas: THREE.Texture | null = null;
      gltf.scene.traverse((o) => {
        if (!(o instanceof THREE.Mesh)) return;
        const map = (o.material as THREE.MeshStandardMaterial).map;
        if (map) {
          map.magFilter = THREE.NearestFilter;
          map.minFilter = THREE.LinearMipmapLinearFilter;
          map.wrapS = map.wrapT = THREE.RepeatWrapping;
          map.anisotropy = 8;
          map.needsUpdate = true;
        }
        if (o.name.startsWith('tile_')) { if (map) tiles.set(o.name.slice(5), map); return; }
        atlas ??= map;
        const g = (o.geometry as THREE.BufferGeometry).clone().applyMatrix4(o.matrixWorld);
        const count = g.getAttribute('position').count, read = (name: string, size: number): Float32Array => {
          const a = g.getAttribute(name), out = new Float32Array(count * size);
          for (let i = 0; i < count; i++) for (let k = 0; k < size; k++) out[i * size + k] = a ? a.getComponent(i, k) : 1;
          return out;
        };
        const index = g.index ? Uint32Array.from(g.index.array) : Uint32Array.from({ length: count }, (_, i) => i);
        g.computeBoundingBox();
        shapes.set(o.name, { low: g.boundingBox!.min, high: g.boundingBox!.max, position: read('position', 3), normal: read('normal', 3), uv: read('uv', 2), shade: read('color', 3), index, count });
      });
      return atlas ? new Kit(shapes, atlas, tiles) : null;
    } catch { return null; }
  }

  shape(name: string): Shape {
    const s = this.shapes.get(name);
    if (!s) throw new Error(`The terrain kit has no "${name}".`);
    return s;
  }

  /** One shape on its own (for instancing), with what the weather lays on it. */
  geometry(name: string, coat: Coat | null = null): THREE.BufferGeometry {
    const b = new Gather(this);
    b.coat = coat;
    b.put(name, 0, 0, 0);
    return b.geometry()!;
  }

  material(): THREE.MeshLambertMaterial { return new THREE.MeshLambertMaterial({ map: this.atlas, vertexColors: true }); }
}

/** Gathers placed shapes and joins them. */
export class Gather {
  private readonly parts: { shape: Shape; at: THREE.Matrix4; tint: THREE.Color; under: number; clip: Clip | null; bare: boolean }[] = [];
  /** Multiplies every tint. */
  tone: THREE.Color | number = 1;
  /** Holds what is put down from now on. */
  clip: Clip | null = null;
  coat: Coat | null = null;
  /** How far the clips had to draw anything in, in inches (for the terrain check). */
  drawnIn = 0;
  constructor(readonly kit: Kit) {}

  /** Puts a shape at (x, y, z). `under` darkens what lies within that many inches of the ground, as damp and shade do. */
  put(name: string, x: number, y: number, z: number, p: Place = {}): void {
    const s = p.scale ?? 1;
    const at = new THREE.Matrix4().compose(new THREE.Vector3(x, y, z), new THREE.Quaternion().setFromEuler(new THREE.Euler(p.pitch ?? 0, p.yaw ?? 0, p.roll ?? 0, 'YXZ')),
      typeof s === 'number' ? new THREE.Vector3(s, s, s) : new THREE.Vector3(...s));
    const tint = p.tint instanceof THREE.Color ? p.tint.clone() : new THREE.Color().setScalar(p.tint ?? 1);
    if (typeof this.tone === 'number') tint.multiplyScalar(this.tone); else tint.multiply(this.tone);
    this.parts.push({ shape: this.kit.shape(name), at, tint, under: p.under ?? 0, clip: this.clip, bare: CLEAN.test(name) });
  }

  /** A timber (or any shape one inch long along x) stretched between two points. */
  span(name: string, a: THREE.Vector3, b: THREE.Vector3, thick = 1, tint = 1, wide = thick): void {
    const d = b.clone().sub(a), long = d.length();
    this.put(name, (a.x + b.x) / 2, (a.y + b.y) / 2, (a.z + b.z) / 2, { yaw: Math.atan2(-d.z, d.x), roll: Math.asin(d.y / long), scale: [long, thick, wide], tint });
  }

  geometry(): THREE.BufferGeometry | null {
    if (!this.parts.length) return null;
    let n = 0, m = 0;
    for (const { shape } of this.parts) { n += shape.count; m += shape.index.length; }
    const cap = this.coat ? n + m : n;    // a coated triangle gets corners of its own
    const position = new Float32Array(cap * 3), normal = new Float32Array(cap * 3), uv = new Float32Array(cap * 2), colour = new Float32Array(cap * 3), index = new Uint32Array(m);
    const v = new THREE.Vector3(), turn = new THREE.Matrix3(), tile = this.coat && this.tile(this.coat.tile);
    let at = 0, face = 0, extra = n;
    for (const { shape: s, at: matrix, tint, under, clip, bare } of this.parts) {
      turn.getNormalMatrix(matrix);
      for (let i = 0; i < s.count; i++) {
        const o = (at + i) * 3;
        v.fromArray(s.position, i * 3).applyMatrix4(matrix);
        if (clip) {
          const x = Math.min(clip.x1, Math.max(clip.x0, v.x)), y = Math.min(clip.top, v.y), z = Math.min(clip.z1, Math.max(clip.z0, v.z));
          this.drawnIn = Math.max(this.drawnIn, Math.abs(x - v.x), v.y - y, Math.abs(z - v.z));
          v.set(x, y, z);
        }
        v.toArray(position, o);
        const shade = under > 0 ? 0.55 + 0.45 * Math.min(1, Math.max(0, v.y / under)) : 1;
        v.fromArray(s.normal, i * 3).applyMatrix3(turn).normalize().toArray(normal, o);
        colour[o] = s.shade[i * 3] * tint.r * shade; colour[o + 1] = s.shade[i * 3 + 1] * tint.g * shade; colour[o + 2] = s.shade[i * 3 + 2] * tint.b * shade;
      }
      uv.set(s.uv, at * 2);
      const mirrored = matrix.determinant() < 0;   // a mirrored piece needs its faces wound the other way
      for (let i = 0; i < s.index.length; i += 3) {
        const c = [at + s.index[i], at + s.index[i + (mirrored ? 2 : 1)], at + s.index[i + (mirrored ? 1 : 2)]];
        if (tile && !bare && this.lies(position, c)) {
          // Snow or ash: the triangle keeps its place and takes the coat's picture, laid by where it is on the table.
          const [a, b, d] = c, mx = Math.floor((position[a * 3] + position[b * 3] + position[d * 3]) / 3), mz = Math.floor((position[a * 3 + 2] + position[b * 3 + 2] + position[d * 3 + 2]) / 3);
          for (let k = 0; k < 3; k++) {
            const from = c[k], to = extra++;
            for (let q = 0; q < 3; q++) { position[to * 3 + q] = position[from * 3 + q]; normal[to * 3 + q] = normal[from * 3 + q]; }
            // Shade only half as deep as the thing beneath, and a little uneven.
            const shade = Math.min(1.05, 0.45 + 0.6 * (colour[from * 3] + colour[from * 3 + 1]) / 2);
            colour.fill(shade, to * 3, to * 3 + 3);
            const u = Math.min(1, Math.max(0, (position[from * 3] - mx + 0.5) / 2)), w = Math.min(1, Math.max(0, (position[from * 3 + 2] - mz + 0.5) / 2));
            uv[to * 2] = tile.u0 + u * (tile.u1 - tile.u0); uv[to * 2 + 1] = tile.v0 + w * (tile.v1 - tile.v0);
            c[k] = to;
          }
        }
        index[face++] = c[0]; index[face++] = c[1]; index[face++] = c[2];
      }
      at += s.count;
    }
    const g = new THREE.BufferGeometry(), end = extra;
    g.setAttribute('position', new THREE.BufferAttribute(position.slice(0, end * 3), 3));
    g.setAttribute('normal', new THREE.BufferAttribute(normal.slice(0, end * 3), 3));
    g.setAttribute('uv', new THREE.BufferAttribute(uv.slice(0, end * 2), 2));
    g.setAttribute('color', new THREE.BufferAttribute(colour.slice(0, end * 3), 3));
    g.setIndex(new THREE.BufferAttribute(index, 1));
    return g;
  }

  /** Whether the coat lies on this triangle: it faces up, and its place is not one of the bare patches. */
  private lies(p: Float32Array, [a, b, c]: number[]): boolean {
    const ux = p[b * 3] - p[a * 3], uy = p[b * 3 + 1] - p[a * 3 + 1], uz = p[b * 3 + 2] - p[a * 3 + 2], vx = p[c * 3] - p[a * 3], vy = p[c * 3 + 1] - p[a * 3 + 1], vz = p[c * 3 + 2] - p[a * 3 + 2];
    const nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx, long = Math.hypot(nx, ny, nz);
    if (!long || ny / long < 0.55) return false;
    const x = (p[a * 3] + p[b * 3] + p[c * 3]) / 3, z = (p[a * 3 + 2] + p[b * 3 + 2] + p[c * 3 + 2]) / 3;
    const patch = 0.5 + 0.25 * Math.sin(x * 1.9 + Math.sin(z * 1.3) * 1.7) + 0.25 * Math.sin(z * 2.3 + Math.sin(x * 1.1) * 1.9);
    return patch > this.coat!.bare;
  }

  private tile(name: string): { u0: number; u1: number; v0: number; v1: number } {
    const uv = this.kit.shape(name).uv, us = uv.filter((_, i) => i % 2 === 0), vs = uv.filter((_, i) => i % 2 === 1);
    return { u0: Math.min(...us), u1: Math.max(...us), v0: Math.min(...vs), v1: Math.max(...vs) };
  }

  mesh(): THREE.Mesh | null {
    const g = this.geometry();
    return g && new THREE.Mesh(g, this.kit.material());
  }
}
