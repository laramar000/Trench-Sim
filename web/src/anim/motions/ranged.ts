import { low, toward, type Frame, type Motion, type Playing, type Stage } from '../motion';
import { clamp01, smooth } from '../maths';
import { filled, fire, hurl, reloading, sight, snapshot } from '../clips/shoot';
import { send, slung } from '../clips/cast';
import type { Mover } from '../body';
import { aimSide } from '../clips/build';
import { sideOf } from './melee';
import type { Pose } from '../pose';
import { jolt, sidearm, weaponOf } from '../weapons';

// Attacks from afar: taking aim, the shot with its kick, the jet, the throw, and loading.

/** Seconds of the clock to one of the engine's, from the length its settling was given. */
const rate = (m: Playing, tail: number): number => Math.max(1e-6, (m.t1 - m.hit) / tail);

/** Notes how far up the target is, and sets the feet. */
function level(f: Frame, m: Playing, stage: Stage, set: number, up = false): void {
  if (m.rise === undefined) {
    const d = toward(f, stage, m.beat.other, m.beat.at), o = stage.unit(m.beat.other), u = f.unit;
    const up = d ? (o ? o.standing + o.tall * 0.55 : u.standing) - (u.standing + u.tall * 0.72) : 0;
    m.rise = d && d.far > 0.5 && o ? Math.max(-0.5, Math.min(0.5, Math.atan2(up, d.far))) : 0;
    // Down in a trench the barrel is laid over the edge, however far off the target is.
    const under = o ? o.standing - (u.standing + u.tall * 0.72) : 0;
    if (o && o.standing - u.standing > 0.4 && under > 0) m.rise = Math.max(m.rise, Math.min(0.5, under / 0.9));
  }
  if (up && m.side === undefined) m.side = sideBy(f, m, stage);
  if (up && m.side && m.level === undefined) {   // (up there it looks straight at its target)
    m.level = true; const o = stage.unit(m.beat.other), d = toward(f, stage, m.beat.other, m.beat.at), eye = f.unit.standing + 0.8 * f.unit.tall;
    m.rise = o && d ? Math.max(-0.3, Math.min(0.5, Math.atan2(o.standing + o.tall * 0.5 - eye, d.far))) : 0;
  }
  if (up && m.side && set > 0 && !f.walk && !f.turning) { stepUp(f, m.side, set); return; }
  if (!f.walk && !f.turning) f.stance = Math.max(f.stance, set);
}
/** The side of a trench right before one down in it who shoots out over it. */
function sideBy(f: Frame, m: Playing, stage: Stage): Playing['side'] {
  const d = toward(f, stage, m.beat.other, m.beat.at), o = stage.unit(m.beat.other), g = f.unit.rig?.mover;
  if (!d || !(d.far > 0.5) || (o && o.standing - f.unit.standing < 0.35) || !g || g.floats || g.build.b.gait || g.build.b.wheels) return null;
  const way = { x: d.x / d.far, z: d.y / d.far }, side = sideOf(f, stage, way, Math.min(d.far, 0.62 * f.unit.tall));
  return side && { ...side, ...way };
}
/** Up on the foot of a trench's side to lay the barrel over the edge: the front foot on it, the other on its ball, and close in. */
function stepUp(f: Frame, { wall, rise, x, z }: NonNullable<Playing['side']>, w: number): void {
  const { tall, copy } = f.unit, k = copy.scale.x, rest = f.unit.rig!.mover.gait(0).rest, lead = rest[0].z >= rest[1].z ? 0 : 1, lift = Math.min(0.13 * tall, Math.max(0, rise + 0.2 - 0.66 * tall)), near = Math.max(0, wall - 0.36 * tall);
  f.still = true; f.raised = lift * w; f.laid = w; f.shift.x += x * near * w; f.shift.y += z * near * w;
  f.tread.push((leads) => { const far = (leads ? wall - 0.13 * tall : near + 0.1 * tall) - rest[leads ? lead : 1 - lead].z * k; return { x: x * far * w, z: z * far * w, h: leads ? Math.min(rise * 0.4, 0.16 * tall + lift * 0.5) * w : 0, lift: Math.sin(Math.PI * w) * (leads ? 0.35 : 0.15), pitch: (leads ? 6 : 26) * w }; });
}
const lifted = (p: Pose, f: Frame): Pose => (f.raised > 0 ? { ...p, hip: p.hip.clone().setY(p.hip.y + f.raised / f.unit.copy.scale.x) } : p);
/** 0 as a motion begins, 1 while it lasts, 0 again when it is over. */
const lasting = (m: Playing, t: number): number => (t <= m.t0 || t >= m.t1 ? 0 : smooth((t - m.t0) / Math.max((m.hit - m.t0) * 0.7, 1e-6)) * smooth((m.t1 - t) / Math.max((m.t1 - m.hit) * 0.4, 1e-6)));

const THROW = { full: 0.45, land: 0, lead: 0.42, tail: 0.7 };
export const throws: Motion = {
  layer: 'act', times: THROW,
  whole(f, m) { step(f, m); },
  lay: (m, f) => (under, body) => (body.build.b.gait === 'fours' ? slung(under, body.build, m, f.t, low(f)) : hurl(under, body.clip('throw'), m, f.t, low(f))),
};
/** The front foot goes out under a throw and comes back. */
function step(f: Frame, m: Playing): void {
  const g = f.unit.rig?.mover;
  if (!g || g.floats || g.build.b.gait || g.gait(0).kneels || f.walk || f.turning || f.t <= m.t0 || f.t >= m.t1) return;
  const x = (f.t - m.t0) / Math.max(m.hit - m.t0, 1e-6), y = (f.t - m.hit) / Math.max(m.t1 - m.hit, 1e-6);
  const p = 0.5 * smooth((x - 0.45) / 0.5) + 0.5 * smooth((y - 0.45) / 0.5), dx = Math.sin(f.yaw), dz = Math.cos(f.yaw), far = 0.17 * f.unit.tall, s = far * Math.sin(Math.PI * p);
  f.shift.x += Math.sin(f.yaw) * s; f.shift.y += Math.cos(f.yaw) * s;
  // The front foot steps out and back; the other gathers half as far.
  f.tread.push((leads) => {
    const go = clamp01(leads ? p / 0.42 : (p - 0.18) / 0.32), back = clamp01(leads ? (p - 0.62) / 0.38 : (p - 0.56) / 0.32), w = far * (leads ? 1 : 0.5) * (smooth(go) - smooth(back));
    return { x: dx * w, z: dz * w, lift: Math.sin(Math.PI * (back > 0 ? back : go)), pitch: 0 };
  });
}

/** With no gun: thrown by the arm, not sent. */
const hurls = (body: Mover): boolean => body.fling === 'hurl' || body.fling === 'chain';
const firing = (full: number, tail: number, jet: boolean): Motion => ({
  layer: 'act', times: { full, land: 0, lead: 0.36, tail },
  whole(f, m, stage) {
    const body = f.unit.rig?.mover;
    level(f, m, stage, body && (body.gun || sidearm(body.build.b, m.beat.weapon) !== null) ? lasting(m, f.t) : 0, true);
    if (body && !body.gun && hurls(body) && sidearm(body.build.b, m.beat.weapon) === null) step(f, m);
  },
  lay: (m, f) => (under, body) => {
    const shot = { w: weaponOf(m.beat.weapon), k: rate(m, tail), rise: m.rise ?? 0, jet }, b = body.build.b;
    if (body.gun) return lifted(fire(under, body.build, body.clip('shoot'), aimSide(b), m, f.t, low(f), shot), f);
    const drawing = sidearm(b, m.beat.weapon) !== null;
    if (drawing) return lifted(snapshot(under, body.clip('draw'), m, f.t, low(f), shot), f);
    // (One who only has a stone to send throws it.)
    if (b.gait === 'fours') return slung(under, body.build, m, f.t, low(f));
    return hurls(body) ? hurl(under, body.clip('throw'), m, f.t, low(f)) : send(under, body.build, m, f.t, low(f));
  },
});
export const shoot = firing(0.08, 0.9, false);
export const flame = firing(0.35, 0.95, true);

/** What a shot does to the rest of the body: it rocks back over its planted feet at once and comes slowly upright. */
export const kick: Motion = {
  layer: 'act', settle: 0.45,
  whole(f, m) {
    const body = f.unit.rig?.mover, after = (f.t - m.beat.t0) / Math.max(m.beat.seconds / 0.18, 1e-6);
    if (after <= 0 || f.t >= m.t1 || (body && !body.gun && sidearm(body.build.b, m.beat.weapon) === null)) return;
    const w = weaponOf(m.beat.weapon);
    f.pitch -= 0.1 * w.kick * jolt(w, after) * smooth((m.t1 - f.t) / (m.t1 - m.beat.t0) * 4);
  },
};

/** The AIM ACTION: the gun comes up, it sinks into its aim and stays so a while; one with no gun fixes its eyes on the field. */
export const aim: Motion = {
  layer: 'act', times: { full: 0.5, land: 0.6, lead: 0.3, tail: 0.85 },
  whole(f, m, stage) { level(f, m, stage, f.unit.rig?.mover.gun ? lasting(m, f.t) : 0, true); },
  lay: (m, f) => (under, body) => {
    const p = (f.t - m.t0) / Math.max(m.hit - m.t0, 1e-6), y = (f.t - m.hit) / Math.max(m.t1 - m.hit, 1e-6);
    return body.gun ? lifted(sight(under, body.clip('shoot'), p, clamp01(y / 0.35), (y - 0.45) / 0.55, low(f), 0), f) : under;
  },
};

/** Loading a gun that must be loaded by hand after its shot. */
export const reload: Motion = {
  layer: 'act', times: { full: 0.7, land: 1, lead: 0.7, tail: 0.35 },
  whole(f, m, stage) { level(f, m, stage, f.unit.rig?.mover.gun ? lasting(m, f.t) : 0); },
  lay: (m, f) => (under, body) => {
    const q = clamp01((f.t - m.t0) / Math.max(m.hit - m.t0, 1e-6)), y = (f.t - m.hit) / Math.max(m.t1 - m.hit, 1e-6);
    if (body.gun) return reloading(under, body.build, body.clip('load'), q, y, low(f));
    return sidearm(body.build.b, m.beat.weapon) !== null ? filled(under, body.clip('draw'), q, y, low(f)) : under;
  },
};
