import type * as THREE from 'three';
import { J } from '../../rig';
import { V, clamp01, smooth, turn } from '../maths';
import { low, step, toward, type Frame, type Motion, type Playing, type Stage } from '../motion';
import { bends, kneeling, knelt, perform, tremble, type Score } from '../clips/act';
import { add, rest, type Pose } from '../pose';
import type { Build } from '../clips/build';
import type { Unit } from '../types';

// A score of stances (clips/act.ts) as a motion: on the beat's clock, with the feet going down on a knee or a step nearer, and
// the free hand to what it is about.

/** What a gesture is about: a friend (at the chest, or on the ground where it lies), the ground ahead, or nothing. */
export type About = 'other' | 'ground';
export interface Gesture {
  /** Engine seconds: the beat's full length, the share of it at which it comes to its point, and before and after that. */
  full: number; land: number; lead: number; tail: number;
  /** Its stances, and where on their clock the point is. */
  score: Score | ((m: Playing, stage: Stage, f: Frame) => Score); peak: number;
  about?: About;
  /** What a beast does instead, with its muzzle and its paws (clips/beast.ts). */
  beast?: Score | ((other: Unit | null) => Score);
  /** Its stances may change while it lasts (they are not kept from its beginning). */
  live?: boolean;
  /** `whole` runs from the update's arrival to the end (one who is not yet where it will be), not only while it lasts. */
  always?: boolean;
  /** Trembling of the body and of the working hand, over the score's clock. */
  shake?: (q: number) => [number, number];
  whole?: (f: Frame, m: Playing, stage: Stage, q: number) => void;
  /** Something of its own laid over the stances. */
  over?: (p: Pose, build: Build, q: number, t: number, m: Playing) => Pose;
}

/** Where on its score a motion is. */
export const clockOf = (m: Playing, t: number, peak: number): number => (t < m.hit ? peak * clamp01((t - m.t0) / Math.max(m.hit - m.t0, 1e-6)) : peak + (1 - peak) * clamp01((t - m.hit) / Math.max(m.t1 - m.hit, 1e-6)));

export const lies = (u: Unit): boolean => u.lying;
/** How near another must be to be touched (inches, middle to middle). */
export const NEAR = 2.6;
/** The point on a model that a hand goes to, in the world. */
export function touchAt(u: Unit, from: { x: number; y: number }): THREE.Vector3 {
  const far = Math.hypot(from.x - u.x, from.y - u.y) || 1, by = (lies(u) ? 0.1 : 0.13) * u.tall / far;
  return V(u.x + (from.x - u.x) * by, u.standing + (lies(u) ? 0.3 : 0.06 + 0.66 * u.tall), u.y + (from.y - u.y) * by);
}

/** Where on its score each gesture comes to its point (for the effects: rites.ts). */
export const peaks = new WeakMap<Motion, number>();
/** What each motion under way is about, worked out as it begins. */
const things = new WeakMap<Playing, { at: THREE.Vector3; way: { x: number; y: number }; far: number } | null>();
const scores = new WeakMap<Playing, Score>();

export const gesture = (g: Gesture): Motion => {
  const scoreOf = (m: Playing, stage: Stage | null, f: Frame): Score => { const { beast } = g; if (beast && f.unit.rig?.mover.build.b.gait === 'fours') { if (typeof beast !== 'function') return beast; let s = scores.get(m); if (!s && stage) scores.set(m, s = beast(stage.unit(m.beat.other) ?? null)); return s ?? []; } if (typeof g.score !== 'function') return g.score; if (g.live) return g.score(m, stage!, f); let s = scores.get(m); if (!s && stage) scores.set(m, s = g.score(m, stage, f)); return s ?? []; };
  const made: Motion = {
    layer: 'act', times: { full: g.full, land: g.land, lead: g.lead, tail: g.tail },
    whole(f, m, stage) {
      if (g.always) g.whole?.(f, m, stage, clockOf(m, f.t, g.peak));
      if (f.t < m.t0 || f.t >= m.t1) return;
      const u = f.unit, body = u.rig?.mover, q = clockOf(m, f.t, g.peak), score = scoreOf(m, stage, f), dx = Math.sin(f.yaw), dy = Math.cos(f.yaw);
      if (!g.always) g.whole?.(f, m, stage, q);
      if (!things.has(m)) {
        const o = stage.unit(m.beat.other), d = toward(f, stage, m.beat.other, null), s = step(f, stage, m.beat.other);
        things.set(m, g.about === 'ground' ? { at: V(f.x + dx * 0.42 * u.tall, u.standing + 0.1, f.y + dy * 0.42 * u.tall), way: { x: dx, y: dy }, far: 0 }
          : g.about === 'other' && o && o !== u && d && s && d.far < NEAR ? { at: touchAt(o, f), way: s, far: body?.build.b.gait === 'fours' ? Math.max((g.beast ? -0.42 : -0.28) * u.tall, Math.min(0, d.far - body.build.R(J.HeadTop).z * u.copy.scale.x - 0.1 * u.tall)) : Math.max(0, Math.min(0.32 * u.tall, d.far - (lies(o) ? 0.62 : 0.58) * u.tall)) } : null);
      }
      if (!body) { f.pitch += 0.12 * Math.sin(Math.PI * q); return; }
      if (body.floats || f.walk || f.turning) return;
      const most = Math.max(...score.map((k) => k.s.kneel ?? 0)), by = most * bends(body.build.b), w = by > 0 ? kneeling(score, q) / most : 0, near = things.get(m)?.far ?? 0, go = Math.abs(near) > 0.03 ? clamp01(q / 0.24) : 0, home = Math.abs(near) > 0.03 ? clamp01((q - 0.76) / 0.22) : 0, way = things.get(m)?.way ?? { x: 0, y: 0 }, L = body.build.leg * u.copy.scale.x;
      const body1 = near * (smooth(go) - smooth(home)); f.shift.x += way.x * body1; f.shift.y += way.y * body1;
      if (w <= 0.001 && Math.abs(near) <= 0.03) return;
      const still = body.gait(0).kneels || !!body.build.b.gait;
      f.tread.push((leads) => {
        const k = still ? { z: 0, lift: 0, heel: 0 } : knelt(w, leads), a = clamp01(leads ? go / 0.6 : (go - 0.4) / 0.6), z = clamp01(leads ? (home - 0.4) / 0.6 : home / 0.6), s = near * (smooth(a) - smooth(z));
        return { x: dx * k.z * by * L + way.x * s, z: dy * k.z * by * L + way.y * s, lift: k.lift * (w < 0.98 ? 1 : 0) * by + 0.7 * (Math.sin(Math.PI * a) + Math.sin(Math.PI * z)), pitch: k.heel * by };
      });
    },
    lay: (m, f) => (under, body) => {
      const q = clockOf(m, f.t, g.peak), thing = things.get(m), score = scoreOf(m, null, f);
      if (score.length === 0) return under;
      const at = thing ? thing.at.clone().applyMatrix4(f.unit.rig!.into()) : null;
      let p = perform(under, body.build, score, q, low(f), at);
      // A beast sees to another with its muzzle as much as with its paw.
      if (body.build.b.gait === 'fours' && g.about === 'other' && thing && !g.beast) { const w = during(q, 0.2, 0.8, 0.14), o = rest(); o.chestQ.copy(turn(5 * w)); o.headQ.copy(turn((10 + 5 * Math.sin(q * 26)) * w, 9 * Math.sin(q * 13) * w, 7 * Math.sin(q * 13 + 0.8) * w)); p = add(p, o); }
      if (g.shake && !(g.beast && body.build.b.gait === 'fours')) { const [b, h] = g.shake(q); p = tremble(p, body.build, f.t, b, h); }
      return g.over && !(g.beast && body.build.b.gait === 'fours') ? g.over(p, body.build, q, f.t, m) : p;
    },
  };
  peaks.set(made, g.peak);
  return made;
};
/** 1 between a and b, coming and going over `soft`. */
export const during = (q: number, a: number, b: number, soft = 0.06): number => smooth((q - a) / soft) * (1 - smooth((q - b + soft) / soft));
