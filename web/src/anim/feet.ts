import type * as THREE from 'three';
import { between, footAt, stepTo, type Foot, type Spot } from '../gait';
import { RAD, clamp01, pointAlong, smooth } from './maths';
import { footing } from './clips/stand';
import { bounds } from './clips/walk';
import type { Frame } from './motion';
import { asideOn, EDGE, FOOT, descent, LANDED, LEFT, type Way } from './motions/way';

/** Where the feet of a frame are: set down in the world and left there while the body passes over them (gait.ts), stepping
 *  round when it turns, up the face it climbs, drawn in under a leap, off its place and back in a blow or a stagger, and still under a body that
 *  only leans or is knocked. Null: it floats. Works out the walk's phase and flight on the way. */
export function feetOf(f: Frame): Foot[] | null {
  const feet = placed(f), u = f.unit, { build, bearing } = u.rig!.mover;
  if (!feet) return null;
  // As it stands it shifts its feet now and then, and where it hides it is down on a knee.
  const L = build.leg * u.copy.scale.x, c = Math.cos(f.yaw), s = Math.sin(f.yaw), rest = u.rig!.mover.gait(0).rest, front = rest[0].z >= rest[1].z ? 0 : 1;
  if (f.going) return feet;   // (it goes from where it stood)
  return feet.map((foot, i) => {
    const o = footing(build, i, (i < 2 ? i : 3 - i) === front, bearing);
    return o.x === 0 && o.z === 0 && o.lift === 0 ? foot : { ...foot, x: foot.x + (o.x * c + o.z * s) * L, z: foot.z + (o.z * c - o.x * s) * L, yaw: foot.yaw + o.yaw * RAD, lift: Math.max(foot.lift, o.lift * L), pitch: Math.max(foot.pitch, i < 2 ? o.heel : 0), flat: foot.flat + (1 - foot.flat) * o.flat };
  });
}
function placed(f: Frame): Foot[] | null {
  const u = f.unit, { going, feat, walk, turning, tread } = f;
  const k = u.copy.scale.x, g = u.rig!.mover.gait(going?.w.run ?? 0), beast = u.rig!.mover.build.b.gait === 'fours';
  if (g.floats) { if (going && walk) walk.phase = Math.PI * going.u; return null; }
  const spot = (x: number, y: number, yaw: number, p: THREE.Vector3): Spot => ({ x: x + (p.x * Math.cos(yaw) + p.z * Math.sin(yaw)) * k, z: y + (p.z * Math.cos(yaw) - p.x * Math.sin(yaw)) * k, yaw });
  /** A foot's place at rest when the model stands so far along a way. */
  const clear = (w: Way, d: number) => { const o = pointAlong(w.way, clamp01(d / w.length)), by = asideOn(f, w, d); return { x: o.x + by.x, y: o.y + by.y }; };
  const stand = (w: Way, d: number, h: number, yaw: number, p: THREE.Vector3): Spot => { const o = clear(w, d); return { ...spot(o.x, o.y, yaw, p), h }; };
  const front = g.rest[0].z >= g.rest[1].z ? 0 : 1, pair = (i: number) => (i < 2 ? i : 3 - i);   // (on all fours the paw across from a foot goes with it)
  if (going && walk) {
    const { s, w } = going, yaw0 = w.heading(s.d0), lead = (p: THREE.Vector3, yaw: number) => { const o = spot(0, 0, yaw, p); return o.x * Math.sin(yaw0) + o.z * Math.cos(yaw0); };
    // The foot behind goes first.
    const behind = lead(g.rest[0], going.yaw0) <= lead(g.rest[1], going.yaw0) ? 0 : 1;
    const bound = bounds(u.rig!.mover.build.b, walk.run);   // (the paws first)
    walk.phase = Math.PI * (going.u - (behind === 0 && !bound ? 1 : 0));
    walk.flight = clamp01(s.over * 2);
    const ahead = u.pivot.rotation.x * u.tall * 0.35 + walk.run * u.tall * 0.03;   // leaning into it, the feet come down farther ahead
    const small = beast ? 0.25 + 0.75 * clamp01((s.d1 - s.d0) / s.n / (0.45 * u.tall)) : 1;   // (a beast's short step is a low one)
    return g.rest.map((r, i) => {
      const under = (d: number) => { const o = clear(w, d), yaw = w.heading(d), at = spot(o.x, o.y, yaw, g.under[i]); return { x: at.x + Math.sin(yaw) * ahead, z: at.z + Math.cos(yaw) * ahead, yaw, h: Math.max(w.ground(d), Math.min(w.ground(d + u.tall * 0.1), w.ground(d) + 0.15), Math.min(w.ground(d - u.tall * 0.06), w.ground(d) + 0.15)) }; };
      const o = s === w.stretches[0] ? (w.stood ??= g.rest.map((_, j) => footing(u.rig!.mover.build, j, pair(j) === front, u.rig!.mover.bearing)))[i] : null, first = stand(w, s.d0, s.h0, going.yaw0, r), L = u.rig!.mover.build.leg * k;
      if (o) { const c = Math.cos(going.yaw0), n = Math.sin(going.yaw0); first.x += (o.x * c + o.z * n) * L; first.z += (o.z * c - o.x * n) * L; first.yaw += o.yaw * RAD; first.set = o.flat; }
      const foot = footAt({ n: s.n, far: going.far, over: s.over }, going.u, (bound ? i > 1 : pair(i) === behind) ? 0 : 1, under, first, stand(w, s.d1, s.h1, w.heading(s.d1), r), { lift: g.lift * k * small, heel: g.heel * (1 - 0.7 * walk.back), toe: g.toe * (1 - walk.back), soft: beast ? 1 : undefined });
      return i < 2 ? foot : { ...foot, pitch: 0 };
    });
  }
  if (feat?.s.low === 'up') {
    // A toe on the side to push from, the knee drawn up and that foot set over the edge; the other pushes off and follows it.
    const { s, q, w } = feat, face = pointAlong(w.way, clamp01(s.wall / w.length)), rise = s.h1 - s.h0, toe = u.tall * 0.12;
    return g.rest.map((r, i) => {
      const leads = i === front, from = stand(w, s.d0, s.h0, w.heading(s.d0), r), to = stand(w, s.d1, s.h1, w.heading(s.d1), r), at = spot(face.x, face.y, feat.yaw, g.under[i]), out = g.under[i].z * k + toe;
      const hold: Spot = { x: at.x - Math.sin(feat.yaw) * out, z: at.z - Math.cos(feat.yaw) * out, yaw: feat.yaw, h: s.h0 + rise * (leads ? 0.42 : 0.6) }, [a, b, c, d] = leads ? [0.12, 0.27, 0.38, 0.6] : [0.3, 0.46, 0.56, 0.86];
      const p = clamp01((q - a) / (b - a)), o = clamp01((q - c) / (d - c)), up = smooth(p), rises = smooth(o / 0.6), over = smooth((o - 0.3) / 0.7);
      return { x: from.x + (hold.x - from.x) * up + (to.x - hold.x) * over, z: from.z + (hold.z - from.z) * up + (to.z - hold.z) * over, yaw: from.yaw + between(from.yaw, to.yaw) * over, h: from.h! + (hold.h! - from.h!) * smooth(p * 1.3) + (to.h! - hold.h!) * rises, lift: u.tall * (0.03 * Math.sin(Math.PI * p) + 0.07 * Math.sin(Math.PI * o)), pitch: 30 * up * (1 - smooth(o / 0.75)), flat: 0 };
    });
  }
  if (feat?.s.low === 'down') {
    // The foot in front goes out over the edge and is the first down; the other stays on the lip till its knee is deep.
    const { s, q, w } = feat;
    return g.rest.map((r, i) => {
      const leads = i === front, from = stand(w, s.d0, s.h0, w.heading(s.d0), r), to = stand(w, s.d1, s.h1, w.heading(s.d1), r), [a, b] = leads ? [0.08, LANDED - 0.04] : [0.3, LANDED + 0.12], o = clamp01((q - a) / (b - a)), out = smooth(o / 0.62), falls = Math.pow(smooth((o - 0.22) / 0.78), 1.15);
      return { x: from.x + (to.x - from.x) * out, z: from.z + (to.z - from.z) * out, yaw: from.yaw + between(from.yaw, to.yaw) * out, h: from.h! + (to.h! - from.h!) * falls, lift: u.tall * 0.09 * Math.sin(Math.PI * clamp01(o / 0.7)), pitch: (leads ? 16 : 34) * Math.sin(Math.PI * clamp01(o * 1.15)) + (leads ? 0 : 26 * smooth((q - 0.14) / 0.16) * (1 - smooth(o * 2))), flat: 0 };
    });
  }
  if (feat && feat.s.kind === 'climb') {
    // Toes to the face, one above the other; the way down is the way up backwards.
    const { s, w } = feat, down = s.h1 < s.h0, q = down ? 1 - descent(feat.q) : feat.q, [foot, top] = down ? [{ d: s.d1, h: s.h1 }, { d: s.d0, h: s.h0 }] : [{ d: s.d0, h: s.h0 }, { d: s.d1, h: s.h1 }], face = pointAlong(w.way, clamp01(s.wall / w.length));
    const step = { n: s.n, far: (x: number) => x, over: s.over }, toe = u.tall * 0.13, rise = top.h - foot.h;
    if (down && feat.q < EDGE) return g.rest.map((r, i) => ({ ...stepTo(stand(w, top.d, top.h, w.heading(s.d0), r), stand(w, top.d, top.h, feat.yaw, r), feat.q / EDGE, pair(i) === front ? 0 : 0.42, pair(i) === front ? 0.58 : 1, g.lift * k * 0.45), h: top.h }));
    if (down && feat.q > FOOT) return g.rest.map((r, i) => ({ ...stepTo(stand(w, foot.d, foot.h, feat.yaw, r), stand(w, foot.d, foot.h, w.heading(s.d1), r), (feat.q - FOOT) / (1 - FOOT), pair(i) === front ? 0 : 0.42, pair(i) === front ? 0.58 : 1, g.lift * k * 0.45), h: foot.h }));
    return g.rest.map((r, i) => {
      const wall = (n: number): Spot => {
        // A paw goes for the edge as soon as that is in reach.
        if (i > 1 && rise * n / s.n + u.tall * 0.62 > rise) { const o = spot(face.x, face.y, feat.yaw, g.under[i]), on = u.tall * 0.36 - g.under[i].z * k; return { x: o.x + Math.sin(feat.yaw) * on, z: o.z + Math.cos(feat.yaw) * on, yaw: feat.yaw, h: top.h }; }
        const at = spot(face.x, face.y, feat.yaw, g.under[i]), out = g.under[i].z * k + toe; return { x: at.x - Math.sin(feat.yaw) * out, z: at.z - Math.cos(feat.yaw) * out, yaw: feat.yaw, h: foot.h + Math.min(rise * 0.97 - (i < 2 ? u.tall * 0.1 : 0), rise * n / s.n + u.tall * (i < 2 ? 0.02 : 0.6)) }; };
      const made = footAt(step, Math.min(s.n, q * 1.04 * s.n), pair(i) === front ? 0 : 1, wall, stand(w, foot.d, foot.h, feat.yaw, r), stand(w, top.d, top.h, feat.yaw, r), { lift: u.tall * 0.03, heel: 20, toe: 0, soft: beast ? 2 : undefined });
      return i < 2 ? made : { ...made, pitch: 0 };
    });
  }
  if (feat) {
    // Both feet leave together, one a little before the other, are drawn up, and reach for the ground.
    const { s, q, w } = feat;
    return g.rest.map((r, i) => {
      const late = pair(i) === front ? 0.02 : 0, off = LEFT - 0.02 + late, on = LANDED - 0.03 + late, from = stand(w, s.d0, s.h0, w.heading(s.d0), r), to = stand(w, s.d1, s.h1, w.heading(s.d1), r);
      if (q < off) return { ...from, lift: 0, pitch: 38 * smooth((q - off + 0.07) / 0.07), flat: 0 };
      if (q >= on) return { ...to, lift: 0, pitch: 0, flat: 0 };
      const p = (q - off) / (on - off), here = spot(f.x + f.aside.x, f.y + f.aside.y, f.yaw, r), w0 = 1 - smooth(p / 0.25), w1 = smooth((p - 0.7) / 0.3), tuck = Math.sin(Math.PI * p) * (pair(i) === front ? 0.2 : 0.3) * u.tall * 0.55, trail = pair(i) === front ? 0.06 : -0.1;
      const x = here.x + Math.sin(f.yaw) * trail * u.tall * Math.sin(Math.PI * p), z = here.z + Math.cos(f.yaw) * trail * u.tall * Math.sin(Math.PI * p);
      const h = (f.up + tuck) * (1 - w0 - w1) + (from.h ?? 0) * w0 + (to.h ?? 0) * w1;
      return { x: x * (1 - w0 - w1) + from.x * w0 + to.x * w1, z: z * (1 - w0 - w1) + from.z * w0 + to.z * w1, yaw: f.yaw, h, lift: 0, pitch: 38 * w0 + 26 * Math.sin(Math.PI * p) * (i < 2 ? 1 : 0), flat: 0 };
    });
  }
  return g.rest.map((r, i) => {
    const x = f.x + f.aside.x, y = f.y + f.aside.y, own = { ...spot(x, y, f.yaw, r), h: f.up }, leads = pair(i) === front;
    if (turning && Math.abs(between(turning.from, turning.to)) > 0.12) {
      // A long way round is taken in two goes, each foot in turn.
      const far = between(turning.from, turning.to), goes = Math.abs(far) > 1.9 ? 2 : 1, q = Math.min(goes - 1e-6, turning.p * goes), i0 = Math.floor(q);
      const a = spot(x, y, turning.from + far * i0 / goes, r), b = spot(x, y, turning.from + far * (i0 + 1) / goes, r);
      return { ...stepTo(a, b, q - i0, leads ? 0 : 0.42, leads ? 0.58 : 1, g.lift * k * 0.45), h: f.up };
    }
    if (tread.length > 0) {
      const all = tread.map((step) => step(leads)), sum = (of: (a: typeof all[number]) => number) => all.reduce((n, a) => n + of(a), 0);
      return { ...own, h: own.h + sum((a) => a.h ?? 0), x: own.x + sum((a) => a.x), z: own.z + sum((a) => a.z), lift: Math.max(...all.map((a) => a.lift)) * g.lift * k * 0.45, pitch: i < 2 ? Math.min(40, sum((a) => a.pitch)) : 0, flat: 0 };
    }
    return { ...own, lift: 0, pitch: 0, flat: g.kneels || i > 1 ? 0 : f.stance };
  });
}
