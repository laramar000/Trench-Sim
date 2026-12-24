import { cheer, cringe, despair, dread, duck, flail, glance, landed, resolve } from '../clips/mood';
import { clamp01, lerpAngle, smooth } from '../maths';
import { through, type Frame, type Motion, type Playing } from '../motion';
import type { Lay, Mover } from '../body';
import { mix, type Pose } from '../pose';

// How the day goes for a warband (its nerve, the end of the match), what a model makes of what happens near it, and a drop from
// a height. Of a whole warband no two start together.

const own = (m: Playing, k = 7) => { let h = k; for (const c of m.beat.model) h = (h * 33 + c.charCodeAt(0)) % 9973; return (h % 97) / 97; };
const side = (m: Playing): 1 | -1 => (own(m, 3) < 0.5 ? 1 : -1);
/** How far through it is, after a moment of its own; seconds: how long the gesture lasts; late: the most it hangs back. */
const at = (m: Playing, t: number, late: number): number => { const begin = m.t0 + own(m) * late * (m.t1 - m.t0); return clamp01((t - begin) / Math.max((m.t1 - m.t0) * (1 - late), 1e-6)); };

const gesture = (tail: number, late: number, pose: (s: number, m: Playing, f: Frame) => Lay): Motion => ({
  layer: 'act', times: { full: 0.4, land: 0, lead: 0, tail },
  lay: (m, f) => (under, body) => { const s = at(m, f.t, late); return s <= 0 || s >= 1 ? under : pose(s, m, f)(under, body); },
});

export const shaken = gesture(1.35, 0.22, (s, m) => (u, body) => dread(u, body.build, s, side(m)));
export const steadied = gesture(1.1, 0.2, (s) => (u, body) => resolve(u, body.build, s));
export const victory = gesture(1.8, 0.2, (s, m) => (u, body) => { const c = body.profile.style.restless; return cheer(u, body.build, s, c < 0.9 ? 1 : c > 1.2 ? 4 : own(m, 5) < 0.4 ? 2 : 3, c < 0.9 ? 0.3 : c > 1.2 ? 1.4 : 1, side(m)); });
export const defeat = gesture(1.9, 0.2, (s, m) => (u, body) => despair(u, body.build, s, own(m, 11), side(m)));

/** Breaks and runs: round on its heel, away. (The match is over with it: nobody goes anywhere.) */
export const flee: Motion = {
  ...gesture(1.7, 0.18, (s, m) => (u, body) => cringe(u, body.build, s, side(m))),
  whole(f, m) {
    if (f.t < m.t0) return;
    const s = at(m, f.t, 0.18), p = clamp01((s - 0.05) / 0.36), to = (m.yaw0 ??= f.yaw) + side(m) * Math.PI * (0.8 + 0.3 * own(m, 5));
    m.yaw1 = to;
    f.turning = p > 0 && p < 1 ? { from: m.yaw0, to, p } : null;
    f.yaw = lerpAngle(m.yaw0, m.yaw0 + (to - m.yaw0) / 2, smooth(p * 2)) + (to - m.yaw0) / 2 * smooth(p * 2 - 1);
  },
};

/** Where a thing is from a model as it stands (x to its left, z ahead), an inch long. */
const seen = (f: Frame, at: { x: number; y: number }) => { const dx = at.x - f.x, dy = at.y - f.y, n = Math.hypot(dx, dy) || 1, c = Math.cos(f.yaw), s = Math.sin(f.yaw); return { x: (dx * c - dy * s) / n, z: (dx * s + dy * c) / n }; };

/** Flinches from a blast that did it no harm; size: how near it was (0..1). */
export const ducks: Motion = {
  layer: 'react', times: { full: 0.4, land: 0, lead: 0, tail: 0.75 },
  lay: (m, f) => (under, body) => duck(under, body.build, clamp01((f.t - m.t0) / (m.t1 - m.t0)), m.beat.at ? seen(f, m.beat.at) : { x: 0, z: 1 }, m.beat.size),
};
/** Looks round at one of its own going down. */
export const glances: Motion = {
  layer: 'react', times: { full: 0.4, land: 0, lead: 0, tail: 1 },
  lay: (m, f) => (under, body) => { const w = m.beat.at ? seen(f, m.beat.at) : { x: 0, z: 1 }; return glance(under, body.build, clamp01((f.t - m.t0) / (m.t1 - m.t0)), Math.atan2(w.x, w.z) * 180 / Math.PI); },
};

/** Off a ledge, or short of the far side of a jump: down to where it lands, by its own weight. What that does to it follows. */
const touch = (under: Pose, body: Mover, m: Playing, t: number): Pose => { const s = clamp01((t - m.beat.t1) / Math.max(m.t1 - m.beat.t1, 1e-6)); return mix(flail(under, body.build, 1, t - m.beat.t0), landed(under, body.build, s), smooth(s / 0.13)); };
export const plunge: Motion = {
  layer: 'move', settle: 0.42,
  whole(f, m) {
    const from = m.origin!, p = through(m, f.t), glide = f.t < m.beat.t0 && f.going;
    if (glide || f.feat) return;
    const w = f.t < m.beat.t0 ? 0 : p, h1 = f.unit.standing, h0 = Math.max(from.standing, h1), hop = 0.12 * f.unit.tall;
    f.x = from.x + (f.unit.x - from.x) * Math.sin(w * Math.PI / 2); f.y = from.y + (f.unit.y - from.y) * Math.sin(w * Math.PI / 2);
    f.up = (h0 - h1) * (1 - w * w) + hop * 4 * w * (1 - w) * (w < 0.5 ? 1 : 0.6 + 0.8 * (1 - w));
    if (w > 0 && w < 1 && f.unit.rig) { f.pitch += 0.3 * w; f.tread.push((leads) => ({ x: 0, z: (leads ? 0.13 : -0.13) * f.unit.tall * Math.sin(w * 9) * w, lift: (0.5 + 0.5 * Math.sin(w * 9 + (leads ? 0 : Math.PI))) * smooth(w * 4) * (1 - smooth((w - 0.8) / 0.2)), pitch: 22 * smooth(w * 4) * (1 - smooth((w - 0.8) / 0.2)) })); }
  },
  lay: (m, f) => (under, body) => (f.t < m.beat.t0 ? under : f.t < m.beat.t1 ? flail(under, body.build, through(m, f.t), f.t - m.beat.t0) : touch(under, body, m, f.t)),
};
