import * as THREE from 'three';
import { Q, V, clamp01, smooth, wayLength } from './maths';
import { aside, overEdges } from './brink';
import { asideOn } from './motions/way';
import { LAYERS, type Frame, type Playing, type Stage } from './motion';
import { feetOf } from './feet';
import type { Ground } from './body';
import { alongside, fallen, letGo, thingsOf, type Drop, type Lies } from './drop';
import { easy, type Mood } from './clips/stand';
import { Body, between, downed, lies, prop, sprawl, rising, stir, type Fallen, type Lying } from './clips/lying';
import { Rig, J, JOINTS, type Bodily } from '../rig';
import { hide } from './motions/actions';
import { drawnFor } from './loadout';
import { lobSide } from './clips/build';
import type { Pose, Side } from './pose';
import type { Lay } from './body';
import type { Live, Unit } from './types';

/** Works a body's fall out from its joints now, and how fast each goes when that is known (null: from standing at rest); null
 *  without a table. down: it stays on its place (Down, not Out of Action). */
export type FallOf = (u: Unit, beat: Live | null, from: number[] | null, down: boolean) => number[] | null;

/** How long a figure caught in the middle of something takes to go limp (its wrists and grip), as a share of the fall. */
const SLACK = 0.12;
/** The solver's pictures a second (Client.Core/Ragdoll.cs). */
const RATE = 60;
/** How far each part of one with a pack on its back is held up by it where it lies on it: head, trunk and arms most, the feet not. */
const PROPPED: [number, number][] = [[J.Neck, 1], [J.HeadTop, 1.1], [J.ShoulderL, 1], [J.ShoulderR, 1], [J.ElbowL, 0.7], [J.ElbowR, 0.7], [J.HandL, 0.3], [J.HandR, 0.3], [J.Hips, 0.4], [J.HipL, 0.4], [J.HipR, 0.4], [J.KneeL, 0.15], [J.KneeR, 0.15]];
/** The frames of a fall, the body laid on its pack (Carriage.pack) as far as it is on its back. */
function propped<T extends number[] | undefined | null>(frames: T, u: Unit): T {
  const pack = u.rig?.mover.build.b.pack;
  if (!pack || !frames) return frames;
  const made = [...frames], at = (i: number, j: number) => V(made[i + j * 3], made[i + j * 3 + 1], made[i + j * 3 + 2]);
  for (let i = 0; i < made.length; i += JOINTS * 3) {
    const by = pack * u.tall * smooth(clamp01(at(i, J.ShoulderL).sub(at(i, J.ShoulderR)).cross(at(i, J.Neck).sub(at(i, J.Hips))).normalize().y));
    for (const [j, share] of PROPPED) made[i + j * 3 + 1] += by * share;
  }
  return made as T;
}

/** Seconds of a fall before the hands open: a dead man's sooner. And how long one who is Down lies before he gathers himself, and takes to. */
const OPENS = { dead: 0.16, down: 0.34 }, STUNNED = 0.2, GATHERS = 1.1;

/** Changing weapons, in seconds: how long before a wind-up it begins, how long the hand takes to the belt or the back, how long to come
 *  up with the other, and how long it is kept out after. */
const DRAW = { early: 0.34, reach: 0.2, up: 0.26, keep: 0.55 };

type Footfall = (x: number, y: number, z: number, yaw: number, tall: number) => void;

/** A body on the ground: its fall, how it came to lie there, and what it let go of. */
interface Lie {
  frames: number[]; x: number; y: number; standing: number; dead: boolean;
  body: Body; fallen: Fallen; pose: Lying; drops: (Drop | null)[]; seconds: number;
  /** When the fall was over (null: long ago), and how much quicker than life it was played. */
  since: number | null; rate: number;
  /** Where what perched on it was as it fell (regrip.ts), and where it alights. */
  perch: { from: Lies; to: Lies } | null;
  /** As it lay when it began to get up. */
  from?: Lying; joints?: number[];
}

// One model's part in the play: the motions it has under way, put together each frame (motion.ts), and what it remembers
// from one redraw of the table to the next (a redraw makes a new Unit). It is always in one of three states: up, going down
// or getting up, or lying. The state layer decides that and outranks the rest; a body goes on lying just as it fell.
export class Performer {
  /** Where each foot last stood. */
  private readonly soles: { x: number; z: number }[] = [];
  constructor(private readonly table: () => Pick<Stage, 'level' | 'brinks' | 'low'> & { onStep?: Footfall }) {}
  unit!: Unit;
  playing: Playing[] = [];
  /** The way it faces, once it is known: it goes on facing where its last motion left it, whatever the board would guess. */
  yaw: number | null = null;
  /** What it shows now ('' after a redraw: nothing yet), so a figure at rest is not posed again. */
  shown = '';
  private lie: Lie | null = null;
  /** What last laid it down, for the way it was thrown. */
  private fell: Live | null = null;
  private at = { x: 0, y: 0 };
  /** How high it stood before the last redraw. */
  private stood = 0;
  private grip: { turns: THREE.Quaternion[]; body: Playing } | null = null;
  /** Its joints a moment ago, while something is about to lay it down (for the speed they go on with). */
  private trail: { t: number; joints: number[] } | null = null;

  /** The unit a redraw made of this model. */
  take(unit: Unit): void {
    // New, moved with nothing to show it (a catch-up), or on a base that lies as the rules say: the board knows best.
    const was = this.unit as Unit | undefined, moved = !was || Math.hypot(unit.x - was.x, unit.y - was.y) > 0.05;
    if (!this.playing.some((m) => m.beat.kind === 'Glide') && (moved || unit.base)) this.yaw = unit.yaw;
    this.stood = was?.standing ?? unit.standing;
    this.unit = unit; this.shown = ''; this.grip = null;
    if (unit.holds && unit.holds.now !== this.hold) this.into(this.hold);
    if (!unit.lying && !this.playing.some((m) => m.motion.layer === 'state')) this.lie = this.fell = null;
  }

  start(motions: Playing[]): void {
    this.playing.push(...motions);
    for (const m of motions) {
      const on = this.playing.find((p) => p.beat.kind === 'Glide' && p.beat.path)?.beat, u = this.unit as Unit | undefined;
      if (m.beat.act === 'Plunge' && u) m.origin = on ? { ...on.path![on.path!.length - 1], standing: on.heights?.[on.heights.length - 1].y ?? u.standing } : { x: u.x, y: u.y, standing: u.standing };
    }
    for (const m of motions) if (m.motion.layer === 'state' && m.beat.kind !== 'Rise') this.fell = m.beat;
  }

  /** Which of its holds it is in (loadout.ts); on its way into another: which, since when and how long its hand takes there; and how it held
   *  itself as it changed, to come up from. */
  private hold = 0;
  private change: { to: number; t0: number; seconds: number } | null = null;
  private was: { body: Bodily; t0: number } | null = null;

  /** Stands it in another of its holds, from one moment to the next. */
  private into(i: number): void {
    const u = this.unit, { copy, rig } = u.holds!.body(i);
    if (copy !== u.copy) { copy.position.copy(u.copy.position); copy.rotation.copy(u.copy.rotation); u.copy.visible = false; copy.visible = true; u.copy = copy; u.rig = rig; }
    u.holds!.now = this.hold = i;
  }

  /** The weapon for what it does now or next comes to its hand, and goes back after; returns whether it is changing. */
  private arm(t: number): Lay | boolean {
    const u = this.unit, h = u.holds;
    if (!h) return false;
    let want = 0, by: Playing | null = null, thrown = false, spent = false;
    for (const m of this.playing) {
      const need = m.motion.layer === 'act' ? drawnFor(h.load, m.beat) : m.motion.layer === 'move' && h.load.ready.leans ? h.load.melee : null;   // (what it leans on it takes up to go)
      if (need === null) continue;
      if (need === h.load.gun && h.load.hurls && t >= m.hit && t < Math.max(m.t1, m.beat.t1) + DRAW.keep) spent = true;
      if (need === 'throw') { if (t >= m.t0 && t < m.hit) thrown = true; continue; }
      if (t >= m.t0 - DRAW.early - DRAW.reach && t < Math.max(m.t1, m.beat.t1) + DRAW.keep && (!by || m.t0 >= by.t0)) { want = need; by = m; }
    }
    // While a hand throws, what it held is put by.
    if (h.load.throws || h.load.hurls) {
      const side = lobSide(u.rig!.mover.build.b), held = h.load.holds[this.hold].held[side];
      u.copy.traverse((o) => { if (held && side === 1 && o.name === 'Weapon') o.visible = !thrown && !(spent && this.hold === h.load.gun);
        else if (held && side === 0 && o.name === 'Weapon2') o.visible = !thrown; });
    }
    if (h.load.holds.length > 1 && want !== (this.change?.to ?? this.hold)) this.change = want === this.hold ? null : { to: want, t0: t, seconds: by && by.hit > t ? Math.min(DRAW.reach, 0.35 * (by.hit - t)) : DRAW.reach };
    const c = this.change;
    if (c && t >= c.t0 + c.seconds) {
      if (this.shown !== '') this.was = { body: u.rig!.body(), t0: t };
      this.into(c.to); this.change = null; this.shown = 'moving';
    } else if (c) return this.reach(c.to, smooth((t - c.t0) / c.seconds));
    if (this.was && t >= this.was.t0 + DRAW.up) this.was = null;
    return !!this.was;
  }
  /** The right hand (each, where both take up claws) to where the other weapon hangs. */
  private reach(to: number, w: number): Lay {
    const { load } = this.unit.holds!, next = load.holds[to].held, now = load.holds[this.hold], back = next.some((m) => m !== null && now.back.includes(m));
    return (under, body): Pose => {
      const { R, leg, b } = body.build, hand = [...under.hand] as Pose['hand'], none = () => ({ p: V(), belt: 0, to: 0, out: 0 }), loose = (under.loose ?? [none(), none()]).map((l) => ({ ...l })) as NonNullable<Pose['loose']>;
      for (const i of [1, 0] as Side[]) {
        if ((i === 0 && !(next[0] && next[0] === next[1])) || (next[i] && next[i] === now.held[i])) continue;
        const h = R(i === 0 ? J.HipL : J.HipR), s = R(i === 0 ? J.ShoulderL : J.ShoulderR), at = back ? V(s.x * 0.9, s.y + 0.1 * leg, s.z - 0.06 * leg) : V(h.x * 1.45, h.y + 0.12 * leg, h.z + 0.05 * leg), by = at.sub(R(i === 0 ? J.HandL : J.HandR)).multiplyScalar(w);
        if (b.two) loose[i] = { ...loose[i], p: by.add(loose[i].p), out: Math.max(loose[i].out, w) };
        else hand[i] = { p: under.hand[i].p.clone().lerp(by.divideScalar(Math.max(w, 1e-6)), w), q: under.hand[i].q };
      }
      return { ...under, hand, ...(b.two && { loose }) };
    };
  }

  /** Everything over at once: it is where the server has it, standing or lying. */
  stop(stage: Stage['unit']): void {
    if (this.playing.length > 0) this.yaw = this.compose(Infinity, { unit: stage, playing: this.playing, ...this.table() }).yaw;
    this.risen([]);
    this.playing = []; this.grip = null; this.trail = null; this.change = this.was = null;
    if (this.hold !== 0 && this.unit && !this.unit.lying) this.into(0);
    this.unit?.copy.traverse((o) => { if (/^Weapon/.test(o.name)) o.visible = true; });
    if (this.unit?.fallen) this.unit.shade?.(1);
    if (this.lie) this.lie.since = null;
  }

  /** Once it has got up, how it lay is forgotten: the next fall is from where it stands then. */
  private risen(left: Playing[]): void {
    if (!this.playing.some((m) => m.beat.kind === 'Rise' && !left.includes(m))) return;
    this.lie = null;
    if (this.playing.filter((m) => m.motion.layer === 'state').pop()!.beat.kind === 'Rise') this.fell = null;
  }

  /** Motions whose time is up leave; a turn made stays made. */
  settle(t: number): void {
    // (Getting up ends the fall, however long that takes to come to rest; so does dying end being Down.)
    const last = this.playing.filter((m) => m.motion.layer === 'state' && t >= m.beat.t0).pop();
    const left = this.playing.filter((m) => !last || m.motion.layer !== 'state' || m === last || m.beat.t0 > last.beat.t0).filter((m) => { const on = t < Math.max(m.t1, m.beat.t1) + (this.unit?.holds && m.motion.layer === 'act' && !this.unit.lying ? DRAW.keep : 0); if (!on) this.yaw = m.yaw1 ?? this.yaw; return on; });
    this.risen(left);
    this.playing = left;
  }

  /** Whether its gun is up and aimed at this moment. */
  aimed(t: number): boolean { return this.playing.some((m) => m.motion.lay && (m.beat.kind === 'MuzzleFlash' || m.beat.kind === 'Flame') && t >= m.hit - 0.02 && t < m.t1); }

  /** A move halted on its way and gone on with (a mine) is two in one update: a level one of them is on the other's height, not where the model
   *  stands when all is over. */
  private levels(): void {
    const glides = this.playing.filter((m) => m.beat.kind === 'Glide' && m.beat.path).map((m) => m.beat);
    if (glides.length < 2 || !glides.some((b) => b.heights?.length)) return;
    glides.forEach((b, i) => {
      if (b.heights?.length) return;
      const next = glides.slice(i + 1).find((o) => o.heights?.length), y = next ? next.heights![0].y : glides.slice(0, i).reverse().find((o) => o.heights?.length)!.heights!.at(-1)!.y;
      b.heights = [{ x: 0, y }, { x: wayLength([b.from ?? b.path![0], ...b.path!]), y }];
    });
  }

  /** The model as its motions have it at moment t. */
  private compose(t: number, stage: Stage): Frame {
    this.levels();
    const u = this.unit, glide = this.playing.find((m) => m.beat.kind === 'Glide' && m.beat.from)?.beat, first = glide?.from, laid = this.playing.find((m) => m.motion.layer === 'state');
    const f: Frame = {
      t, unit: u, x: first?.x ?? u.x, y: first?.y ?? u.y, yaw: this.yaw ?? u.yaw, up: glide ? (glide.heights?.[0].y ?? this.stood) - u.standing : 0, stood: this.stood, shift: { x: 0, y: 0 }, pitch: 0, crouch: 1,
      knock: { x: 0, y: 0, pitch: 0, most: 0, steepest: 0, held: 1 }, walk: null, going: null, feat: null, turning: null, tread: [], grip: [null, null], raised: 0, laid: 0, down: 0, still: false, aside: { x: 0, y: 0 }, clear: (x, y, h = u.standing + f.up) => aside(stage.brinks, x, y, u.tall, h, (a, b) => stage.level(a, b)), stance: 0,
      // Before the first fall or rise of an update it is as that finds it, not as the server has it at the end.
      limp: laid ? (laid.beat.kind === 'Rise' || (laid.beat.kind === 'Casualty' && !laid.beat.hit) ? 1 : 0) : u.lying ? 1 : 0, body: null, rising: null,
    };
    for (const layer of LAYERS) for (const m of this.playing) if (m.motion.layer === layer) m.motion.whole?.(f, m, stage);
    if (stage.brinks.length > 0 && !u.rig?.mover.floats) {
      // (Over an edge it goes from where it stood clear of it to where it will.)
      const { feat, going } = f;
      if (going) f.aside = asideOn(f, going.w, going.far(going.u));
      else if (feat) { const p = asideOn(f, feat.w, feat.s.d0), q = asideOn(f, feat.w, feat.s.d1), k = smooth(feat.q); f.aside = { x: p.x + (q.x - p.x) * k, y: p.y + (q.y - p.y) * k }; } else f.aside = f.clear(f.x, f.y);
    }
    // However many blows land at once, it is knocked no further than a little more than the hardest would.
    const k = f.knock, far = Math.hypot(k.x, k.y), held = k.held = far > k.most * 1.2 ? k.most * 1.2 / far : 1;
    f.shift.x += k.x * held; f.shift.y += k.y * held;
    f.pitch += Math.max(k.pitch, -k.steepest * 1.2);
    return f;
  }

  /** Draws the model at moment t. breath: where it is in its breath (0: it holds still). Returns whether it walked. */
  frame(t: number, unit: Stage['unit'], breath: number, fallOf: FallOf): boolean {
    this.others = unit;
    const u = this.unit, f = this.compose(t, { unit, playing: this.playing, ...this.table() });
    // Caught by a fall in the middle of something, it goes down from the pose it is in, as fast as it was going.
    let caught: number[] | null = null;
    if (u.rig && f.body && f.body.frames === undefined && this.shown !== '') {
      const dx = f.x - this.at.x, dy = f.y - this.at.y, now = this.lie?.joints ?? u.rig.jointsNow();
      caught = now.map((v, i) => (i % 3 === 0 ? v + dx : i % 3 === 2 ? v + dy : v));
      if (this.shown === 'moving') this.grip = { turns: u.rig.turns(), body: f.body };
      const was = this.trail, gone = was ? this.at_ - was.t : 0;
      const known = was && gone > 1e-3 && gone < 0.1;
      caught.push(...now.map((v, i) => (known ? (v - was.joints[i]) / gone : 0)));
    }
    this.at = { x: f.x, y: f.y };
    // (One that steps up on a trench's side leaves its base where it is, or that would go into the earth.)
    const own = f.still ? 0 : 1;
    u.group.position.set(f.x + f.shift.x * own, u.standing + f.up, f.y + f.shift.y * own);
    u.pivot.position.x = f.aside.x + f.shift.x * (1 - own); u.pivot.position.z = f.aside.y + f.shift.y * (1 - own);
    // An oval base turns only with a move, so it goes with the figure until the walk is done and then lies as the rules say.
    if (u.base) u.base.rotation.y = this.playing.some((m) => m.beat.kind === 'Glide' && t < m.beat.t1) ? f.yaw : u.yaw;
    u.pivot.rotation.order = 'YXZ';
    u.pivot.rotation.set(f.pitch, f.yaw, 0);
    u.pivot.scale.set(1, f.crouch, 1);
    const falls = this.playing.some((m) => m.motion.layer === 'state');
    const arming = f.limp > 0 || f.rising !== null || !u.rig ? false : this.arm(t);
    if (f.limp > 0) this.change = this.was = null;
    if (u.fallen && falls) u.shade?.(f.body?.beat.kind === 'Casualty' ? f.limp : 0);
    if (!u.rig) { this.tip(f.limp); return false; }
    // A figure with a skeleton goes limp by its ragdoll; it never tips over as one piece.
    u.copy.rotation.x = 0;
    u.copy.position.set(0, u.standY, 0);
    if (f.limp > 0 || f.rising !== null) { this.lay(f, caught, fallOf, breath); return false; }
    const busy = this.playing.some((m) => (m.motion.lay && t > m.t0 && t < m.t1) || (m.motion.layer !== 'state' && t >= m.beat.t0 && t < m.beat.t1));
    if (busy || arming) {
      const body = u.rig.mover;
      this.carry(t, breath, true);
      const lays = LAYERS.flatMap((layer) => this.playing.filter((m) => m.motion.layer === layer && m.motion.lay && t > m.t0 && t < m.t1).map((m) => m.motion.lay!(m, f)));
      if (typeof arming === 'function') lays.push(arming);
      const ground = this.ground(f);
      if (ground) this.tread(ground, f.walk !== null);
      body.pose(t, breath, lays, ground, f.walk ? f.walk.weight * (0.4 + 0.6 * f.walk.run) : 0);
      if (this.was) u.rig.easeBody(this.was.body, 1 - smooth((t - this.was.t0) / DRAW.up));
      this.shown = 'moving';
      if (falls) this.track(t);
      return f.walk !== null;
    }
    if (this.shown !== 'rest' && !(breath !== 0 && this.shown === 'breath')) this.rest(t, breath);
    return false;
  }

  /** Says when a foot comes down on a walk. */
  private tread({ feet }: Ground, walks: boolean): void {
    const u = this.unit;
    feet.forEach((o, i) => {
      if (o.lift > u.tall * 0.012) return;
      // (By how far it has come, not by its being seen in the air: a slow page draws few frames of a step.)
      const was = this.soles[i];
      if (was && Math.hypot(o.x - was.x, o.z - was.z) < u.tall * 0.12) return;
      if (walks && was) this.table().onStep?.(o.x, u.standing + (o.h ?? 0), o.z, o.yaw, u.tall);
      this.soles[i] = { x: o.x, z: o.z };
    });
  }

  /** Its feet on the table, for its body to stand on (null: it floats). */
  private ground(f: Frame): Ground | null {
    const u = this.unit, feet = feetOf(f);
    return feet && { feet, level: u.standing + u.pivot.position.y, into: u.rig!.into(), turn: u.pivot.quaternion.clone().invert(), scale: u.copy.scale.x, grip: f.grip, over: this.edges(), laid: f.laid, down: f.down };
  }

  /** What it holds is kept out of the sides of a trench it is by (brink.ts). */
  private edges(): Ground['over'] {
    const u = this.unit, { brinks, level, low } = this.table();
    return brinks.length === 0 ? null : overEdges(low ? [...brinks, ...low.brinks] : brinks, u.group.position.x + u.pivot.position.x, u.group.position.z + u.pivot.position.z, u.tall, low ? (x, y) => level(x, y) || low.level(x, y) : level);
  }

  private others: Stage['unit'] = () => undefined;
  private at_ = 0;
  private now: number[] | null = null;

  /** What it stands with from one redraw to the next, and since when it is busy (null: at rest). */
  private bearing = easy();
  private broken: number | null = null;
  /** Whether it was going down to hide a moment ago. */
  private hiding = false;
  private seen = 0;
  /** Its spirits change (null: as ever). */
  feel(mood: Mood | null): void { if (mood && mood !== this.bearing.mood) { this.bearing.mood = mood; this.bearing.deep = 0; } this.wants = mood ? 1 : 0; }
  private wants = 0;
  /** Its bearing at moment t: wounds and spirits show little by little. */
  private carry(t: number, breath: number, busy: boolean): void {
    const b = this.bearing, u = this.unit, first = this.seen === 0, gone = first ? 0 : Math.max(0, t - this.seen), to = (a: number, z: number, s: number) => (a < z ? Math.min(z, a + gone / s) : Math.max(z, a - gone / s));
    this.seen = t;
    if (busy && this.broken === null) { this.broken = t; b.until = breath; }
    else if (!busy && this.broken !== null) { this.broken = null; b.since = breath; b.until = Infinity; }
    b.quiet = this.broken === null ? to(b.quiet, 0, 0.6) : smooth((t - this.broken) / 0.25);
    // (A wound is felt once what gave it is over.)
    const hurt = [0, 0.5, 0.75, 1][Math.min(3, u.hurt ?? 0)];
    if (!busy || hurt < b.hurt) b.hurt = first ? hurt : to(b.hurt, hurt, 1.4);
    b.deep = to(b.deep, this.wants, 0.9);
    // Hidden, it is down: brought there by the ACTION itself, or found so; and up again as soon as it is not.
    const hides = u.hidden && this.playing.some((m) => m.motion === hide && t < m.t1);
    b.crouch = hides ? 0 : first || this.hiding || breath === 0 ? (u.hidden ? 1 : 0) : to(b.crouch, u.hidden ? 1 : 0, 0.4);
    this.hiding = !!hides; b.phase = breath;
    if (b.deep === 0 && this.wants === 0) b.mood = null;
    u.rig!.mover.bearing = b;
  }
  /** Remembers the last two pictures' joints. */
  private track(t: number): void {
    if (t <= this.at_ && this.now) return;
    this.trail = this.now && { t: this.at_, joints: this.now };
    this.now = this.unit.rig!.jointsNow(); this.at_ = t;
  }

  /** At rest: standing (breathing, when it does), or lying. */
  rest(t: number, breath: number): void {
    const rig = this.unit.rig;
    if (this.lie && this.unit.lying) { this.lies(t, breath !== 0, 0); return; }
    if (rig) this.carry(t, breath, false);
    if (rig && (breath !== 0 || this.bearing.crouch > 0 || this.edges())) rig.mover.pose(t, breath, [], this.ground(this.compose(t, { unit: this.others, playing: this.playing, ...this.table() }))); else rig?.reset();
    this.shown = breath !== 0 ? 'breath' : 'rest';
  }

  /** Whether it may breathe: a figure at rest, on its feet or Down. */
  get resting(): boolean {
    if (!this.unit.rig) return false;
    if (this.unit.lying) return !!this.lie && !this.lie.dead && (this.shown === 'lies' || this.shown === 'stirs');
    return this.shown === '' || this.shown === 'rest' || this.shown === 'breath';
  }

  /** What it makes of a fall: how it lies, and what falls from its hands. */
  private laid(solved: number[], f: Frame, dead: boolean, since: number | null, rate: number, was: Lie | null, raised = false): Lie {
    const u = this.unit, rig = u.rig!, own = () => new Body(rig.standingWorld(), f.yaw, u.standing + 0.06, u.tall, rig.mover.build.b), body = own(), frames = raised ? solved : rig.mover.build.b.ape ? sprawl(solved, own()) : prop(solved, u.tall, rig.mover.build.b);
    const count = frames.length / (JOINTS * 3), end = Rig.at(frames, 1), how = lies(body, end), pose = dead ? how.end : downed(body, how), scale = u.copy.scale.x, trunk: [THREE.Vector3, THREE.Vector3] = [V(end[0], 0, end[2]), V(end[3], 0, end[5])];
    const drops = was?.drops ?? thingsOf(u.copy, (j) => rig.jointRest(j), body.b).map((thing) => {
      if (!thing) return null;
      const opens = Math.min(count - 1, Math.round((dead ? OPENS.dead : OPENS.down) * RATE * (0.85 + 0.3 * thing.side))), j = (thing.side === 0 ? J.HandL : J.HandR) * 3, at = (i: number) => frames.slice(i * JOINTS * 3 + j, i * JOINTS * 3 + j + 3);
      rig.poseJoints(frames.slice(opens * JOINTS * 3, (opens + 1) * JOINTS * 3));
      const [x, y, z] = at(opens), before = at(Math.max(0, opens - 1));
      const drop = letGo(thing, scale, { p: V(x, y, z), q: rig.hands[thing.side].clone() }, V(x - before[0], y - before[1], z - before[2]).multiplyScalar(RATE), opens / RATE, end[j + 1] - body.limb, u.tall, trunk, body.thick * 1.3, dead ? null : pose.hand[thing.side], dead ? (rig.mover.build.b.beside ?? 0) * u.tall : 0, body.b.lays ? V(end[J.ShoulderL * 3] - end[J.ShoulderR * 3], 0, end[J.ShoulderL * 3 + 2] - end[J.ShoulderR * 3 + 2]).multiplyScalar(thing.side === 0 ? 1 : -1) : null);
      return dead && u.holds?.load.ready.burdened ? alongside(drop, trunk, body.thick * 1.3) : drop;
    });
    // What perched on it hops down beside it, clear of the body and of what it dropped.
    let perch: Lie['perch'] = null; const bird = this.bird();
    if (bird) {
      rig.poseJoints(frames.slice(0, JOINTS * 3)); bird.updateWorldMatrix(true, false);
      const from = { p: V().setFromMatrixPosition(bird.matrixWorld), q: bird.getWorldQuaternion(Q()) }, [a, b] = trunk, mid = a.clone().lerp(b, 0.75), side = V(b.z - a.z, 0, a.x - b.x).normalize(), far = body.thick * 1.3 + 0.32 * u.tall;
      const free = (s: number) => { const p = mid.clone().addScaledVector(side, s * far); return Math.min(9, ...drops.map((d) => (d ? Math.hypot(d.mid1.x - p.x, d.mid1.z - p.z) - d.thing.reach * d.scale * 0.5 : 9)), 0.6 + 0.1 * side.clone().multiplyScalar(s).dot(from.p.clone().sub(mid).setY(0))); };
      if (free(-1) > free(1)) side.negate();
      const p = mid.addScaledVector(side, far).setY(how.level + 0.02 * u.tall);
      perch = { from, to: { p, q: Q().setFromAxisAngle(V(0, 1, 0), Math.atan2(side.x, side.z)).multiply(Q().setFromAxisAngle(V(1, 0, 0), 0.34)) } };   // (bent forward: its tail is clear of the ground)
    }
    return { frames, x: f.x, y: f.y, standing: u.standing, dead, body, fallen: how, pose, drops, perch, seconds: was?.drops ? Infinity : (count - 1) / RATE, since, rate };
  }

  // Falling, lying or getting up.
  private lay(f: Frame, caught: number[] | null, fallOf: FallOf, breath: number): void {
    this.bearing.crouch = 0;
    const u = this.unit, m = f.body, rig = u.rig!;
    if (m && m.frames === undefined) {
      const dead = m.beat.kind === 'Casualty', was = this.lie && !m.beat.hit ? this.lie : null;
      u.group.updateWorldMatrix(true, true);
      caught?.push(...rig.standingWorld());
      m.frames = propped(fallOf(u, m.impact ? { ...m.beat, impact: m.impact } : m.beat, caught, !dead), u);
      this.lie = m.frames && this.laid(m.frames, f, dead, Infinity, m.rate ?? 1, was);
      this.trail = this.now = null;
    }
    if (!this.lie) {
      // Drawn lying from the start: as its last fall left it, or as one fresh from the board lies.
      const next = this.playing.some((p) => p.motion.layer === 'state' && p.beat.t0 > f.t), beat = next ? null : this.fell, dead = beat ? beat.kind === 'Casualty' : !next && u.fallen;
      u.group.updateWorldMatrix(true, true);
      const frames = propped(fallOf(u, beat, null, !dead), u);
      this.lie = frames && this.laid(frames, f, dead, null, 1, null);
    }
    const l = this.lie;
    if (!l) { rig.reset(); this.tip(f.rising !== null ? 1 - f.rising : f.limp); return; }
    if (f.rising !== null) { this.raise(l, f, f.rising); return; }
    // Moved while it lay (thrown, dragged): it lies the same way there.
    const dx = f.x - l.x, dy = f.y - l.y, up = u.standing + f.up - l.standing;
    if (f.limp >= 1 && Math.abs(dx) + Math.abs(dy) + Math.abs(up) > 0.005) {
      const place = { ...this.unit, standing: u.standing + f.up };
      u.group.updateWorldMatrix(true, true);
      this.lie = { ...this.laid(l.frames.map((v, i) => v + [dx, up, dy][i % 3]), f, l.dead, null, 1, null, true), standing: place.standing };
      this.shown = '';
    }
    if (f.limp < 1) {
      this.shown = 'falls';
      const joints = Rig.at(l.frames, f.limp);
      rig.poseJoints(joints, this.things(l, f.limp * l.seconds));
      l.joints = joints;
      if (this.grip && m === this.grip.body && f.limp < SLACK) rig.ease(this.grip.turns, 1 - smooth(clamp01(f.limp / SLACK)));
      else this.grip = null;
      this.hop(l, f.limp * l.seconds);
      return;
    }
    if (l.since === Infinity) l.since = f.t;
    const jolt = f.knock.most > 0 ? clamp01(Math.hypot(f.knock.x, f.knock.y) / 0.06) : 0;
    if (jolt === 0 && (this.shown === 'lies' || this.shown === 'stirs')) return;
    this.lies(f.t, breath !== 0, jolt);
  }

  /** Lying at moment t: the dead as they fell, one who is Down gathering himself and then stirring. */
  private lies(t: number, alive: boolean, jolt: number): void {
    const l = this.lie!, rig = this.unit.rig!, gone = l.since === null ? Infinity : (t - l.since) * l.rate;
    if (l.dead) {
      l.joints = Rig.at(l.frames, 1);
      rig.poseJoints(l.joints, this.things(l, l.seconds + gone)); this.hop(l, l.seconds + gone);
      this.shown = gone > 1 ? 'lies' : 'falls';
      return;
    }
    const w = smooth(clamp01((gone - STUNNED) / GATHERS)), seed = (this.unit.id.length * 3 + this.unit.id.charCodeAt(this.unit.id.length - 1)) % 17;
    const now = between(l.fallen.end, l.pose, w, smooth(clamp01((gone - STUNNED - 0.15) / GATHERS)), smooth(clamp01((gone - STUNNED) / (GATHERS * 0.8))));
    const lay = alive || jolt > 0 ? stir(l.body, l.fallen, now, alive ? t : 0, seed, jolt) : now;
    l.joints = l.body.joints(w < 1 ? between(now, lay, w, w, w) : lay, l.fallen.level, t);
    rig.poseJoints(l.joints, this.things(l, l.seconds + gone)); this.hop(l, l.seconds + gone);
    this.shown = w < 1 ? 'gathers' : alive ? 'stirs' : 'lies';
  }

  /** The bone of what is perched on it, if anything is. */
  private bird(): THREE.Object3D | null { return this.unit.holds?.load.ready.perches ? this.unit.copy.getObjectByName('perched') ?? null : null; }
  /** So many seconds into the fall it is on its way down; back: how far it is on its way up to its perch again. */
  private hop(l: Lie, seconds: number, back = 0): void {
    const bird = l.perch && this.bird(); if (!bird) return;
    bird.parent!.updateWorldMatrix(true, false); bird.updateMatrixWorld();
    const { from, to } = l.perch!, HOP = 0.85, up = back > 0, k = up ? back : clamp01(seconds / HOP), w = smooth(k), a = up ? to : from, z = up ? { p: V().setFromMatrixPosition(bird.matrixWorld), q: bird.getWorldQuaternion(Q()) } : to;
    const p = a.p.clone().lerp(z.p, w), q = a.q.clone().slerp(z.q, w); p.y += 0.9 * this.unit.tall * k * (1 - k) * (1 - 0.3 * k);
    bird.position.copy(bird.parent!.worldToLocal(p)); bird.quaternion.copy(bird.parent!.getWorldQuaternion(Q()).invert().multiply(q));
  }

  /** Where what it let go of is, so many seconds into its fall. */
  private things(l: Lie, seconds: number): (Lies | null)[] { return l.drops.map((d) => (d && seconds >= d.t0 ? fallen(d, seconds) : null)); }

  // To its feet, taking up what it had dropped.
  private raise(l: Lie, f: Frame, p: number): void {
    const u = this.unit, rig = u.rig!;
    if (!l.from) {
      if (!l.joints) this.lies(f.t, false, 0);
      const from = l.joints!;
      u.group.updateWorldMatrix(true, true);
      l.body = new Body(rig.standingWorld(), f.yaw, u.standing + 0.06, u.tall, l.body.b);
      l.from = l.body.from(from);
    }
    const now = rising(l.body, l.fallen, l.from, p), up = V(0, 1, 0), stand = Q().setFromAxisAngle(up, f.yaw), lie = this.things(l, Infinity);
    const takes = smooth((p - 0.34) / 0.16), reach = smooth((p - 0.1) / 0.2) * (1 - takes);
    lie.forEach((thing, i) => { if (thing) now.hand[i as 0 | 1].lerp(thing.p, reach); });
    const joints = l.joints = l.body.joints(now, Math.min(l.fallen.level, l.body.level), f.t);
    rig.poseJoints(joints, lie.map((thing, i) => {
      if (!thing) return null;
      const j = (i === 0 ? J.HandL : J.HandR) * 3;
      return { p: thing.p.lerp(V(joints[j], joints[j + 1], joints[j + 2]), takes), q: thing.q.slerp(stand, smooth((p - 0.34) / 0.3)) };
    }));
    this.hop(l, Infinity, Math.max(1e-6, clamp01((p - 0.5) / 0.45)));
    this.shown = 'rises';
  }

  // A figure without a skeleton tips over as one piece.
  private tip(limp: number): void {
    const u = this.unit;
    u.copy.rotation.x = -Math.PI / 2 * limp;
    u.copy.position.y = u.standY + (u.lyingY - u.standY) * limp;
    u.copy.position.z = u.lyingZ * limp;
  }
}
