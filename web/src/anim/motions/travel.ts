import { lerpAngle, pointAlong, smooth, wayLength } from '../maths';
import { through, toward, when, type Motion } from '../motion';
import { stride } from '../clips/walk';
import { mix } from '../pose';

// Getting about: along a path, round to face something, leaning into a charge.

export const travel: Motion = {
  layer: 'move',
  whole(f, m, stage) {
    const b = m.beat, way = [b.from ?? { x: f.x, y: f.y }, ...(b.path ?? [])], now = when(m, f.t), p = through(m, f.t);
    if (now > 0) { const end = way[way.length - 1]; f.x = end.x; f.y = end.y; }
    if (now !== 0) return;
    const at = pointAlong(way, smooth(p));
    f.x = at.x; f.y = at.y;
    if (!f.unit.rig) return;
    const length = wayLength(way), run = b.charging ? 1 : 0.4, set = stage.playing.find((o) => o.beat.kind === 'Turn' && Math.abs(o.beat.t0 - b.t0) < 1e-3);
    f.going = { way, gone: length * smooth(p), length, rate: length / Math.max(b.seconds, 1e-6), run, yaw0: set?.yaw0 ?? f.yaw };
    f.walk = { phase: 0, weight: smooth(Math.min(p, 1 - p) / 0.15), run, flight: 0 };
  },
  lay: (_m, f) => (under, body) => (f.walk ? mix(under, stride(body.build, f.walk), f.walk.weight) : under),
};

export const face: Motion = {
  layer: 'move',
  whole(f, m, stage) {
    const d = toward(f, stage, m.beat.other, m.beat.at), now = when(m, f.t);
    if (!d || d.far < 0.01 || now < 0) return;
    const to = Math.atan2(d.x, d.y);
    m.yaw0 ??= f.yaw; m.yaw1 = to;
    if (now === 0) { f.turning = { from: m.yaw0, to, p: through(m, f.t) }; f.yaw = lerpAngle(m.yaw0, to, smooth(f.turning.p)); }
    else f.yaw = to;
  },
};

export const lean: Motion = {
  layer: 'move',
  whole(f, m) {
    const p = through(m, f.t);
    if (when(m, f.t) === 0) f.pitch = Math.max(f.pitch, 0.28 * smooth(p * 3) * (1 - (p > 0.8 ? (p - 0.8) * 5 : 0)));
  },
};
