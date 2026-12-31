import type { Point } from './maths';
import type { Lay } from './body';
import type { Walk } from './clips/walk';
import type { Impact, Live, Unit } from './types';
import type { Stretch, Way } from './motions/way';
import type { Bout } from './motions/melee';
import type { Brink } from '../trench';

// The contract of a motion: one thing a model does for a while. Motions are registered by name (motions/index.ts), started by
// the director for the engine's beats and put together by the performer, layer over layer, into one Frame a model. A motion
// never sets a bone or a node itself, so no two can fight over one.
//
// Layers, lowest first. Within a layer motions run in the order the engine planned them.
//   move   where the model is and faces, and its legs
//   act    what it does with its arms and body; over legs that still walk only the upper body follows
//   react  what is done to it; added to whatever it is doing, never more than the hardest knock
//   state  falling, lying, rising: takes the whole figure, and what it was doing ends
export type Layer = 'move' | 'act' | 'react' | 'state';
export const LAYERS: Layer[] = ['move', 'act', 'react', 'state'];

export interface Motion {
  layer: Layer;
  /** Seconds round the moment it lands, for a beat of the engine's own full length: when the wind-up begins before it, and when
   *  the figure is back at rest after it. `land`: the share of the beat at which it lands. Not given: just the beat's own time. */
  times?: { full: number; land: number; lead: number; tail: number };
  /** Seconds (at the engine's own full length) it takes to come to rest after its beat, while `lay` still runs. */
  settle?: number;
  /** Moves, turns, leans or lays down the model as one piece. Called every frame from the update's arrival on (before, during
   *  and after the beat: see `when`). */
  whole?(f: Frame, m: Playing, stage: Stage): void;
  /** The figure's own pose, laid over the layers under it. Only while it runs. */
  lay?(m: Playing, f: Frame): Lay;
}

/** A motion under way or to come. */
export interface Playing {
  motion: Motion; beat: Live; t0: number; hit: number; t1: number;
  /** The way the model faced when a turn began (the feet step round from there). */
  yaw0?: number;
  /** The way it faces once it has turned. */
  yaw1?: number;
  /** How far up its target is from it (radians), once it takes aim. */
  rise?: number;
  /** The side of a trench it shoots out over: how far off, how high and which way (null: none). */
  /** Its aim is worked out for up there. */ level?: boolean;
  side?: { wall: number; rise: number; x: number; z: number } | null;
  /** The fall it plays or lies in (frames x 15 joints x 3). */
  frames?: number[] | null;
  /** How much quicker than life that fall is played. */
  rate?: number;
  /** How that fall is thrown, by what caused it. */
  impact?: Impact;
  /** What a blow or a guard is aimed at, worked out as it begins (motions/melee.ts). */
  bout?: Bout;
  /** Where it stood when this was planned (a drop from there). */
  origin?: Point & { standing: number };
  /** The way a hit throws it. */
  push?: Point;
}

/** One model, one moment. */
export interface Frame {
  t: number; unit: Unit; x: number; y: number; yaw: number;
  /** How far its feet are over the height it stands at in the end, and the height it stood at before. */
  up: number; stood: number;
  /** Off its place for a moment (a lunge, a reach), and the whole figure's lean (radians, forward) and crouch (share of its height). */
  shift: Point; pitch: number; crouch: number;
  /** Knocks added up, and the hardest one. */
  knock: { x: number; y: number; pitch: number; most: number; steepest: number; /** The share of them that is let through. */ held: number };
  walk: Walk | null; going: Going | null; feat: Feat | null; turning: { from: number; to: number; p: number } | null;
  /** Steps taken on the spot (into a blow, back from a hit): how far each foot is off its place, added up. */
  tread: Tread[];
  /** A hand on the ground's edge, in the world: where its wrist is, and how far it is held there (0..1). */
  grip: [Grip | null, Grip | null];
  /** How far a fighter has stepped up the side before it (inches). */
  raised: number; /** How far its gun is laid level over an edge (0..1). */ laid: number; /** How far a great gun is driven down at one who lies before it (0..1). */ down: number;
  /** How far aside of a place on the table the figure stands there (h: how high that is; as it is now), clear of a trench's side (brink.ts); and of where it is now. */
  clear(x: number, y: number, h?: number): Point; aside: Point;
  /** Its base stays where it is while it is off its place. */
  still: boolean;
  /** How firmly its feet are set to fire or throw (0..1). */
  stance: number;
  /** 0 upright, 1 lying; and the motion that laid it down (null: it already lay so). rising: how far it has got to its feet. */
  limp: number; body: Playing | null; rising: number | null;
}
export interface Grip { x: number; y: number; z: number; w: number }
/** Where one foot is on the way there and back; leads: the foot in front. */
export type Tread = (leads: boolean) => { x: number; z: number; lift: number; pitch: number; /** Set on something this much higher. */ h?: number };
/** A walk or a run under way: the stretch of the way it is on (motions/way.ts), how many steps are done, how far it has come after
 *  so many, and the way it faced as it set off. */
export interface Going { s: Stretch; u: number; far: (u: number) => number; w: Way; yaw0: number }
/** A climb or a leap under way: how far through it is, and the way its face is set. */
export interface Feat { s: Stretch; q: number; w: Way; yaw: number }

export interface Stage {
  unit(id: string | null): Unit | undefined;
  /** What this model has under way and to come. */
  playing: readonly Playing[];
  /** How high the ground is there (a trench's floor below 0): what the feet and hands of a fighter find. */
  level(x: number, y: number): number;
  brinks: readonly Brink[];
  /** The low walls before the trenches' steps (what a figure holds is kept over them: brink.ts). */
  low?: { brinks: readonly Brink[]; level: (x: number, y: number) => number } | null;
}

/** -1 before the beat, 0 during it, 1 after; and how far through it is. */
export const when = (m: Playing, t: number): -1 | 0 | 1 => (t < m.beat.t0 ? -1 : t < m.beat.t1 ? 0 : 1);
export const through = (m: Playing, t: number): number => Math.min(1, Math.max(0, (t - m.beat.t0) / Math.max(m.beat.seconds, 1e-6)));

/** How far an act may take the hips and legs: over legs that still walk only the upper body takes aim or winds up. */
export const low = (f: Frame): number => 1 - (f.walk?.weight ?? 0);

/** The way from where the model is to another model or a point; null when neither is there. */
export function toward(f: Frame, stage: Stage, other: string | null, at: Point | null): (Point & { far: number }) | null {
  const o = stage.unit(other), x = o ? o.x : at?.x, y = o ? o.y : at?.y;
  if (x === undefined || y === undefined) return null;
  const dx = x - f.x, dy = y - f.y;
  return { x: dx, y: dy, far: Math.hypot(dx, dy) };
}
/** The same as a step of one inch. */
export function step(f: Frame, stage: Stage, other: string | null): Point | null {
  const d = toward(f, stage, other, null);
  return d && { x: d.x / (d.far || 1), y: d.y / (d.far || 1) };
}
