import { step, through, when, type Motion } from '../motion';
import { shoot as shot, swing } from '../clips';
import { weaponOf } from '../profile';

// Attacks: the step in under a blow, the blow, the shot with its kick, the throw. Over legs that still walk the hips keep to
// the walk and only the upper body takes aim or winds up.
const low = (walking: number) => 1 - walking;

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
  lay: (m, f) => (under, body) => swing(under, body.clip('strike'), m, f.t, low(f.walk?.weight ?? 0)),
};

export const throws: Motion = {
  layer: 'act', times: { full: 0.45, land: 0, lead: 0.32, tail: 0.62 },
  lay: (m, f) => (under, body) => swing(under, body.clip('throw'), m, f.t, low(f.walk?.weight ?? 0)),
};

const firing = (full: number, tail: number): Motion => ({
  layer: 'act', times: { full, land: 0, lead: 0.26, tail },
  // (One who only has a stone to send throws it.)
  lay: (m, f) => (under, body) => (body.fling === 'hurl' ? swing(under, body.clip('throw'), m, f.t, low(f.walk?.weight ?? 0)) : shot(under, body.clip('shoot'), body.gun, m, f.t, low(f.walk?.weight ?? 0))),
});
export const shoot = firing(0.08, 0.62);
export const flame = firing(0.35, 0.95);

/** The kick of a gun: the body snaps back at once and settles slowly; it stays where it stands. A cast has none. */
export const kick: Motion = {
  layer: 'act',
  whole(f, m) {
    if (when(m, f.t) !== 0 || !(f.unit.rig?.mover.gun ?? true)) return;
    const p = through(m, f.t), k = p < 0.12 ? p / 0.12 : Math.pow(1 - (p - 0.12) / 0.88, 2);
    f.pitch -= (0.16 + 0.04 * Math.min(m.beat.size, 3)) * k * weaponOf(m.beat.weapon).kick;
    f.crouch = Math.min(f.crouch, 1 - 0.03 * k);
  },
};
