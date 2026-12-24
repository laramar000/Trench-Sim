import * as THREE from 'three';
import type { Rig } from './rig';
import { STEP, actOf, type Act, type Fling, type Walk } from './motions';
import { footAt, mixYaw, slotAt, stepTo, strides, type Foot, type Spot } from './gait';
import { burst, flameJet, setAge, type RecipeName } from './effects';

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
  /** An oval base's own holder, which points along the model's last move. */
  base?: THREE.Group | null;
}

interface Live extends BeatIn { t0: number; t1: number; spawned: boolean; fx: THREE.Object3D | null;
  /** The way the model faced before a turn (the feet step round from there). */
  yaw0?: number;
  /** Where something flung or thrown left the hand. */
  origin?: THREE.Vector3 }

const BLASTS = new Set(['Explosion', 'MineBlast', 'MartyrBlast']);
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
  /** Things a shot leaves behind (smoke, a spent case) that outlive its beat; they have their own clock. */
  private extras: { obj: THREE.Object3D; t0: number; t1: number; step: (o: THREE.Object3D, p: number) => void }[] = [];
  /** One light for every muzzle flash (always in the scene, so no shader is rebuilt when a shot is fired). */
  private readonly glow = new THREE.PointLight(0xffc060, 0, 7, 1.6);
  private readonly posed = new Map<string, string>();
  /** The hand-made motions under way or to come (aim and fire, blow, throw), by model; they settle a little after their beat. */
  private readonly acts = new Map<string, Act[]>();
  /** Whether resting figures breathe (Full only), and whose turn it is: a third of them each frame. */
  get idle(): boolean { return this.breathing; }
  set idle(on: boolean) {
    if (this.breathing && !on) for (const u of this.units.values()) if (u.rig && this.posed.get(u.id) === 'breath') { u.rig.reset(); this.posed.set(u.id, 'rest'); }
    this.breathing = on;
  }
  private breathing = false;
  private turnOf = 0;
  /** What the page's checks read: beats started, beats finished, poses applied while playing. */
  stats = { scheduled: 0, started: 0, finished: 0, skipped: 0, frames: 0, falls: 0, walks: 0 };

  constructor(stage: THREE.Scene, private readonly now: () => number = () => performance.now() / 1000) {
    stage.add(this.fx);
    stage.add(this.glow);
  }

  /** How much longer than the engine's plan everything plays (Full is slowed so each step can be followed; Fast is as planned). */
  timeScale = 1;

  get busy(): boolean { return this.live.length > 0 && this.now() < this.end; }

  /** Anything on the table still changing (for the High graphics, which redraw shadows and motion only then). */
  get moving(): boolean { return this.live.length > 0 || this.acts.size > 0 || this.extras.length > 0 || this.fx.children.length > 0; }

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
      const act = actOf(this.live[this.live.length - 1], b.seconds, start);
      if (act) this.acts.set(b.model, [...(this.acts.get(b.model) ?? []), act]);
    }
    this.end = Math.max(this.end, start + anim.length * k);
    this.stats.scheduled += anim.beats.length;
  }

  /** The units a redraw made: poses are applied at once, so the first frame never shows the finished picture. */
  bind(units: Map<string, Unit>): void {
    this.units = units;
    this.posed.clear();
    this.apply();
    this.breathe(true);
  }

  /** Everything finished at once (a command sent, a new match, a catch-up): effects gone, models at rest. */
  finish(): void {
    if (this.live.length > 0) this.stats.skipped++;
    this.live = [];
    this.acts.clear();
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
    this.breathe(false);
    if (this.live.length === 0 && this.acts.size === 0 && this.extras.length === 0 && this.fx.children.length === 0) return;
    this.apply();
    this.tickExtras(this.now());
  }

  /** Resting figures breathe: a third of them each frame (all of them after a redraw, so none jumps). */
  private breathe(all: boolean): void {
    if (!this.idle) return;
    this.turnOf = (this.turnOf + 1) % 3;
    let i = 0;
    const t = this.now();
    for (const u of this.units.values()) {
      if ((i++ % 3 !== this.turnOf && !all) || !u.rig || u.lying) continue;
      const state = this.posed.get(u.id);
      if (state !== undefined && state !== 'rest' && state !== 'breath') continue;
      u.rig.mover.pose(t, null, [], this.breath(u, t));
      this.posed.set(u.id, 'breath');
    }
  }

  /** Where a figure is in its breath (each at its own pace); 0: it holds still. */
  private breath(u: Unit, t: number): number {
    if (!this.idle) return 0;
    let own = 0;
    for (let i = 0; i < u.id.length; i++) own = (own * 31 + u.id.charCodeAt(i)) % 97;
    return t * (1.5 + own * 0.004) + own;
  }

  private clearEffects(): void {
    for (const child of [...this.fx.children]) this.fx.remove(child);
    this.extras = [];
    this.glow.intensity = 0;
  }

  private tickExtras(t: number): void {
    if (this.extras.length === 0) return;
    const keep: typeof this.extras = [];
    for (const e of this.extras) {
      if (t >= e.t1) { this.fx.remove(e.obj); continue; }
      if (t >= e.t0) e.step(e.obj, clamp01((t - e.t0) / Math.max(e.t1 - e.t0, 1e-6)));
      keep.push(e);
    }
    this.extras = keep;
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
    for (const [id, acts] of this.acts) { const left = acts.filter((a) => t < a.t1); if (left.length === 0) this.acts.delete(id); else if (left.length < acts.length) this.acts.set(id, left); }
    for (const u of this.units.values()) this.pose(u, byModel.get(u.id) ?? [], t);
    for (const b of this.live) this.effect(b, t);
    // Finished beats leave; a model's last pose then is its rest.
    const still: Live[] = [];
    for (const b of this.live) {
      if (t >= b.t1 && (b.spawned || POSING.has(b.kind))) {
        this.stats.finished++;
        if (b.kind === 'MuzzleFlash' || BLASTS.has(b.kind)) this.glow.intensity = 0;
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
    let walk: Walk | null = null, ragBeat: Live | null = null, going: { way: { x: number; y: number }[]; gone: number; length: number; rate: number; run: number; yaw0: number } | null = null;
    let turning: { from: number; to: number; p: number } | null = null, lunge: { dx: number; dz: number; p: number } | null = null, stirs = false;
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
              let length = 0;
              for (let i = 1; i < way.length; i++) length += Math.hypot(way[i].x - way[i - 1].x, way[i].y - way[i - 1].y);
              const set = beats.find((o) => o.kind === 'Turn' && Math.abs(o.t0 - b.t0) < 1e-3);
              going = { way, gone: length * ease(p), length, rate: length / Math.max(b.seconds, 1e-6), run: b.charging ? 1 : 0.4, yaw0: set?.yaw0 ?? yaw };
              walk = { phase: 0, weight: ease(Math.min(1, Math.min(p, 1 - p) / 0.15)), run: going.run, flight: 0 };
            }
          }
          break;
        }
        case 'Turn': {
          const d = toward(b.other, b.at);
          if (!d || Math.hypot(d.x, d.y) < 0.01) break;
          const target = Math.atan2(d.x, d.y);
          if (t >= b.t0) b.yaw0 ??= yaw;
          if (running) turning = { from: b.yaw0 ?? yaw, to: target, p };
          if (done) { yaw = target; this.shownYaw.set(u.id, target); }
          else if (running) yaw = lerpAngle(this.shownYaw.get(u.id) ?? u.yaw, target, ease(p));
          break;
        }
        case 'Lunge':
          if (running) { const d = toward(b.other, null); if (d) { const n = Math.hypot(d.x, d.y) || 1; const s = 0.6 * Math.sin(Math.PI * p); dx += (d.x / n) * s; dz += (d.y / n) * s; lunge = { dx: (d.x / n) * 0.6, dz: (d.y / n) * 0.6, p }; } }
          break;
        case 'Lean':
          if (running) pitch = Math.max(pitch, 0.28 * ease(Math.min(1, p * 3)) * (1 - (p > 0.8 ? (p - 0.8) * 5 : 0)));
          break;
        case 'Recoil':
          // A firer's kick: the body snaps back at once and settles slowly. It stays where it stands (only its lean and crouch move).
          // Only a gun kicks: a figure without one is casting (motions.ts).
          if (running && (u.rig?.mover.gun ?? true)) {
            const kick = p < 0.12 ? p / 0.12 : Math.pow(1 - (p - 0.12) / 0.88, 2);
            pitch -= (0.16 + 0.04 * Math.min(b.size, 3)) * kick;
            crouch = Math.min(crouch, 1 - 0.03 * kick);
          }
          break;
        case 'Flinch': case 'Wound':
          if (running) {
            const d = toward(b.other, null);
            const amp = 0.18 * (1 + b.size * 0.25);
            if (d) { const n = Math.hypot(d.x, d.y) || 1; const s = Math.sin(Math.PI * p) * amp; dx += (d.x / n) * s; dz += (d.y / n) * s; }
            pitch -= 0.22 * Math.sin(Math.PI * p);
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
    stirs = beats.some((b) => b.kind !== 'Glide' && b.kind !== 'Fall' && b.kind !== 'Casualty' && b.kind !== 'Rise' && POSING.has(b.kind) && t >= b.t0 && t < b.t1);
    u.group.position.set(x + dx, u.standing, y + dz);
    // An oval base turns only with a move, so it goes with the figure until the walk is done and then lies as the rules say.
    if (u.base) u.base.rotation.y = firstGlide && beats.some((b) => b.kind === 'Glide' && t < b.t1) ? yaw : u.yaw;
    u.pivot.rotation.order = 'YXZ';
    u.pivot.rotation.set(pitch, yaw, 0);
    u.pivot.scale.set(1, crouch, 1);
    if (u.rig) {
      // A figure with a skeleton goes limp by its ragdoll (or walks); it never tips over as one piece.
      u.copy.rotation.x = 0;
      u.copy.position.set(0, u.standY, 0);
      const acts = this.acts.get(u.id)?.some((a) => t > a.t0) ? this.acts.get(u.id) : undefined;
      if ((walk || acts || stirs) && tilt === 0) {
        const feet = this.feet(u, { x, y, yaw }, going, walk, turning, lunge);
        u.rig.mover.pose(t, walk, acts ?? [], this.breath(u, t), feet && { feet, level: u.standing + u.pivot.position.y, into: u.rig.into(), turn: u.pivot.quaternion.clone().invert(), scale: u.copy.scale.x });
        this.posed.set(u.id, 'moving');
        if (walk) this.stats.walks++;
        return;
      }
      const key = tilt > 0 ? `f${Math.round(tilt * 400)}:${u.frames ? 1 : 0}` : 'rest';
      if (this.posed.get(u.id) !== key && !(key === 'rest' && this.idle && this.posed.get(u.id) === 'breath')) {
        this.posed.set(u.id, key);
        if (tilt > 0) {
          u.group.updateWorldMatrix(true, true);
          u.frames ??= this.fallOf(u, ragBeat);
          if (u.frames) u.rig.poseFrames(u.frames, tilt); else { u.rig.reset(); u.copy.rotation.x = -Math.PI / 2 * tilt; u.copy.position.y = u.standY + (u.lyingY - u.standY) * tilt; u.copy.position.z = u.lyingZ * tilt; }
        } else if (this.idle) { u.rig.mover.pose(t, null, [], this.breath(u, t)); this.posed.set(u.id, 'breath'); }
        else u.rig.reset();
      }
    } else {
      u.copy.rotation.x = -Math.PI / 2 * tilt;
      u.copy.position.y = u.standY + (u.lyingY - u.standY) * tilt;
      u.copy.position.z = u.lyingZ * tilt;
    }
  }

  /** Where the feet are: set down in the world and left there while the body passes over them (gait.ts), stepping round when
   *  it turns, forward and back in a lunge, and still under a body that only leans or is knocked. Null: it floats. */
  private feet(u: Unit, at: { x: number; y: number; yaw: number }, going: { way: { x: number; y: number }[]; gone: number; length: number; rate: number; run: number; yaw0: number } | null,
    walk: Walk | null, turning: { from: number; to: number; p: number } | null, lunge: { dx: number; dz: number; p: number } | null): Foot[] | null {
    const k = u.copy.scale.x, g = u.rig!.mover.gait(going?.run ?? 0);
    if (g.floats) return null;
    const spot = (x: number, y: number, yaw: number, p: THREE.Vector3): Spot => ({ x: x + (p.x * Math.cos(yaw) + p.z * Math.sin(yaw)) * k, z: y + (p.z * Math.cos(yaw) - p.x * Math.sin(yaw)) * k, yaw });
    if (going && walk && going.length > 0.05) {
      const { way, length } = going, end = way[way.length - 1], yaw1 = turning?.to ?? at.yaw, first = way[0];
      const s = strides(length, Math.max(STEP.length * u.tall * g.step, going.rate / STEP.most), g.hold * k);
      const head = Math.atan2(end.x - first.x, end.y - first.y);
      const lead = (p: THREE.Vector3, yaw: number) => { const o = spot(0, 0, yaw, p); return o.x * Math.sin(head) + o.z * Math.cos(head); };
      // The foot behind goes first; on all fours the paw across from it goes with it.
      const behind = lead(g.rest[0], going.yaw0) <= lead(g.rest[1], going.yaw0) ? 0 : 1;
      walk.phase = Math.PI * (slotAt(s, going.gone) - (behind === 0 ? 1 : 0));
      walk.flight = clamp01((s.step - s.hold) / s.step);
      const pitch = u.pivot.rotation.x * u.tall * 0.35;   // leaning into a charge, the feet come down farther ahead
      return g.rest.map((r, i) => {
        const turn = ((i < 2 ? i : 3 - i) === behind ? 0 : 1) as 0 | 1;
        const under = (d: number) => { const o = pointAlong(way, d / length), f = spot(o.x, o.y, yaw1, g.under[i]); return { x: f.x + Math.sin(head) * pitch, z: f.z + Math.cos(head) * pitch, yaw: yaw1 }; };
        const foot = footAt(s, going.gone, turn, under, { ...spot(first.x, first.y, going.yaw0, r), lead: lead(r, going.yaw0) }, { ...spot(end.x, end.y, yaw1, r), lead: lead(r, yaw1) }, g.lift * k * (1 + walk.flight * 0.6));
        return i < 2 ? foot : { ...foot, pitch: 0 };
      });
    }
    const ahead = g.rest[0].z >= g.rest[1].z ? 0 : 1;
    return g.rest.map((r, i) => {
      const own = spot(at.x, at.y, at.yaw, r), leads = (i < 2 ? i : 3 - i) === ahead;
      if (turning && Math.abs(mixYaw(0, turning.to - turning.from, 1)) > 0.12) {
        const a = spot(at.x, at.y, turning.from, r), b = spot(at.x, at.y, turning.to, r);
        return stepTo(a, b, turning.p, leads ? 0 : 0.45, leads ? 0.55 : 1, g.lift * k * 0.6);
      }
      if (lunge) {
        // The front foot steps in under the blow and back; the other gathers half as far.
        const share = leads ? 1 : 0.5, out = { x: own.x + lunge.dx * share, z: own.z + lunge.dz * share, yaw: own.yaw };
        return lunge.p < 0.5 ? stepTo(own, out, lunge.p, leads ? 0 : 0.18, leads ? 0.42 : 0.5, g.lift * k * 0.7) : stepTo(out, own, lunge.p, leads ? 0.62 : 0.56, leads ? 1 : 0.88, g.lift * k * 0.6);
      }
      return { ...own, lift: 0, pitch: 0, flat: 0 };
    });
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

  /** What a shot leaves: a puff of smoke that drifts up and a brass case thrown out to the side that falls. */
  private afterShot(at: THREE.Vector3, yaw: number, b: Live): void {
    const t = this.now();
    this.linger('muzzleSparks', at, 0.22);
    this.linger('gunSmoke', at, 0.9);
    const casing = new THREE.Mesh(new THREE.CylinderGeometry(0.018, 0.018, 0.07, 5), new THREE.MeshBasicMaterial({ color: 0xd8b04a }));
    casing.position.copy(at);
    this.fx.add(casing);
    const side = (b.start * 13 + b.model.length) % 2 < 1 ? 1 : -1;
    const dx = Math.sin(yaw + Math.PI / 2) * side * 0.9, dz = Math.cos(yaw + Math.PI / 2) * side * 0.9;
    this.extras.push({ obj: casing, t0: t + 0.03 * this.timeScale, t1: t + 0.6 * this.timeScale, step: (o, p) => { o.position.set(at.x + dx * p, Math.max(0.05, at.y + 0.5 * p - 3.2 * p * p), at.z + dz * p); o.rotation.set(p * 14, 0, p * 9); } });
  }

  /** A burst that plays on its own clock and may outlive the beat that made it (times are Fast seconds). */
  private linger(name: RecipeName, at: THREE.Vector3, seconds: number, size = 1, delay = 0): void {
    const t = this.now() + delay * this.timeScale;
    const o = burst(name, at, size);
    this.fx.add(o);
    this.extras.push({ obj: o, t0: t, t1: t + seconds * this.timeScale, step: setAge });
  }

  /** Where a shot leaves the gun: at shoulder height, out in front of the firer toward its target. */
  private muzzle(id: string, toward: string | null, at: { x: number; y: number } | null): THREE.Vector3 | null {
    const u = this.units.get(id);
    if (!u) return null;
    if (u.rig && !u.rig.mover.gun) return u.rig.mover.source();   // what it casts leaves its hand, not a barrel
    // An aimed gun fires from its own muzzle.
    const t = this.now(), aimed = u.rig && this.acts.get(id)?.some((a) => a.kind === 'shoot' && t >= a.hit - 0.02 && t < a.t1) ? u.rig.mover.muzzle() : null;
    if (aimed) return aimed;
    const o = toward ? this.units.get(toward) : undefined;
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
  private fling(id: string): Fling | null { return this.units.get(id)?.rig?.mover.fling ?? null; }

  private chest(id: string | null): THREE.Vector3 | null {
    const u = id ? this.units.get(id) : undefined;
    return u ? new THREE.Vector3(u.x, u.standing + 0.8, u.y) : null;
  }

  private make(b: Live): THREE.Object3D | null {
    const ball = (colour: number) => new THREE.Mesh(new THREE.SphereGeometry(1, 6, 4), new THREE.MeshBasicMaterial({ color: colour }));
    const spot = b.at ? new THREE.Vector3(b.at.x, 0.3, b.at.y) : this.chest(b.model);
    switch (b.kind) {
      case 'MuzzleFlash': {
        const fling = this.fling(b.model), flame = this.live.some((o) => o.kind === 'Flame' && o.model === b.model && Math.abs(o.t0 - b.t0) < 1e-3);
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
          const o = b.other ? this.units.get(b.other) : undefined, tx = o ? o.x : b.at?.x, ty = o ? o.y : b.at?.y;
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
          if (b.hit) this.linger(fling === 'fire' ? 'castFire' : 'castLight', to, 0.4, 1.2, b.seconds / this.timeScale);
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
      case 'Impact': { const c = this.chest(b.model); if (c) c.y = (this.units.get(b.model)?.standing ?? 0) + 0.15; return this.spatter('dust', c); }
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
        const a = b.kind === 'Lob' ? (b.origin ??= this.units.get(b.model)?.rig?.mover.hand() ?? this.chest(b.model) ?? undefined) ?? null : b.from ? new THREE.Vector3(b.from.x, 0.3, b.from.y) : null;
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
