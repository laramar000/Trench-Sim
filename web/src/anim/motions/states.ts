import { clamp01, smooth } from '../maths';
import { through, when, type Frame, type Motion, type Playing } from '../motion';
import { ablaze, choking, crumple, runThrough, seized } from '../clips/dying';
import { hurt } from '../clips/react';
import type { Lay } from '../body';
import type { BeatIn, Impact } from '../types';

// Falling, lying, rising. The fall itself is the engine's solver's (Client.Core/Ragdoll.cs), begun from the pose the figure is
// in and played at its own speed; the performer keeps it, so a body goes on lying as it fell and gets up from there. What a
// figure does before it goes limp, and how it is thrown, depends on what laid it low.

/** What lays a figure low. */
export type Cause = 'shot' | 'blade' | 'crush' | 'fire' | 'gas' | 'blast' | 'height' | 'rite' | 'none';

/** What laid the model of a beat low: what else happens to it in the same update, then the weapon. */
export function causeOf(b: BeatIn, all: BeatIn[]): Cause {
  const on = (kind: string) => all.some((o) => o.kind === kind && o.model === b.model && o.start <= b.start + 0.01 && o.start > b.start - 0.9);
  if (all.some((o) => o.act === 'Plunge' && o.model === b.model && o.start <= b.start)) return 'height';
  if ((b.impact?.lift ?? 0) > 0 || b.weapon === 'Launcher') return 'blast';
  if (b.weapon === 'Flamethrower' || on('Fire')) return 'fire';
  if (on('Gas')) return 'gas';
  switch (b.weapon) {
    case 'Grenade': return 'blast';
    case 'Blade': return 'blade';
    case 'HeavyMelee': case 'Unarmed': return 'crush';
    case 'Rite': return 'rite';
    case null: case undefined: return b.impact ? 'shot' : 'none';
    default: return 'shot';
  }
}

/** How long a fall and a casualty are given in Full (seconds on the clock): the solver's own time is the same. */
const GIVEN = { Fall: 0.9, Casualty: 1.9 } as Record<string, number>;
/** How much quicker than life the beat is to be played (Fast, a long update). */
const quick = (m: Playing) => Math.max(1, (GIVEN[m.beat.kind] ?? 0.9) / Math.max(m.beat.seconds, 0.05));

/** How far down it is, going limp so many seconds after its beat begins. */
function drop(m: Playing, t: number, after = 0): number {
  m.rate = quick(m);
  const gone = (t - m.beat.t0) * m.rate - after;
  return gone < 0 ? 0 : m.frames ? clamp01(Math.max(gone, 1e-3) / Math.max(m.frames.length / 45 - 1, 1) * 60) : clamp01(Math.pow(Math.max(gone, 1e-3) / 0.8, 2));
}

interface Death {
  /** Seconds it is still on its feet: when it dies of it, and when it is only taken Down. */
  lead: number; short: number;
  /** The same for one in heavy plate, that does not go down at once. */
  stout?: [number, number];
  pose?: (s: number, t: number, side: 1 | -1, m: Playing, f: Frame) => Lay;
  whole?: (f: Frame, s: number, side: 1 | -1) => void;
  /** How it is thrown when it goes limp. ahead: the way it faces. */
  shove: (hit: Impact, ahead: { dx: number; dy: number }) => Impact;
}
const sideOf = (m: Playing): 1 | -1 => ((m.beat.model.charCodeAt(m.beat.model.length - 1) + m.beat.model.length) % 2 === 0 ? 1 : -1);
const forward = (by: number) => (_: Impact, a: { dx: number; dy: number }): Impact => ({ ...a, strength: by, lift: 0, hit: 0.75 });

const SHOT = { knock: 24, pain: 0, clutch: false, flail: 1.1, step: 0, steps: 0 as const };
const DEATHS: Record<Cause, Death> = {
  // Shot: the part that is hit goes first, and everything after it.
  shot: {
    lead: 0.11, short: 0.11, stout: [0.62, 0.42], shove: (h) => ({ ...h, strength: h.strength * 0.7 }),
    // (A hull is rocked back on its heels, hangs there, and its one leg gives under it. Plate rocks with it, stands a moment, and the knees go.)
    pose: (s0, _, side, m, f) => (under0, body) => { const plate = body.build.b.stout, hull = !!body.build.b.bend, s = hull ? 1.25 * smooth(s0 / 0.4) * (1 - 0.3 * smooth((s0 - 0.45) / 0.3)) : plate ? Math.min(1, s0 / 0.22) * (1 - 0.7 * smooth((s0 - 0.3) / 0.4)) : s0, under = plate ? crumple(under0, body.build, clamp01((s0 - 0.24) / 0.76), side) : under0, h = m.beat.impact, c = Math.cos(f.yaw), n = Math.sin(f.yaw); return hurt(under, body.build, SHOT, h ? { x: h.dx * c - h.dy * n, z: h.dx * n + h.dy * c } : { x: 0, z: -1 }, side, s * 0.075); },
  },
  blade: { lead: 0.62, short: 0.4, pose: (s, _, side) => (under, body) => runThrough(under, body.build, s, side), shove: forward(0.18) },
  // A great weapon does not leave time for anything.
  crush: { lead: 0, short: 0, shove: (h) => ({ ...h, strength: Math.max(1.15, h.strength * 1.3), lift: 0.12, hit: 0.88 }) },
  fire: {
    lead: 1, short: 0.55, pose: (s, t) => (under, body) => ablaze(under, body.build, s, t), shove: forward(0.35),
    whole(f, s, side) {
      f.yaw += side * 1.1 * smooth(s);
      // Blind steps on the spot.
      const step = s * 5, w = smooth(s / 0.15) * (1 - smooth((s - 0.7) / 0.15));
      f.tread.push((leads) => { const p = (step + (leads ? 0 : 1)) % 2; return { x: 0.14 * w * Math.sin(step * 1.9 + (leads ? 0 : 2)), z: 0.14 * w * Math.cos(step * 1.3 + (leads ? 1 : 0)), lift: p < 1 ? Math.sin(Math.PI * p) * w * 1.6 : 0, pitch: p < 1 ? 14 * Math.sin(Math.PI * p) * w : 0 }; });
    },
  },
  gas: { lead: 1.05, short: 0.6, pose: (s, t) => (under, body) => choking(under, body.build, s, t), shove: forward(0.1) },
  blast: { lead: 0, short: 0, shove: (h) => h },
  height: { lead: 0, short: 0, shove: (_, a) => ({ ...a, strength: 0.2, lift: 0, hit: 0.5 }) },
  rite: { lead: 0.55, short: 0.4, pose: (s, t) => (under, body) => seized(under, body.build, s, t), shove: (h) => ({ ...h, strength: 0.15 }) },
  none: { lead: 0.42, short: 0.35, pose: (s, _, side) => (under, body) => crumple(under, body.build, s, side), shove: forward(0.05) },
};

const falling = (d: Death): Motion => {
  const lead = (m: Playing, f: Frame) => { const [long, short] = d.stout && f.unit.rig?.mover.build.b.stout ? d.stout : [d.lead, d.short]; return (m.beat.kind === 'Fall' ? short : long) * (m.beat.seconds < 0.5 ? 0.5 : 1); };
  return {
    layer: 'state', settle: 1.75,
    whole(f, m) {
      if (when(m, f.t) < 0) return;
      const limp = drop(m, f.t, f.unit.rig ? lead(m, f) : 0);
      if (limp > 0) {
        const ahead = { dx: Math.sin(f.yaw), dy: Math.cos(f.yaw) };
        m.impact ??= d.shove(m.beat.impact ?? { dx: -ahead.dx, dy: -ahead.dy, strength: 0.5, lift: 0, hit: 0.65 }, ahead);
        f.limp = limp; f.body = m;
      } else d.whole?.(f, clamp01((f.t - m.beat.t0) * quick(m) / lead(m, f)), sideOf(m));
      if (limp > 0 && d.whole) { f.yaw += sideOf(m) * 1.1; }
    },
    lay: d.pose && ((m, f) => (under, body) => (f.t < m.beat.t0 ? under : d.pose!(clamp01((f.t - m.beat.t0) * quick(m) / lead(m, f)), f.t - m.beat.t0, sideOf(m), m, f)(under, body))),
  };
};

export const fallShot = falling(DEATHS.shot), fallBlade = falling(DEATHS.blade), fallCrush = falling(DEATHS.crush), fallFire = falling(DEATHS.fire), fallGas = falling(DEATHS.gas),
  fallBlast = falling(DEATHS.blast), fallHeight = falling(DEATHS.height), fallRite = falling(DEATHS.rite), fallNone = falling(DEATHS.none);
/** The motion of a fall by what caused it. */
export const FALLS = { shot: 'fallShot', blade: 'fallBlade', crush: 'fallCrush', fire: 'fallFire', gas: 'fallGas', blast: 'fallBlast', height: 'fallHeight', rite: 'fallRite', none: 'fallNone' } as const satisfies Record<Cause, string>;

/** Out of Action from where it already lay: a last jolt, and all of it lets go. */
export const lieStill: Motion = {
  layer: 'state', settle: 1,
  whole(f, m) { if (when(m, f.t) >= 0) { f.limp = Math.max(1e-3, drop(m, f.t)); f.body = m; } },
};

export const rise: Motion = {
  layer: 'state',
  whole(f, m) { const now = when(m, f.t); if (now >= 0) { f.limp = 0; f.body = null; f.rising = now > 0 ? null : through(m, f.t); } },
};
