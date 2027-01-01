import { clamp01, pointAlong, smooth, wayLength, type Point } from '../maths';
import { through, type Frame, type Playing } from '../motion';
import { between, overlap } from '../../gait';
import { steepOf } from '../brink';
import type { footing } from '../clips/stand';

// How a move is made: its path cut into stretches (going, climbing, leaping), each with its share of the time, its steps and
// its heights. Worked out once as the move begins; travel.ts plays it. Display only: it starts and ends where the server says.

/** How each way of going looks (by StageAct): how hard it runs (0 a walk, 1 flat out) and its steps a second (for a figure of
 *  a man's height). */
const GOING: Record<string, { run: number; beat: number }> = {
  Move: { run: 0.45, beat: 5.4 }, Dash: { run: 0.85, beat: 6.4 }, Charge: { run: 1, beat: 6.4 }, Retreat: { run: 0.7, beat: 6.8 }, Flee: { run: 0.9, beat: 6.6 }, Driven: { run: 0.25, beat: 5 },
};
const MAN = 1.55;

/** How far along a move it is at a share p of its time: it gathers speed, goes evenly, and pulls up. a, d: the shares it takes
 *  over the first and the last. */
export function pace(p: number, a: number, d: number): number {
  const top = 1 / (1 - (a + d) / 2);
  return p < a ? top * p * p / (2 * a) : p <= 1 - d ? top * (p - a / 2) : 1 - top * (1 - p) * (1 - p) / (2 * d);
}

export type Kind = 'go' | 'climb' | 'leap';
/** One stretch: from d0 to d1 inches along and h0 to h1 high, from t0 to t1 of the move's time (0..1); its steps (or pulls) and
 *  how it gathers and loses speed. wall: how far along the face it climbs stands. */
export interface Stretch { kind: Kind; d0: number; d1: number; h0: number; h1: number; t0: number; t1: number; n: number; a: number; d: number; over: number; wall: number; seconds: number;
  /** Up over an edge no higher than itself, on its hands; down off one into a trench, a step and not a spring. */
  low: 'up' | 'down' | null }
export interface Way {
  way: Point[]; length: number; wait: number; run: number; stretches: Stretch[];
  /** The ground's height so far along, over the place the model stands in the end; and the same as a body goes over it. */
  ground: (far: number) => number; body: (far: number) => number;
  heading: (far: number) => number; yaw0: number; first: number; last: number;
  /** Goes backwards, its face to what it leaves (0..1), so far along. */
  back: (far: number) => number;
  /** Where its feet stood as it set off, off their sculpted places. */
  stood?: ReturnType<typeof footing>[];
  /** How far aside of its way the figure goes, at each step of ASIDE inches (asideOn). */
  aside?: { h: number; p: Point }[];
}

const ways = new WeakMap<Playing, Way>();
export function wayOf(f: Frame, m: Playing): Way {
  let made = ways.get(m);
  if (!made) ways.set(m, made = plan(f, m));
  return made;
}

/** How far aside of its way a figure goes to be clear of a trench's sides, so far along (Frame.clear, evened out: from one side to
 *  the next it bears over and does not jump). */
const ASIDE = 0.1, OVER = 4;
export function asideOn(f: Frame, w: Way, d: number): Point {
  const n = Math.max(1, Math.round(w.length / ASIDE)), at = clamp01(d / w.length) * n, on = w.ground(d);
  if (!w.aside) {
    const raw = Array.from({ length: n + 1 }, (_, i) => { const p = pointAlong(w.way, i / n), h = w.ground(i / n * w.length); return { h, p: f.clear(p.x, p.y, f.unit.standing + h) }; });
    w.aside = raw.map(({ h, p }, i) => {
      let x = 0, y = 0, sum = 0; const far = Math.min(OVER, i, n - i);   // (it starts and ends just where it stands)
      for (let j = i - far; j <= i + far; j++) if (Math.abs(raw[j].h - h) < 0.2) { const k = far + 1 - Math.abs(j - i); x += raw[j].p.x * k; y += raw[j].p.y * k; sum += k; }
      return { h, p: sum > 0 ? { x: x / sum, y: y / sum } : p };
    });
  }
  const a = w.aside[Math.floor(at)], b = w.aside[Math.min(n, Math.floor(at) + 1)], k = at - Math.floor(at), ka = Math.abs(a.h - on) < 0.2 ? 1 - k : 0, kb = Math.abs(b.h - on) < 0.2 ? k : 0, sum = ka + kb;
  if (sum < 1e-6) { const p = pointAlong(w.way, clamp01(d / w.length)); return f.clear(p.x, p.y, f.unit.standing + on); }
  return { x: (a.p.x * ka + b.p.x * kb) / sum, y: (a.p.y * ka + b.p.y * kb) / sum };
}

function plan(f: Frame, m: Playing): Way {
  const b = m.beat, u = f.unit, way = [b.from ?? { x: f.x, y: f.y }, ...(b.path ?? [])], length = Math.max(wayLength(way), 1e-3), tall = u.tall;
  const float = u.rig?.mover.floats ?? true, round = Math.min(tall * 0.35, length / 2), g = GOING[b.act ?? ''] ?? (b.charging ? GOING.Charge : GOING.Move);
  // Towards a point a little ahead from one a little behind, so it comes round a corner in a bend.
  const course = (far: number): number => { if (length < 0.2) return f.yaw; const p = pointAlong(way, clamp01((far - round) / length)), q = pointAlong(way, clamp01((far + round) / length)); return Math.hypot(q.x - p.x, q.y - p.y) < 1e-3 ? f.yaw : Math.atan2(q.x - p.x, q.y - p.y); };
  // Out of a fight it goes backwards for its first steps, then turns and runs.
  const leaves = b.act === 'Retreat' && !float && length > 1 && Math.abs(between(f.yaw, course(0) + Math.PI)) < 1.3, b0 = Math.min(2, length * 0.25), b1 = Math.min(1.9, length * (length < 3 ? 0.6 : 0.42)), round1 = b.model.charCodeAt(b.model.length - 1) % 2 ? 1 : -1;
  const back = (far: number): number => (leaves ? 1 - smooth((far - b0) / b1) : 0), heading = (far: number): number => course(far) + round1 * Math.PI * back(far);
  const first = heading(0), off = Math.abs(between(f.yaw, first)), wait = off > 0.9 && !float ? 0.24 * off / Math.PI : 0;   // it turns before it goes

  const at = b.heights?.length ? b.heights : [{ x: 0, y: f.stood }, { x: length, y: u.standing }], base = u.standing;
  const ground = (far: number): number => { for (let i = 1; i < at.length; i++) if (far <= at[i].x) return at[i - 1].y + (at[i].y - at[i - 1].y) * clamp01((far - at[i - 1].x) / Math.max(at[i].x - at[i - 1].x, 1e-6)) - base; return at[at.length - 1].y - base; };
  // One that floats is over a wall before it comes to it, and goes level over a gap it is said to jump.
  const over = !float ? ground : (far: number): number => { let top = b.act === 'Jump' ? ground(0) + (ground(length) - ground(0)) * far / length : -Infinity; for (let i = -2; i <= 2; i++) top = Math.max(top, ground(clamp01((far + i * tall * 0.2) / length) * length)); return top; };
  const body = (far: number): number => { let sum = 0; for (let i = -3; i <= 3; i++) sum += over(clamp01((far + i * tall * 0.09) / length) * length); const g = ground(far), near = Math.min(far, length - far) / Math.min(0.5, length / 2); return g + (sum / 7 - g) * smooth(near); };   // (it starts and ends on the ground it stands on)

  // Where the ground jumps by more than a man steps: up it climbs, down it drops (or climbs down), over a gap it leaps.
  const cuts: Pick<Stretch, 'kind' | 'd0' | 'd1' | 'h0' | 'h1' | 'wall'>[] = [], reach = tall * 0.3, steep = steepOf(tall), inside = (d: number) => Math.min(length, Math.max(0, d));
  const add = (kind: Kind, d0: number, d1: number, wall: number) => { const s = Math.max(cuts[cuts.length - 1]?.d1 ?? 0, inside(d0)), e = Math.max(s, inside(d1)); cuts.push({ kind, d0: s, d1: e, h0: ground(s), h1: ground(e), wall }); };
  const rises = at.slice(1).map((p, i) => ({ d: (at[i].x + p.x) / 2, by: p.y - at[i].y, over: p.x - at[i].x })).filter((s) => Math.abs(s.by) > 0.2 && Math.abs(s.by) > s.over * 1.5);
  if (b.act === 'Jump' && !float) {
    const down = rises.find((s) => s.by < 0), up = down && rises.find((s) => s.d > down.d && s.by > 0);
    if (down && up) add('leap', down.d - reach * 0.6, up.d + reach * 0.6, down.d); else if (down) add('leap', down.d - reach * 0.6, down.d + reach * 1.4, down.d); else add('leap', length * 0.25, length * 0.75, length / 2);
  } else if (!float) for (const s of rises) {
    if (s.by > steep) add('climb', s.d - reach * (s.by < 0.95 * tall ? 1.3 : 1), s.d + reach, s.d);   // (its hands go before it)
    else if (s.by < -steep) { if (b.act === 'Climb' || s.by < -2.9 && b.act !== 'Dive') add('climb', s.d - reach, s.d + reach, s.d); else add('leap', s.d - reach * 0.6, s.d + reach * (b.act === 'Dive' ? 2 : 1.4), s.d); }
  }
  const all: typeof cuts = [];
  let far = 0;
  // (Plate does not fit two quick steps into a hand's breadth before a wall: it is at it already.)
  const least = u.rig?.mover.build.b.stout && !float && u.rig.mover.build.b.gait !== 'fours' ? Math.max(0.12, 0.22 * tall) : 0.12;
  for (const c of cuts) { if (c.d0 - far > least) all.push({ kind: 'go', d0: far, d1: c.d0, h0: ground(far), h1: c.h0, wall: 0 }); else c.d0 = Math.max(0, far); all.push(c); far = c.d1; }
  if (length - far > least || all.length === 0) all.push({ kind: 'go', d0: far, d1: length, h0: ground(far), h1: ground(length), wall: 0 }); else all[all.length - 1].d1 = length;
  // How long each would like, and what there is.
  const wish = all.map((s) => (s.kind === 'climb' ? (s.h1 < s.h0 ? 0.6 : s.h1 - s.h0 < 0.95 * tall ? 0.7 : 0.35) + Math.abs(s.h1 - s.h0) / 2.6 : s.kind === 'leap' ? (intoTrench(s) ? 0.95 : 0.55) + 0.12 * Math.sqrt(Math.max(0, s.h0 - s.h1)) + 0.04 * (s.d1 - s.d0) : 0.12 + (s.d1 - s.d0) / 6.5));
  const low = (s: typeof all[number]): Stretch['low'] => (u.rig?.mover.build.b.gait === 'fours' ? null : s.kind === 'climb' && s.h1 > s.h0 && s.h1 - s.h0 < 0.95 * tall && s.d1 - s.d0 > reach ? 'up' : s.kind === 'leap' && b.act !== 'Dive' && b.act !== 'Jump' && intoTrench(s) ? 'down' : null);
  const sum = wish.reduce((x, y) => x + y, 0), beat = g.beat * Math.sqrt(MAN / tall) / Math.sqrt(u.rig?.mover.build.b.stride ?? 1), hold = u.rig ? u.rig.mover.gait(g.run).hold * u.copy.scale.x : 1;
  let t = wait;
  const stretches = all.map((s, i): Stretch => {
    const share = (1 - wait) * wish[i] / sum, seconds = b.seconds * share, t0 = t, long = s.d1 - s.d0, end = i === all.length - 1;
    t += share;
    const most = float ? 0.36 : 0.26, a = Math.min(most, 0.24 / seconds), d = end && b.charging && b.hit ? 0.08 : all[i + 1]?.kind === 'leap' ? 0.1 : Math.min(most + 0.04, 0.3 / seconds);
    const n = s.kind === 'climb' ? Math.max(3, Math.round(Math.abs(s.h1 - s.h0) / (tall * 0.24))) : Math.max(2, Math.round(seconds * beat));
    return { ...s, t0, t1: end ? 1 : t, n, a, d, seconds, low: low(s), over: s.kind === 'climb' ? -0.06 : overlap(long / (1 - (a + d) / 2) / n, hold) };
  });
  return { way, length, wait, run: g.run, stretches, ground, body, heading, yaw0: f.yaw, first, last: heading(length), back };
}

/** The stretch a move is in, and how far through it is. */
export function stretchAt(f: Frame, m: Playing, w: Way): { s: Stretch; q: number } {
  const p = through(m, f.t), s = w.stretches.find((x) => p < x.t1) ?? w.stretches[w.stretches.length - 1];
  return { s, q: clamp01((p - s.t0) / Math.max(s.t1 - s.t0, 1e-6)) };
}

/** On a way down it turns to the wall until EDGE, climbs, and from FOOT on turns away from it. descent: 0 at the edge, 1 at the foot. */
export const EDGE = 0.2, FOOT = 0.8, descent = (q: number) => clamp01((q - EDGE) / (FOOT - EDGE));

/** Where a climber is at a share q of its climb: how far along, and how high (0..1 of the rise). Up the face, then over the
 *  edge; going down, the same backwards. */
export function climbing(s: Stretch, q: number): { far: number; up: number } {
  // Over a low edge: in close with the hands on it, heaved up on them, over it bent low, and up.
  if (s.low === 'up') return { far: s.d0 + (s.d1 - s.d0) * (0.2 * smooth(q / 0.26) + 0.8 * smooth((q - 0.4) / 0.46)), up: smooth((q - 0.17) / 0.45) };
  const down = s.h1 < s.h0, p = down ? 1 - descent(q) : q, up = clamp01(smooth(clamp01(p / 0.86) * 0.94 + 0.03) * 1.06 - 0.03) * 0.6 + clamp01(p / 0.86) * 0.4, over = smooth((p - 0.66) / 0.34);
  return down ? { far: s.d1 + (s.d0 - s.d1) * over, up: 1 - up } : { far: s.d0 + (s.d1 - s.d0) * over, up };
}

/** A drop no deeper than a trench: it steps off the edge, and takes its time over it; over a gap or down from a wall it springs. */
const intoTrench = (s: Pick<Stretch, 'h0' | 'h1' | 'd0' | 'd1'>): boolean => s.h0 - s.h1 > 0.4 && s.h0 - s.h1 < 1.6 && s.d1 - s.d0 < 2;

/** A leap: gathered until LEFT, in the air until LANDED, then taken up by the knees. */
export const LEFT = 0.22, LANDED = 0.7;
/** fall: how fast it comes down as it lands (inches over the whole of the leap's time). */
export function leaping(s: Stretch, q: number): { far: number; h: number; air: number; fall: number } {
  const air = clamp01((q - LEFT) / (LANDED - LEFT)), long = s.d1 - s.d0, rise = intoTrench(s) ? 0.07 + 0.03 * long : 0.24 + 0.12 * long;
  // Up over the edge and down: a throw between the two heights that clears the higher by `rise`.
  const top = Math.max(s.h0, s.h1) + rise, up = Math.sqrt(top - s.h0), down = Math.sqrt(top - s.h1), peak = up / (up + down), v = (air - peak) * (up + down);
  // (Its way on ends a little after its feet are down: it comes over them.)
  return { far: s.d0 + long * (0.2 * clamp01(q / LEFT) + 0.8 * pace(clamp01((q - LEFT) / (LANDED + 0.1 - LEFT)), 0.05, 0.36)), fall: 2 * down * (up + down) / (LANDED - LEFT), h: q < LEFT ? s.h0 : q > LANDED ? s.h1 : top - v * v, air };
}
