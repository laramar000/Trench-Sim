import * as THREE from 'three';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';

// The modelled terrain pieces (client/assets/terrain/kit.glb, made by tools/art/make_terrain.py): walls, crowns, sandbags, trees...
// Each is a named shape, in inches, standing on y = 0. dress.ts places them; this gathers what it places into one mesh with
// one painted texture (one draw call a terrain piece). Decoration only. Without the file, dress.ts draws the plain boxes.

interface Shape { position: Float32Array; normal: Float32Array; uv: Float32Array; shade: Float32Array; index: Uint32Array; count: number }
export interface Place { yaw?: number; scale?: number | [number, number, number]; tint?: number | THREE.Color; pitch?: number; roll?: number; under?: number }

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
        shapes.set(o.name, { position: read('position', 3), normal: read('normal', 3), uv: read('uv', 2), shade: read('color', 3), index, count });
      });
      return atlas ? new Kit(shapes, atlas, tiles) : null;
    } catch { return null; }
  }

  shape(name: string): Shape {
    const s = this.shapes.get(name);
    if (!s) throw new Error(`The terrain kit has no "${name}".`);
    return s;
  }

  /** One shape on its own (for instancing). */
  geometry(name: string): THREE.BufferGeometry {
    const b = new Gather(this);
    b.put(name, 0, 0, 0);
    return b.geometry()!;
  }

  material(): THREE.MeshLambertMaterial { return new THREE.MeshLambertMaterial({ map: this.atlas, vertexColors: true }); }
}

/** Gathers placed shapes and joins them. */
export class Gather {
  private readonly parts: { shape: Shape; at: THREE.Matrix4; tint: THREE.Color; under: number }[] = [];
  /** Multiplies every tint. */
  tone = 1;
  constructor(readonly kit: Kit) {}

  /** Puts a shape at (x, y, z). `under` darkens what lies within that many inches of the ground, as damp and shade do. */
  put(name: string, x: number, y: number, z: number, p: Place = {}): void {
    const s = p.scale ?? 1;
    const at = new THREE.Matrix4().compose(new THREE.Vector3(x, y, z), new THREE.Quaternion().setFromEuler(new THREE.Euler(p.pitch ?? 0, p.yaw ?? 0, p.roll ?? 0, 'YXZ')),
      typeof s === 'number' ? new THREE.Vector3(s, s, s) : new THREE.Vector3(...s));
    const tint = p.tint instanceof THREE.Color ? p.tint.clone() : new THREE.Color().setScalar(p.tint ?? 1);
    this.parts.push({ shape: this.kit.shape(name), at, tint: tint.multiplyScalar(this.tone), under: p.under ?? 0 });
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
    const position = new Float32Array(n * 3), normal = new Float32Array(n * 3), uv = new Float32Array(n * 2), colour = new Float32Array(n * 3), index = new Uint32Array(m);
    const v = new THREE.Vector3(), turn = new THREE.Matrix3();
    let at = 0, face = 0;
    for (const { shape: s, at: matrix, tint, under } of this.parts) {
      turn.getNormalMatrix(matrix);
      for (let i = 0; i < s.count; i++) {
        const o = (at + i) * 3;
        v.fromArray(s.position, i * 3).applyMatrix4(matrix).toArray(position, o);
        const shade = under > 0 ? 0.55 + 0.45 * Math.min(1, Math.max(0, v.y / under)) : 1;
        v.fromArray(s.normal, i * 3).applyMatrix3(turn).normalize().toArray(normal, o);
        colour[o] = s.shade[i * 3] * tint.r * shade; colour[o + 1] = s.shade[i * 3 + 1] * tint.g * shade; colour[o + 2] = s.shade[i * 3 + 2] * tint.b * shade;
      }
      uv.set(s.uv, at * 2);
      const mirrored = matrix.determinant() < 0;   // a mirrored piece needs its faces wound the other way
      for (let i = 0; i < s.index.length; i += 3) {
        index[face++] = at + s.index[i];
        index[face++] = at + s.index[i + (mirrored ? 2 : 1)];
        index[face++] = at + s.index[i + (mirrored ? 1 : 2)];
      }
      at += s.count;
    }
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(position, 3));
    g.setAttribute('normal', new THREE.BufferAttribute(normal, 3));
    g.setAttribute('uv', new THREE.BufferAttribute(uv, 2));
    g.setAttribute('color', new THREE.BufferAttribute(colour, 3));
    g.setIndex(new THREE.BufferAttribute(index, 1));
    return g;
  }

  mesh(): THREE.Mesh | null {
    const g = this.geometry();
    return g && new THREE.Mesh(g, this.kit.material());
  }
}
