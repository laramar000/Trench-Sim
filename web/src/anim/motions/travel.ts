import { clamp01, lerpAngle, pointAlong, smooth } from '../maths';
import { through, toward, when, type Frame, type Motion, type Playing, type Stage } from '../motion';
import { climb, leap, round, settle, stepDown, stride, vault } from '../clips/walk';
import { add, mix, type Side } from '../pose';
import { aimSide } from '../clips/build';
import { J } from '../../rig';
import { between } from '../../gait';
import { EDGE, FOOT, climbing, descent, leaping, pace, stretchAt, wayOf, type Stretch, type Way } from './way';

// Getting about: along a path and over what is in its way, round to face something, leaning into a charge.

/** Its free hands on the edge it climbs over or steps down from: they stay where they are set while the body goes past them. */
function holdEdge(f: Frame, w: Way, s: Stretch, q: number): void {
  const u = f.unit, mover = u.rig?.mover;
  if (!mover || mover.floats || mover.build.b.gait === 'fours' || mover.build.b.wheels || mover.build.b.slung) return;
  const { b, R } = mover.build, k = u.copy.scale.x, down = s.h1 < s.h0, p = s.low ? q : down ? 1 - descent(q) : q, top = Math.max(s.h0, s.h1), edge = pointAlong(w.way, clamp01(s.wall / w.length)), yaw = w.heading(s.wall) + (down && !s.low ? Math.PI : 0);
  const keeps: Side | null = b.two ? aimSide(b) : b.guard ? 0 : null, reach = 1 - (top - (s.h0 + (s.h1 - s.h0) * (s.low ? 0 : climbing(s, q).up))) / (0.95 * u.tall);
  for (const i of [0, 1] as Side[]) {
    // (Down off it one hand steadies it, the one it need not carry with.)
    if (i === keeps || s.low === 'up' && s.h1 - s.h0 < 0.55 * u.tall || s.low === 'down' && keeps === null && i !== 0) continue;
    const late = i === 0 ? 0 : 0.05, held = s.low === 'up' ? smooth((p - 0.04 - late) / 0.13) * (1 - smooth((p - 0.62 - late) / 0.15)) : s.low === 'down' ? smooth((p - 0.16) / 0.18) * (1 - smooth((p - 0.55) / 0.14)) : smooth(reach / 0.3) * smooth((p - 0.06) / 0.26) * (1 - smooth((p - 0.7 - late) / 0.14));
    if (held <= 0) continue;
    const side = Math.abs(R(i === 0 ? J.ShoulderL : J.ShoulderR).x) * k * (s.low === 'down' ? 1.25 : 1.1) * (i === 0 ? 1 : -1), on = (s.low === 'down' ? -0.09 : 0.1) * u.tall;
    f.grip[i] = { x: edge.x + Math.sin(yaw) * on + Math.cos(yaw) * side, y: u.standing + top + 0.06 + 0.05 * u.tall, z: edge.y + Math.cos(yaw) * on - Math.sin(yaw) * side, w: held };
  }
}

export const travel: Motion = {
  layer: 'move', settle: 0.21,
  whole(f, m) {
    const now = when(m, f.t);
    if (now < 0) return;
    const w = wayOf(f, m), { way, length, wait } = w, end = way[way.length - 1];
    m.yaw0 = w.yaw0; m.yaw1 = w.last;
    if (now > 0) { f.x = end.x; f.y = end.y; f.up = w.ground(length); f.yaw = m.yaw1; return; }
    const p = through(m, f.t), clear = (d: number) => clamp01(d / length);
    if (p < wait) { f.up = w.ground(0); f.x = way[0].x; f.y = way[0].y; f.turning = { from: w.yaw0, to: w.first, p: p / wait }; f.yaw = lerpAngle(w.yaw0, w.first, smooth(p / wait)); return; }
    const { s, q } = stretchAt(f, m, w), { d0, d1, n, a, d } = s, long = d1 - d0, whole = clamp01((p - wait) / (1 - wait)), turned = wait > 0 ? 1 : smooth(whole / 0.3);
    if (s.kind === 'climb') {
      const c = climbing(s, q), o = pointAlong(way, clear(c.far)), yaw = w.heading(s.wall) + (s.h1 < s.h0 ? Math.PI : 0);
      f.x = o.x; f.y = o.y; f.up = s.h0 + (s.h1 - s.h0) * c.up;
      // Going down it turns its face to the wall, and away from it at the foot.
      f.yaw = s.h1 < s.h0 ? lerpAngle(lerpAngle(w.heading(d0), yaw, smooth(q / EDGE)), w.heading(d1), smooth((q - FOOT) / (1 - FOOT))) : lerpAngle(lerpAngle(w.heading(d0), yaw, smooth(q / 0.1)), w.heading(d1), smooth((q - 0.8) / 0.2));
      f.feat = { s, q, w, yaw };
      holdEdge(f, w, s, q);
      return;
    }
    if (s.kind === 'leap') {
      const l = leaping(s, q), o = pointAlong(way, clear(l.far));
      f.x = o.x; f.y = o.y; f.up = l.h; f.yaw = lerpAngle(w.yaw0, w.heading(l.far), turned); f.feat = { s, q, w, yaw: f.yaw };
      if (s.low === 'down') holdEdge(f, w, s, q);
      return;
    }
    const far = (x: number) => d0 + long * pace(clamp01(x), a, d), gone = far(q);
    // The body cuts a corner by a hair.
    const cut = Math.min(0.22, gone - d0, d1 - gone), before = pointAlong(way, clear(gone - cut)), after = pointAlong(way, clear(gone + cut)), here = pointAlong(way, clear(gone));
    f.x = (before.x + here.x * 2 + after.x) / 4; f.y = (before.y + here.y * 2 + after.y) / 4; f.up = w.body(gone);
    // (Near a face it is still on its own level.)
    if (s !== w.stretches[0]) f.up += (s.h0 - f.up) * (1 - smooth(q / 0.25));
    if (s !== w.stretches[w.stretches.length - 1]) f.up += (s.h1 - f.up) * smooth((q - 0.75) / 0.25);
    f.yaw = lerpAngle(w.yaw0, w.heading(gone), turned);
    if (!f.unit.rig) return;
    const bend = between(w.heading(Math.max(d0, gone - 0.3)), w.heading(Math.min(d1, gone + 0.3))), push = q < a ? 1 - 0.5 * q / a : q > 1 - d ? -(1 - Math.pow((1 - q) / d, 2)) : 0;
    const slope = (w.body(Math.min(length, gone + 0.3)) - w.body(Math.max(0, gone - 0.3))) / 0.6;
    f.going = { s, u: q * n, far: (x) => far(x / n), w, yaw0: turned < 1 && s === w.stretches[0] ? w.yaw0 : w.heading(d0) };
    f.walk = { phase: 0, weight: smooth(q / 0.12) * (1 - smooth((q - 1 + d * 0.8) / (d * 0.8))), run: w.run, back: w.back(gone), flees: m.beat.act === 'Retreat' ? 1 : 0, glance: m.beat.act === 'Retreat' ? smooth((gone / length - 0.6) / 0.12) * (1 - smooth((gone / length - 0.84) / 0.12)) * (between(w.first, w.heading(length * 0.5)) >= 0 ? 1 : -1) : 0, flight: 0, push: push * Math.min(1, long / 3) + Math.max(-0.5, Math.min(0.6, slope * 0.8)), bank: Math.max(-0.2, Math.min(0.2, bend * 0.22)), look: Math.max(-0.7, Math.min(0.7, between(w.heading(gone), w.heading(Math.min(length, gone + 1.1))))) };
  },
  lay: (m, f) => (under, body) => {
    if (f.t >= m.beat.t1) return wayOf(f, m).stretches.at(-1)!.kind !== 'go' ? under : add(under, settle(body.build, (f.t - m.beat.t1) / Math.max(m.t1 - m.beat.t1, 1e-6), 0.5 + 0.5 * wayOf(f, m).run));
    if (f.feat) return f.feat.s.kind === 'climb' ? f.feat.s.low === 'up' ? vault(under, body.build, f.feat.q) : climb(under, body.build, f.feat.s.h1 < f.feat.s.h0 ? 1 - descent(f.feat.q) : f.feat.q, f.feat.s.n) : f.feat.s.low === 'down' ? stepDown(under, body.build, f.feat.q) : leap(under, body.build, f.feat.q, m.beat.act === 'Dive', leaping(f.feat.s, 1).fall / f.unit.copy.scale.x);
    if (f.turning) return round(under, body.build, between(f.turning.from, f.turning.to), f.turning.p);
    return f.walk ? mix(under, stride(body.build, f.walk), f.walk.weight) : under;
  },
};

/** Whether this turn is only the start of a move, which turns the model itself. */
const setsOff = (m: Playing, stage: Stage) => stage.playing.some((o) => o.beat.kind === 'Glide' && Math.abs(o.beat.t0 - m.beat.t0) < 1e-3);

export const face: Motion = {
  layer: 'move',
  whole(f, m, stage) {
    const now = when(m, f.t);
    if (now < 0 || setsOff(m, stage)) return;
    const d = toward(f, stage, m.beat.other, m.beat.at);
    if (!d || d.far < 0.01) return;
    const to = Math.atan2(d.x, d.y);
    m.yaw0 ??= f.yaw; m.yaw1 = to;
    if (now === 0) { f.turning = { from: m.yaw0, to, p: through(m, f.t) }; f.yaw = lerpAngle(m.yaw0, to, smooth(f.turning.p)); }
    else f.yaw = to;
  },
  lay: (_, f) => (under, body) => (f.turning && !f.walk && !f.feat ? round(under, body.build, between(f.turning.from, f.turning.to), f.turning.p) : under),
};

export const lean: Motion = {
  layer: 'move',
  whole(f, m) {
    const p = through(m, f.t);
    if (when(m, f.t) === 0 && !f.feat) f.pitch = Math.max(f.pitch, 0.14 * smooth(p * 3) * (1 - smooth((p - 0.75) * 4)));
  },
};
