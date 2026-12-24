import type * as THREE from 'three';
import type { Rig } from '../rig';
import type { Load } from './loadout';
import type { Point } from './maths';
import type { Cause } from './motions/states';

// What the engine tells the page to play (Client.Core/Choreography.cs, StageCues.cs, through Web.Host), and what is drawn.
export interface Impact { dx: number; dy: number; strength: number; lift: number; hit: number }
export interface BeatIn {
  kind: string; start: number; seconds: number; model: string; other: string | null; hit: boolean;
  path: Point[] | null;
  /** The ground's height along the path, where it changes (x: inches from the start, y: how high); none: level. */
  heights?: Point[] | null; charging: string | null; from: Point | null; at: Point | null; size: number;
  impact?: Impact | null;
  /** What the model is really doing (StageAct: Dash, Climb, Cast, Aim...) and the class of weapon it does it with (WeaponClass);
   *  null when the event does not say. */
  act?: string | null; weapon?: string | null;
  /** What laid it low (motions/states.ts), for a fall. */
  cause?: Cause;
}
/** A roll to show over its model (Client.Core/DiceRolls): a die below zero was rolled but not kept. */
export interface RollPop { model: string | null; at: number; word: string; tone: string; faces: number[] }
export interface AnimIn { skip: boolean; length: number; beats: BeatIn[]; rolls?: RollPop[] }

/** A beat on the page's clock. */
export interface Live extends BeatIn {
  t0: number; t1: number; spawned: boolean; fx: THREE.Object3D | null;
  /** Where something flung or thrown left the hand. */
  origin?: THREE.Vector3;
  /** Where a shot ends. */
  goal?: THREE.Vector3;
}

/** The holds of a model (Load.holds): which it is in, and its body in another, made when first asked for. */
export interface Holds { load: Load; now: number; /** One of what it throws. */ thrown: (() => THREE.Object3D) | null; /** One of what it hurls with its shots (a bomb). */ hurled: (() => THREE.Object3D) | null; body(i: number): { copy: THREE.Object3D; rig: Rig | null } }

/** One drawn model: its group sits at the model's place; the pivot carries its facing, the copy its lying pose. A redraw makes
 *  new ones; what must outlive a redraw is the Performer's. */
export interface Unit {
  id: string; group: THREE.Group; pivot: THREE.Group; copy: THREE.Object3D; x: number; y: number; standing: number;
  yaw: number; lying: boolean; standY: number; lyingY: number; lyingZ: number;
  /** The figure's height in inches and its skeleton (null: it tips over instead). */
  tall: number; rig: Rig | null;
  /** One armed at run time (loadout.ts) that has another way to stand, with its other weapon drawn: copy and rig are always those of the
   *  hold it is in now. */
  holds?: Holds | null;
  /** True for a body that fell out of the match (Out of Action), false for a model still on the table. */
  fallen: boolean;
  /** Its BLOOD MARKERS, and whose it is (null: nobody's). */
  hurt?: number; side?: string | null;
  /** Hidden by its Hide ACTION: it stays down for as long as it is. */
  hidden?: boolean;
  /** Darkens a body as it dies (0: as it was, 1: a corpse). */
  shade?: (dead: number) => void;
  /** An oval base's own holder, which points along the model's last move. */
  base?: THREE.Group | null;
}
