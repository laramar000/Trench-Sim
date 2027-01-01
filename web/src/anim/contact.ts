import * as THREE from 'three';
import { burst, type RecipeName } from '../effects';
import { J } from '../rig';
import { wardOf, type Ward } from './clips/ward';
import type { Live, Unit } from './types';

// What is seen where something strikes home: blood thrown on the way the hit was going, sparks only where iron meets iron. A
// blow that is swayed from strikes nothing, so nothing is shown (and cues.ts lets nothing be heard).

/** How a model meets a blow that fails (null: it lies, or is a piece without a skeleton). */
export function wards(u: Unit | undefined): Ward | null { return !u?.rig || down(u) ? null : wardOf(u.rig.mover.build.b); }
const down = (u: Unit) => u.lying && !!u.rig && u.rig.jointsNow()[J.Neck * 3 + 1] - u.standing < 0.4 * u.tall;

function put(name: RecipeName, at: THREE.Vector3, size: number, way: THREE.Vector3 | null): THREE.Points {
  const o = burst(name, at, size);
  if (way && way.lengthSq() > 1e-6) o.rotation.y = Math.atan2(way.x, way.z);
  return o;
}

/** What to draw for a hit, a miss or a blow (null: nothing). live: the beats under way, to tell a blow's own from a shot's. */
export function contact(b: Live, unit: (id: string | null) => Unit | undefined, live: readonly Live[]): THREE.Object3D | null {
  const u = unit(b.model), o = unit(b.other);
  if (!u) return null;
  const way = o ? new THREE.Vector3(u.x - o.x, 0, u.y - o.y).normalize() : new THREE.Vector3(), lying = down(u), stout = !!u.rig?.mover.build.b.stout;
  const at = new THREE.Vector3(u.group.position.x, u.standing + (lying ? 0.22 : 0.6 * u.tall), u.group.position.z), front = at.clone().addScaledVector(way, lying ? 0 : -0.1 * u.tall);
  const blow = b.kind === 'Strike' || live.some((x) => x.kind === 'Strike' && x.model === b.model && Math.abs(x.t0 - b.t0) < 1e-3);
  const power = Math.max(1, live.find((x) => (x.kind === 'Strike' || x.kind === 'Flinch') && x.model === b.model && Math.abs(x.t0 - b.t0) < 1e-3)?.size ?? 2);
  switch (b.kind) {
    case 'HitPuff': {
      const blood = put('gore', front, 0.8 + 0.12 * power, way);
      if (blow) return blood;
      const sparks = put('clash', front, 0.55 + 0.08 * power, null), both = new THREE.Group();
      both.add(blood, sparks);
      return both;
    }
    case 'DirtPuff': return blow && !lying ? null : put('dirt', lying ? at.setY(u.standing + 0.08) : at, 1, null);
    case 'Strike': {
      if (b.hit) return put('clash', front, stout && !lying ? 0.85 : 0.6, null);
      const met = wards(u);
      return met === null || met === 'sway' ? null : put('clash', at.addScaledVector(way, -(met === 'stand' ? 0.2 : 0.32) * u.tall), 1, null);
    }
    case 'Impact': return put('dust', at.setY(u.standing + 0.12).addScaledVector(way, -0.2), 1, null);
    default: return null;
  }
}
