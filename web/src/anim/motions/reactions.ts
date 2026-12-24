import { clamp01 } from '../maths';
import { step, type Motion } from '../motion';
import { give, hurt, staggered, type Hurt } from '../clips/react';

// What a hit does to one who stays up, by where it came from and how hard it was. Each motion only adds to what the figure is
// doing, so a hit on a runner or in the middle of a blow bends that, and a wound goes on from the flinch before it. However far
// it is driven off its place, it is back there at the end: the rules did not move it.

const reaction = (full: number, tail: number, h: Hurt): Motion => ({
  layer: 'react', times: { full, land: 0, lead: 0, tail },
  whole(f, m, stage) {
    if (f.t < m.hit || f.t >= m.t1) return;
    const s = (f.t - m.hit) / (m.t1 - m.hit), at = step(f, stage, m.beat.other), rig = f.unit.rig;
    // Thrown away from what hit it; hurt by itself, it only gives at the knees.
    const way = at ? { x: -at.x, y: -at.y } : null, k = f.knock;
    if (!rig) {
      // (A piece without a skeleton rocks on its base.)
      const w = Math.sin(Math.PI * Math.pow(s, 0.45)) * (1 - s), far = (0.05 + 0.4 * h.step) * w, tip = 0.2 * w;
      if (way) { k.x += way.x * far; k.y += way.y * far; k.most = Math.max(k.most, far); }
      k.pitch -= tip; k.steepest = Math.max(k.steepest, tip);
      return;
    }
    if (!way) return;
    m.push = way;
    const build = rig.mover.build, far = Math.max(h.step, 0.04) * give(build) * f.unit.tall / 1.5, now = staggered(h, s), w = now.body;
    k.x += way.x * far * w; k.y += way.y * far * w; k.most = Math.max(k.most, far * Math.abs(w));
    // The foot on the side it is thrown to goes first.
    const back = way.x * Math.sin(f.yaw) + way.y * Math.cos(f.yaw) < 0;
    f.tread.push((leads) => { const o = now.foot(leads !== back); return { x: way.x * far * o.w * k.held, z: way.y * far * o.w * k.held, lift: o.up * (0.5 + h.step), pitch: 0 }; });
  },
  lay: (m, f) => (under, body) => {
    const s = clamp01((f.t - m.hit) / (m.t1 - m.hit)), at = m.push ?? { x: 0, y: -1 }, c = Math.cos(f.yaw), n = Math.sin(f.yaw);
    // From the table to its own frame.
    const way = { x: at.x * c - at.y * n, z: at.x * n + at.y * c }, side = (m.beat.model.length + (m.beat.other?.length ?? 0) + Math.round(m.beat.start * 10)) % 2 === 0 ? 1 : -1;
    return hurt(under, body.build, h, m.push ? way : { x: 0, z: -0.3 }, side, s);
  },
});

/** The moment it is struck: what it does before anyone knows how bad it is. */
export const flinch = reaction(0.2, 0.5, { knock: 16, pain: 0.2, clutch: false, flail: 0.5, step: 0.07, steps: 0 });
/** Run into by a charger. */
export const shoved = reaction(0.2, 0.66, { knock: 18, pain: 0.1, clutch: false, flail: 0.9, step: 0.28, steps: 1 });
/** A wound, by how hard the hit was: a graze, a rifle's, a great weapon's, a blast's. */
export const wince = reaction(0.4, 0.62, { knock: 8, pain: 0.55, clutch: true, flail: 0.3, step: 0.04, steps: 0 });
export const wound = reaction(0.5, 0.86, { knock: 14, pain: 0.85, clutch: true, flail: 0.6, step: 0.2, steps: 1 });
export const reel = reaction(0.65, 1.1, { knock: 22, pain: 1, clutch: true, flail: 1, step: 0.36, steps: 2 });
export const blasted = reaction(0.8, 1.2, { knock: 28, pain: 1, clutch: false, flail: 1.6, step: 0.5, steps: 2 });
