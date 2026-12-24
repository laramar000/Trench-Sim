import { step, through, when, type Motion } from '../motion';

// The ACTIONS a model takes on itself or a friend.
const crouch = (by: number): Motion => ({
  layer: 'act',
  whole(f, m) { if (when(m, f.t) === 0) f.crouch = 1 + by * Math.sin(Math.PI * through(m, f.t)); },
});
export const brace = crouch(-0.14);
export const digIn = crouch(-0.14);
export const rally = crouch(0.06);

export const reach: Motion = {
  layer: 'act',
  whole(f, m, stage) {
    if (when(m, f.t) !== 0) return;
    const s = Math.sin(Math.PI * through(m, f.t)), way = step(f, stage, m.beat.other);
    if (way) { f.shift.x += way.x * 0.35 * s; f.shift.y += way.y * 0.35 * s; }
    f.pitch += 0.2 * s;
  },
};
