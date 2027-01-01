import { J } from '../../rig';
import { RAD, clamp01, smooth, turn } from '../maths';
import { across } from '../pose';
import { strikeSide } from '../clips/build';
import { low, type Frame, type Motion, type Playing, type Stage, type Tread } from '../motion';
import { add, mix, play, rest, type Clip, type Pose } from '../pose';
import { lands, strikeAt, type Aim } from '../clips/strike';
import { wardOf } from '../clips/ward';
import { between } from '../../gait';
import type { Unit } from '../types';
import type { Carriage } from '../profile';

// Fighting hand to hand: the blow with the step that carries it, the shock at the end of a charge, and how a blow that fails is
// met. Who strikes looks for where the other stands, how high and how it will be met, so the weapon stops where they are.

/** What a blow or a guard is aimed at. x, z: the way there; far: how deep it steps in (inches). */
export interface Bout extends Aim { x: number; z: number; far: number; turn: number;
  /** Up out of a trench: how far off its side is, how high that goes, and how far the fighter steps up on it (inches). */
  side?: { wall: number; rise: number; lift: number } }

/** Whether a model lies on the ground now (its state at the end of the update may be another). */
function lies(u: Unit): boolean {
  if (!u.rig) return u.lying;
  return u.lying && u.rig.jointsNow()[J.Neck * 3 + 1] - u.standing < 0.4 * u.tall;
}

/** A beast whose head reaches out before its paws: it draws back to have room for a blow. */
const muzzled = (b: Carriage): boolean => b.gait === 'fours' && !b.low;

function size(f: Frame, m: Playing, stage: Stage, clip: Clip | null, body = false): Bout | null {
  const other = stage.unit(m.beat.other);
  if (!other) return null;
  const dx = other.x - f.x, dy = other.y - f.y, far = Math.hypot(dx, dy) || 1, bout: Bout = { x: dx / far, z: dy / far, far: 0, most: 1, drop: 0, met: 'body', turn: between(f.yaw, Math.atan2(dx, dy)) };
  const mover = f.unit.rig?.mover, down = lies(other);
  bout.met = m.beat.hit ? 'body' : down || !other.rig ? 'air' : { block: 'block', stand: 'block', parry: 'parry', sway: 'air' }[wardOf(other.rig.mover.build.b)] as Aim['met'];
  // Where they are to be met: at the chest, or before it on what they hold up.
  const room = far - (bout.met === 'block' || bout.met === 'parry' ? 0.3 : 0.1) * other.tall;
  if (!mover || !clip) { bout.far = Math.max(0.1, Math.min(0.6, room - 0.5 * f.unit.tall)); return bout; }
  // A charger comes in behind the shoulder, or what it holds before it.
  if (body) { const { b, chest } = mover.build, z = lands(mover.build, clip).z, hand = b.hound || muzzled(b) ? mover.build.R(J.HeadTop).z : b.two || b.bare || b.blow === 'claw' ? z : 0; bout.far = Math.max(b.ape || b.hound || muzzled(b) ? -0.2 * f.unit.tall : 0.08, Math.min(0.42 * f.unit.tall, room - Math.max(chest.z + (b.guard ? 0.34 : 0.24), hand) * f.unit.copy.scale.x)); return bout; }
  const k = f.unit.copy.scale.x, L = lands(mover.build, clip), hinge = mover.build.chest.y * k, high = L.y * k - hinge, reach = Math.hypot(L.z * k, high);
  // A foot goes up on the side of a trench, and the whole body with it, so that even a short weapon comes over the edge.
  const gap = other.standing - f.unit.standing, side = gap > 0.35 && !body && mover.build.b.gait !== 'fours' && !mover.floats && !mover.build.b.wheels ? sideOf(f, stage, bout, far) : null;
  if (side && side.wall < 0.75 * f.unit.tall + 0.1) bout.side = { ...side, lift: Math.min(0.44 * f.unit.tall, side.rise * 0.62) };
  const aim = gap - (bout.side?.lift ?? 0) + (down ? 0.12 : 0.6) * other.tall - hinge, low = Math.max(-reach * 0.75, Math.min(reach * 0.6, aim));
  // (The hinge is the middle of the back; the arms do some of it too.)
  if (mover.build.b.gait !== 'fours') {
    const want = (Math.atan2(high, L.z * k) - Math.atan2(low, Math.sqrt(reach * reach - low * low))) / RAD * 0.9, stoop = mover.build.b.stoop ?? 46;
    bout.drop = Math.max(bout.side ? -34 : -22, Math.min(stoop, want));
    if (down && mover.build.b.stoop) bout.sink = clamp01((want - stoop) / 24);
  }
  const ahead = mover.build.b.hound ? mover.build.R(J.HeadTop).z * k : muzzled(mover.build.b) ? Math.max(L.z, mover.build.R(J.HeadTop).z) * k : Math.abs(bout.drop) < 1 ? L.z * k : Math.sqrt(reach * reach - low * low), most = 0.42 * f.unit.tall;
  const least = mover.build.b.ape || mover.build.b.hound || muzzled(mover.build.b) || mover.build.b.stings || mover.build.b.bend ? -0.2 * f.unit.tall : mover.build.b.blow === 'stab' ? 0.15 * f.unit.tall : 0.05;
  bout.far = Math.max(least, Math.min(most, room - ahead));
  // Up out of a trench: its side is in the way of the legs, so it is the arms and back that reach.
  if (bout.side) bout.far = Math.max(-0.1, bout.side.wall - 0.24 * f.unit.tall); else if (gap > 0.35) bout.far = Math.min(bout.far, 0.12 * f.unit.tall);
  // No room for the whole of a thrust: it is a short one.
  if (room - ahead < least) { const z0 = lands(mover.build, clip, 0).z * k; bout.most = Math.max(0.2, Math.min(1, (room - least - z0) / Math.max(L.z * k - z0, 1e-3))); }
  return bout;
}

/** The side of the trench between a fighter and one above it. */
export function sideOf(f: Frame, stage: Stage, way: { x: number; z: number }, far: number): { wall: number; rise: number } | null {
  const own = f.unit.standing, aside = f.clear(f.x, f.y), off = aside.x * way.x + aside.y * way.z;   // (the figure may stand a little off the middle of its base)
  for (let d = 0; d < far; d += 0.04) { const up = stage.level(f.x + way.x * d, f.y + way.z * d) - own; if (up > 0.35) return { wall: d - off, rise: up }; }
  return null;
}

/** There and back in steps: how far a foot is on its way (0..1) and how high it is lifted. */
const trip = (t: number, a: number, b: number, c: number, d: number) => { const go = clamp01((t - a) / (b - a)), back = clamp01((t - c) / (d - c)); return { w: smooth(go) - smooth(back), up: Math.sin(Math.PI * go) + Math.sin(Math.PI * back) }; };

interface Kind { clip: 'strike' | 'heavy' | 'butt' | 'barge'; lead: number; tail: number }
const attack = ({ clip, lead, tail }: Kind): Motion => ({
  layer: 'act', times: { full: 0.25, land: 0.48, lead, tail },
  whole(f, m, stage) {
    if (f.t < m.t0) return;
    const mover = f.unit.rig?.mover;
    // (A charger is still on its way as it draws back.)
    if (!m.bout || f.t < m.beat.t0) m.bout = size(f, m, stage, mover ? mover.clip(clip) : null, clip === 'barge') ?? undefined;
    const b = m.bout;
    if (!b || f.t >= m.t1) return;
    const ran = stage.playing.some((o) => o.beat.kind === 'Glide' && Math.abs(o.beat.t1 - m.beat.t0) < 0.05), from = ran ? m.beat.t0 : m.hit - (m.hit - m.t0) * 0.5, L = m.hit - from, T = m.t1 - m.hit, t = f.t;
    if (t < from) return;
    const body = trip(t, from, m.hit + 0.03 * T, m.hit + 0.46 * T, m.hit + 0.92 * T);
    const one = stage.unit(m.beat.other); if (one && lies(one)) f.down = Math.max(f.down, smooth((t - from) / Math.max(m.hit - from, 1e-6)) * (1 - smooth((t - m.hit - 0.3 * T) / (0.4 * T))));
    f.shift.x += b.x * b.far * body.w; f.shift.y += b.z * b.far * body.w;
    if (!mover) { f.pitch += 0.3 * Math.sin(Math.PI * clamp01((t - m.t0) / (m.t1 - m.t0))); return; }
    // The front foot comes down just before the blow; the other turns up on its ball behind it and gathers after.
    const lift = Math.min(1.2, 0.55 + b.far * 1.4), front = trip(t, from, m.hit - 0.1 * L, m.hit + 0.6 * T, m.hit + 0.9 * T), rear = trip(t, m.hit, m.hit + 0.16 * T, m.hit + 0.5 * T, m.hit + 0.74 * T), heel = smooth((t - m.hit + 0.5 * L) / (0.5 * L)) * (1 - smooth((t - m.hit - 0.3 * T) / (0.25 * T)));
    if (b.side) {
      f.still = true;
      // Up on the side of the trench: one foot high on it and the other below, a hand on the edge if one is free, and down again.
      const { wall, rise, lift } = b.side, k = f.unit.copy.scale.x, g = mover.gait(0).rest, lead = g[0].z >= g[1].z ? 0 : 1, { b: c, R } = mover.build, up = trip(t, from, m.hit - 0.06 * L, m.hit + 0.42 * T, m.hit + 0.86 * T).w;
      f.raised = lift * up;
      f.tread.push((leads) => {
        const s = leads ? trip(t, from - 0.1 * L, m.hit - 0.45 * L, m.hit + 0.56 * T, m.hit + 0.92 * T) : trip(t, from + 0.3 * L, m.hit - 0.08 * L, m.hit + 0.4 * T, m.hit + 0.76 * T), far = wall - 0.12 * f.unit.tall - g[leads ? lead : 1 - lead].z * k;
        return { x: b.x * far * s.w, z: b.z * far * s.w, h: rise * (leads ? 0.46 : 0.24) * s.w, lift: s.up * 0.5, pitch: (leads ? 10 : 28) * s.w };
      });
      const i = across(strikeSide(c));
      if (!c.two && !(c.guard && i === 0)) { const yaw = Math.atan2(b.x, b.z), on = wall + 0.08 * f.unit.tall, off = Math.abs(R(i === 0 ? J.ShoulderL : J.ShoulderR).x) * k * (i === 0 ? 1.15 : -1.15); const at = f.clear(f.x, f.y); f.grip[i] = { x: f.x + at.x + b.x * on + Math.cos(yaw) * off, y: f.unit.standing + rise + 0.06 + 0.05 * f.unit.tall, z: f.y + at.y + b.z * on - Math.sin(yaw) * off, w: up }; }
      return;
    }
    const tread: Tread = (leads) => { const s = leads ? front : rear, far = b.far * (leads ? 1.06 : 0.4); return { x: b.x * far * s.w, z: b.z * far * s.w, lift: s.up * lift, pitch: leads ? 0 : 24 * heel }; };
    f.tread.push(tread);
  },
  lay: (m, f) => (under, body) => { const p = strikeAt(under, body.build, body.clip(clip), m, f.t, low(f), m.bout ?? { most: 1, drop: 0, met: 'body' }); return f.raised > 0 ? { ...p, hip: p.hip.clone().setY(p.hip.y + f.raised / f.unit.copy.scale.x) } : p; },
});

export const strike = attack({ clip: 'strike', lead: 0.34, tail: 0.66 });
/** A great weapon: longer to raise, and it takes the body with it. */
export const heavy = attack({ clip: 'heavy', lead: 0.48, tail: 0.86 });
export const clout = attack({ clip: 'butt', lead: 0.3, tail: 0.56 });
export const barge = attack({ clip: 'barge', lead: 0.2, tail: 0.5 });

/** A blow that fails: met as the one it is aimed at can. Its beat begins as the blow lands. */
export const ward: Motion = {
  layer: 'react', times: { full: 0.15, land: 0, lead: 0.24, tail: 0.58 },
  whole(f, m, stage) {
    if (f.t < m.t0 || f.t >= m.t1) return;
    if (!m.bout) m.bout = size(f, m, stage, null) ?? undefined;
    if (!m.bout || !f.unit.rig) return;
    const back = 0.045 * f.unit.tall * jar((f.t - m.hit) / (m.t1 - m.hit));
    f.shift.x -= m.bout.x * back; f.shift.y -= m.bout.z * back;
  },
  lay: (m, f) => (under, body) => {
    // Up into it the eyes are first, then the feet and hips, then the trunk, and the guard snaps up last; the shock goes the
    // other way: the hands have it at once, the trunk after them, the head at the end.
    const clip = body.clip('ward'), at = (up: number, down: number): Pose => {
      const s = (f.t - m.hit) / (m.t1 - m.hit) - down, q = clamp01((f.t - m.t0) / Math.max(m.hit - m.t0, 1e-6) / 0.8 - up), c = s < 0 ? 0 : s < 0.09 ? Math.sin(s / 0.09 * Math.PI / 2) : 1 + smooth((s - 0.12) / 0.3);
      w = smooth(q) * (1 - smooth((s - 0.42) / (0.58 - down)));
      return mix(under, play(clip, c), w, w * low(f));
    };
    let w = 0;
    const hips = at(0.05, 0.03), head = at(0, 0.08), hands = at(0.25, 0), chest = at(0.13, 0.05), side = m.bout?.turn ?? 0;
    const p: Pose = { hip: hips.hip, hipQ: hips.hipQ, chestQ: chest.chestQ, headQ: head.headQ, hand: hands.hand };
    // From the side it turns to it as far as a waist goes.
    if (Math.abs(side) < 0.3) return p;
    const most = Math.max(-1.1, Math.min(1.1, side)) / RAD * w, o = rest();
    if (!body.build.b.wheels) { o.hipQ.copy(turn(0, most * 0.2)); o.chestQ.copy(turn(0, most * 0.42)); o.headQ.copy(turn(0, most * 0.35)); }
    return add(p, o);
  },
};
/** The shock of something turned: all at once, and slowly out of it. */
const jar = (s: number) => (s < 0 ? 0 : s < 0.07 ? s / 0.07 : 1 - smooth((s - 0.07) / 0.5));
