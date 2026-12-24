import { low, step, through, when, type Motion } from '../motion';
import { swing } from '../clips/strike';

// Attacks by hand: the step in under a blow, and the blow.

export const lunge: Motion = {
  layer: 'act',
  whole(f, m, stage) {
    const way = when(m, f.t) === 0 ? step(f, stage, m.beat.other) : null;
    if (!way) return;
    const p = through(m, f.t), other = stage.unit(m.beat.other), room = other ? Math.hypot(other.x - f.x, other.y - f.y) - 0.4 * (f.unit.tall + other.tall) : 0.6;
    // It steps in as far as there is room before the other's chest.
    const far = Math.max(0.12, Math.min(0.6, room)), s = far * Math.sin(Math.PI * p);
    f.shift.x += way.x * s; f.shift.y += way.y * s;
    f.lunge = { dx: way.x * far, dz: way.y * far, p };
  },
};

export const strike: Motion = {
  layer: 'act', times: { full: 0.25, land: 0.48, lead: 0.32, tail: 0.62 },
  lay: (m, f) => (under, body) => swing(under, body.clip('strike'), m, f.t, low(f)),
};
