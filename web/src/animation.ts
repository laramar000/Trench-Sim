import * as THREE from 'three';
import { WALK, type Rig } from './rig';

// What the battlefield plays for the new events of an update (web P5). The rules engine's own Choreography (Client.Core)
// decides which beats there are and when; this file only draws them: glides, turns, lunges, flinches, falls and the
// effects (flash, tracer, puff, blast). Display only: the scene drawn after the beats is always the server's.
export interface Impact { dx: number; dy: number; strength: number; lift: number; hit: number }
export interface BeatIn {
  impact?: Impact | null;
  kind: string; start: number; seconds: number; model: string; other: string | null; hit: boolean;
  path: { x: number; y: number }[] | null; charging: string | null; from: { x: number; y: number } | null;
  at: { x: number; y: number } | null; size: number;
}
export interface AnimIn { skip: boolean; length: number; beats: BeatIn[] }

/** One drawn model: its group sits at the model's place; the pivot carries its facing, the copy its lying pose. */
export interface Unit {
  id: string; group: THREE.Group; pivot: THREE.Group; copy: THREE.Object3D; x: number; y: number; standing: number;
  yaw: number; lying: boolean; standY: number; lyingY: number; lyingZ: number;
  /** The figure's height in inches, its skeleton (null: it tips over instead) and the fall it lies in (frames x 15 x 3). */
  tall: number; rig: Rig | null; frames: number[] | null;
  /** True for a body that fell out of the match (Out of Action), false for a model still on the table. */
  fallen: boolean;
}

interface Live extends BeatIn { t0: number; t1: number; spawned: boolean; fx: THREE.Object3D | null }

const POSING = new Set(['Glide', 'Flinch', 'Turn', 'Lunge', 'Lean', 'Fall', 'Rise', 'Casualty', 'Recoil', 'Wound', 'Brace', 'DigIn', 'Rally', 'Reach']);
const ease = (p: number) => p * p * (3 - 2 * p);
const clamp01 = (p: number) => Math.min(1, Math.max(0, p));

function lerpAngle(a: number, b: number, p: number): number {
  let d = (b - a) % (Math.PI * 2);
  if (d > Math.PI) d -= Math.PI * 2;
  if (d < -Math.PI) d += Math.PI * 2;
  return a + d * p;
}

export class Animator {
  private live: Live[] = [];
  private end = 0;
  private units = new Map<string, Unit>();
  private readonly shownYaw = new Map<string, number>();
  readonly fx = new THREE.Group();
  /** Works a body's fall out (the host's Client.Core solver): flat joint frames, or null without a table. Set by the page. */
  simulate: ((model: string, joints: number[], ground: number, push: [number, number, number], height: number, hit: number, down: boolean) => number[] | null) | null = null;
  private readonly falls = new Map<string, number[] | null>();
  private readonly posed = new Map<string, string>();
  /** What the page's checks read: beats started, beats finished, poses applied while playing. */
  stats = { scheduled: 0, started: 0, finished: 0, skipped: 0, frames: 0, falls: 0, walks: 0 };

  constructor(stage: THREE.Scene, private readonly now: () => number = () => performance.now() / 1000) {
    stage.add(this.fx);
  }

  /** How much longer than the engine's plan everything plays (Full is slowed so each step can be followed; Fast is as planned). */
  timeScale = 1;

  get busy(): boolean { return this.live.length > 0 && this.now() < this.end; }

  /** Takes the beats of an update, after whatever still plays (or now, if nothing does). */
  schedule(anim: AnimIn | undefined): void {
    if (!anim) return;
    if (anim.skip) { this.finish(); return; }
    const now = this.now();
    if (this.live.length === 0) this.end = now;
    const start = Math.max(now, this.end);
    const k = this.timeScale;
    for (const b of anim.beats) {
      const seconds = b.seconds * k;
      this.live.push({ ...b, seconds, start: b.start * k, t0: start + b.start * k, t1: start + b.start * k + seconds, spawned: false, fx: null });
    }
    this.end = Math.max(this.end, start + anim.length * k);
    this.stats.scheduled += anim.beats.length;
  }

  /** The units a redraw made: poses are applied at once, so the first frame never shows the finished picture. */
  bind(units: Map<string, Unit>): void {
    this.units = units;
    this.apply();
  }

  /** Everything finished at once (a command sent, a new match, a catch-up): effects gone, models at rest. */
  finish(): void {
    if (this.live.length > 0) this.stats.skipped++;
    this.live = [];
    this.end = this.now();
    this.shownYaw.clear();
    this.clearEffects();
    this.apply();
  }

  /** A new match remembers nothing of the last one. */
  reset(): void {
    this.falls.clear();
    this.posed.clear();
    this.units = new Map();
    this.finish();
  }

  /** Called every frame. */
  frame(): void {
    if (this.live.length === 0 && this.fx.children.length === 0) return;
    this.apply();
  }

  private clearEffects(): void {
    for (const child of [...this.fx.children]) this.fx.remove(child);
  }

  private apply(): void {
    const t = this.now();
    this.stats.frames++;
    const byModel = new Map<string, Live[]>();
    for (const b of this.live) {
      let list = byModel.get(b.model);
      if (!list) byModel.set(b.model, list = []);
      list.push(b);
    }
    for (const u of this.units.values()) this.pose(u, byModel.get(u.id) ?? [], t);
    for (const b of this.live) this.effect(b, t);
    // Finished beats leave; a model's last pose then is its rest.
    const still: Live[] = [];
    for (const b of this.live) {
      if (t >= b.t1 && (b.spawned || POSING.has(b.kind))) {
        this.stats.finished++;
        if (b.fx) { this.fx.remove(b.fx); b.fx = null; }
      } else if (t >= b.t1 && !b.spawned) {
        // An effect whose time passed unseen (a slow frame): never drawn, simply over.
        this.stats.finished++;
      } else still.push(b);
    }
    this.live = still;
    if (this.live.length === 0) this.end = t;
  }

  private pose(u: Unit, beats: Live[], t: number): void {
    let x = u.x, y = u.y, yaw = this.shownYaw.get(u.id) ?? u.yaw, tilt = u.lying ? 1 : 0, pitch = 0, crouch = 1;
    let dx = 0, dz = 0;
    let walk: { phase: number; weight: number } | null = null, ragBeat: Live | null = null;
    const firstGlide = beats.find((b) => b.kind === 'Glide' && b.from);
    if (firstGlide?.from) { x = firstGlide.from.x; y = firstGlide.from.y; }
    const toward = (other: string | null, at: { x: number; y: number } | null) => {
      const o = other ? this.units.get(other) : undefined;
      const px = o ? o.x : at?.x, py = o ? o.y : at?.y;
      return px === undefined || py === undefined ? null : { x: px - x, y: py - y };
    };
    for (const b of beats) {
      const p = clamp01((t - b.t0) / Math.max(b.seconds, 1e-6)), running = t >= b.t0 && t < b.t1, done = t >= b.t1;
      switch (b.kind) {
        case 'Glide': {
          const way = [b.from ?? { x, y }, ...(b.path ?? [])];
          if (done) { const end = way[way.length - 1]; x = end.x; y = end.y; }
          else if (running) {
            const at = pointAlong(way, ease(p));
            x = at.x; y = at.y;
            if (u.rig) {
              // Walk cycle: a step every 0.55 of the figure's height along the way, at most 7 a second; fades in and out.
              let length = 0;
              for (let i = 1; i < way.length; i++) length += Math.hypot(way[i].x - way[i - 1].x, way[i].y - way[i - 1].y);
              const steps = length / (WALK.stepLength * u.tall), rate = steps / Math.max(b.seconds, 1e-6);
              const slow = rate > WALK.maxStepsPerSecond ? WALK.maxStepsPerSecond / rate : 1;
              const edge = Math.min(p, 1 - p) / 0.15;
              walk = { phase: Math.PI * steps * ease(p) * slow, weight: ease(Math.min(1, edge)) };
            }
          }
          break;
        }
        case 'Turn': {
          const d = toward(b.other, b.at);
          if (!d || Math.hypot(d.x, d.y) < 0.01) break;
          const target = Math.atan2(d.x, d.y);
          if (done) { yaw = target; this.shownYaw.set(u.id, target); }
          else if (running) yaw = lerpAngle(this.shownYaw.get(u.id) ?? u.yaw, target, ease(p));
          break;
        }
        case 'Lunge':
          if (running) { const d = toward(b.other, null); if (d) { const n = Math.hypot(d.x, d.y) || 1; const s = 0.6 * Math.sin(Math.PI * p); dx += (d.x / n) * s; dz += (d.y / n) * s; } }
          break;
        case 'Lean':
          if (running) pitch = Math.max(pitch, 0.28 * ease(Math.min(1, p * 3)) * (1 - (p > 0.8 ? (p - 0.8) * 5 : 0)));
          break;
        case 'Flinch': case 'Wound': case 'Recoil':
          if (running) {
            const d = toward(b.other, null);
            const amp = (b.kind === 'Recoil' ? 0.12 : 0.18) * (1 + b.size * 0.25);
            if (d) { const n = Math.hypot(d.x, d.y) || 1; const s = Math.sin(Math.PI * p) * amp; const sign = b.kind === 'Recoil' ? 1 : -1; dx += (d.x / n) * s * -sign; dz += (d.y / n) * s * -sign; }
            pitch -= 0.22 * Math.sin(Math.PI * p) * (b.kind === 'Recoil' ? 0.5 : 1);
          }
          break;
        case 'Fall': case 'Casualty':
          ragBeat = b;
          if (t < b.t0) tilt = 0; else if (running) tilt = ease(p); else tilt = 1;
          break;
        case 'Rise':
          if (t < b.t0) tilt = 1; else if (running) tilt = 1 - ease(p); else tilt = 0;
          break;
        case 'Brace': case 'DigIn':
          if (running) crouch = 1 - 0.14 * Math.sin(Math.PI * p);
          break;
        case 'Rally':
          if (running) crouch = 1 + 0.06 * Math.sin(Math.PI * p);
          break;
        case 'Reach':
          if (running) { const d = toward(b.other, null); if (d) { const n = Math.hypot(d.x, d.y) || 1; const s = 0.35 * Math.sin(Math.PI * p); dx += (d.x / n) * s; dz += (d.y / n) * s; } pitch += 0.2 * Math.sin(Math.PI * p); }
          break;
        default: break;
      }
    }
    u.group.position.set(x + dx, u.standing, y + dz);
    u.pivot.rotation.order = 'YXZ';
    u.pivot.rotation.set(pitch, yaw, 0);
    u.pivot.scale.set(1, crouch, 1);
    if (u.rig) {
      // A figure with a skeleton goes limp by its ragdoll (or walks); it never tips over as one piece.
      u.copy.rotation.x = 0;
      u.copy.position.set(0, u.standY, 0);
      const key = walk ? `w${Math.round(walk.phase * 40)}:${Math.round(walk.weight * 20)}` : tilt > 0 ? `f${Math.round(tilt * 400)}:${u.frames ? 1 : 0}` : 'rest';
      if (this.posed.get(u.id) !== key) {
        this.posed.set(u.id, key);
        if (walk && tilt === 0) { u.rig.poseWalk(walk.phase, walk.weight); this.stats.walks++; }
        else if (tilt > 0) {
          u.group.updateWorldMatrix(true, true);
          u.frames ??= this.fallOf(u, ragBeat);
          if (u.frames) u.rig.poseFrames(u.frames, tilt); else { u.rig.reset(); u.copy.rotation.x = -Math.PI / 2 * tilt; u.copy.position.y = u.standY + (u.lyingY - u.standY) * tilt; u.copy.position.z = u.lyingZ * tilt; }
        } else u.rig.reset();
      }
    } else {
      u.copy.rotation.x = -Math.PI / 2 * tilt;
      u.copy.position.y = u.standY + (u.lyingY - u.standY) * tilt;
      u.copy.position.z = u.lyingZ * tilt;
    }
  }

  /** The fall a body lies in: thrown the way its last hit sent it (else backwards), worked out by Client.Core's solver. */
  private fallOf(u: Unit, beat: Live | null): number[] | null {
    if (!u.rig || !this.simulate) return null;
    const impact = beat?.impact;
    const push: [number, number, number] = impact
      ? [impact.dx * impact.strength, impact.lift, impact.dy * impact.strength]
      : [-Math.sin(u.pivot.rotation.y) * 0.5, 0, -Math.cos(u.pivot.rotation.y) * 0.5];
    const down = beat ? beat.kind === 'Fall' : !u.fallen;
    const key = `${u.id}|${u.x.toFixed(2)},${u.y.toFixed(2)}|${down}|${push.map((n) => n.toFixed(2)).join(',')}`;
    if (this.falls.has(key)) return this.falls.get(key) ?? null;
    // Standing: the pose at rest, at the place and facing it has now.
    u.rig.reset();
    u.group.updateWorldMatrix(true, true);
    const frames = this.simulate(u.id, u.rig.standingWorld(), u.standing + 0.06, push, u.tall, impact?.hit ?? 0.65, down);
    this.falls.set(key, frames);
    this.stats.falls++;
    return frames;
  }

  private effect(b: Live, t: number): void {
    if (POSING.has(b.kind) || t < b.t0) return;
    const p = clamp01((t - b.t0) / Math.max(b.seconds, 1e-6));
    if (!b.spawned) {
      b.spawned = true;
      this.stats.started++;
      b.fx = this.make(b);
      if (b.fx) this.fx.add(b.fx);
    }
    if (b.fx) this.update(b, b.fx, p);
  }

  private chest(id: string | null): THREE.Vector3 | null {
    const u = id ? this.units.get(id) : undefined;
    return u ? new THREE.Vector3(u.x, u.standing + 0.8, u.y) : null;
  }

  private make(b: Live): THREE.Object3D | null {
    const mat = (colour: number, opacity = 0.7) => new THREE.MeshBasicMaterial({ color: colour, transparent: true, opacity, depthWrite: false });
    const ball = (colour: number) => new THREE.Mesh(new THREE.SphereGeometry(1, 10, 8), mat(colour));
    const line = (colour: number) => new THREE.Line(new THREE.BufferGeometry().setFromPoints([new THREE.Vector3(), new THREE.Vector3()]), new THREE.LineBasicMaterial({ color: colour }));
    const spot = b.at ? new THREE.Vector3(b.at.x, 0.3, b.at.y) : this.chest(b.model);
    switch (b.kind) {
      case 'MuzzleFlash': { const m = ball(0xffd96a); const c = this.chest(b.model); if (c) m.position.copy(c); return m; }
      case 'Tracer': return line(0xfff0b0);
      case 'Flame': return line(0xff7a2a);
      case 'HitPuff': { const m = ball(0xa81e1e); const c = this.chest(b.model); if (c) m.position.copy(c); return m; }
      case 'DirtPuff': { const m = ball(0x7a6040); const c = this.chest(b.model); if (c) m.position.copy(c); return m; }
      case 'Strike': { const m = ball(0xf2ead8); const c = this.chest(b.model); if (c) m.position.copy(c); return m; }
      case 'Impact': { const m = ball(0xc8b890); const c = this.chest(b.model); if (c) { c.y = (this.units.get(b.model)?.standing ?? 0) + 0.2; m.position.copy(c); } return m; }
      case 'Explosion': case 'MineBlast': case 'MartyrBlast': { const m = ball(0xffa030); if (spot) m.position.copy(spot); return m; }
      case 'Lob': return ball(0x2a2a22);
      case 'Scatter': return ball(0x3a3a2a);
      case 'Dust': { const m = ball(0xa89878); if (spot) m.position.copy(spot); return m; }
      case 'Shrapnel': { const m = ball(0x8a8a8a); const c = this.chest(b.model); if (c) m.position.copy(c); return m; }
      case 'Gas': { const m = ball(0x8aaa3a); const c = this.chest(b.model); if (c) m.position.copy(c); return m; }
      case 'Fire': { const m = ball(0xff6a20); const c = this.chest(b.model); if (c) m.position.copy(c); return m; }
      default: return null;
    }
  }

  private update(b: Live, o: THREE.Object3D, p: number): void {
    const fade = (alpha: number) => { ((o as THREE.Mesh).material as THREE.Material).opacity = alpha; };
    const grow = (from: number, to: number) => o.scale.setScalar(from + (to - from) * ease(p));
    switch (b.kind) {
      case 'MuzzleFlash': grow(0.3, 0.12); fade(0.9 * (1 - p)); break;
      case 'Tracer': case 'Flame': {
        const a = this.chest(b.model), z = this.chest(b.other);
        if (!a || !z) break;
        const head = a.clone().lerp(z, p), tail = a.clone().lerp(z, Math.max(0, p - (b.kind === 'Flame' ? 0.6 : 0.3)));
        (o as THREE.Line).geometry.setFromPoints([tail, head]);
        break;
      }
      case 'HitPuff': grow(0.15, 0.4); fade(0.5 * (1 - p)); (o as THREE.Mesh).position.y += 0.002; break;
      case 'DirtPuff': grow(0.15, 0.4); fade(0.5 * (1 - p)); break;
      case 'Strike': grow(0.2, 0.35); fade(0.5 * (1 - p)); break;
      case 'Impact': grow(0.2, 0.45); fade(0.45 * (1 - p)); break;
      case 'Explosion': case 'MineBlast': case 'MartyrBlast': grow(0.2, Math.max(0.6, b.size * 0.8)); fade(0.55 * (1 - p * p)); break;
      case 'Lob': case 'Scatter': {
        const a = b.kind === 'Lob' ? this.chest(b.model) : b.from ? new THREE.Vector3(b.from.x, 0.3, b.from.y) : null;
        const z = b.kind === 'Lob' ? (b.other ? this.chest(b.other) : b.at ? new THREE.Vector3(b.at.x, 0.3, b.at.y) : null) : b.at ? new THREE.Vector3(b.at.x, 0.3, b.at.y) : null;
        if (!a || !z) break;
        o.position.copy(a.clone().lerp(z, p));
        o.position.y += Math.sin(Math.PI * p) * (b.kind === 'Lob' ? 2.2 : 0.6);
        o.scale.setScalar(0.14);
        break;
      }
      case 'Dust': grow(0.2, 0.7); fade(0.4 * (1 - p)); break;
      case 'Shrapnel': case 'Gas': case 'Fire': grow(0.3, b.kind === 'Gas' ? 0.9 : 0.6); fade(0.45 * (1 - p)); o.position.y += 0.004; break;
      default: break;
    }
  }
}

function pointAlong(way: { x: number; y: number }[], p: number): { x: number; y: number } {
  let total = 0;
  for (let i = 1; i < way.length; i++) total += Math.hypot(way[i].x - way[i - 1].x, way[i].y - way[i - 1].y);
  let left = total * p;
  for (let i = 1; i < way.length; i++) {
    const len = Math.hypot(way[i].x - way[i - 1].x, way[i].y - way[i - 1].y);
    if (left <= len || i === way.length - 1) {
      const f = len > 0 ? Math.min(1, left / len) : 1;
      return { x: way[i - 1].x + (way[i].x - way[i - 1].x) * f, y: way[i - 1].y + (way[i].y - way[i - 1].y) * f };
    }
    left -= len;
  }
  return way[way.length - 1];
}
