import * as THREE from 'three';
import type { Terrain } from './types';

// Raised ground (rules U197): hills and embankments as mounds whose top is the rules' own footprint, and bridges as a deck with
// low parapets; and hills with sheer sides (U198) as rocks. Decoration only. A deck is drawn see-through while a model is under it.

const FLARE = 0.5;   // how far the slope's foot stands out from the top's edge

export interface Mounds { group: THREE.Group; surfaces: THREE.Mesh[] }

export function raisedGround(t: Terrain, table: { width: number; depth: number }, earth: THREE.Material, occupied: boolean): Mounds {
  const group = new THREE.Group(), surfaces: THREE.Mesh[] = [];
  const { x0, x1, y0, y1, width, depth, centreX, centreY } = t.area;
  if (t.bridge) {
    const wood = new THREE.MeshLambertMaterial({ color: 0x44392b, transparent: occupied, opacity: occupied ? 0.4 : 1, depthWrite: !occupied });
    const box = (w: number, h: number, d: number, x: number, y: number, z: number): THREE.Mesh => {
      const mesh = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), wood);
      mesh.position.set(x, y, z);
      group.add(mesh);
      return mesh;
    };
    surfaces.push(box(width, 0.3, depth, centreX, t.height - 0.15, centreY));
    const along = t.northSouth;
    for (const side of [-1, 1]) {
      // A girder below each long side and a low parapet on it.
      if (along) { box(0.25, 0.9, depth, centreX + side * (width / 2 - 0.12), t.height - 0.6, centreY); box(0.15, 0.35, depth, centreX + side * (width / 2 - 0.08), t.height + 0.17, centreY); }
      else { box(width, 0.9, 0.25, centreX, t.height - 0.6, centreY + side * (depth / 2 - 0.12)); box(width, 0.35, 0.15, centreX, t.height + 0.17, centreY + side * (depth / 2 - 0.08)); }
    }
    return { group, surfaces };
  }
  if (t.sheer) {
    // A rock with upright sides, inside its footprint: courses that step in and out, and the ground on top.
    const rock = [0x4d463a, 0x5a5244, 0x524a3d];
    const courses = Math.max(2, Math.round(t.height));
    for (let i = 0; i < courses; i++) {
      const inset = i === courses - 1 ? 0 : 0.06 + 0.1 * ((i * 7 + t.id.length) % 3);
      const stone = new THREE.Mesh(new THREE.BoxGeometry(width - 2 * inset, t.height / courses, depth - 2 * inset), new THREE.MeshLambertMaterial({ color: rock[i % 3] }));
      stone.position.set(centreX, (t.height * (i + 0.5)) / courses, centreY);
      group.add(stone);
      surfaces.push(stone);
    }
    const top = new THREE.Mesh(new THREE.PlaneGeometry(width, depth), earth);
    top.rotation.x = -Math.PI / 2;
    top.position.set(centreX, t.height + 0.01, centreY);
    group.add(top);
    surfaces.push(top);
    return { group, surfaces };
  }
  // The slopes run out at the foot, except along the table's edges and against a bridge (flat faces there).
  const flat = t.flatSides ?? [];
  const w0 = x0 <= 0 || flat.includes('west') ? x0 : x0 - FLARE, w1 = x1 >= table.width || flat.includes('east') ? x1 : x1 + FLARE;
  const d0 = y0 <= 0 || flat.includes('south') ? y0 : y0 - FLARE, d1 = y1 >= table.depth || flat.includes('north') ? y1 : y1 + FLARE;
  const h = t.height;
  const quad = (p: number[][]): number[] => [0, 1, 2, 0, 2, 3].flatMap((i) => p[i]);
  const mesh = (positions: number[]): THREE.Mesh => {
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
    g.setAttribute('uv', new THREE.Float32BufferAttribute(Array.from({ length: positions.length / 3 }, (_, i) =>
      [positions[i * 3] / 12, (positions[i * 3 + 2] + positions[i * 3 + 1]) / 12]).flat(), 2));
    g.computeVertexNormals();
    const m = new THREE.Mesh(g, earth);
    group.add(m);
    return m;
  };
  surfaces.push(mesh(quad([[x0, h, y0], [x0, h, y1], [x1, h, y1], [x1, h, y0]])));
  surfaces.push(mesh([
    ...quad([[w0, 0, d1], [w1, 0, d1], [x1, h, y1], [x0, h, y1]]),
    ...quad([[w1, 0, d0], [w0, 0, d0], [x0, h, y0], [x1, h, y0]]),
    ...quad([[w0, 0, d0], [w0, 0, d1], [x0, h, y1], [x0, h, y0]]),
    ...quad([[w1, 0, d1], [w1, 0, d0], [x1, h, y0], [x1, h, y1]]),
  ]));
  return { group, surfaces };
}
