import * as THREE from 'three';
import { burst, flameJet, setAge, type RecipeName } from '../effects';
import { arrow, dart, fade, flash, grenade, GUN, sideGun, shell, spent, stone, streak } from './arms';
import { BOLT } from './clips/shoot';
import { contact } from './contact';
import { clamp01, V } from './maths';
import { BOULDER, CLEAN, palm, pawed, rites, staged } from './rites';
import { sidearm, weaponOf } from './weapons';
import type { Fling } from './profile';
import type { Live, Unit } from './types';

// What flies, flashes, burns and settles: the effects of the engine's beats, from the muzzle or hand the figure really has
// there at that moment. Each belongs to its beat; what outlives it (smoke, a spent case, debris) keeps its own clock.

/** What the effects need to know of the play. */
export interface Scene {
  unit(id: string | null): Unit | undefined;
  units(): Iterable<Unit>;
  /** Whether a model's gun is up and aimed now. */
  aimed(id: string): boolean;
  live(): readonly Live[];
  /** How high a shot from a place must be as it comes to another to go over the edges on its way (-Infinity: it may be any). */
  clears(from: THREE.Vector3, to: THREE.Vector3): number;
  now(): number;
  timeScale(): number;
}

/** When a shot's round flies (engine seconds, Client.Core/Choreography.cs: TracerSeconds). */
const SHOT = { fly: 0.07 };
export const BLASTS = new Set(['Explosion', 'MineBlast', 'MartyrBlast']);
/** The beats that draw something. */
const DRAWN = new Set([...BLASTS, 'MuzzleFlash', 'Tracer', 'Flame', 'HitPuff', 'DirtPuff', 'Strike', 'Impact', 'Lob', 'Scatter', 'Dust', 'Shrapnel', 'Gas', 'Fire', 'Act', 'Brace', 'DigIn', 'Rally', 'Reach', 'Wound', 'Fall', 'Casualty']);
export const drawn = (kind: string): boolean => DRAWN.has(kind);

interface Extra { obj?: THREE.Object3D | null; make?: () => THREE.Object3D | null; t0: number; t1: number; step: (o: THREE.Object3D, p: number, seconds: number) => void; done?: () => void }
/** Where a stray shot struck, the way out of it, and when. */
interface Stray { at: THREE.Vector3; out: THREE.Vector3; t: number }
/** Seconds of the page's clock to one of the engine's, from a beat's own full length. */
const rate = (b: Live, full: number): number => Math.max(0.2, b.seconds / full);

export class Effects {
  readonly group = new THREE.Group();
  /** One light for every muzzle flash (always in the scene, so no shader is rebuilt when a shot is fired). */
  readonly glow = new THREE.PointLight(0xffc060, 0, 7, 1.6);
  private extras: Extra[] = [];
  /** Where shots that missed struck, for the dirt they throw up; and the beats whose thrower or firer has it in hand already. */
  private readonly strays = new Map<string, Stray>();
  private held = new WeakSet<Live>();

  constructor(private readonly stage: THREE.Scene, private readonly scene: Scene) { stage.add(this.group, this.glow); }

  get lingering(): boolean { return this.extras.length > 0; }

  clear(): void {
    for (const child of [...this.group.children]) this.group.remove(child);
    this.extras = []; this.strays.clear();
    this.glow.intensity = 0;
  }

  /** Draws a beat at moment t; returns true on its first frame. */
  play(b: Live, t: number): boolean {
    const first = !b.spawned;
    if (first) { b.spawned = true; if (staged(b)) { this.kit.scale = this.scene.timeScale(); rites(b, this.kit); } b.fx = this.make(b); if (b.fx) this.group.add(b.fx); }
    if (b.fx) this.update(b, b.fx, clamp01((t - b.t0) / Math.max(b.seconds, 1e-6)));
    return first;
  }

  /** A beat that is over. */
  end(b: Live): void {
    if (b.kind === 'Flame' || BLASTS.has(b.kind)) this.glow.intensity = 0;
    if (b.fx) { this.group.remove(b.fx); b.fx = null; }
  }

  /** What outlives its beat goes on. */
  tick(t: number): void {
    this.inHand(t);
    if (this.extras.length === 0) return;
    const keep: typeof this.extras = [];
    for (const e of this.extras) {
      if (t >= e.t1) { if (e.obj) this.group.remove(e.obj); e.done?.(); continue; }
      if (t >= e.t0) {
        if (e.obj === undefined) { e.obj = e.make?.() ?? null; if (e.obj) this.group.add(e.obj); }
        if (e.obj) e.step(e.obj, clamp01((t - e.t0) / Math.max(e.t1 - e.t0, 1e-6)), t - e.t0);
      }
      keep.push(e);
    }
    this.extras = keep;
  }

  /** Something with a clock of its own: made when its time comes (seconds of the page's clock). */
  private later(t0: number, seconds: number, make: () => THREE.Object3D | null, step: Extra['step'], done?: () => void): void {
    this.extras.push({ make, t0, t1: t0 + seconds, step, done });
  }

  /** A burst turned so that its own +z points along `way`. */
  private spray(name: RecipeName, at: THREE.Vector3, way: THREE.Vector3, seconds: number, size = 1): void {
    this.linger(name, at, seconds, size);
    this.extras[this.extras.length - 1].obj!.lookAt(at.clone().add(way));
  }

  /** Where a model's gun ends now and which way it points: the one its figure holds, or the plain one it has drawn. */
  private barrel(b: Live): { at: THREE.Vector3; way: THREE.Vector3; breech: THREE.Vector3 } | null {
    const at = this.muzzle(b), mover = this.scene.unit(b.model)?.rig?.mover;
    if (!at) return null;
    const held = mover && this.scene.aimed(b.model) ? mover.barrel() : null, hand = mover ? sidearm(mover.build.b, b.weapon) : null;
    if (held) return { at, way: held.way, breech: held.breech.clone().addScaledVector(held.way, 0.12) };
    if (hand !== null) { const p = mover!.pointing(hand); return { at, way: p.way, breech: p.at.clone().add(V(0, 0.05, 0)) }; }
    const end = this.aimedAt(b), way = end ? end.sub(at).normalize() : V(0, 0, 1);
    return { at, way, breech: at.clone().addScaledVector(way, -0.4) };
  }

  /** A shot at its muzzle: for each round a flash that stays with the barrel as it jumps, sparks, smoke and a spent case. */
  private report(b: Live): void {
    const w = weaponOf(b.weapon), k = rate(b, 0.08), rig = this.scene.unit(b.model)?.rig;
    if (rig?.mover.build.b.bow) return;
    for (let i = 0; i < w.rounds; i++) {
      const t0 = b.t0 + i * w.gap * k, size = w.flash * (0.5 + 0.12 * ((i * 7 + b.model.length) % 3));
      this.later(t0, 0.05 * k, () => {
        const c = this.barrel(b);
        if (!c) return null;
        this.spray('shotSparks', c.at, c.way, 0.2, w.flash);
        this.spray('shotSmoke', c.at, c.way, 0.8 + 0.25 * w.smoke, 0.6 + 0.5 * w.smoke);
        return flash(i * 1.1 + b.start * 5);
      }, (o, p) => {
        // Brightest at once, gone in a blink; the light goes with it.
        const c = this.barrel(b), on = Math.pow(1 - p, 1.8);
        if (c) { o.position.copy(c.at); o.lookAt(c.at.clone().add(c.way)); this.glow.position.copy(c.at); }
        o.scale.setScalar(size * (0.75 + 0.35 * p)); fade(o, on);
        this.glow.intensity = 9 * w.flash * on;
      }, () => { this.glow.intensity = 0; });
      // The case comes out with the shot, or when the bolt is drawn back.
      if (w.drops && rig) this.eject(b, t0 + (w.bolt && rig.mover.build.b.shot === 'shoulder' ? (BOLT.from + (BOLT.to - BOLT.from) * 0.42) * k : 0.01), w.drops === 'hull', i);
    }
  }

  /** A spent case thrown out to the gun's right: it turns over, falls, bounces once and lies a while. */
  private eject(b: Live, t0: number, hull: boolean, n: number): void {
    let from = V(), out = V(), floor = 0, spin = 0;
    this.later(t0, 1.3 * this.scene.timeScale(), () => {
      const c = this.barrel(b), u = this.scene.unit(b.model);
      if (!c || !u) return null;
      from = c.breech; floor = u.standing + 0.075; spin = 13 + 4 * ((n * 5 + b.model.length) % 3);
      out = V(-c.way.z, 0, c.way.x).normalize().multiplyScalar(1.1 + 0.25 * (n % 3)).addScaledVector(c.way, -0.25 - 0.15 * (n % 2));
      return spent(hull);
    }, (o, _p, s) => {
      const up = 1.5, g = 9, h = from.y - floor, land = (up + Math.sqrt(up * up + 2 * g * h)) / g, hop = 0.17, a = Math.min(s, land), b2 = Math.min(Math.max(0, s - land), hop);
      o.position.set(from.x + out.x * (a + b2 * 0.4), s < land ? from.y + up * s - g * s * s / 2 : floor + g / 2 * b2 * (hop - b2), from.z + out.z * (a + b2 * 0.4));
      const turned = (a + b2 * 0.6) * spin; o.rotation.set(s < land + hop ? turned : Math.round(turned / Math.PI) * Math.PI, turned * 0.4, 0);
    });
  }

  /** What rites.ts may use. */
  private readonly kit = { unit: (id: string | null) => this.scene.unit(id), scale: 1, later: (t0: number, seconds: number, make: () => THREE.Object3D | null, step: Extra['step']) => this.later(t0, seconds, make, step) };

  /** What is in the hand before it flies or fires: a grenade taken from the belt, a small gun drawn. */
  private inHand(t: number): void {
    for (const b of this.scene.live()) {
      if (this.held.has(b) || (b.kind !== 'Lob' && b.kind !== 'MuzzleFlash' && b.act !== 'Reload')) continue;
      const mover = this.scene.unit(b.model)?.rig?.mover, lob = b.kind === 'Lob', fills = b.act === 'Reload', k = rate(b, lob ? 0.45 : fills ? 0.7 : 0.08), hand = mover && !lob ? sidearm(mover.build.b, b.weapon) : null;
      if (mover && b.kind === 'MuzzleFlash' && mover.fling === 'hurl' && mover.build.b.gait === 'fours' && b.weapon !== 'Rite') { this.held.add(b); pawed(b, this.scene.unit(b.model)!, this.kit); continue; }
      if (!mover || (!lob && hand === null)) { this.held.add(b); continue; }
      const lead = Math.min(b.start, (lob ? 0.42 : 0.36) * k), from = fills ? b.t0 + 0.13 * k : b.t0 - lead * (lob ? 0.72 : 0.66);
      if (t < from) continue;
      this.held.add(b);
      this.later(from, (lob ? b.t0 : b.t0 + (fills ? 0.85 : 0.64) * k) - from, () => (lob ? this.scene.unit(b.model)?.holds?.thrown?.() ?? grenade() : sideGun(b.weapon !== 'Pistol')), (o) => {
        const p = lob ? { at: mover.hand(), way: V(0, 1, 0) } : this.scene.unit(b.model)!.rig!.mover.pointing(hand!);
        o.position.copy(p.at); o.lookAt(p.at.clone().add(p.way).add(V(0.001, 0, 0.001)));
      });
    }
  }

  /** What a shot that goes past strikes first on its way: ground, a wall; null: nothing near. */
  private strikes(from: THREE.Vector3, through: THREE.Vector3): Stray | null {
    const solid: THREE.Object3D[] = [], skip = new Set<THREE.Object3D>([this.group]);
    for (const u of this.scene.units()) skip.add(u.group);
    const gather = (o: THREE.Object3D): void => {
      if (!o.visible || skip.has(o)) return;
      const m = o as THREE.Mesh, look = m.material as THREE.Material | undefined;
      if (m.isMesh && !(o as THREE.SkinnedMesh).isSkinnedMesh && look && !Array.isArray(look) && !look.transparent) solid.push(o);
      o.children.forEach(gather);
    };
    gather(this.stage);
    const way = through.clone().sub(from), ray = new THREE.Raycaster(from, way.clone().normalize(), 0.6, way.length() + 7), first = ray.intersectObjects(solid, false)[0];
    if (!first) return null;
    const out = first.face ? first.face.normal.clone().transformDirection(first.object.matrixWorld) : V(0, 1, 0);
    if (out.dot(way) > 0) out.negate();
    return { at: first.point.clone().addScaledVector(out, 0.03), out, t: this.scene.now() };
  }

  /** Dirt or splinters where a stray shot strikes. */
  private thud(s: Stray, size = 1): void {
    if (s.out.y > 0.6) this.linger('spout', s.at, 0.6, size);
    else { this.spray('chips', s.at, s.out.clone().setY(0), 0.6, size); this.spray('glance', s.at, s.out.clone().setY(0), 0.3, size); }
  }

  /** A burst that plays on its own clock and may outlive the beat that made it (times are Fast seconds). */
  private linger(name: RecipeName, at: THREE.Vector3, seconds: number, size = 1, delay = 0): void {
    const t = this.scene.now() + delay * this.scene.timeScale();
    const o = burst(name, at, size);
    this.group.add(o);
    this.extras.push({ obj: o, t0: t, t1: t + seconds * this.scene.timeScale(), step: setAge });
  }

  /** Where a shot leaves the gun now: its muzzle, the plain gun's, the hand of one with neither; else at shoulder height before it. */
  private muzzle(b: Live): THREE.Vector3 | null {
    const u = this.scene.unit(b.model);
    if (!u) return null;
    const mover = u.rig?.mover, hand = mover ? sidearm(mover.build.b, b.weapon) : null;
    if (mover && hand !== null) { const p = mover.pointing(hand); return p.at.addScaledVector(p.way, b.weapon === 'Pistol' ? GUN.short : GUN.long).add(V(0, 0.035, 0)); }
    if (mover && b.weapon === 'Rite') return palm(this.scene.unit(b.model)!, true);
    if (mover && !mover.gun) return mover.source();   // what it casts leaves its hand, not a barrel
    const aimed = mover && this.scene.aimed(b.model) ? mover.muzzle() : null;
    if (aimed) return aimed;
    const o = this.scene.unit(b.other), tx = o ? o.x : b.at?.x, ty = o ? o.y : b.at?.y;
    let dx = Math.sin(u.pivot.rotation.y), dz = Math.cos(u.pivot.rotation.y);
    if (tx !== undefined && ty !== undefined) { const n = Math.hypot(tx - u.x, ty - u.y); if (n > 0.01) { dx = (tx - u.x) / n; dz = (ty - u.y) / n; } }
    return new THREE.Vector3(u.x + dx * 0.5, u.standing + 0.06 + u.tall * 0.55, u.y + dz * 0.5);
  }

  /** A bullet on its way: a short bright streak that grows out of the muzzle and runs into where it ends. */
  private bolt(from: THREE.Vector3, to: THREE.Vector3, p: number, o: THREE.Object3D): void {
    const far = from.distanceTo(to), long = Math.min(2.2, far * 0.6), head = p * (far + long), a = Math.max(0, head - long), b = Math.min(far, head), thin = (o.userData.thin as number | undefined) ?? 1;
    o.visible = b - a > 0.02;
    if (!o.visible) return;
    const way = to.clone().sub(from).normalize();
    o.position.copy(from).addScaledVector(way, (a + b) / 2);
    o.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), way);
    o.scale.set(thin, b - a, thin);
  }

  /** The smoke a shell leaves hanging along its way. */
  private trail(b: Live, from: THREE.Vector3, to: THREE.Vector3): void {
    const n = Math.min(9, Math.ceil(from.distanceTo(to) / 0.8)), way = to.clone().sub(from).normalize();
    for (let i = 0; i < n; i++) this.later(b.t0 + b.seconds * (i + 0.5) / n, 0.02, () => { this.spray('shotSmoke', from.clone().lerp(to, (i + 0.5) / n), way, 0.8, 0.8); return null; }, () => {});
  }

  private contact(b: Live): THREE.Object3D | null { return contact(b, (id) => this.scene.unit(id), this.scene.live()); }

  /** Where an attack lands on its target, or beside it. A blow, and blood of any kind, is contact.ts's; a shot that misses
   *  throws up what it struck. */
  private landed(b: Live): THREE.Object3D | null {
    const u = this.scene.unit(b.model), c = this.chest(b.model);
    if (!u || !c) return null;
    if (this.scene.live().some((x) => x.kind === 'Strike' && x.model === b.model && Math.abs(x.t0 - b.t0) < 1e-3)) return this.contact(b);
    const key = `${b.other}>${b.model}`, stray = this.strays.get(key);
    this.strays.delete(key);
    if (b.weapon === 'Grenade' || b.weapon === 'Launcher') return null;   // its burst says it all
    if (b.weapon === 'Flamethrower') { this.linger('lick', b.hit ? c.setY(u.standing + u.tall * 0.35) : V(u.x, u.standing + 0.08, u.y), 0.65, b.hit ? 1 : 0.7); this.linger('burnSmoke', c, 0.9, 1, 0.1); return null; }
    if (b.hit) return this.contact(b);
    if (stray && b.t0 - stray.t < 1) this.thud(stray, weaponOf(b.weapon).kick > 1.2 ? 1.4 : 1);
    return null;   // (else gone off into nothing)
  }

  /** What a shot is aimed at: its target's chest, or a point on the ground. */
  private aimedAt(b: Live): THREE.Vector3 | null {
    return this.chest(b.other) ?? (b.at ? new THREE.Vector3(b.at.x, (this.scene.unit(b.model)?.standing ?? 0) + 0.12, b.at.y) : null);
  }

  /** Where a shot ends: at what it is aimed at on a hit; on a miss it goes by, a little to one side and low, into what is behind.
   *  n: which of several rounds or pellets (each goes its own way). */
  private shotEnd(b: Live, start: THREE.Vector3, n = 0, spread = 0): { at: THREE.Vector3; stray: Stray | null } | null {
    const z = this.aimedAt(b);
    if (!z) return null;
    // At one down in a trench: the part of it that shows over the edge.
    const u = this.scene.unit(b.other); if (u) z.y = Math.max(z.y, Math.min(u.standing + u.tall * 0.93, this.scene.clears(start, z)));
    const dir = z.clone().sub(start).setY(0).normalize(), side = V(-dir.z, 0, dir.x), wild = (m: number) => Math.sin(n * 12.9 + b.start * 7 + m * 4.1);
    if (b.hit || !b.other) return { at: z.addScaledVector(side, spread * wild(1)).add(V(0, spread * wild(2), 0)), stray: null };
    const sign = (b.model.length + Math.round(b.start * 7) + n) % 2 < 1 ? 1 : -1;
    // Low enough to come down a couple of inches past it, if nothing stands in the way.
    const ground = this.scene.unit(b.other)?.standing ?? 0, far = Math.hypot(z.x - start.x, z.z - start.z), drop = Math.max(0, start.y - ground) * far / (far + 2 + 0.5 * n);
    const by = z.addScaledVector(side, (0.42 + 0.12 * n) * sign);
    if (start.y > ground) by.y = Math.min(by.y - 0.1, start.y - drop);
    const stray = this.strikes(start, by);
    return { at: stray?.at ?? by.add(by.clone().sub(start).setLength(6)), stray };
  }

  /** What a model without a gun sends in place of a bullet (null: it has one, or no skeleton to tell by). */
  private fling(b: Live): Fling | null { const m = this.scene.unit(b.model)?.rig?.mover; return m && sidearm(m.build.b, b.weapon) === null ? (b.weapon === 'Rite' && (!m.fling || m.fling === 'hurl' || m.fling === 'chain') ? 'light' : m.fling) : null; }

  private chest(id: string | null): THREE.Vector3 | null {
    const u = this.scene.unit(id);
    return u ? new THREE.Vector3(u.x, u.standing + 0.8, u.y) : null;
  }

  private make(b: Live): THREE.Object3D | null {
    const spot = b.at ? new THREE.Vector3(b.at.x, 0.3, b.at.y) : this.chest(b.model);
    switch (b.kind) {
      case 'MuzzleFlash': {
        const fling = this.fling(b), flame = this.scene.live().some((o) => o.kind === 'Flame' && o.model === b.model && Math.abs(o.t0 - b.t0) < 1e-3);
        this.glow.color.setHex(fling === 'light' ? 0xffe6b0 : fling === 'fire' || flame ? 0xff8a30 : 0xffc060);
        if (flame) return null;   // (the jet is its own light)
        if (!fling) { this.report(b); return null; }
        // No powder, no case: fire or light gathers at the hand (a hurled stone shows nothing).
        const from = fling === 'hurl' || fling === 'chain' ? null : this.muzzle(b);
        if (from) { this.glow.position.copy(from); const name = fling === 'light' ? 'castLight' : 'castFire';
          // (A word sent from the hand: its light stays in the hand while the arm is still going out.)
          if (b.weapon === 'Rite') { const u = this.scene.unit(b.model)!; this.later(b.t0, 0.35 * this.scene.timeScale(), () => burst(name, palm(u, true)), (o, p) => { o.position.copy(palm(u, true)); setAge(o as ReturnType<typeof burst>, p); }); }
          else this.linger(name, from, 0.35); }
        return null;
      }
      case 'Tracer': {
        const fling = this.fling(b), w = weaponOf(b.weapon), from = this.muzzle(b), to = from ? this.shotEnd(b, from) : null;
        if (!from || !to) return null;
        b.origin = from; b.goal = to.at;
        if (to.stray) this.strays.set(`${b.model}>${b.other}`, to.stray);
        const own = fling === 'hurl' ? this.scene.unit(b.model)?.holds?.hurled?.() : null;
        if (own) return own;
        if (fling === 'hurl') { const s = stone(); if (this.scene.unit(b.model)?.rig?.mover.build.b.gait === 'fours') s.scale.setScalar(BOULDER); return s; }
        if (fling === 'chain') return dart();
        if (fling) {
          if (b.hit) this.linger(fling === 'fire' ? 'castFire' : 'castLight', to.at, 0.4, 1.2, b.seconds / this.scene.timeScale());
          return burst(fling === 'fire' ? 'boltFire' : 'boltLight', from);
        }
        if (this.scene.unit(b.model)?.rig?.mover.build.b.bow) return arrow();
        if (w.flies === 'shell') { this.trail(b, from, to.at); return shell(); }
        // The rest of a burst follows the first round; pellets go together and spread.
        const pellets = w.flies === 'pellets', more = pellets ? 6 : w.rounds - 1, k = rate(b, SHOT.fly), long = from.distanceTo(to.at);
        for (let i = 1; i <= more; i++) {
          let start = from, end: ReturnType<Effects['shotEnd']> = null;
          this.later(b.t0 + (pellets ? 0 : i * w.gap * k), b.seconds, () => { start = this.muzzle(b) ?? from; end = !b.hit && pellets && i > 2 ? { at: to.at.clone().add(V(Math.sin(i * 5) * 0.3, Math.cos(i * 3) * 0.2, Math.sin(i * 7) * 0.3)), stray: null } : this.shotEnd(b, start, i, pellets ? 0.06 * long * 0.5 : 0.12); const m = streak(); if (pellets) m.userData.thin = 0.5; return m; },
            (o, p) => { if (end) this.bolt(start, end.at, p, o); }, () => { if (end?.stray) this.thud(end.stray, 0.8); });
        }
        const m = streak(); if (pellets) m.userData.thin = 0.5; else if (w.kick > 1.2) m.userData.thin = 1.5;
        return m;
      }
      case 'Flame': {
        // It breaks on what it is aimed at from the moment it gets there.
        this.later(b.t0 + b.seconds * 0.45, 0.02, () => { const z = this.aimedAt(b); if (z) this.linger('lick', z.add(V(0, b.other ? -0.2 : 0, 0)), 0.65, 0.8); return null; }, () => {});
        const jet = flameJet(); jet.visible = false; return jet;
      }
      case 'HitPuff': case 'DirtPuff': return this.landed(b);
      case 'Strike': case 'Impact': return this.contact(b);
      case 'Explosion': case 'MineBlast': case 'MartyrBlast': {
        // The flash, fire and sparks belong to the beat; debris and rolling smoke play on after it.
        const at = spot ?? new THREE.Vector3();
        const size = Math.max(0.6, b.size * 0.8) * (b.kind === 'MineBlast' ? 0.85 : 1);
        this.glow.position.copy(at).y += 0.6;
        this.linger('debris', at, b.kind === 'MineBlast' ? 1 : 0.85, size);
        this.linger('rolling', at, 1.1, size);
        return this.spatter('blastFlash', at, size);
      }
      case 'Lob': return this.scene.unit(b.model)?.holds?.thrown?.() ?? grenade();
      case 'Scatter': return b.weapon === 'Grenade' ? this.scene.unit(b.model)?.holds?.thrown?.() ?? grenade() : this.scene.unit(b.model)?.holds?.hurled?.() ?? shell();
      case 'Dust': return b.act && CLEAN.has(b.act) ? null : this.spatter('dust', spot);
      case 'Shrapnel': return this.spatter('shrapnel', this.chest(b.model));
      case 'Gas': return this.spatter('gas', this.chest(b.model));
      case 'Fire': {
        const c = this.chest(b.model);
        if (!c) return null;
        c.y -= 0.45;
        this.linger('burnSmoke', c, 1.1);
        return this.spatter('burning', c);
      }
      default: return null;
    }
  }

  private spatter(name: RecipeName, at: THREE.Vector3 | null, size = 1): THREE.Object3D | null {
    return at ? burst(name, at, size) : null;
  }

  private update(b: Live, o: THREE.Object3D, p: number): void {
    switch (b.kind) {
      case 'Tracer': {
        const a = b.origin, z = b.goal;
        if (!a || !z) break;
        if (o instanceof THREE.Mesh && o.userData.thin === undefined && o.geometry.type !== 'CylinderGeometry') { o.position.copy(a).lerp(z, p); o.position.y += Math.sin(Math.PI * p) * Math.min(0.8, a.distanceTo(z) * 0.08); o.rotation.set(p * 11, p * 4, 0); }   // a stone goes over in a low arc
        else if (o instanceof THREE.Points) { o.position.copy(a).lerp(z, p); o.lookAt(z.clone().add(z).sub(a)); setAge(o, p); }   // fire and light fly straight with their trail behind
        else if (o.userData.arrow) { o.position.copy(a).lerp(z, p); o.lookAt(z.clone().add(z).sub(a)); }   // point first, without a spin
        else if (o instanceof THREE.Group) { o.position.copy(a).lerp(z, p); o.lookAt(z.clone().add(z).sub(a)); o.rotateZ(p * 9); }
        else this.bolt(a, z, p, o);
        break;
      }
      case 'Flame': {
        // Painted tongues rolling out to the target, swept across it as the firer sweeps.
        const a = this.muzzle(b), z = this.aimedAt(b);
        if (!a || !z) break;
        const after = 0.35 * p, sweep = 0.087 * Math.sin((after / 0.35) * Math.PI * 2 - 0.6), way = z.clone().sub(a), long = way.length();
        o.visible = true; o.position.copy(a); o.lookAt(a.clone().add(way.applyAxisAngle(V(0, 1, 0), sweep))); o.scale.set(1, 1, long); setAge(o, p);
        this.glow.position.copy(a).addScaledVector(way.normalize(), Math.min(1.5, long * 0.4)); this.glow.intensity = 7 * Math.sin(Math.PI * clamp01(p * 0.9 + 0.1)) * (0.8 + 0.2 * Math.sin(p * 50));
        break;
      }
      case 'Lob': case 'Scatter': {
        const lob = b.kind === 'Lob', floor = (id: string | null) => this.scene.unit(id)?.standing ?? 0, u = this.scene.unit(b.other);
        const a = lob ? b.origin ??= this.scene.unit(b.model)?.rig?.mover.hand() ?? this.chest(b.model) ?? undefined : b.from ? V(b.from.x, 0.3, b.from.y) : null;
        const z = lob && u ? V(u.x, u.standing + 0.12, u.y) : b.at ? V(b.at.x, floor(b.model) + 0.12, b.at.y) : null;
        if (!a || !z) break;
        // Thrown end over end, higher the farther it goes.
        const way = z.clone().sub(a).setY(0), high = lob ? Math.min(2.2, 0.35 + way.length() * 0.24) : 0.6;
        o.position.copy(a).lerp(z, p); o.position.y += 4 * high * p * (1 - p);
        o.lookAt(o.position.clone().add(way.lengthSq() > 1e-6 ? way : V(0, 0, 1))); o.rotateX(-p * (lob ? 15 : 0));
        break;
      }
      case 'Explosion': case 'MineBlast': case 'MartyrBlast':
        setAge(o, p);
        this.glow.intensity = 14 * Math.max(0, 1 - p * 3);
        break;
      default: if (o instanceof THREE.Group) for (const c of o.children) setAge(c, p); else setAge(o, p); break;
    }
  }
}
