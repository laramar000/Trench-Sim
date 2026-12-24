import { step, through, when, type Motion } from '../motion';

// What a hit does to one who stays up: knocked off its place and back, the harder the hit the further.
export const flinch: Motion = {
  layer: 'react',
  whole(f, m, stage) {
    if (when(m, f.t) !== 0) return;
    const s = Math.sin(Math.PI * through(m, f.t)), far = 0.18 * (1 + m.beat.size * 0.25) * s, tip = 0.22 * s, way = step(f, stage, m.beat.other), k = f.knock;
    if (way) { k.x += way.x * far; k.y += way.y * far; k.most = Math.max(k.most, far); }
    k.pitch -= tip; k.steepest = Math.max(k.steepest, tip);
  },
};
