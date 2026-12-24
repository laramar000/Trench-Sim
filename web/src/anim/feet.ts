import type * as THREE from 'three';
import { footAt, mixYaw, slotAt, stepTo, strides, type Foot, type Spot } from '../gait';
import { clamp01, pointAlong } from './maths';
import type { Frame } from './motion';

/** Steps: each covers this share of the figure's height, or more so that there are at most so many a second. */
const STEP = { length: 0.5, most: 7 };

/** Where the feet of a frame are: set down in the world and left there while the body passes over them (gait.ts), stepping
 *  round when it turns, forward and back in a lunge, and still under a body that only leans or is knocked. Null: it floats.
 *  Works out the walk's phase and flight on the way. */
export function feetOf(f: Frame): Foot[] | null {
  const u = f.unit, { going, walk, turning, lunge } = f;
  const k = u.copy.scale.x, g = u.rig!.mover.gait(going?.run ?? 0);
  if (g.floats) return null;
  const spot = (x: number, y: number, yaw: number, p: THREE.Vector3): Spot => ({ x: x + (p.x * Math.cos(yaw) + p.z * Math.sin(yaw)) * k, z: y + (p.z * Math.cos(yaw) - p.x * Math.sin(yaw)) * k, yaw });
  if (going && walk && going.length > 0.05) {
    const { way, length } = going, end = way[way.length - 1], yaw1 = turning?.to ?? f.yaw, first = way[0];
    const s = strides(length, Math.max(STEP.length * u.tall * g.step, going.rate / STEP.most), g.hold * k);
    const head = Math.atan2(end.x - first.x, end.y - first.y);
    const lead = (p: THREE.Vector3, yaw: number) => { const o = spot(0, 0, yaw, p); return o.x * Math.sin(head) + o.z * Math.cos(head); };
    // The foot behind goes first; on all fours the paw across from it goes with it.
    const behind = lead(g.rest[0], going.yaw0) <= lead(g.rest[1], going.yaw0) ? 0 : 1;
    walk.phase = Math.PI * (slotAt(s, going.gone) - (behind === 0 ? 1 : 0));
    walk.flight = clamp01((s.step - s.hold) / s.step);
    const pitch = u.pivot.rotation.x * u.tall * 0.35;   // leaning into a charge, the feet come down farther ahead
    return g.rest.map((r, i) => {
      const turn = ((i < 2 ? i : 3 - i) === behind ? 0 : 1) as 0 | 1;
      const under = (d: number) => { const o = pointAlong(way, d / length), at = spot(o.x, o.y, yaw1, g.under[i]); return { x: at.x + Math.sin(head) * pitch, z: at.z + Math.cos(head) * pitch, yaw: yaw1 }; };
      const foot = footAt(s, going.gone, turn, under, { ...spot(first.x, first.y, going.yaw0, r), lead: lead(r, going.yaw0) }, { ...spot(end.x, end.y, yaw1, r), lead: lead(r, yaw1) }, g.lift * k * (1 + walk.flight * 0.6));
      return i < 2 ? foot : { ...foot, pitch: 0 };
    });
  }
  const ahead = g.rest[0].z >= g.rest[1].z ? 0 : 1;
  return g.rest.map((r, i) => {
    const own = spot(f.x, f.y, f.yaw, r), leads = (i < 2 ? i : 3 - i) === ahead;
    if (turning && Math.abs(mixYaw(0, turning.to - turning.from, 1)) > 0.12) {
      const a = spot(f.x, f.y, turning.from, r), b = spot(f.x, f.y, turning.to, r);
      return stepTo(a, b, turning.p, leads ? 0 : 0.45, leads ? 0.55 : 1, g.lift * k * 0.6);
    }
    if (lunge) {
      // The front foot steps in under the blow and back; the other gathers half as far.
      const share = leads ? 1 : 0.5, out = { x: own.x + lunge.dx * share, z: own.z + lunge.dz * share, yaw: own.yaw };
      return lunge.p < 0.5 ? stepTo(own, out, lunge.p, leads ? 0 : 0.18, leads ? 0.42 : 0.5, g.lift * k * 0.7) : stepTo(out, own, lunge.p, leads ? 0.62 : 0.56, leads ? 1 : 0.88, g.lift * k * 0.6);
    }
    return { ...own, lift: 0, pitch: 0, flat: 0 };
  });
}
