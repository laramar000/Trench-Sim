import type { BeatIn } from '../src/anim/animator';

// The staged motions of the animation bench: for each, where the figure (a) and the other one (b) stand and the beats
// Client.Core/Choreography.cs would plan for that event (its own lengths, in Fast seconds). One entry a motion, so the audit,
// the contact sheets and the golden poses all look at the same list. See docs/animation-suite.md.
export interface Staged {
  /** Where a ends (it starts at 0,0 facing +y), where b stands, and whether a lies when it is over. */
  a?: { x?: number; y?: number; up?: number; lying?: boolean; fallen?: boolean; hurt?: number; hidden?: boolean };
  b?: { x?: number; y?: number; lying?: boolean; fallen?: boolean };
  beats: BeatIn[]; length: number;
  /** A second update, `at` seconds in: its beats and how a is after it; cut: a command of the player's brought it. */
  then?: { at: number; a?: Staged['a']; beats: BeatIn[]; length: number; cut?: boolean };
  /** Where a stands before it (0,0 on the floor unless said), and whether b is on its side. */
  from?: { x: number; y: number; up: number }; friend?: boolean;
  /** Whether the table is there before the beats come (for what those near by make of them). */
  seen?: boolean;
  /** The figure to look at (a unless said). */
  who?: 'a' | 'b';
}

const base: BeatIn = { kind: '', start: 0, seconds: 0, model: 'a', other: 'b', hit: true, path: null, charging: null, from: null, at: null, size: 2 };
const at = (y: number, x = 0) => ({ x, y });
const clamp = (v: number, lo: number, hi: number) => Math.min(hi, Math.max(lo, v));
// Choreography.TravelSeconds in Full.
const SETTLE = 0.13, seconds = (inches: number, act = 'Move') => (act === 'Climb' ? clamp(SETTLE + inches / 9, 0.95, 1.4) : act === 'Jump' || act === 'Dive' ? clamp(SETTLE + inches / 13, 0.45, 1.4)
  : clamp(SETTLE + inches / (act === 'Dash' || act === 'Retreat' ? 19 : 13), 0.3, 1.4)), rush = (inches: number) => clamp(SETTLE / 2 + inches / 20, 0.3, 1.1);
const turn = (start: number, to: { x: number; y: number } | null = null): BeatIn => ({ ...base, kind: 'Turn', start, seconds: 0.15, other: to ? null : 'b', at: to });
const shot = (start: number, hit = true, size = 2): BeatIn[] => [
  { ...base, kind: 'MuzzleFlash', start, seconds: 0.08, hit, size }, { ...base, kind: 'Recoil', start, seconds: 0.18, hit, size: 0 },
  { ...base, kind: 'Tracer', start: start + 0.01, seconds: 0.07, hit },
];
// What b does to a: the attack is b's, the reaction a's.
const hurt = (kind: string, start: number, length: number, size: number): BeatIn => ({ ...base, kind, start, seconds: length, size });
const blow = (start: number, hit = true, size = 2): BeatIn[] => [
  { ...base, kind: 'Lunge', start, seconds: 0.25, hit }, { ...base, kind: 'Strike', start: start + 0.12, seconds: 0.15, model: 'b', other: 'a', hit, size },
  { ...base, kind: hit ? 'HitPuff' : 'DirtPuff', start: start + 0.12, seconds: hit ? 0.7 : 0.9, model: 'b', other: 'a', hit },
  ...(hit ? [{ ...base, kind: 'Flinch', start: start + 0.12, seconds: 0.2, model: 'b', other: 'a', size }] : []),
];
const armed = (weapon: string, beats: BeatIn[]): BeatIn[] => beats.map((b) => ({ ...b, weapon }));
/** The same the other way round: b at a. */
const back = (beats: BeatIn[]): BeatIn[] => beats.map((b) => ({ ...b, model: b.model === 'a' ? 'b' : 'a', other: b.other === 'a' ? 'b' : 'a' }));
const push = (dx: number, dy: number, strength: number, lift = 0, hit = 0.65) => ({ dx, dy, strength, lift, hit });

const walk = (path: { x: number; y: number }[], act = 'Move', heights?: { x: number; y: number }[]): Staged => {
  const end = path[path.length - 1];
  let far = 0, p = at(0);
  for (const q of path) { far += Math.hypot(q.x - p.x, q.y - p.y); p = q; }
  return { a: { ...end, up: heights?.[heights.length - 1].y }, b: { x: 0, y: 60 }, beats: [turn(0, path[0]), { ...base, kind: 'Glide', seconds: seconds(far, act), other: null, from: at(0), path, act, heights }], length: seconds(far, act) };
};
const charge = (inches: number, reached = true): Staged => {
  const s = rush(inches);
  return { a: { y: inches }, b: { y: inches + 1.4 }, beats: [turn(0), { ...base, kind: 'Glide', start: 0.15, seconds: s, from: at(0), path: [at(inches)], charging: 'b', act: 'Charge' },
    { ...base, kind: 'Lean', start: 0.15, seconds: s + (reached ? 0.25 : 0) },
    ...(reached ? [{ ...base, kind: 'Lunge', start: 0.15 + s, seconds: 0.25, act: 'Charge' }, { ...base, kind: 'Impact', start: 0.27 + s, seconds: 0.5, model: 'b', other: 'a' }, { ...base, kind: 'Flinch', start: 0.27 + s, seconds: 0.2, model: 'b', other: 'a', size: 0 }] : [])], length: s + 0.85 };
};

const fired = (weapon: string, hit: boolean): Staged => ({ b: { y: 5 }, length: 1.3, beats: [turn(0), ...shot(0.35, hit), { ...base, kind: hit ? 'HitPuff' : 'DirtPuff', start: 0.43, seconds: hit ? 0.7 : 0.9, model: 'b', other: 'a', hit }].map((x) => ({ ...x, weapon })) });

export const SCENES: Record<string, () => Staged> = {
  idle: () => ({ b: { y: 60 }, beats: [], length: 16 }),
  turn90: () => ({ b: { x: 6, y: 0 }, beats: [turn(0.05)], length: 0.3 }),
  turn180: () => ({ b: { x: 0.01, y: -6 }, beats: [turn(0.05)], length: 0.3 }),
  walk2: () => walk([at(2)]),
  walk: () => walk([at(6)]),
  walk12: () => walk([at(12)]),
  dash: () => walk([at(6)], 'Dash'),
  // (Out of a fight: away from the one before it.)
  retreat: () => ({ ...walk([at(-6)], 'Retreat'), b: { y: 1.4 } }),
  retreatshort: () => ({ ...walk([at(-2, 0.5)], 'Retreat'), b: { y: 1.4 } }),
  climb: () => walk([at(1.5), at(2.7)], 'Climb', [at(0), at(0, 2.05), at(2, 2.1), at(2, 2.7)]),
  climbdown: () => walk([at(0.6), at(1.8)], 'Climb', [at(2), at(2, 1.15), at(0, 1.2), at(0, 1.8)]),
  jump: () => walk([at(5)], 'Jump', [at(1), at(1, 1.6), at(-0.5, 1.7), at(-0.5, 3.4), at(1, 3.5), at(1, 5)]),
  jumpdown: () => walk([at(3)], 'Move', [at(2), at(2, 1.5), at(0, 1.6), at(0, 3)]),
  ditch: () => walk([at(6)], 'Move', [at(0), at(0, 1.9), at(-0.5, 2), at(-0.5, 4), at(0, 4.1), at(0, 6)]),
  bank: () => walk([at(6)], 'Move', [at(0), at(0, 1.5), at(1, 4), at(1, 6)]),
  walkturned: () => { const w = walk([at(-5)]); return { ...w, b: { x: 0, y: -60 } }; },
  corner: () => walk([at(3), at(3, 3)]),
  charge: () => charge(6),
  chargeshort: () => charge(6, false),
  strike: () => ({ b: { y: 1.5 }, beats: blow(0.32), length: 0.9 }),
  parried: () => ({ b: { y: 1.5 }, beats: blow(0.32, false), length: 0.9 }),
  shoot: () => ({ b: { y: 5 }, beats: [...shot(0.32), { ...base, kind: 'HitPuff', start: 0.48, seconds: 0.7, model: 'b', other: 'a' }], length: 0.95 }),
  miss: () => ({ b: { y: 5 }, beats: [...shot(0.32, false), { ...base, kind: 'DirtPuff', start: 0.48, seconds: 0.9, model: 'b', other: 'a', hit: false }], length: 0.95 }),
  flame: () => ({ b: { y: 5 }, beats: [{ ...base, kind: 'MuzzleFlash', start: 0.32, seconds: 0.08 }, { ...base, kind: 'Flame', start: 0.32, seconds: 0.35 }], length: 1.1 }),
  throw: () => ({ b: { y: 5 }, beats: [{ ...base, kind: 'Lob', start: 0.34, seconds: 0.45 }, { ...base, kind: 'Explosion', start: 0.84, seconds: 0.9, at: at(5), size: 2 }], length: 1.3 }),
  flinch: () => ({ b: { y: 5 }, beats: [hurt('Flinch', 0.05, 0.2, 2)], length: 0.6 }),
  woundlight: () => ({ b: { y: 5 }, beats: [hurt('Wound', 0.05, 0.4, 1)], length: 0.75 }),
  wound: () => ({ b: { y: 5 }, beats: [hurt('Wound', 0.05, 0.5, 2)], length: 1.0 }),
  woundheavy: () => ({ b: { y: 5 }, beats: [hurt('Wound', 0.05, 0.65, 3)], length: 1.25 }),
  woundblast: () => ({ b: { y: 5 }, beats: [hurt('Wound', 0.05, 0.8, 4)], length: 1.35 }),
  woundback: () => ({ b: { y: -5 }, beats: [hurt('Wound', 0.05, 0.5, 2)], length: 1.0 }),
  fall: () => ({ a: { lying: true }, b: { y: 5 }, beats: [{ ...hurt('Fall', 0.05, 0.45, 0), impact: push(0, -1, 0.5) }], length: 0.55 }),
  casualty: () => ({ a: { lying: true, fallen: true }, b: { y: 5 }, beats: [hurt('HitPuff', 0, 0.7, 0), { ...hurt('Casualty', 0.05, 0.95, 0), impact: push(0, -1, 0.7) }], length: 1.05 }),
  casualtyback: () => ({ a: { lying: true, fallen: true }, b: { y: -5 }, beats: [{ ...hurt('Casualty', 0.05, 0.95, 0), impact: push(0, 1, 0.7) }], length: 1.05 }),
  casualtyblast: () => ({ a: { lying: true, fallen: true }, b: { y: 5 }, beats: [{ ...base, kind: 'Explosion', start: 0, seconds: 0.9, at: at(1, 0.6), size: 2, model: 'b' }, { ...hurt('Casualty', 0.05, 0.95, 0), impact: push(-0.5, -0.86, 2.2, 0.7, 0.22) }], length: 1.05 }),
  downdies: () => ({ a: { lying: true, fallen: true }, b: { y: 1.5 }, beats: [{ ...hurt('Casualty', 0.05, 0.5, 0), hit: false, impact: push(0, -1, 0.5) }], length: 0.6 }),
  rise: () => ({ b: { y: 60 }, beats: [{ ...base, kind: 'Rise', start: 0.05, seconds: 0.75, other: null }], length: 0.85 }),
  burn: () => ({ b: { y: 5 }, beats: [hurt('Fire', 0.05, 1.4, 0), hurt('Wound', 0.05, 0.8, 4)], length: 1.5 }),
  // Whole exchanges, as an update brings them.
  shotkill: () => ({ who: 'b', b: { y: 5 }, beats: [turn(0), ...shot(0.15), { ...base, kind: 'HitPuff', start: 0.31, seconds: 0.7, model: 'b', other: 'a' }, { ...base, kind: 'Flinch', start: 0.31, seconds: 0.2, model: 'b', other: 'a' }, { ...base, kind: 'Wound', start: 0.61, seconds: 0.5, model: 'b', other: 'a' }], length: 1.2 }),
  walkshoot: () => { const w = walk([at(4)]), s = w.length; return { ...w, b: { x: 3, y: 9 }, beats: [...w.beats, turn(s), ...shot(s + 0.15)], length: s + 1 }; },
  walkhurt: () => { const w = walk([at(4)]), s = w.length; return { ...w, b: { x: 3, y: 9 }, beats: [...w.beats, hurt('Wound', s - 0.05, 0.5, 3)], length: s + 0.6 }; },
  // From one state to another, and a table redrawn under a figure: none may pop.
  strikefall: () => ({ a: { lying: true }, b: { y: 1.5 }, beats: [...blow(0.32), { ...hurt('Fall', 0.5, 0.45, 0), impact: push(0, -1, 0.8) }], length: 1 }),
  walkfall: () => { const w = walk([at(4)]), s = w.length; return { ...w, a: { y: 4, lying: true }, beats: [...w.beats, { ...hurt('Fall', s - 0.06, 0.45, 0), impact: push(0.7, -0.7, 0.8) }], length: s + 0.45 }; },
  fallredraw: () => ({ a: { lying: true }, b: { y: 5 }, beats: [{ ...hurt('Fall', 0.05, 0.45, 0), impact: push(1, 0, 0.9) }], length: 1, then: { at: 0.7, a: { lying: true }, beats: [], length: 0, cut: true } }),
  fallrise: () => ({ a: { lying: true }, b: { y: 5 }, beats: [{ ...hurt('Fall', 0.05, 0.45, 0), impact: push(1, 0, 0.9) }], length: 1.6, then: { at: 0.7, beats: [{ ...base, kind: 'Rise', start: 0.05, seconds: 0.75, other: null }], length: 0.8 } }),
  falldies: () => ({ a: { lying: true }, b: { y: 1.5 }, beats: [{ ...hurt('Fall', 0.05, 0.45, 0), impact: push(1, 0, 0.9) }], length: 1.4, then: { at: 0.7, a: { lying: true, fallen: true }, beats: [{ ...hurt('Casualty', 0.05, 0.5, 0), hit: false, impact: push(0, -1, 0.5) }], length: 0.55 } }),
  walkcut: () => ({ ...walk([at(6)]), then: { at: 0.3, a: { y: 6 }, beats: [], length: 0, cut: true } }),
  // The ranged group: every class of weapon as the page plays it (a turn, a moment to steady, the shot), aiming and loading.
  ...Object.fromEntries(['Pistol', 'Rifle', 'Automatic', 'Shotgun', 'Heavy', 'Launcher'].flatMap((weapon) => [true, false].map((hit) => [`${hit ? 'fire' : 'miss'}${weapon.toLowerCase()}`, () => fired(weapon, hit)]))),
  jet: () => ({ b: { y: 5 }, beats: [turn(0), { ...base, kind: 'MuzzleFlash', start: 0.35, seconds: 0.08, weapon: 'Flamethrower' }, { ...base, kind: 'Flame', start: 0.35, seconds: 0.35, weapon: 'Flamethrower' }, { ...base, kind: 'HitPuff', start: 0.7, seconds: 0.7, model: 'b', other: 'a', weapon: 'Flamethrower' }], length: 1.5 }),
  aim: () => ({ b: { y: 60 }, beats: [{ ...base, kind: 'Brace', start: 0.05, seconds: 0.5, other: null, act: 'Aim' }], length: 1.3 }),
  reload: () => ({ b: { y: 60 }, beats: [{ ...base, kind: 'Brace', start: 0.05, seconds: 0.7, other: null, act: 'Reload', weapon: 'Rifle' }], length: 1.15 }),
  lob: () => ({ b: { y: 5 }, beats: [turn(0), { ...base, kind: 'Lob', start: 0.35, seconds: 0.45, weapon: 'Grenade' }, { ...base, kind: 'Explosion', start: 0.85, seconds: 0.9, at: at(5), size: 2 }], length: 1.5 }),
  // Hand to hand: a figure's own blows by weapon and by what they meet, and what is done to it from every side.
  strikeheavy: () => ({ b: { y: 1.6 }, beats: armed('HeavyMelee', blow(0.39, true, 3)), length: 1.1 }),
  strikebare: () => ({ b: { y: 1.4 }, beats: armed('Unarmed', blow(0.32, true, 1)), length: 0.9 }),
  strikefar: () => ({ b: { y: 2.1 }, beats: blow(0.32), length: 0.9 }),
  strikedown: () => ({ b: { y: 1.4, lying: true }, beats: blow(0.32), length: 0.9 }),
  chargeblow: () => { const c = charge(6), s = 0.15 + rush(6) + 0.42; return { ...c, beats: [...c.beats, ...blow(s)], length: s + 0.75 }; },
  ward: () => ({ b: { y: 1.5 }, beats: back(blow(0.32, false)), length: 0.95 }),
  wardside: () => ({ b: { x: 1.5, y: 0.1 }, beats: back(blow(0.32, false)), length: 0.95 }),
  shoved: () => ({ b: { y: 1.4 }, beats: [hurt('Impact', 0.1, 0.5, 0), hurt('Flinch', 0.1, 0.2, 0)], length: 0.8 }),
  struck: () => ({ b: { y: 1.5 }, beats: [...back(blow(0.2)), hurt('Wound', 0.62, 0.5, 2)], length: 1.5 }),
  struckheavy: () => ({ b: { y: 1.5 }, beats: [...back(armed('HeavyMelee', blow(0.2, true, 3))), hurt('Wound', 0.62, 0.65, 3)], length: 1.75 }),
  woundleft: () => ({ b: { x: 5, y: 0 }, beats: [hurt('Wound', 0.05, 0.5, 2)], length: 0.95 }),
  strikecut: () => ({ b: { y: 1.5 }, beats: blow(0.32), length: 0.9, then: { at: 0.4, beats: blow(0.32), length: 0.9, cut: true } }),
  // States: lying Down for a while, dead, and what lays them there.
  down: () => ({ a: { lying: true }, b: { y: 60 }, beats: [], length: 8 }),
  downed: () => ({ a: { lying: true }, b: { y: 5 }, beats: [{ ...hurt('Fall', 0.05, 0.45, 0), impact: push(0.2, -0.95, 0.5) }], length: 5 }),
  downedface: () => ({ a: { lying: true }, b: { y: -5 }, beats: [{ ...hurt('Fall', 0.05, 0.45, 0), impact: push(0, 1, 0.8, 0, 0.78) }], length: 5 }),
  ...Object.fromEntries(Object.entries({ shot: 'Rifle', blade: 'Blade', crush: 'HeavyMelee', fire: 'Flamethrower', rite: 'Rite', gas: 'Gas', none: null }).flatMap(([name, weapon]) => ['Casualty', 'Fall'].map((kind) => [`${kind === 'Fall' ? 'fell' : 'dies'}${name}`, (): Staged => ({
    a: { lying: true, fallen: kind === 'Casualty' }, b: { y: name === 'blade' || name === 'crush' ? 1.5 : 5 }, length: 1.7,
    beats: [...(name === 'gas' || name === 'fire' ? [hurt(name === 'gas' ? 'Gas' : 'Fire', 0.05, 1.3, 0)] : name === 'none' ? [] : [hurt('HitPuff', 0.05, 0.7, 0)]), { ...hurt(kind, 0.05, kind === 'Fall' ? 0.45 : 0.95, 0), weapon: name === 'gas' ? 'Rifle' : weapon, ...(name === 'none' ? {} : { impact: push(0.1, -0.99, name === 'crush' ? 0.95 : 0.5) }) }],
  })]))),
  ...Object.fromEntries(['Shaken', 'Steadied', 'Flee', 'Victory', 'Defeat'].map((act) => [act.toLowerCase(), (): Staged => ({ b: { y: 60 }, beats: [{ ...base, kind: 'Act', act, other: null }], length: act === 'Victory' || act === 'Defeat' || act === 'Flee' ? 1.4 : 1.1 })])),
  ...Object.fromEntries([['duckfront', 0, 2.6], ['duckleft', 2.6, 0], ['duckback', 0, -2.6], ['duckfar', -3, 5]].map(([name, x, y]) => [name, (): Staged => ({ b: { y: 60 }, beats: [{ ...base, kind: 'Explosion', model: 'c', other: null, seconds: 0.9, start: 0.05, at: at(y as number, x as number), size: 1.5 }], length: 0.8, seen: true })])),
  glance: () => ({ b: { x: 3, y: 1.5, lying: true, fallen: true }, beats: [{ ...hurt('Casualty', 0.05, 0.95, 0), model: 'b', other: null }], length: 1.2, friend: true, seen: true }),
  ...Object.fromEntries([['plunge', false, 0], ['plungedown', true, 0], ['plungedies', true, 1]].map(([name, lying, dead]) => [name, (): Staged => ({ from: { x: 0, y: -1.6, up: 4 }, a: { lying: !!lying, fallen: !!dead }, b: { y: 60 }, length: lying ? 1.8 : 0.9,
    beats: [{ ...base, kind: 'Act', act: 'Plunge', other: null, start: 0.1, seconds: 0.35 }, ...(lying ? [{ ...hurt(dead ? 'Casualty' : 'Fall', 0.45, dead ? 0.95 : 0.45, 0), other: null }] : [])] })])),
  idlelong: () => ({ b: { y: 60 }, beats: [], length: 60 }),
  idlehurt: () => ({ a: { hurt: 3 }, b: { y: 60 }, beats: [], length: 8 }),
  downedhit: () => ({ a: { lying: true }, b: { y: 1.5 }, beats: [hurt('Flinch', 0.3, 0.2, 2)], length: 1 }),
};

// Spells, abilities and ACTIONS: what the engine's Act beats, and its Brace, DigIn, Rally and Reach, stand for (StageCues.cs).
const act = (name: string, seconds: number, y: number | null, kind = 'Act', more: Partial<BeatIn> = {}, length = 1.2): Staged => ({ b: { y: y ?? 60 }, beats: [{ ...base, kind, start: 0.05, seconds, act: name, other: y === null ? null : 'b', ...more }], length });
Object.assign(SCENES, {
  cast: () => act('Cast', 0.55, null),
  castat: () => act('Cast', 0.55, 5),
  invoke: () => ({ b: { y: 5 }, beats: shot(0.4).map((x) => ({ ...x, weapon: 'Rite' })), length: 1.6 }),
  pray: () => act('Pray', 0.6, null),
  command: () => act('Command', 0.6, 6, 'Rally'),
  layhands: () => act('LayHands', 0.55, 1.5, 'Reach'),
  layhandsfar: () => act('LayHands', 0.55, 5, 'Reach'),
  sanctify: () => act('Sanctify', 0.6, 1.5),
  broken: () => act('Broken', 0, null),
  falter: () => act('Falter', 0, null),
  hexed: () => act('Hexed', 0.3, 5),
  blessed: () => act('Blessed', 0, null),
  mended: () => act('Mended', 0, 1.5),
  warded: () => act('Warded', 0, null),
  bled: () => act('Hexed', 0.3, null, 'Act', { act: 'Bled' }),
  scorched: () => ({ b: { y: 5 }, beats: [{ ...hurt('Wound', 0.05, 0.65, 3), act: 'Scorched' }], length: 1.5 }),
  vanish: () => ({ a: { x: 2, y: 2 }, b: { y: 60 }, beats: [{ ...base, kind: 'Act', start: 0.05, seconds: 0.5, act: 'Vanish', other: null, from: at(0), at: at(2, 2) }], length: 1.2 }),
  driven: () => ({ a: { y: 3 }, b: { y: 9 }, beats: [{ ...base, kind: 'Act', start: 0.05, seconds: 0.5, act: 'Driven', from: at(0), at: at(3) }], length: 1.2 }),
  hide: () => act('Hide', 0.5, null, 'Brace'),
  // Hidden and staying so; found out as it is; and off from where it hid.
  hidden: () => ({ ...act('Hide', 0.5, null, 'Brace'), a: { hidden: true }, length: 5 }),
  hiddenends: () => ({ a: { hidden: true }, b: { y: 60 }, beats: [], length: 1.2, then: { at: 0.4, a: {}, beats: [], length: 0 } }),
  hiddenmoves: () => { const w = walk([at(4)]); return { a: { hidden: true }, b: { y: 60 }, beats: [], length: 0.5 + w.length + 0.3, then: { at: 0.5, a: w.a, beats: w.beats, length: w.length } }; },
  dig: () => act('Fortify', 0.7, null, 'DigIn'),
  setmine: () => act('SetMine', 0.7, null, 'DigIn'),
  defuse: () => act('Defuse', 0.7, null, 'DigIn'),
  ram: () => act('Ram', 0.7, null, 'DigIn'),
  bandage: () => act('Treat', 0.5, null, 'Brace'),
  tend: () => act('Treat', 0.55, 1.5, 'Reach'),
  tenddown: () => { const s = act('Treat', 0.55, 1.5, 'Reach'); return { ...s, b: { y: 1.5, lying: true } }; },
  torture: () => act('Torture', 0.6, 1.4),
  work: () => act('Work', 0.6, null),
  barricade: () => act('Barricade', 0.7, null),
  detonate: () => act('Detonate', 0.5, null),
  guard: () => act('Guard', 0.3, 1.6),
} satisfies Record<string, () => Staged>);
