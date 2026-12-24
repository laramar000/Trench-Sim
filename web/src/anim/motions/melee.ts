import { low, step, through, when, type Motion } from '../motion';
import { swing } from '../clips/strike';

// Attacks by hand: the step in under a blow, and the blow.

export const lunge: Motion = {
  layer: 'act',
  whole(f, m, stage) {
    const way = when(m, f.t) === 0 ? step(f, stage, m.beat.other) : null;
    if (!way) return;
    const p = through(m, f.t), s = 0.6 * Math.sin(Math.PI * p);
    f.shift.x += way.x * s; f.shift.y += way.y * s;
    f.lunge = { dx: way.x * 0.6, dz: way.y * 0.6, p };
  },
};

export const strike: Motion = {
  layer: 'act', times: { full: 0.25, land: 0.48, lead: 0.32, tail: 0.62 },
  lay: (m, f) => (under, body) => swing(under, body.clip('strike'), m, f.t, low(f)),
};
