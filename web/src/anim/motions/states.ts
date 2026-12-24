import { clamp01 } from '../maths';
import { through, when, type Motion, type Playing } from '../motion';

// Falling, lying, rising. The fall itself is the engine's solver's (Client.Core/Ragdoll.cs), begun from the pose the figure is
// in and played at its own speed; the performer keeps it, so a body goes on lying as it fell and gets up from there.

/** How long a fall and a casualty are given in Full (seconds on the clock): the solver's own time is the same. */
const GIVEN = { Fall: 0.9, Casualty: 1.9 } as Record<string, number>;
/** How much quicker than life the beat is to be played (Fast, a long update). */
const quick = (m: Playing) => Math.max(1, (GIVEN[m.beat.kind] ?? 0.9) / Math.max(m.beat.seconds, 0.05));

/** Goes limp so many seconds after its beat begins. */
export function drop(m: Playing, t: number, after = 0): number {
  m.rate = quick(m);
  const gone = (t - m.beat.t0) * m.rate - after;
  return gone < 0 ? 0 : m.frames ? clamp01(Math.max(gone, 1e-3) / Math.max(m.frames.length / 45 - 1, 1) * 60) : clamp01(Math.pow(Math.max(gone, 1e-3) / 0.8, 2));
}

export const fall: Motion = {
  layer: 'state', settle: 1.75,
  whole(f, m) { if (when(m, f.t) >= 0) { const limp = drop(m, f.t); if (limp > 0) { f.limp = limp; f.body = m; } } },
};

/** Out of Action from where it already lay: a last jolt, and all of it lets go. */
export const lieStill: Motion = {
  layer: 'state', settle: 1,
  whole(f, m) { if (when(m, f.t) >= 0) { f.limp = Math.max(1e-3, drop(m, f.t)); f.body = m; } },
};

export const rise: Motion = {
  layer: 'state',
  whole(f, m) { const now = when(m, f.t); if (now >= 0) { f.limp = 0; f.body = null; f.rising = now > 0 ? null : through(m, f.t); } },
};
