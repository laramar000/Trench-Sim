import { clears } from './brink';
import * as THREE from 'three';
import { direct } from './director';
import { Performer, type FallOf } from './performer';
import { Effects, drawn } from './fx';
import { hitStop, joltOf } from './cues';
import { wards } from './contact';
import { causeOf } from './motions/states';
import { MOODS, notices } from './notice';
import { Shake } from './shake';
import type { Brink } from '../trench';
import type { AnimIn, Live, Unit } from './types';
export type { AnimIn, BeatIn, Impact, Unit } from './types';

// What the battlefield plays for the new events of an update. The rules engine's own Choreography (Client.Core) decides
// which beats there are and when; the director picks each model's motions for them, a performer a model puts those together,
// and the effects are drawn beside them. Display only: the scene drawn after the beats is always the server's.
// How it all fits together, and how to add to it: docs/animation-suite.md.
export class Animator {
  private live: Live[] = [];
  private end = 0;
  private units = new Map<string, Unit>();
  private readonly performers = new Map<string, Performer>();
  private readonly effects: Effects;
  private readonly falls = new Map<string, number[] | null>();
  readonly shake = new Shake();
  /** Works a body's fall out (the host's Client.Core solver): flat joint frames, or null without a table. Set by the page. */
  simulate: ((model: string, joints: number[], ground: number, push: [number, number, number], height: number, hit: number, down: boolean) => number[] | null) | null = null;
  /** Whether resting figures breathe and the camera feels a blast (on unless animations are Off, and not where the player wants less motion). */
  get idle(): boolean { return this.breathing; }
  set idle(on: boolean) {
    if (this.breathing && !on) for (const u of this.units.values()) { const p = this.performers.get(u.id); if (p?.shown === 'breath') p.rest(0, 0); }
    this.breathing = on;
  }
  /** How high the ground is at a place (a trench's floor below 0). Set by the board with each table. */
  level: (x: number, y: number) => number = () => 0;
  /** Where that jumps (the sides of its trenches). Set with it. */
  brinks: readonly Brink[] = [];
  /** Told of every foot set down on a walk (x, height, z, the way it points, how tall the figure is): prints and splashes. */
  onStep: (x: number, y: number, z: number, yaw: number, tall: number) => void = () => {};
  /** The low walls before the trenches' steps. */
  low: ReturnType<typeof import('../trench').parapets> = null;
  private breathing = false;
  private turnOf = 0;
  /** Until this moment the picture holds on a hit (display only). */
  private holdUntil = 0;
  /** What the page's checks read: beats started, beats finished, poses applied while playing. */
  stats = { scheduled: 0, started: 0, finished: 0, skipped: 0, frames: 0, falls: 0, walks: 0 };

  constructor(stage: THREE.Scene, private readonly now: () => number = () => performance.now() / 1000) {
    this.effects = new Effects(stage, { unit: (id) => this.unit(id), units: () => this.units.values(), aimed: (id) => !!this.performers.get(id)?.aimed(this.now()), live: () => this.live, clears: (from, to) => (this.brinks.length === 0 ? -Infinity : clears(from, to, this.level)), now: () => this.now(), timeScale: () => this.timeScale });
  }

  /** How much longer than the engine's plan everything plays (Full is 2.6; Fast is the old Full pace, 2). */
  timeScale = 1;

  get fx(): THREE.Group { return this.effects.group; }
  get glow(): THREE.PointLight { return this.effects.glow; }

  /** Whether a model that is missed goes out of the way of a blow, so that nothing is struck (for the sounds). */
  sways(id: string): boolean { const met = wards(this.unit(id)); return met === null || met === 'sway'; }

  /** Whether a model shoots with a bow (for the sounds). */
  shootsBow(id: string): boolean { return !!this.unit(id)?.rig?.mover.build.b.bow; }

  get busy(): boolean { return this.live.length > 0 && this.now() < this.end; }

  /** Anything on the table still changing (for the High graphics, which redraw shadows and motion only then). */
  get moving(): boolean { return this.live.length > 0 || this.effects.lingering || this.fx.children.length > 0 || this.acting; }
  private get acting(): boolean { for (const p of this.performers.values()) if (p.playing.length > 0) return true; return false; }

  private unit(id: string | null): Unit | undefined { return id ? this.units.get(id) : undefined; }
  private performer(id: string): Performer {
    let p = this.performers.get(id);
    if (!p) this.performers.set(id, p = new Performer(() => this));
    return p;
  }

  /** Takes the beats of an update, after whatever still plays (or now, if nothing does). */
  schedule(anim: AnimIn | undefined): void {
    if (!anim) return;
    if (anim.skip) { this.finish(); return; }
    const now = this.now();
    if (this.live.length === 0) this.end = now;
    const start = Math.max(now, this.end), k = this.timeScale;
    const beats = [...anim.beats, ...notices(anim.beats, [...this.units.values()])];
    for (const b of beats) {
      const seconds = b.seconds * k, t0 = start + b.start * k, live: Live = { ...b, cause: b.kind === 'Fall' || b.kind === 'Casualty' ? causeOf(b, anim.beats) : undefined, seconds, start: b.start * k, t0, t1: t0 + seconds, spawned: false, fx: null };
      this.live.push(live);
      // (One that runs does not stop to mourn.)
      const motions = b.act === 'Defeat' && anim.beats.some((o) => o.act === 'Flee' && o.model === b.model) ? [] : direct(live, b.seconds, start, k);
      if (motions.length > 0) this.performer(b.model).start(motions);
      const mood = b.kind === 'Act' ? MOODS[b.act ?? ''] : undefined;
      if (mood !== undefined) this.performer(b.model).feel(mood);
    }
    this.end = Math.max(this.end, start + anim.length * k);
    this.stats.scheduled += beats.length;
  }

  /** The units a redraw made: poses are applied at once, so the first frame never shows the finished picture. */
  bind(units: Map<string, Unit>): void {
    this.units = units;
    for (const u of units.values()) this.performer(u.id).take(u);
    this.apply();
    this.breathe(true);
  }

  /** Everything finished at once (a command sent, a new match, a catch-up): effects gone, models at rest. */
  finish(): void {
    if (this.live.length > 0) this.stats.skipped++;
    this.live = [];
    for (const p of this.performers.values()) p.stop((id) => this.unit(id));
    this.end = this.now();
    this.effects.clear();
    this.shake.clear();
    this.holdUntil = 0;
    this.apply();
  }

  /** A new match remembers nothing of the last one. */
  reset(): void {
    this.falls.clear();
    this.performers.clear();
    this.units = new Map();
    this.finish();
  }

  /** Called every frame. */
  frame(): void {
    this.breathe(false);
    if (!this.moving) return;
    if (this.now() < this.holdUntil) return;
    this.apply();
    this.effects.tick(this.now());
  }

  /** Resting figures breathe: a third of them each frame (all of them after a redraw, so none jumps). */
  private breathe(all: boolean): void {
    if (!this.idle) return;
    this.turnOf = (this.turnOf + 1) % 3;
    let i = 0;
    const t = this.now();
    for (const u of this.units.values()) {
      const p = this.performers.get(u.id)!;
      if ((i++ % 3 === this.turnOf || all) && p.resting) p.rest(t, this.breath(u, t));
    }
  }

  /** Where a figure is in its breath (each at its own pace); 0: it holds still. */
  private breath(u: Unit, t: number): number {
    if (!this.idle) return 0;
    let own = 0;
    for (let i = 0; i < u.id.length; i++) own = (own * 31 + u.id.charCodeAt(i)) % 97;
    return t * (1.5 + own * 0.004) + own;
  }

  private apply(): void {
    const t = this.now();
    this.stats.frames++;
    for (const u of this.units.values()) if (this.performers.get(u.id)!.frame(t, (id) => this.unit(id), this.breath(u, t), this.fallOf)) this.stats.walks++;
    // (A beat for a model that is not drawn is over in its time all the same.)
    for (const p of this.performers.values()) p.settle(t);
    const still: Live[] = [];
    for (const b of this.live) {
      if (drawn(b.kind) && t >= b.t0 && this.effects.play(b, t)) { this.stats.started++; this.jolt(b, t); if (this.idle && hitStop(b)) this.holdUntil = Math.max(this.holdUntil, t + 0.07); }
      if (t < b.t1) { still.push(b); continue; }
      this.stats.finished++;
      this.effects.end(b);
    }
    this.live = still;
    if (this.live.length === 0) this.end = t;
  }

  private jolt(b: Live, t: number): void {
    const by = this.idle ? joltOf(b) : 0;
    const at = b.at ?? this.unit(b.model);
    if (by > 0 && at) this.shake.add(t, by, new THREE.Vector3(at.x, 0.5, at.y));
  }

  /** The fall a body lies in: thrown the way its last hit sent it (else backwards), worked out by Client.Core's solver. */
  private readonly fallOf: FallOf = (u, beat, from, down) => {
    if (!u.rig || !this.simulate) return null;
    const impact = beat?.impact, yaw = u.pivot.rotation.y;
    const push: [number, number, number] = impact ? [impact.dx * impact.strength, impact.lift, impact.dy * impact.strength] : [-Math.sin(yaw) * 0.5, 0, -Math.cos(yaw) * 0.5];
    const solve = (joints: number[]) => { this.stats.falls++; return this.simulate!(u.id, joints, u.standing + 0.06, push, u.tall, impact?.hit ?? 0.65, down); };
    if (from) return solve(from);
    // From standing at rest: the same body falls the same way each time.
    const key = `${u.id}|${u.x.toFixed(2)},${u.y.toFixed(2)}|${down}|${push.map((n) => n.toFixed(2)).join(',')}`;
    if (!this.falls.has(key)) {
      u.rig.reset(); u.group.updateWorldMatrix(true, true);
      this.falls.set(key, solve(u.rig.standingWorld()));
    }
    return this.falls.get(key)!;
  };
}
