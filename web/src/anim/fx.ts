import * as THREE from 'three';
import { burst, flameJet, setAge, type RecipeName } from '../effects';
import { clamp01 } from './maths';
import type { Fling } from './profile';
import type { Live, Unit } from './types';

// What flies, flashes, burns and settles: the effects of the engine's beats, from the muzzle or hand the figure really has
// there at that moment. Each belongs to its beat; what outlives it (smoke, a spent case, debris) keeps its own clock.

/** What the effects need to know of the play. */
export interface Scene {
  unit(id: string | null): Unit | undefined;
  /** Whether a model's gun is up and aimed now. */
  aimed(id: string): boolean;
  live(): readonly Live[];
  now(): number;
  timeScale(): number;
}

export const BLASTS = new Set(['Explosion', 'MineBlast', 'MartyrBlast']);
/** The beats that draw something. */
const DRAWN = new Set([...BLASTS, 'MuzzleFlash', 'Tracer', 'Flame', 'HitPuff', 'DirtPuff', 'Strike', 'Impact', 'Lob', 'Scatter', 'Dust', 'Shrapnel', 'Gas', 'Fire']);
export const drawn = (kind: string): boolean => DRAWN.has(kind);

// The flash at the muzzle: three crossed painted tongues, pointing forward (+x).
let flashShape: THREE.BufferGeometry | null = null, flashPaint: THREE.DataTexture | null = null;
function flashParts(): [THREE.BufferGeometry, THREE.DataTexture] {
  if (!flashShape) flashShape = new THREE.PlaneGeometry(1.9, 0.8).translate(0.75, 0, 0);
  if (!flashPaint) {
    const w = 24, h = 12, data = new Uint8Array(w * h * 4);
    for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
      const along = (x + 0.5) / w, across = Math.abs((y + 0.5) / h * 2 - 1);
      const width = Math.sin(Math.PI * Math.min(1, 0.12 + along * 0.95)) * (1 - along * 0.45) + ((x * 7 + y * 3) % 5 === 0 ? 0.18 : 0);
      const i = (y * w + x) * 4, hot = across < width * 0.4 && along < 0.65;
      data.set([255, hot ? 250 : 190, hot ? 220 : 90, across < width ? (hot ? 255 : 190) : 0], i);
    }
    flashPaint = new THREE.DataTexture(data, w, h, THREE.RGBAFormat);
    flashPaint.colorSpace = THREE.SRGBColorSpace;
    flashPaint.needsUpdate = true;
  }
  return [flashShape, flashPaint];
}

export class Effects {
  readonly group = new THREE.Group();
  /** One light for every muzzle flash (always in the scene, so no shader is rebuilt when a shot is fired). */
  readonly glow = new THREE.PointLight(0xffc060, 0, 7, 1.6);
  private extras: { obj: THREE.Object3D; t0: number; t1: number; step: (o: THREE.Object3D, p: number) => void }[] = [];

  constructor(stage: THREE.Scene, private readonly scene: Scene) { stage.add(this.group, this.glow); }

  get lingering(): boolean { return this.extras.length > 0; }

  clear(): void {
    for (const child of [...this.group.children]) this.group.remove(child);
    this.extras = [];
    this.glow.intensity = 0;
  }

  /** Draws a beat at moment t; returns true on its first frame. */
  play(b: Live, t: number): boolean {
    const first = !b.spawned;
    if (first) { b.spawned = true; b.fx = this.make(b); if (b.fx) this.group.add(b.fx); }
    if (b.fx) this.update(b, b.fx, clamp01((t - b.t0) / Math.max(b.seconds, 1e-6)));
    return first;
  }

  /** A beat that is over. */
  end(b: Live): void {
    if (b.kind === 'MuzzleFlash' || BLASTS.has(b.kind)) this.glow.intensity = 0;
    if (b.fx) { this.group.remove(b.fx); b.fx = null; }
  }

  /** What outlives its beat goes on. */
  tick(t: number): void {
    if (this.extras.length === 0) return;
    const keep: typeof this.extras = [];
    for (const e of this.extras) {
      if (t >= e.t1) { this.group.remove(e.obj); continue; }
      if (t >= e.t0) e.step(e.obj, clamp01((t - e.t0) / Math.max(e.t1 - e.t0, 1e-6)));
      keep.push(e);
    }
    this.extras = keep;
  }

  /** What a shot leaves: a puff of smoke that drifts up and a brass case thrown out to the side that falls. */
  private afterShot(at: THREE.Vector3, yaw: number, b: Live): void {
    const t = this.scene.now();
    this.linger('muzzleSparks', at, 0.22);
    this.linger('gunSmoke', at, 0.9);
    const casing = new THREE.Mesh(new THREE.CylinderGeometry(0.018, 0.018, 0.07, 5), new THREE.MeshBasicMaterial({ color: 0xd8b04a }));
    casing.position.copy(at);
    this.group.add(casing);
    const side = (b.start * 13 + b.model.length) % 2 < 1 ? 1 : -1;
    const dx = Math.sin(yaw + Math.PI / 2) * side * 0.9, dz = Math.cos(yaw + Math.PI / 2) * side * 0.9;
    this.extras.push({ obj: casing, t0: t + 0.03 * this.scene.timeScale(), t1: t + 0.6 * this.scene.timeScale(), step: (o, p) => { o.position.set(at.x + dx * p, Math.max(0.05, at.y + 0.5 * p - 3.2 * p * p), at.z + dz * p); o.rotation.set(p * 14, 0, p * 9); } });
  }

  /** A burst that plays on its own clock and may outlive the beat that made it (times are Fast seconds). */
  private linger(name: RecipeName, at: THREE.Vector3, seconds: number, size = 1, delay = 0): void {
    const t = this.scene.now() + delay * this.scene.timeScale();
    const o = burst(name, at, size);
    this.group.add(o);
    this.extras.push({ obj: o, t0: t, t1: t + seconds * this.scene.timeScale(), step: setAge });
  }

  /** Where a shot leaves the gun: at shoulder height, out in front of the firer toward its target. */
  private muzzle(id: string, toward: string | null, at: { x: number; y: number } | null): THREE.Vector3 | null {
    const u = this.scene.unit(id);
    if (!u) return null;
    if (u.rig && !u.rig.mover.gun) return u.rig.mover.source();   // what it casts leaves its hand, not a barrel
    // An aimed gun fires from its own muzzle.
    const aimed = u.rig && this.scene.aimed(id) ? u.rig.mover.muzzle() : null;
    if (aimed) return aimed;
    const o = this.scene.unit(toward);
    const tx = o ? o.x : at?.x, ty = o ? o.y : at?.y;
    let dx = Math.sin(u.pivot.rotation.y), dz = Math.cos(u.pivot.rotation.y);
    if (tx !== undefined && ty !== undefined) { const n = Math.hypot(tx - u.x, ty - u.y); if (n > 0.01) { dx = (tx - u.x) / n; dz = (ty - u.y) / n; } }
    return new THREE.Vector3(u.x + dx * 0.5, u.standing + 0.06 + u.tall * 0.55, u.y + dz * 0.5);
  }

  /** A glowing bolt (a bullet's streak, a jet of flame): a thin cylinder laid between two points. */
  private bolt(from: THREE.Vector3, to: THREE.Vector3, head: number, tail: number, o: THREE.Object3D): void {
    const a = from.clone().lerp(to, tail), b = from.clone().lerp(to, head);
    const dir = b.clone().sub(a), length = dir.length();
    if (length < 1e-4) { o.visible = false; return; }
    o.visible = true;
    o.position.copy(a).add(b).multiplyScalar(0.5);
    o.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), dir.normalize());
    o.scale.set(1, length, 1);
  }

  /** Where a shot ends: the target's chest on a hit; on a miss it flies on past, a little to one side and low. */
  private shotEnd(b: Live, start: THREE.Vector3): THREE.Vector3 | null {
    const z = this.chest(b.other);
    if (!z) return null;
    if (b.hit) return z;
    const dir = z.clone().sub(start); dir.y = 0;
    const side = new THREE.Vector3(-dir.z, 0, dir.x).normalize();
    const sign = (b.model.length + b.start * 7) % 2 < 1 ? 1 : -1;
    return z.clone().add(dir.normalize().multiplyScalar(2.2)).add(side.multiplyScalar(0.55 * sign)).setY(z.y - 0.45);
  }

  /** What a model without a gun sends in place of a bullet (null: it has one, or no skeleton to tell by). */
  private fling(id: string): Fling | null { return this.scene.unit(id)?.rig?.mover.fling ?? null; }

  private chest(id: string | null): THREE.Vector3 | null {
    const u = this.scene.unit(id);
    return u ? new THREE.Vector3(u.x, u.standing + 0.8, u.y) : null;
  }

  private make(b: Live): THREE.Object3D | null {
    const ball = (colour: number) => new THREE.Mesh(new THREE.SphereGeometry(1, 6, 4), new THREE.MeshBasicMaterial({ color: colour }));
    const spot = b.at ? new THREE.Vector3(b.at.x, 0.3, b.at.y) : this.chest(b.model);
    switch (b.kind) {
      case 'MuzzleFlash': {
        const fling = this.fling(b.model), flame = this.scene.live().some((o) => o.kind === 'Flame' && o.model === b.model && Math.abs(o.t0 - b.t0) < 1e-3);
        this.glow.color.setHex(fling === 'light' ? 0xffe6b0 : fling === 'fire' || flame ? 0xff8a30 : 0xffc060);
        if (fling || flame) {   // no powder, no case: fire or light gathers at the hand (a hurled stone shows nothing), a jet at its nozzle
          const from = fling === 'hurl' && !flame ? null : this.muzzle(b.model, b.other, b.at);
          if (from) { this.glow.position.copy(from); this.linger(fling === 'light' && !flame ? 'castLight' : 'castFire', from, 0.35); }
          return null;
        }
        // A star of three crossed flashes and a hot core at the muzzle, a puff of smoke and a spent case that leave behind.
        const g = new THREE.Group();
        const c = this.muzzle(b.model, b.other, b.at);
        const [shape, paint] = flashParts();
        const flash = new THREE.MeshBasicMaterial({ map: paint, transparent: true, opacity: 1, depthWrite: false, blending: THREE.AdditiveBlending, side: THREE.DoubleSide });
        for (let i = 0; i < 3; i++) { const q = new THREE.Mesh(shape, flash); q.rotation.x = (i * Math.PI) / 3; g.add(q); }
        if (c) {
          g.position.copy(c);
          const o = this.scene.unit(b.other), tx = o ? o.x : b.at?.x, ty = o ? o.y : b.at?.y;
          if (tx !== undefined && ty !== undefined) g.rotation.y = Math.atan2(tx - c.x, ty - c.z) - Math.PI / 2;
          this.glow.position.copy(c);
          this.afterShot(c, g.rotation.y, b);
        }
        return g;
      }
      case 'Tracer': {
        const fling = this.fling(b.model);
        if (fling) {
          const from = b.origin = this.muzzle(b.model, b.other, b.at) ?? undefined, to = from ? this.shotEnd(b, from) : null;
          if (!from || !to) return null;
          if (fling === 'hurl') return new THREE.Mesh(new THREE.DodecahedronGeometry(0.07), new THREE.MeshLambertMaterial({ color: 0x57504a, flatShading: true }));
          if (b.hit) this.linger(fling === 'fire' ? 'castFire' : 'castLight', to, 0.4, 1.2, b.seconds / this.scene.timeScale());
          return burst(fling === 'fire' ? 'boltFire' : 'boltLight', from);
        }
        const m = new THREE.Mesh(new THREE.CylinderGeometry(0.022, 0.022, 1, 5), new THREE.MeshBasicMaterial({ color: 0xfff0b0, transparent: true, opacity: 0.95, depthWrite: false, blending: THREE.AdditiveBlending }));
        m.visible = false;
        return m;
      }
      case 'Flame': { const jet = flameJet(); jet.visible = false; return jet; }
      case 'HitPuff': return this.spatter('blood', this.chest(b.model));
      case 'DirtPuff': return this.spatter('dirt', this.chest(b.model));
      case 'Strike': return this.spatter('clash', this.chest(b.model));
      case 'Impact': { const c = this.chest(b.model); if (c) c.y = (this.scene.unit(b.model)?.standing ?? 0) + 0.15; return this.spatter('dust', c); }
      case 'Explosion': case 'MineBlast': case 'MartyrBlast': {
        // The flash, fire and sparks belong to the beat; debris and rolling smoke play on after it.
        const at = spot ?? new THREE.Vector3();
        const size = Math.max(0.6, b.size * 0.8) * (b.kind === 'MineBlast' ? 0.85 : 1);
        this.glow.position.copy(at).y += 0.6;
        this.linger('debris', at, b.kind === 'MineBlast' ? 1 : 0.85, size);
        this.linger('rolling', at, 1.1, size);
        return this.spatter('blastFlash', at, size);
      }
      case 'Lob': return ball(0x2a2a22);
      case 'Scatter': return ball(0x3a3a2a);
      case 'Dust': return this.spatter('dust', spot);
      case 'Shrapnel': return this.spatter('shrapnel', this.chest(b.model));
      case 'Gas': return this.spatter('gas', this.chest(b.model));
      case 'Fire': {
        const c = this.chest(b.model);
        if (!c) return null;
        c.y -= 0.45;
        this.linger('burnSmoke', c, 1.1);
        return this.spatter('burning', c);
      }
      default: return null;
    }
  }

  private spatter(name: RecipeName, at: THREE.Vector3 | null, size = 1): THREE.Object3D | null {
    return at ? burst(name, at, size) : null;
  }

  private update(b: Live, o: THREE.Object3D, p: number): void {
    switch (b.kind) {
      case 'Tracer': case 'Flame': {
        const flung = b.kind === 'Tracer' && b.origin;
        const a = flung || this.muzzle(b.model, b.other, b.at);
        const z = a ? (b.kind === 'Tracer' ? this.shotEnd(b, a) : this.chest(b.other)) : null;
        if (!a || !z) break;
        if (flung) {
          // Fire and light fly straight with their trail behind; a stone goes over in a low arc, tumbling.
          o.position.copy(a).lerp(z, p);
          if (o instanceof THREE.Points) { o.lookAt(z.clone().add(z).sub(a)); setAge(o, p); }
          else { o.position.y += Math.sin(Math.PI * p) * Math.min(0.8, a.distanceTo(z) * 0.08); o.rotation.set(p * 11, p * 4, 0); }
          break;
        }
        // A bullet is a short bright streak at speed; a jet of flame is painted tongues rolling out to the target.
        const length = a.distanceTo(z), tail = Math.min(0.5, 1.8 / Math.max(length, 0.5));
        if (b.kind === 'Tracer') this.bolt(a, z, p, Math.max(0, p - tail), o);
        else { o.visible = true; o.position.copy(a); o.lookAt(z); o.scale.set(1, 1, length); setAge(o, p); }
        break;
      }
      case 'MuzzleFlash': {
        // Brightest at once, gone in a blink; the light goes with it.
        const k = Math.pow(1 - p, 2.2);
        o.scale.setScalar(0.2 + 0.2 * (1 - k));
        o.traverse((c) => { const m = (c as THREE.Mesh).material as THREE.MeshBasicMaterial | undefined; if (m && 'opacity' in m) m.opacity = k; });
        this.glow.intensity = 9 * k;
        break;
      }
      case 'Lob': case 'Scatter': {
        const a = b.kind === 'Lob' ? (b.origin ??= this.scene.unit(b.model)?.rig?.mover.hand() ?? this.chest(b.model) ?? undefined) ?? null : b.from ? new THREE.Vector3(b.from.x, 0.3, b.from.y) : null;
        const z = b.kind === 'Lob' ? (b.other ? this.chest(b.other) : b.at ? new THREE.Vector3(b.at.x, 0.3, b.at.y) : null) : b.at ? new THREE.Vector3(b.at.x, 0.3, b.at.y) : null;
        if (!a || !z) break;
        o.position.copy(a.clone().lerp(z, p));
        o.position.y += Math.sin(Math.PI * p) * (b.kind === 'Lob' ? 2.2 : 0.6);
        o.scale.setScalar(0.1);
        break;
      }
      case 'Explosion': case 'MineBlast': case 'MartyrBlast':
        setAge(o, p);
        this.glow.intensity = 14 * Math.max(0, 1 - p * 3);
        break;
      default: setAge(o, p); break;
    }
  }
}
