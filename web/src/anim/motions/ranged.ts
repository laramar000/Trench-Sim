import { low, through, when, type Motion } from '../motion';
import { shoot as shot } from '../clips/shoot';
import { swing } from '../clips/strike';
import { weaponOf } from '../weapons';

// Attacks from afar: the shot with its kick, the jet, the throw.

export const throws: Motion = {
  layer: 'act', times: { full: 0.45, land: 0, lead: 0.32, tail: 0.62 },
  lay: (m, f) => (under, body) => swing(under, body.clip('throw'), m, f.t, low(f)),
};

const firing = (full: number, tail: number): Motion => ({
  layer: 'act', times: { full, land: 0, lead: 0.26, tail },
  // (One who only has a stone to send throws it.)
  lay: (m, f) => (under, body) => (body.fling === 'hurl' ? swing(under, body.clip('throw'), m, f.t, low(f)) : shot(under, body.clip('shoot'), body.gun, m, f.t, low(f))),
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
