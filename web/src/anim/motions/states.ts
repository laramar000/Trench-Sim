import { smooth } from '../maths';
import { through, when, type Motion } from '../motion';

// Falling, lying, rising. The fall itself is the engine's solver's (Client.Core/Ragdoll.cs), begun from the pose the figure is
// in; the performer keeps the frames, so a body goes on lying as it fell and gets up from there.
export const fall: Motion = {
  layer: 'state',
  whole(f, m) { const now = when(m, f.t); if (now >= 0) { f.limp = now > 0 ? 1 : smooth(through(m, f.t)); f.body = m; } },
};

/** Out of Action from where it already lay. */
export const lieStill: Motion = { layer: 'state', whole(f, m) { if (when(m, f.t) >= 0) f.limp = 1; } };

export const rise: Motion = {
  layer: 'state',
  whole(f, m) { const now = when(m, f.t); if (now >= 0) { f.limp = now > 0 ? 0 : 1 - smooth(through(m, f.t)); f.body = null; } },
};
