import * as THREE from 'three';
import { burst, setAge, type RecipeName } from '../effects';
import { psxMaterial } from '../psx';
import { stone } from './arms';
import { freeSide } from './clips/act';
import { MOTIONS } from './motions/index';
import { motionsFor } from './director';
import { BITES } from './motions/actions';
import { peaks, touchAt, NEAR } from './motions/gesture';
import { V } from './maths';
import { J } from '../rig';
import type { Live, Unit } from './types';

// What is seen of a spell, a prayer or an ACTION beside the figure itself: what gathers at a hand, what falls on the one it is
// laid on, and the things the hands work with. Kept low: ash, a dull glow, a few motes. Each comes at a moment of the figure's own
// score (motions/gesture.ts), so it stays with the hand at any speed.

/** What the play lends (fx.ts). Times are the page's clock. */
export interface Kit {
  unit(id: string | null): Unit | undefined;
  scale: number;
  later(t0: number, seconds: number, make: () => THREE.Object3D | null, step: (o: THREE.Object3D, p: number, seconds: number) => void): void;
}

const shapes = new Map<string, THREE.BufferGeometry>(), looks = new Map<number, THREE.Material>();
const part = (name: string, make: () => THREE.BufferGeometry, colour: number): THREE.Mesh => {
  let g = shapes.get(name), m = looks.get(colour);
  if (!g) shapes.set(name, g = make());
  if (!m) looks.set(colour, m = psxMaterial({ colour: new THREE.Color(colour), texture: null, shaded: true }));
  return new THREE.Mesh(g, m);
};
/** A short spade, held near the top of its handle; the blade is at +z. */
function spade(): THREE.Object3D {
  const g = new THREE.Group(), blade = part('blade', () => new THREE.BoxGeometry(0.13, 0.016, 0.17), 0x4c4e4e), neck = part('neck', () => new THREE.CylinderGeometry(0.02, 0.014, 0.05, 5).rotateX(Math.PI / 2), 0x3a3c3c);
  blade.position.z = 0.4; neck.position.z = 0.3;
  g.add(part('handle', () => new THREE.CylinderGeometry(0.015, 0.015, 0.36, 5).rotateX(Math.PI / 2).translate(0, 0, 0.1), 0x5e4a30), blade, neck);
  return g;
}
/** A flat iron mine with its pressure plate up (+y). */
function mine(): THREE.Object3D {
  const g = new THREE.Group(), cap = part('cap', () => new THREE.CylinderGeometry(0.045, 0.05, 0.03, 7), 0x5a5a4c); cap.position.y = 0.035;
  g.add(part('pan', () => new THREE.CylinderGeometry(0.115, 0.125, 0.05, 9), 0x3c4034), cap);
  return g;
}
/** A filled sandbag, squared off by its own weight, its neck tied at one end. */
function bag(): THREE.Object3D {
  const g = new THREE.Group(), neck = part('tie', () => new THREE.ConeGeometry(0.055, 0.1, 6).rotateZ(Math.PI / 2).translate(0.25, 0.01, 0), 0x5e5038);
  g.add(part('bag', () => {
    const s = new THREE.SphereGeometry(1, 10, 7), p = s.attributes.position, sq = (v: number) => Math.sign(v) * Math.pow(Math.abs(v), 0.5);
    for (let i = 0; i < p.count; i++) { const x = sq(p.getX(i)); p.setXYZ(i, x * 0.22, sq(p.getY(i)) * 0.075 - 0.02 * (1 - x * x), sq(p.getZ(i)) * 0.125); }
    s.computeVertexNormals(); return s;
  }, 0x6e6046), neck);
  return g;
}
/** A roll of dressing, stained. */
const dressing = (): THREE.Object3D => { const g = new THREE.Group(), tail = part('strip', () => new THREE.BoxGeometry(0.045, 0.13, 0.008).translate(0, -0.07, 0.03), 0xa09680); g.add(part('roll', () => new THREE.CylinderGeometry(0.038, 0.038, 0.06, 7).rotateZ(Math.PI / 2), 0xb0a68e), tail); return g; };

/** The middle of a body, at a share of its height: over its neck and hips, not over its base. */
const chest = (u: Unit, up = 0.62): THREE.Vector3 => {
  const j = u.rig?.jointsNow(), y = u.standing + (u.lying ? 0.25 : up * u.tall);
  return j ? V((j[J.Hips * 3] + j[J.Neck * 3]) / 2, y, (j[J.Hips * 3 + 2] + j[J.Neck * 3 + 2]) / 2) : V(u.group.position.x, y, u.group.position.z);
};
/** The hand at work now; held: what the figure sends with, when that is a staff or a relic. */
export function palm(u: Unit, held = false): THREE.Vector3 {
  const m = u.rig?.mover; if (!m) return chest(u);
  const side = freeSide(m.build.b);
  // (A beast's maw does what another's hand does.)
  if (m.build.b.gait === 'fours') { const j = u.rig!.jointsNow(); return V(j[J.Neck * 3], j[J.Neck * 3 + 1], j[J.Neck * 3 + 2]).addScaledVector(way(u), 0.34 * u.tall); }
  return side === null || held && m.build.b.asIs ? m.source() : m.hand(side);
}
const way = (u: Unit): THREE.Vector3 => V(Math.sin(u.pivot.rotation.y), 0, Math.cos(u.pivot.rotation.y));

/** The acts whose dust the engine lays under them (the spade throws its own; a mine is set down with care). */
export const CLEAN = new Set(['Fortify', 'SetMine', 'Defuse', 'Ram']);
const STAGED = new Set(['Act', 'Brace', 'DigIn', 'Rally', 'Reach', 'Wound', 'Fall', 'Casualty']);
export const staged = (b: Live): boolean => STAGED.has(b.kind) && !!b.act;

type Look = 'Dark' | 'Pale' | 'Fire';
/** What its spells are made of: fire for those who send fire, a pale light for those who send light, ash and a dull red for the rest. */
const lookOf = (u: Unit): Look => { const f = u.rig?.mover.build.b.fling; return f === 'fire' ? 'Fire' : f === 'light' ? 'Pale' : 'Dark'; };
const GATHER: Record<Look, RecipeName> = { Dark: 'gatherDark', Pale: 'gatherPale', Fire: 'gatherFire' };
const WISP: Record<Look, RecipeName> = { Dark: 'wispDark', Pale: 'boltLight', Fire: 'boltFire' };
const BREAK: Record<Look, RecipeName> = { Dark: 'sendDark', Pale: 'castLight', Fire: 'castFire' };

/** Everything a beat shows, laid on the clock as it begins. */
export function rites(b: Live, kit: Kit): void {
  const u = kit.unit(b.model), o = kit.unit(b.other), k = kit.scale;
  if (!u) return;
  const other = o && o !== u ? o : undefined, burstAt = (t: number, name: RecipeName, at: () => THREE.Vector3, seconds: number, size = 1, follow = false, to?: () => THREE.Vector3) =>
    kit.later(t, seconds * k, () => { const p = burst(name, at(), size); if (to) p.lookAt(p.position.clone().add(to())); return p; }, (p, age) => { if (follow) p.position.copy(at()); setAge(p, age); });
  // Where on the clock a moment of its score comes (gesture.ts: clockOf, the other way round).
  const name = motionsFor(b).find((n) => peaks.has(MOTIONS[n])), motion = name && MOTIONS[name], w = motion?.times, peak = motion ? peaks.get(motion)! : 0;
  const pace = w && b.seconds > 0 ? b.seconds / Math.max(w.full, 1e-6) : k, hit = b.t0 + (w ? b.seconds * w.land : 0);
  const when = (q: number): number => (!w ? b.t0 : q < peak ? hit - w.lead * pace * (1 - q / Math.max(peak, 1e-6)) : hit + w.tail * pace * (q - peak) / (1 - peak));
  const prop = (from: number, to: number, make: () => THREE.Object3D, put: (o: THREE.Object3D, at: THREE.Vector3, p: number) => void) =>
    kit.later(when(from), when(to) - when(from), () => { const c = u.rig?.mover.build.b; if (!c || c.gait === 'fours' || c.guard || freeSide(c) === null) /* (a paw, a mace hand: nothing in it) */ return null; const g = make(); g.scale.setScalar(u.tall / 1.8); return g; }, (g, p) => put(g, palm(u), p));
  const flat = (g: THREE.Object3D, at: THREE.Vector3) => { g.position.copy(at).addScaledVector(way(u), 0.05); g.position.y -= 0.02; g.rotation.set(0.15, u.pivot.rotation.y, 0); };
  switch (b.act) {
    case 'Cast': {
      const look = lookOf(u), out = when(0.52);
      burstAt(when(0.1), GATHER[look], () => palm(u, true), (out - when(0.1)) / k, 1, true);
      if (other) {
        // What it sends: seen on its way, and it breaks on the one it is for.
        let from = V(), to = V(); const fly = Math.min(0.24, 0.1 + 0.012 * Math.hypot(other.x - u.x, other.y - u.y)) * k;
        kit.later(out, fly, () => { from = palm(u, true); to = chest(other); return burst(WISP[look], from); }, (p, age) => { p.position.copy(from).lerp(to, age); p.position.y += Math.sin(Math.PI * age) * 0.12; p.lookAt(to.clone().multiplyScalar(2).sub(from)); setAge(p, age); });
        burstAt(out + fly, BREAK[look], () => chest(other), 0.45);
      } else burstAt(out, BREAK[look], () => palm(u, true), 0.45, 0.9, true);
      break;
    }
    case 'Pray': burstAt(when(0.45), 'motes', () => palm(u), 0.75, 0.8, true); break;
    case 'LayHands': burstAt(when(0.4), 'motes', () => (other && Math.hypot(other.x - u.x, other.y - u.y) < NEAR ? touchAt(other, u) : palm(u)), 0.8, 0.8); break;
    case 'Sanctify': if (other) burstAt(when(0.34), 'motes', () => palm(u), 0.8, 0.7, true); break;
    case 'Broken': burstAt(b.t0, 'gutter', () => palm(u), 0.7, 1); break;
    case 'Hexed': burstAt(b.t0 + 0.04 * k, 'hex', () => chest(u, 0.55), 0.9, u.tall / 1.8, true); break;
    case 'Blessed': burstAt(b.t0, 'benison', () => chest(u, 0.95), 1, u.tall / 1.8, true); break;
    case 'Warded': burstAt(b.t0 + 0.03 * k, 'wardFlash', () => chest(u, 0.6).addScaledVector(way(u), 0.3 * u.tall), 0.4); break;
    case 'Bled': burstAt(b.t0, 'bloodRain', () => V(u.group.position.x, u.standing + 2.4, u.group.position.z), 0.9, 1); break;
    case 'Scorched': burstAt(b.t0, 'scorch', () => V(u.group.position.x, u.standing, u.group.position.z), 0.7); burstAt(b.t0 + 0.2 * k, 'burnSmoke', () => chest(u), 0.9); break;
    case 'Vanish': {
      const from = b.from ?? u, at = b.at ?? u;
      const middle = chest(u, 0.45).sub(u.group.position);   // (now it still stands where it was)
      for (const [q, p] of [[0.02, from], [0.18, at]] as const) burstAt(when(q), 'shroud', () => V(p.x + middle.x, u.standing + 0.45 * u.tall, p.y + middle.z), 0.95, u.tall / 1.8);
      break;
    }
    case 'Driven': for (const s of [0.1, 0.4, 0.7]) burstAt(b.t0 + b.seconds * s, 'scrape', () => V(u.group.position.x, u.standing + 0.05, u.group.position.z), 0.55, 0.8); break;
    case 'Torture': if (other) burstAt(when(0.46), 'gore', () => touchAt(other, u), 0.6, 0.45, false, () => V(u.x - other.x, 0, u.y - other.y)); break;
    case 'Detonate': burstAt(when(0.36), 'fuse', () => palm(u).addScaledVector(way(u), 0.12), 0.7, 1.5, true); break;
    case 'Barricade': {
      // Carried to its place, let go of just above the ground, and it lies there.
      const down = (0.56 - 0.17) / (0.94 - 0.17);
      prop(0.17, 0.94, bag, (g, at, p) => {
        const held = at.clone().lerp(chest(u, 0.5).addScaledVector(way(u), 0.24 * u.tall).setY(at.y), 0.5), laid = V(u.x, u.standing + 0.075 * u.tall / 1.8, u.y).addScaledVector(way(u), 0.44 * u.tall);
        const w = Math.min(1, Math.max(0, (p - down * 0.72) / (down * 0.28)));
        g.position.copy(held).lerp(laid, w * w); g.rotation.y = u.pivot.rotation.y;
      });
    } burstAt(when(0.56), 'scrape', () => V(u.x, u.standing + 0.05, u.y).addScaledVector(way(u), 0.42 * u.tall), 0.6, 1.3); break;
    case 'Work': burstAt(when(0.6), 'scrape', () => V(u.x, u.standing + 0.05, u.y).addScaledVector(way(u), 0.4 * u.tall), 0.55, 0.7); break;
    case 'Ram': burstAt(when(0.38), 'scrape', () => V(u.group.position.x, u.standing + 0.05, u.group.position.z), 0.6, 1); break;
    case 'Fortify':
      prop(0.09, 0.9, spade, (g, at) => {
        const m = u.rig!.mover, e = m.pointing(freeSide(m.build.b)!).way;
        g.position.copy(at); g.lookAt(at.clone().add(e.multiplyScalar(0.6)).add(V(0, -0.75, 0)).addScaledVector(way(u), 0.25));
      });
      for (const q of BITES) {
        burstAt(when(q), 'scrape', () => V(u.x, u.standing + 0.04, u.y).addScaledVector(way(u), 0.42 * u.tall), 0.4, 0.45);
        burstAt(when(q + 0.075), 'clods', () => V(u.x, u.standing + 0.28, u.y).addScaledVector(way(u), 0.36 * u.tall), 0.55, 1, false, () => { const s = freeSide(u.rig?.mover.build.b ?? {} as never) === 0 ? 1 : -1, f = way(u); return V(f.z * s, 0, -f.x * s).addScaledVector(f, 0.4); });
      }
      break;
    case 'SetMine': prop(0.13, 0.4, mine, flat); burstAt(when(0.48), 'scrape', () => V(u.x, u.standing + 0.04, u.y).addScaledVector(way(u), 0.42 * u.tall), 0.5, 0.4); break;
    case 'Defuse': prop(0.62, 0.92, mine, flat); break;
    case 'Treat': prop(0.13, 0.74, dressing, (g, at) => { g.position.copy(at); g.rotation.y = u.pivot.rotation.y; }); break;
    default:
  }
}

/** A beast's stone, in its paw until it goes. */
export function pawed(b: Live, u: Unit, kit: Kit): void {
  const paw = u.rig?.mover; if (!paw) return;
  const from = b.t0 - 0.36 * 0.6 * (b.seconds / 0.08);
  kit.later(from, b.t0 - from, () => { const s = stone(); s.scale.setScalar(BOULDER); return s; }, (s, p) => { s.position.copy(paw.hand()); s.position.y -= 0.04; s.rotation.set(p, 0, p * 2); });
}
export const BOULDER = 2.1;
