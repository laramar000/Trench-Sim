import { PLATED } from './anim/plated';
import * as THREE from 'three';

// Skirts, robes and long coats. The files bind every point to its nearest leg, so a stride used to pull a robe apart between
// the legs. Here a skirt hangs on a ring of eight strips (sixteen when it reaches below the knee) that are swung out only as
// far as a knee or a shin pushes them and hang straight otherwise. Decoration only; at rest it is drawn exactly as sculpted.

const V = (x = 0, y = 0, z = 0) => new THREE.Vector3(x, y, z);
const clamp01 = (p: number) => Math.min(1, Math.max(0, p));
const smooth = (p: number) => { const c = clamp01(p); return c * c * (3 - 2 * c); };
const UP = V(0, 1, 0);
const RAD = Math.PI / 180;

/** The figure's legs at rest: hips, knees and the points on the ground under the ankles, left then right. */
export interface Legs { hip: [THREE.Vector3, THREE.Vector3]; knee: [THREE.Vector3, THREE.Vector3]; ankle: [THREE.Vector3, THREE.Vector3]; chest: THREE.Vector3 }

/** A mesh's points joined where the file split them at texture seams, their neighbours, and its separate pieces (largest first). */
export interface Weld { place: THREE.Vector3[]; members: number[][]; near: Set<number>[]; pieces: number[][] }
export function weld(g: THREE.BufferGeometry): Weld {
  const at = g.getAttribute('position') as THREE.BufferAttribute;
  const spot = new Map<string, number>(), one: number[] = [], place: THREE.Vector3[] = [], members: number[][] = [];
  for (let i = 0; i < at.count; i++) {
    const p = V().fromBufferAttribute(at, i), key = `${p.x.toFixed(4)},${p.y.toFixed(4)},${p.z.toFixed(4)}`;
    let n = spot.get(key);
    if (n === undefined) { spot.set(key, n = place.length); place.push(p); members.push([]); }
    one.push(n); members[n].push(i);
  }
  const near: Set<number>[] = place.map(() => new Set<number>());
  const corner = (i: number) => one[g.index ? g.index.getX(i) : i], corners = g.index ? g.index.count : at.count;
  for (let i = 0; i + 2 < corners; i += 3) { const a = corner(i), b = corner(i + 1), c = corner(i + 2); near[a].add(b).add(c); near[b].add(a).add(c); near[c].add(a).add(b); }
  const seen = new Set<number>(), pieces: number[][] = [];
  for (let n = 0; n < place.length; n++) {
    if (seen.has(n)) continue;
    const patch = [n]; seen.add(n);
    for (let k = 0; k < patch.length; k++) for (const m of near[patch[k]]) if (!seen.has(m)) { seen.add(m); patch.push(m); }
    pieces.push(patch);
  }
  return { place, members, near, pieces: pieces.sort((x, y) => y.length - x.length) };
}

const WAYS = 8;
const RING = WAYS + 1;   // and one strip in the middle
const DIRS = Array.from({ length: WAYS }, (_, j) => V(Math.sin(j * Math.PI * 2 / WAYS), 0, Math.cos(j * Math.PI * 2 / WAYS)));   // 0 the front, 2 the left
const AXES = DIRS.map((d) => UP.clone().cross(d));   // a turn about it swings a hanging strip outward for a negative angle

/** How a figure's skirt hangs (worked out once per file): the ring's middle, the heights where the strips begin and bend and
 *  where the hem is, and how far out they are there. */
export interface Cut {
  first: number; middle: THREE.Vector3; top: number; bend: number; hem: number | null;
  atTop: number[]; atBend: number[]; atHem: number[]; legs: Legs; thick: number;
  /** The cloth's own middle at the bend and at the hem (a robe that trails is not round the legs' middle). */
  offBend: THREE.Vector3; offHem: THREE.Vector3;
}

/** Finds the skirts of a figure and hangs them on the ring (null: it wears none). `first`: the ring's first bone number. */
export function cutSkirt(figure: THREE.Object3D, name: string, legs: Legs, first: number): Cut | null {
  if (name === 'barbed-wire-banshee' || name === 'assault-beast' || name === 'pit-locust' || name === 'alchemical-lion' || name === 'plague-hound' || name === 'fly-herald') return null;   // one hangs in the air as one piece, the others go on all fours
  interface Part { mesh: THREE.SkinnedMesh; w: Weld; skirts: number[][]; rest: number[][] }
  const parts: Part[] = [];
  figure.traverse((o) => {
    const mesh = o as THREE.SkinnedMesh;
    const part = `${mesh.name} ${mesh.parent?.name ?? ''}`;
    if (!mesh.isSkinnedMesh || /Weapon|Shield|Helmet/.test(part)) return;
    if (name === 'mechanized-heavy-infantry' && !/Coat/.test(part)) return;   // its plates are bound whole in the file; only the mail skirt hangs
    const g = mesh.geometry, index = g.getAttribute('skinIndex') as THREE.BufferAttribute, weight = g.getAttribute('skinWeight') as THREE.BufferAttribute;
    const names = mesh.skeleton.bones.map((b) => b.name), w = weld(g);
    const on = (n: number, side: 'L' | 'R') => { let sum = 0; const i = w.members[n][0]; for (let c = 0; c < 4; c++) if (new RegExp(`^(upperleg|lowerleg|foot)\\.?${side}$`).test(names[index.getComponent(i, c)] ?? '')) sum += weight.getComponent(i, c); return sum; };
    const skirts: number[][] = [], rest: number[][] = [];
    // The chain between two shackled feet: each link between them, by how far along it is.
    const chain = (piece: number[]) => {
      const [a, b] = legs.ankle, ab = b.clone().sub(a).setY(0), feet = ['foot.L', 'foot.R'].map((n) => names.findIndex((x) => x === n || x === n.replace('.', '')));
      for (const n of piece) { const t = clamp01((w.place[n].clone().sub(a).dot(ab) / ab.lengthSq() - 0.12) / 0.76); for (const i of w.members[n]) { index.setXYZW(i, feet[0], feet[1], 0, 0); weight.setXYZW(i, 1 - t, t, 0, 0); } }
      index.needsUpdate = weight.needsUpdate = true;
    };
    for (const piece of w.pieces) {
      let l = 0, r = 0, low = Infinity, high = -Infinity;
      for (const n of piece) { if (on(n, 'L') > 0.05) l++; if (on(n, 'R') > 0.05) r++; low = Math.min(low, w.place[n].y); high = Math.max(high, w.place[n].y); }
      if (l + r === 0) continue;
      if (high < 0.15 && !/Body/.test(part) && name === 'ecclesiastic-prisoner') { chain(piece); continue; }
      if (high < 0.15 && name !== 'reliquary-walker') continue;   // (boots stay on the feet)
      const body = /Body/.test(part) && low < 0.05 && high > legs.hip[0].y + 0.1;   // the man himself
      if (body && UNSEEN.has(name)) slim(g, w, piece, legs);
      // Cloth goes round both legs; a greave, a boot or a pouch is on one.
      const cloth = !body && !(PLATED.has(name) && /Body/.test(part)) && name !== 'reliquary-walker' && (/Robe|Coat|Lappet/.test(part) || (piece.length >= 10 && Math.min(l, r) >= Math.max(3, piece.length * 0.06)));
      if (cloth) skirts.push(piece); else if (name === 'reliquary-walker' || !/Body/.test(part)) rest.push(piece);
    }
    // A stud on a strap that hangs, hangs with it.
    const hanging = [...skirts];
    if (PLATED.has(name)) for (const piece of w.pieces) {
      if (piece.length > 24 || skirts.includes(piece) || /Body/.test(part)) continue;
      if (hanging.some((k) => k.length > piece.length && k.some((n) => w.place[n].distanceToSquared(w.place[piece[0]]) < 0.04 * 0.04))) { skirts.push(piece); if (rest.includes(piece)) rest.splice(rest.indexOf(piece), 1); }
    }
    parts.push({ mesh, w, skirts, rest });
  });
  const cloth = parts.flatMap((p) => p.skirts.flatMap((s) => s.map((n) => p.w.place[n])));
  trunk(parts, legs, name);
  if (name !== 'reliquary-walker') for (const part of parts) greaves(part, legs);
  if (cloth.length < 12) return null;
  const hipY = (legs.hip[0].y + legs.hip[1].y) / 2, kneeY = Math.min(legs.knee[0].y, legs.knee[1].y) + 0.01, shin = kneeY;
  const sorted = cloth.map((p) => p.y).sort((a, b) => a - b), hemY = sorted[Math.floor(sorted.length * 0.02)];
  const long = hemY < kneeY - 0.25 * shin, top = hipY + 0.05, bend = long ? kneeY : Math.max(hemY, kneeY);
  if (top - bend < 0.04) return null;
  const middle = legs.hip[0].clone().add(legs.hip[1]).multiplyScalar(0.5);
  const midst = (y: number): THREE.Vector3 => {
    const box = new THREE.Box3().setFromPoints(cloth.filter((p) => Math.abs(p.y - y) < 0.05)), size = box.getSize(V());
    return size.x > 0.15 && size.z > 0.13 ? box.getCenter(V()).setY(middle.y).sub(middle) : V();
  };
  const offBend = midst(bend), offHem = long ? midst(hemY + 0.04) : offBend;
  const off = (y: number) => (y > bend ? offBend.clone().multiplyScalar(clamp01((top - y) / (top - bend))) : offBend.clone().lerp(offHem, long ? clamp01((bend - y) / Math.max(bend - hemY, 1e-3)) : 0));
  // How far out the cloth is at a height, each way.
  const out = (y: number): number[] => DIRS.map((d) => {
    const c = middle.clone().add(off(y));
    const reach = cloth.filter((p) => { if (Math.abs(p.y - y) > 0.06) return false; const x = p.x - c.x, z = p.z - c.z; return (x * d.x + z * d.z) > 0.8 * Math.hypot(x, z); })
      .map((p) => (p.x - c.x) * d.x + (p.z - c.z) * d.z).sort((a, b) => a - b);
    return reach.length > 0 ? reach[Math.floor(reach.length * 0.6)] : NaN;
  });
  const whole = (r: number[], by: number) => { const known = r.filter((x) => !Number.isNaN(x)), mean = known.length > 0 ? known.reduce((a, b) => a + b, 0) / known.length : by; return r.map((x) => (Number.isNaN(x) ? mean : x)); };
  const atTop = whole(out(top - 0.03), 0.12), atBend = whole(out(bend), 0.14), hem = long ? hemY + 0.02 : null, atHem = long ? whole(out(hemY + 0.03), 0.16) : [];

  const strips = (p: THREE.Vector3): [number, number][] => {
    const c = middle.clone().add(off(p.y)), x = p.x - c.x, z = p.z - c.z, far = Math.hypot(x, z);
    const a = (Math.atan2(x, z) / (Math.PI * 2) * WAYS + WAYS) % WAYS, j = Math.floor(a) % WAYS, f = a - Math.floor(a), out: [number, number][] = [];
    // What hangs between the legs goes with the middle strip, which takes the mean of both.
    const core = 1 - smooth((far - 0.02) / 0.07);
    // Above the strips the trunk has it; then the upper strips; past the bend the lower ones.
    const down = smooth((top + 0.02 - p.y) / 0.11), low = long ? smooth((bend + 0.05 - p.y) / 0.1) : 0;
    for (const [way, share] of [[j, (1 - f) * (1 - core)], [(j + 1) % WAYS, f * (1 - core)], [WAYS, core]] as [number, number][]) { out.push([first + way, share * down * (1 - low)]); if (long) out.push([first + RING + way, share * down * low]); }
    out.push([-1, 1 - down]);
    return out;
  };
  for (const { mesh, w, skirts, rest } of parts) {
    const g = mesh.geometry, index = g.getAttribute('skinIndex') as THREE.BufferAttribute, weight = g.getAttribute('skinWeight') as THREE.BufferAttribute;
    const pelvis = mesh.skeleton.bones.findIndex((b) => b.name === 'pelvis');
    const give = (n: number, shares: [number, number][]) => {
      const list = shares.map(([b, x]) => [b < 0 ? pelvis : b, x] as [number, number]).filter(([, x]) => x > 0.002).sort((a, b) => b[1] - a[1]).slice(0, 4);
      const all = list.reduce((s, [, x]) => s + x, 0);
      while (list.length < 4) list.push([0, 0]);
      for (const i of w.members[n]) { index.setXYZW(i, list[0][0], list[1][0], list[2][0], list[3][0]); weight.setXYZW(i, list[0][1] / all, list[1][1] / all, list[2][1] / all, list[3][1] / all); }
    };
    // A skirt with a lining is two sheets: a point of the second hangs where the nearest of the first does, so neither pokes through.
    const outer: number[] = [];
    const sheet = (n: number): THREE.Vector3 => { let best = 0.03 * 0.03, at = w.place[n]; for (const m of outer) { const d = w.place[m].distanceToSquared(w.place[n]); if (d < best) { best = d; at = w.place[m]; } } return at; };
    // A lappet keeps its width: each row of it hangs by its middle, and what is fixed on it, a seal with its sign (the larger piece comes first), whole by its own.
    const lappet = /Lappet/.test(`${mesh.name} ${mesh.parent?.name ?? ''}`), midOf = (points: number[]) => points.reduce((s, n) => s.add(w.place[n]), V()).divideScalar(points.length), seals: THREE.Vector3[] = [];
    for (const piece of skirts) {
      if (lappet && piece.length <= 24) { let mid = midOf(piece); const on = seals.find((c) => c.distanceTo(mid) < 0.035); if (on) mid = on; else seals.push(mid); const s = strips(mid); piece.forEach((n) => give(n, s)); continue; }
      const hung = piece.map((n) => (lappet ? midOf(piece.filter((m) => Math.abs(w.place[m].y - w.place[n].y) < 0.03)).setY(w.place[n].y) : sheet(n)));
      outer.push(...piece);
      for (const [k, n] of piece.entries()) {
        if (w.place[n].y < top + 0.02) give(n, strips(hung[k]));
        else {   // what the skirt runs up into (a coat's back, a scarf) keeps its trunk, not a thigh or a forearm
          const i = w.members[n][0], own: [number, number][] = [];
          for (let c = 0; c < 4; c++) { const b = index.getComponent(i, c), x = weight.getComponent(i, c); if (x > 0) own.push([b, x]); }
          give(n, own);
        }
      }
    }
    // A strip of parchment, a patch, a fringe or a bead on the skirt hangs with it; a small one keeps its shape.
    for (const piece of rest) {
      let best = 0.05 * 0.05, host: THREE.Vector3 | null = null;
      for (const p of cloth) { const q = w.place[piece[0]]; if (Math.abs(p.y - q.y) > 0.3) continue; for (let k = 0; k < piece.length; k += Math.max(1, piece.length >> 3)) { const d = p.distanceToSquared(w.place[piece[k]]); if (d < best) { best = d; host = p; } } }
      if (!host || host.y > top) continue;
      const mid = piece.reduce((s, n) => s.add(w.place[n]), V()).divideScalar(piece.length);
      if (piece.length <= 40) { const s = strips(mid); piece.forEach((n) => give(n, s)); }
      else if (/Accent|Hip/.test(`${mesh.name} ${mesh.parent?.name ?? ''}`) && piece.length < 120) piece.forEach((n) => give(n, strips(w.place[n])));
    }
    index.needsUpdate = weight.needsUpdate = true;
  }
  return { first, middle, top, bend, hem, atTop, atBend, atHem, legs, thick: 0.075, offBend, offHem };
}

/** Closed robes cut so close that a knee comes through: the legs under them, never seen there, are drawn in to the bone. */
const UNSEEN = new Set(['stigmatic-nun', 'trench-cleric']);
function slim(g: THREE.BufferGeometry, w: Weld, piece: number[], legs: Legs): void {
  const at = g.getAttribute('position') as THREE.BufferAttribute;
  for (const n of piece) {
    const p = w.place[n], s = p.x > (legs.hip[0].x + legs.hip[1].x) / 2 ? 0 : 1, hip = legs.hip[s], knee = legs.knee[s], ankle = legs.ankle[s];
    const share = smooth((hip.y - 0.05 - p.y) / 0.1) * smooth((p.y - knee.y * 0.75) / (knee.y * 0.25));
    if (share <= 0) continue;
    const [a, b] = p.y > knee.y ? [hip, knee] : [knee, ankle], axis = a.clone().lerp(b, clamp01((a.y - p.y) / Math.max(a.y - b.y, 1e-4)));
    p.lerp(axis.setY(p.y), 0.65 * share);
    for (const i of w.members[n]) at.setXYZ(i, p.x, p.y, p.z);
  }
  at.needsUpdate = true;
}

/** A greave, a thigh plate or a knee cop goes round one leg: it is whole on that bone, with the rims and rivets that sit on
 *  it, and is no part of a skirt that touches it. (What is found here is taken out of the pieces that may hang from one.) */
function greaves(part: { mesh: THREE.SkinnedMesh; w: Weld; skirts: number[][]; rest: number[][] }, legs: Legs): void {
  const { mesh, w } = part, index = mesh.geometry.getAttribute('skinIndex') as THREE.BufferAttribute, weight = mesh.geometry.getAttribute('skinWeight') as THREE.BufferAttribute;
  const bone = (n: string) => mesh.skeleton.bones.findIndex((b) => b.name === n || b.name === n.replace('.', ''));
  const bones: [number, THREE.Vector3, THREE.Vector3][] = ([0, 1] as const).flatMap((s) => [[bone(['upperleg.L', 'upperleg.R'][s]), legs.hip[s], legs.knee[s]], [bone(['lowerleg.L', 'lowerleg.R'][s]), legs.knee[s], legs.ankle[s]]] as [number, THREE.Vector3, THREE.Vector3][]);
  const put = (piece: number[], to: number) => { for (const n of piece) for (const i of w.members[n]) { index.setXYZW(i, to, 0, 0, 0); weight.setXYZW(i, 1, 0, 0, 0); } };
  const plates: { piece: number[]; to: number }[] = [], left: number[][] = [], hipY = Math.max(legs.hip[0].y, legs.hip[1].y);
  for (const piece of part.rest) {
    let to = -1, best = 0.13;
    if (piece.length > 24 && piece.every((n) => w.place[n].y < hipY + 0.03)) for (const [b, from, end] of bones) {
      const way = end.clone().sub(from), sum = V(); let far = 0;
      for (const n of piece) { const p = w.place[n].clone().sub(from), d = p.addScaledVector(way, -clamp01(p.dot(way) / way.lengthSq())); sum.add(d); far += d.length(); }
      if (sum.length() / Math.max(far, 1e-9) < 0.75 && far / piece.length < best) { best = far / piece.length; to = b; }
    }
    if (to >= 0) { put(piece, to); plates.push({ piece, to }); } else left.push(piece);
  }
  const near = (piece: number[], other: number[]) => { let d = Infinity; for (const n of piece) for (const m of other) d = Math.min(d, w.place[n].distanceTo(w.place[m])); return d; };
  part.rest = left.filter((piece) => {
    if (piece.length > 24) return true;
    let to = -1, best = 0.03;
    for (const plate of plates) { const d = near(piece, plate.piece); if (d < best) { best = d; to = plate.to; } }
    if (to < 0 || part.skirts.some((s) => near(piece, s) < best)) return true;
    put(piece, to);
    return false;
  });
  index.needsUpdate = weight.needsUpdate = true;
}

/** What lies above the hips is the trunk's, not a thigh's that happens to be near it. */
function trunk(parts: { mesh: THREE.SkinnedMesh; w: Weld; skirts: number[][]; rest: number[][] }[], legs: Legs, name: string): void {
  const hipY = (legs.hip[0].y + legs.hip[1].y) / 2;
  for (const { mesh, w, skirts, rest } of parts) {
    const index = mesh.geometry.getAttribute('skinIndex') as THREE.BufferAttribute, weight = mesh.geometry.getAttribute('skinWeight') as THREE.BufferAttribute;
    const bone = (n: string) => mesh.skeleton.bones.findIndex((b) => b.name === n || b.name === n.replace('.', ''));
    const pelvis = bone('pelvis'), chest = bone('chest'), leg = new Set(['upperleg.L', 'upperleg.R', 'lowerleg.L', 'lowerleg.R'].map(bone));
    for (const piece of [...skirts, ...rest]) {
      const high = Math.max(...piece.map((n) => w.place[n].y)), low = Math.min(...piece.map((n) => w.place[n].y));
      if (name === 'reliquary-walker') {
        // All iron plates: each whole on one bone, the hull's own when it reaches up to it.
        let to = pelvis;
        if (high <= hipY + 0.02) {
          const all = new Map<number, number>();
          for (const n of piece) { const i = w.members[n][0]; for (let c = 0; c < 4; c++) { const b = index.getComponent(i, c); all.set(b, (all.get(b) ?? 0) + weight.getComponent(i, c)); } }
          to = [...all].sort((a, b) => b[1] - a[1])[0][0];
        }
        for (const n of piece) for (const i of w.members[n]) { index.setXYZW(i, to, 0, 0, 0); weight.setXYZW(i, 1, 0, 0, 0); }
        continue;
      }
      if (high < hipY + 0.04) continue;
      for (const n of piece) {
        const y = w.place[n].y;
        if (y < hipY + 0.05 && low < hipY - 0.03) continue;
        for (const i of w.members[n]) for (let c = 0; c < 4; c++) if (weight.getComponent(i, c) > 0 && leg.has(index.getComponent(i, c))) index.setComponent(i, c, y > (hipY + legs.chest.y) / 2 ? chest : pelvis);
      }
    }
    index.needsUpdate = weight.needsUpdate = true;
  }
}

/** What hangs at the belt over a skirt goes out with the cloth it lies on, whole. */
export function hangOn(cut: Cut, meshes: THREE.SkinnedMesh[]): void {
  for (const { geometry: g } of meshes) {
    const at = g.userData.sways as number[] | undefined; if (!at) continue;
    const a = (Math.atan2(at[0] - cut.middle.x, at[2] - cut.middle.z) / (Math.PI * 2) * WAYS + WAYS) % WAYS, j = Math.floor(a) % WAYS, f = a - Math.floor(a);
    const index = g.getAttribute('skinIndex') as THREE.BufferAttribute, weight = g.getAttribute('skinWeight') as THREE.BufferAttribute;
    for (let i = 0; i < index.count; i++) { index.setXYZW(i, cut.first + j, cut.first + (j + 1) % WAYS, 0, 0); weight.setXYZW(i, 1 - f, f, 0, 0); }
    index.needsUpdate = weight.needsUpdate = true;
  }
}

/** The strips of one drawn figure. */
export class Skirt {
  private readonly bones: THREE.Bone[] = [];
  private readonly hinge: THREE.Vector3[] = [];

  /** Adds the ring's bones to a figure's own copy; `space` is the node that holds its skeleton. */
  constructor(private readonly cut: Cut, figure: THREE.Object3D, space: THREE.Object3D) {
    for (let level = 0; level < (cut.hem === null ? 1 : 2); level++) for (let j = 0; j < RING; j++) {
      const bone = new THREE.Bone();
      bone.name = `skirt${level}${j}`;
      const at = cut.middle.clone().setY(level === 0 ? cut.top : cut.bend);
      if (j < WAYS) at.addScaledVector(DIRS[j], level === 0 ? cut.atTop[j] : cut.atBend[j]);
      if (level === 1) at.add(cut.offBend);
      bone.position.copy(at);
      this.hinge.push(at); this.bones.push(bone); space.add(bone);
    }
    const inverses = this.hinge.map((h) => new THREE.Matrix4().makeTranslation(-h.x, -h.y, -h.z));
    const made = new Map<THREE.Skeleton, THREE.Skeleton>();
    figure.traverse((o) => {
      const mesh = o as THREE.SkinnedMesh;
      if (!mesh.isSkinnedMesh) return;
      let own = made.get(mesh.skeleton);
      if (!own) {
        // (Every file lists the same sixteen bones; the ring's numbers begin after the longest list.)
        const bones = [...mesh.skeleton.bones], bind = [...mesh.skeleton.boneInverses];
        while (bones.length < cut.first) { bones.push(bones[0]); bind.push(bind[0]); }
        made.set(mesh.skeleton, own = new THREE.Skeleton([...bones, ...this.bones], [...bind, ...inverses]));
      }
      mesh.bind(own, mesh.bindMatrix);
    });
  }

  rest(): void { this.bones.forEach((b, i) => { b.position.copy(this.hinge[i]); b.quaternion.identity(); }); }

  /** Hangs it round legs posed so: the pelvis's turn and place, the knees and ankles (all in the skeleton's space), and a push
   *  of the air on the hem (backward when the figure runs). */
  hang(turn: THREE.Quaternion, pelvisRest: THREE.Vector3, pelvis: THREE.Vector3, knees: THREE.Vector3[], ankles: THREE.Vector3[], air: THREE.Vector3): void {
    const { cut } = this, { legs } = cut;
    // The ring turns with the hips but hangs plumb.
    const yaw = new THREE.Quaternion(0, turn.y, 0, turn.w).normalize(), back = yaw.clone().invert();
    const carried = (p: THREE.Vector3) => p.clone().sub(pelvisRest).applyQuaternion(turn).add(pelvis);
    const middle = carried(cut.middle);
    const from = (p: THREE.Vector3) => p.clone().sub(middle).applyQuaternion(back);
    const at = (a: THREE.Vector3, b: THREE.Vector3, y: number) => a.clone().lerp(b, clamp01((a.y - y) / Math.max(a.y - b.y, 1e-4)));
    const hips = legs.hip.map(carried);
    const bendDrop = cut.top - cut.bend, wind = air.clone().applyQuaternion(back);
    // Where each leg is at the height of the bend, now and at rest; the same at the hem.
    const thighs = [0, 1].map((i) => from(at(hips[i], knees[i], middle.y - (cut.middle.y - cut.bend))).sub(cut.offBend));
    const was = [0, 1].map((i) => at(legs.hip[i], legs.knee[i], cut.bend).sub(cut.middle).sub(cut.offBend));
    const flat = (v: THREE.Vector3) => v.setY(0);
    // A strip swung out by so much each way over a drop.
    const swung = (by: THREE.Vector3, drop: number, most: number) => { const n = by.length(); return n < 1e-5 ? new THREE.Quaternion() : new THREE.Quaternion().setFromAxisAngle(UP.clone().cross(by).divideScalar(n), -Math.min(most, Math.atan2(n, drop))); };
    {
      const by = flat(thighs[0].clone().add(thighs[1]).sub(was[0]).sub(was[1]).multiplyScalar(0.5)).addScaledVector(wind, 0.2 * bendDrop), q = yaw.clone().multiply(swung(by, bendDrop, 0.9));
      const top = carried(this.hinge[WAYS]);
      this.bones[WAYS].position.copy(top); this.bones[WAYS].quaternion.copy(q);
      if (cut.hem !== null) {
        const hinge = this.hinge[RING + WAYS].clone().sub(this.hinge[WAYS]).applyQuaternion(q).add(top), drop = cut.bend - cut.hem;
        const shin = (i: number) => from(at(knees[i], ankles[i], hinge.y - drop)), then = (i: number) => at(legs.knee[i], legs.ankle[i], cut.hem!).sub(cut.middle);
        const low = flat(shin(0).add(shin(1)).sub(then(0)).sub(then(1)).multiplyScalar(0.5)).sub(by).addScaledVector(wind, 0.4 * drop);
        this.bones[RING + WAYS].position.copy(hinge); this.bones[RING + WAYS].quaternion.copy(yaw).multiply(swung(low, drop, 1));
      }
    }
    // How far a strip must swing (an angle) so that no leg is outside it. A leg that already showed at rest goes on showing
    // only while it stays about where it was.
    const cover = (now: THREE.Vector3[], then: THREE.Vector3[], d: THREE.Vector3, reach: number, thick: number, hinge: number, drop: number): number => {
      let most = 0;
      now.forEach((p, i) => {
        // (Between two strips the cloth is a straight line, closer in than either: hence a little more.)
        const out = p.dot(d) * 1.13 + thick, was = then[i].dot(d) * 1.13 + thick, bare = Math.max(0, was - reach), moved = Math.max(0, out - was);
        const need = out - reach - bare * (1 - smooth(moved / 0.06));
        if (need > 0) most = Math.max(most, Math.atan2(need, Math.max(0.05, Math.min(drop, hinge - p.y))));
      });
      return most;
    };
    DIRS.forEach((d, j) => {
      const top = carried(this.hinge[j]), upper = this.bones[j];
      const lean = Math.min(1.25, cover(thighs, was, d, cut.atBend[j], cut.thick, top.y - middle.y, bendDrop) + 0.2 * Math.max(0, wind.dot(d)));
      const q = yaw.clone().multiply(new THREE.Quaternion().setFromAxisAngle(AXES[j], -lean));
      upper.position.copy(top); upper.quaternion.copy(q);
      if (cut.hem === null) return;
      const lower = this.bones[RING + j], hinge = this.hinge[RING + j].clone().sub(this.hinge[j]).applyQuaternion(q).add(top);
      const drop = cut.bend - cut.hem, reachNow = from(hinge).sub(cut.offBend).dot(d) + cut.atHem[j] - cut.atBend[j];
      const shins = [0, 1].map((i) => from(at(knees[i], ankles[i], hinge.y - drop)).sub(cut.offHem)), shinsWere = [0, 1].map((i) => at(legs.knee[i], legs.ankle[i], cut.hem!).sub(cut.middle).sub(cut.offHem));
      // Not pushed: it drops plumb from the knee, a little stiff; the air lifts it behind.
      const lift = Math.min(1.35, Math.max(0.25 * lean, cover(shins, shinsWere, d, reachNow, cut.thick, from(hinge).y, drop)) + 0.3 * Math.max(0, wind.dot(d)));
      lower.position.copy(hinge);
      lower.quaternion.copy(yaw).multiply(new THREE.Quaternion().setFromAxisAngle(AXES[j], -lift));
    });
  }

  /** On a body that has fallen: each strip lies along the leg on its side. */
  limp(torso: THREE.Quaternion, pelvisRest: THREE.Vector3, pelvis: THREE.Vector3, thighs: THREE.Quaternion[], shins: THREE.Quaternion[]): void {
    const turn = (legs: THREE.Quaternion[], j: number, share: number) => torso.clone().slerp(legs[1].clone().slerp(legs[0], j < WAYS ? clamp01(0.5 + 0.7 * DIRS[j].x) : 0.5), share);
    for (let j = 0; j < RING; j++) {
      const q = turn(thighs, j, 0.85), top = this.hinge[j].clone().sub(pelvisRest).applyQuaternion(torso).add(pelvis);
      this.bones[j].position.copy(top); this.bones[j].quaternion.copy(q);
      if (this.cut.hem === null) continue;
      this.bones[RING + j].position.copy(this.hinge[RING + j]).sub(this.hinge[j]).applyQuaternion(q).add(top);
      this.bones[RING + j].quaternion.copy(q).slerp(turn(shins, j, 1), 0.8);
    }
  }
}

/** A flail's ball, a bunch of bells, a rag on a spear: what hangs from a weapon, by which bone, where, and which way at rest. */
export interface Hung { bone: number; hinge: THREE.Vector3; way: THREE.Vector3 }

/** What is a wing on a figure: the parts it is made of, and where its left one is joined on (the right is the mirror). tail: where an
 *  abdomen slung behind it hangs from (up, back), how many degrees it stands out behind at rest, and over what depth the body goes over into it. */
export interface Winged { part: RegExp; at: [number, number, number]; tail: { at: [number, number]; out: number; from: [number, number] } }
const WINGED: Record<string, Winged> = { 'fly-herald': { part: /Accent|Wings/, at: [0.084, 0.858, -0.057], tail: { at: [0.53, -0.15], out: 30, from: [-0.15, -0.25] } } };
/** Binds the wings of a figure, and its abdomen, to three bones of their own, numbered from `first` (null: it has none). Done once per loaded figure. */
export function wingsOf(figure: THREE.Object3D, name: string, first: number): Winged | null {
  const what = WINGED[name];
  if (!what) return null;
  figure.traverse((o) => {
    const mesh = o as THREE.SkinnedMesh;
    if (!mesh.isSkinnedMesh) return;
    const wing = what.part.test(`${mesh.name} ${mesh.parent?.name ?? ''}`), hips = mesh.skeleton.bones.findIndex((b) => /pelvis/i.test(b.name));
    const at = mesh.geometry.getAttribute('position'), index = mesh.geometry.getAttribute('skinIndex') as THREE.BufferAttribute, weight = mesh.geometry.getAttribute('skinWeight') as THREE.BufferAttribute;
    for (let i = 0; i < at.count; i++) {
      if (wing) { index.setXYZW(i, first + (at.getX(i) > 0 ? 0 : 1), 0, 0, 0); weight.setXYZW(i, 1, 0, 0, 0); continue; }
      const { from } = what.tail, w = smooth((at.getZ(i) - from[0]) / (from[1] - from[0]));
      if (w === 0) continue;
      const bones = [0, 1, 2, 3].map((c) => index.getComponent(i, c)), shares = [0, 1, 2, 3].map((c) => weight.getComponent(i, c)), c = bones.findIndex((b, n) => b === hips && shares[n] > 0), spare = shares.indexOf(Math.min(...shares));
      if (c < 0) continue;
      if (spare === c || w === 1) { index.setComponent(i, c, first + 2); continue; }
      index.setComponent(i, spare, first + 2); weight.setComponent(i, c, shares[c] * (1 - w)); weight.setComponent(i, spare, shares[spare] + shares[c] * w);
    }
    index.needsUpdate = weight.needsUpdate = true;
  });
  return what;
}

/** Wings that shiver as it hangs in the air, beat as it goes, and fall open when it does. */
export class Wings {
  private readonly bones = [0, 1, 2].map((i) => { const b = new THREE.Bone(); b.name = i < 2 ? `wing${i}` : 'abdomen'; return b; });
  private readonly rest0 = [0, 1, 2].map(() => new THREE.Quaternion());
  private readonly hung = V();
  private readonly metre = V(1, 1, 1);

  constructor(private readonly what: Winged, figure: THREE.Object3D, chest: THREE.Object3D, hips: THREE.Object3D, first: number) {
    figure.updateWorldMatrix(true, true);   // (its parents too: it may just have been put on the table)
    const made = new Map<THREE.Skeleton, THREE.Skeleton>();
    let space: THREE.Matrix4 | null = null;
    figure.traverse((o) => { const m = o as THREE.SkinnedMesh; if (!space && m.isSkinnedMesh) space = m.skeleton.bones[0].matrixWorld.clone().multiply(m.skeleton.boneInverses[0]); });   // (from the shape's own measure to the world, at rest)
    if (!space) return;
    this.bones.forEach((b, i) => {
      const on = i < 2 ? chest : hips, spot = i < 2 ? V(what.at[0] * (i === 0 ? 1 : -1), what.at[1], what.at[2]) : V(0, ...what.tail.at);
      b.position.copy(on.worldToLocal(spot.applyMatrix4(space!)));
      b.quaternion.copy(on.getWorldQuaternion(new THREE.Quaternion()).invert().multiply(figure.getWorldQuaternion(new THREE.Quaternion())));
      this.rest0[i].copy(b.quaternion);
      on.add(b); b.updateMatrixWorld(true);
    });
    this.hung.copy(this.bones[2].position); this.metre.setFromMatrixScale(space).divide(hips.getWorldScale(V()));
    figure.traverse((o) => {
      const mesh = o as THREE.SkinnedMesh;
      if (!mesh.isSkinnedMesh) return;
      let own = made.get(mesh.skeleton);
      if (!own) {
        const bones = [...mesh.skeleton.bones], bind = [...mesh.skeleton.boneInverses];
        while (bones.length < first) { bones.push(bones[0]); bind.push(bind[0]); }
        made.set(mesh.skeleton, own = new THREE.Skeleton([...bones, ...this.bones], [...bind, ...this.bones.map((b) => b.matrixWorld.clone().invert().multiply(space!))]));
      }
      mesh.bind(own, mesh.bindMatrix);
    });
  }

  /** up: how far the tips are raised (degrees); ahead: how far they are brought forward. */
  private set(up: number, ahead: number): void {
    this.bones.slice(0, 2).forEach((b, i) => { const o = i === 0 ? 1 : -1; b.quaternion.copy(this.rest0[i]).multiply(new THREE.Quaternion().setFromEuler(new THREE.Euler(0, -ahead * o * RAD, up * o * RAD, 'YXZ'))); });
  }
  /** The abdomen swung back and up by so many degrees, and shifted (up, ahead) from where it hangs. */
  private sling(by: number, up = 0, ahead = 0): void {
    const b = this.bones[2];
    b.quaternion.copy(this.rest0[2]).multiply(new THREE.Quaternion().setFromAxisAngle(V(1, 0, 0), by * RAD));
    b.position.copy(V(0, up, ahead).multiply(this.metre).applyQuaternion(this.rest0[2])).add(this.hung);
  }
  rest(): void { this.set(0, 0); this.sling(0); }
  /** At moment t; air: how hard it goes (0..1). */
  beat(t: number, air: number): void { const w = Math.sin(t * Math.PI * 2 * 5.3); this.set((4.5 + 13 * air) * w + 3 * Math.sin(t * 2.3) + 4 * air, -5 * air * Math.cos(t * Math.PI * 2 * 5.3)); this.sling(2.5 * Math.sin(t * 2.3 - 0.9) + 9 * air); }
  /** On a body that falls: torso, how far that has turned from upright; high: how far its hips are over its lowest joint. The abdomen
   *  comes to lie along the ground: out behind one that sits, between the legs of one on its back. */
  limp(torso: THREE.Quaternion, high: number): void {
    const up = UP.clone().applyQuaternion(torso).y, front = V(0, 0, 1).applyQuaternion(torso).y, w = clamp01((0.95 - up) / 0.7), low = 1 - smooth((high - 0.2) / 0.2), back = smooth((front - 0.1) / 0.3);
    this.set(-24 * w, 26 * w);
    const flat = Math.atan2(up, -front) / RAD, sits = (flat < 0 ? flat + 180 : flat) - this.what.tail.out, lies = flat - 188 - this.what.tail.out, lift = 0.16 * low * clamp01(1 + 1.6 * front);   // (the turns that lay it level behind, and ahead)
    this.sling(low * clamp01(1 + 1.6 * front) * ((1 - back) * Math.min(100, sits) + back * lies), lift * up, lift * front);
  }
}


/** Swings it: a weight on a cord that comes after the hand, falls back and settles as sculpted. */
export class Dangle {
  private readonly bone = new THREE.Bone();
  private readonly at = V();
  private readonly speed = V();
  private readonly from = V();
  private last = -Infinity;

  constructor(readonly hung: Hung, figure: THREE.Object3D, space: THREE.Object3D) {
    this.bone.name = 'loose';
    this.rest();
    space.add(this.bone);
    const inverse = new THREE.Matrix4().makeTranslation(-hung.hinge.x, -hung.hinge.y, -hung.hinge.z), made = new Map<THREE.Skeleton, THREE.Skeleton>();
    figure.traverse((o) => {
      const mesh = o as THREE.SkinnedMesh;
      if (!mesh.isSkinnedMesh) return;
      let own = made.get(mesh.skeleton);
      if (!own) {
        const bones = [...mesh.skeleton.bones], bind = [...mesh.skeleton.boneInverses];
        while (bones.length < hung.bone) { bones.push(bones[0]); bind.push(bind[0]); }
        made.set(mesh.skeleton, own = new THREE.Skeleton([...bones, this.bone], [...bind, inverse]));
      }
      mesh.bind(own, mesh.bindMatrix);
    });
  }

  rest(): void { this.bone.position.copy(this.hung.hinge); this.bone.quaternion.identity(); this.last = -Infinity; }

  /** On a body that falls it goes with the hand. */
  stiff(turn: THREE.Quaternion, handRest: THREE.Vector3, hand: THREE.Vector3): void {
    this.bone.position.copy(this.hung.hinge).sub(handRest).applyQuaternion(turn).add(hand); this.bone.quaternion.copy(turn); this.last = -Infinity;
  }

  /** At moment t, hanging from a point given in the skeleton's space. The weight feels the body's own motion, not the
   *  figure's way over the table (that is far quicker than a man walks, and would whirl it round). */
  swing(t: number, hinge: THREE.Vector3): void {
    const from = hinge.clone(), still = this.hung.way.clone().normalize(), long = this.hung.way.length();
    const gone = t - this.last;
    if (!(gone >= 0 && gone < 0.25)) { this.at.copy(from).addScaledVector(still, long); this.speed.set(0, 0, 0); }
    else { const pull = from.clone().sub(this.from).divideScalar(Math.max(gone, 1e-4)), start = this.from.clone(); for (let left = gone; left > 1e-5;) {
      const dt = Math.min(left, 1 / 120); left -= dt;
      start.addScaledVector(pull, dt);   // the hand's own way between two frames; the swing dies down against it, not against still air
      this.speed.sub(pull).addScaledVector(still, 90 * long * dt).multiplyScalar(Math.exp(-5 * dt)).add(pull);
      const next = this.at.clone().addScaledVector(this.speed, dt), way = next.sub(start).setLength(long).add(start);
      this.speed.copy(way).sub(this.at).divideScalar(dt).clampLength(0, 40 * long + pull.length());
      this.at.copy(way);
    } }
    this.last = t; this.from.copy(from);
    this.bone.position.copy(hinge);
    this.bone.quaternion.setFromUnitVectors(this.hung.way.clone().normalize(), this.at.clone().sub(hinge).normalize());
  }
}
