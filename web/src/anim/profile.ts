import type { Side } from './pose';
import { STYLES, usual, type Style } from './styles';
export type { Style } from './styles';

// Who moves how. A figure's carriage is put together from reusable parts: a body (its build and gait), a hold (what is in its
// hands, which decides the blow, the shot and the throw) and a style (its faction's bearing). A new figure needs one line in
// FIGURES naming the three, and `also` only for what its file does differently. The styles are in styles.ts; what a weapon does
// to the one who fires it is in weapons.ts.

/** What leaves one with no gun: fire, light, a stone, or a dart on a chain. */
export type Fling = 'fire' | 'light' | 'hurl' | 'chain';
export type Blow = 'chop' | 'slash' | 'lash' | 'heave' | 'stab' | 'claw';
export type Shot = 'shoulder' | 'hip' | 'arm' | 'cast' | 'none';

/** How a figure carries itself. Everything not said: right hand, one-handed, a chopping blow, a cast, an ordinary stride. */
export interface Carriage {
  /** Goes on all fours, or glides without steps. */
  gait?: 'fours' | 'float';
  /** Rolls: it goes like one that glides, but heavy and level. */
  wheels?: boolean;
  /** Share of the ordinary stride (long robes, short legs) and of a blow's reach. */
  stride?: number; swing?: number;
  /** The hand that leads a blow and the one that aims (the right unless said). */
  strike?: Side; aim?: Side;
  /** The hand that throws a grenade (the one that does not aim, unless that carries a shield or the like). */
  lob?: Side;
  /** One weapon in both hands: the other hand stays on it. */
  two?: boolean;
  /** A blow: swung overhead, cut across with an edge, whipped round (a flail), heaved over the shoulder (a head too broad to
   *  swing over), thrust, or clawed. low: a thrust that comes down on smaller folk. */
  blow?: Blow; low?: boolean;
  /** A shot. A gun: a long one to the shoulder, a heavy one from the hip, a pistol with that arm alone. No gun: a cast (the
   *  arm, or both, winds up and is flung forward and up, with no kick), or only a heave of the body. */
  shot?: Shot;
  /** What a shot is for one that holds no gun: fire or light sent from what it holds, or a stone hurled by the free hand. */
  fling?: Fling;
  /** In a cast, what is held keeps its own way up (else it is swung upright, never levelled at the target). */
  asIs?: boolean;
  /** Carries a shield or board in the left hand: held out clear of the legs. */
  guard?: boolean;
  /** How far its trunk and its head can bend, where they are one hull (1, as anyone, unless said). */
  bend?: [number, number];
  /** In heavy plate: a hit moves it less, and its hands do not reach its wounds. */
  stout?: boolean;
  /** Shows every weapon it has (loadout.ts), so none is drawn from nowhere. */
  armed?: boolean;
  /** Claws and gauntlets are part of the arm, not held. */
  bare?: boolean;
  /** The weapon's axis found from its shape points the wrong way, or is hidden by what hangs on it (then given). */
  flip?: boolean; dir?: [number, number, number];
}

/** Figures whose file binds each plate whole to its bone: hulls, no man's body in them. */
export const HULLED = new Set(['mechanized-heavy-infantry', 'brazen-bull']);

const BODIES = {
  soldier: {},
  heavy: { stride: 0.8, stout: true },
  robed: { stride: 0.7 },
  shuffling: { stride: 0.5 },
  beast: { gait: 'fours', bare: true },
  floating: { gait: 'float' },
  /** A hull on two short iron legs. */
  hull: { stride: 0.62, stout: true, swing: 0.8, bend: [0.62, 0.22] },
} satisfies Record<string, Carriage>;

const HOLDS = {
  /** A long gun with a bayonet or a butt. */
  rifle: { two: true, blow: 'stab', shot: 'shoulder' },
  /** A heavy gun at the hip. */
  hipGun: { two: true, blow: 'stab', low: true, shot: 'hip' },
  pistol: { shot: 'arm' },
  /** One weapon in the right hand, the left free. */
  oneHand: { shot: 'cast' },
  /** A weapon in the right hand, a shield or board on the left arm. */
  shield: { guard: true, lob: 1, shot: 'cast' },
  /** A great hammer, a maul: both hands on it. */
  twoHands: { two: true, shot: 'cast' },
  /** A staff or relic held upright, never levelled. */
  relic: { shot: 'cast', asIs: true },
  claws: { blow: 'claw', shot: 'cast', bare: true },
  /** Nothing to aim with: the whole body heaves. */
  none: { shot: 'none' },
} satisfies Record<string, Carriage>;

interface Entry { body: keyof typeof BODIES; hold: keyof typeof HOLDS; style: keyof typeof STYLES; also?: Carriage }

const FIGURES: Record<string, Entry> = {
  // The Principality
  yeoman: { body: 'soldier', hold: 'rifle', style: 'principality' },
  'blind-marksman': { body: 'soldier', hold: 'rifle', style: 'principality' },
  'combat-engineer': { body: 'soldier', hold: 'rifle', style: 'principality' },
  'combat-medic': { body: 'soldier', hold: 'pistol', style: 'principality' },
  lieutenant: { body: 'soldier', hold: 'oneHand', style: 'principality', also: { fling: 'hurl', blow: 'slash' } },
  'mechanized-heavy-infantry': { body: 'heavy', hold: 'hipGun', style: 'principality' },
  'shock-trooper': { body: 'soldier', hold: 'twoHands', style: 'principality', also: { fling: 'hurl' } },
  'trench-cleric': { body: 'heavy', hold: 'pistol', style: 'principality', also: { lob: 1 } },
  // Pilgrims
  'trench-pilgrim': { body: 'soldier', hold: 'rifle', style: 'pilgrims' },
  castigator: { body: 'heavy', hold: 'shield', style: 'pilgrims', also: { fling: 'light', blow: 'lash', asIs: true } },
  'ecclesiastic-prisoner': { body: 'shuffling', hold: 'none', style: 'pilgrims', also: { fling: 'hurl', lob: 1, two: true, blow: 'stab', bare: true, stride: 0.4 } },   // both hands locked in the board
  'holy-warrior': { body: 'soldier', hold: 'twoHands', style: 'pilgrims', also: { fling: 'light' } },
  'reliquary-walker': { body: 'hull', hold: 'shield', style: 'none', also: { fling: 'light', shot: 'none' } },   // the great wheel is its shield
  'sanctified-giant': { body: 'soldier', hold: 'twoHands', style: 'pilgrims', also: { fling: 'light', dir: [-0.76, 0.62, 0.15] } },
  'scripture-guardian': { body: 'shuffling', hold: 'relic', style: 'none', also: { fling: 'light', lob: 1, strike: 0, swing: 0.7 } },   // (fights for anyone)
  'stigmatic-nun': { body: 'robed', hold: 'pistol', style: 'pilgrims', also: { strike: 0, blow: 'slash' } },
  'war-prophet': { body: 'robed', hold: 'relic', style: 'pilgrims', also: { fling: 'light', flip: true, swing: 0.8 } },
  // Heretics
  'heretic-trooper': { body: 'soldier', hold: 'rifle', style: 'heretics' },
  'heretic-priest': { body: 'robed', hold: 'relic', style: 'heretics', also: { fling: 'fire', strike: 0, flip: true } },
  'brand-sworn-heavy-infantry': { body: 'soldier', hold: 'twoHands', style: 'heretics', also: { fling: 'fire', flip: true } },
  'assault-beast': { body: 'beast', hold: 'none', style: 'heretics', also: { fling: 'hurl', blow: 'claw' } },
  'night-commando': { body: 'soldier', hold: 'claws', style: 'heretics', also: { fling: 'hurl' } },
  chorister: { body: 'shuffling', hold: 'relic', style: 'heretics', also: { fling: 'fire', blow: 'claw', aim: 0, stride: 0.6 } },
  'bombard-witch': { body: 'floating', hold: 'relic', style: 'heretics', also: { fling: 'fire' } },
  'goetic-warlock': { body: 'heavy', hold: 'claws', style: 'heretics', also: { fling: 'fire' } },
  wretched: { body: 'soldier', hold: 'relic', style: 'heretics', also: { fling: 'hurl', lob: 0, aim: 0 } },
  // The Cult and the Court
  'sin-eater': { body: 'heavy', hold: 'twoHands', style: 'court', also: { fling: 'hurl', blow: 'heave', flip: true } },
  'barbed-wire-banshee': { body: 'floating', hold: 'oneHand', style: 'cult', also: { fling: 'fire', blow: 'stab' } },
  // The Sultanate, and those who hire out
  azeb: { body: 'soldier', hold: 'none', style: 'sultanate' },
  sapper: { body: 'soldier', hold: 'none', style: 'sultanate' },
  janissary: { body: 'soldier', hold: 'none', style: 'sultanate' },
  yuzbasi: { body: 'soldier', hold: 'none', style: 'sultanate' },
  alchemist: { body: 'robed', hold: 'none', style: 'sultanate' },
  assassin: { body: 'soldier', hold: 'none', style: 'sultanate' },
  'master-assassin': { body: 'soldier', hold: 'none', style: 'sultanate' },
  dervish: { body: 'soldier', hold: 'none', style: 'sultanate' },
  'mamluk-faris': { body: 'soldier', hold: 'none', style: 'sultanate' },
  faris: { body: 'heavy', hold: 'none', style: 'sultanate' },
  silahdar: { body: 'heavy', hold: 'none', style: 'sultanate' },
  homunculus: { body: 'shuffling', hold: 'none', style: 'none', also: { fling: 'hurl', blow: 'claw' } },
  'combat-biologist': { body: 'soldier', hold: 'none', style: 'none' },
  'alchemical-lion': { body: 'beast', hold: 'none', style: 'sultanate', also: { fling: 'hurl', blow: 'claw' } },
  'brazen-bull': { body: 'heavy', hold: 'none', style: 'sultanate', also: { stride: 0.7, blow: 'chop' } },
  // The practice warbands
  rifleman: { body: 'soldier', hold: 'rifle', style: 'none' },
  skirmisher: { body: 'soldier', hold: 'rifle', style: 'none' },
  shield: { body: 'soldier', hold: 'shield', style: 'none', also: { fling: 'hurl' } },
  standard: { body: 'soldier', hold: 'none', style: 'none', also: { fling: 'light', two: true, flip: true, blow: 'stab', strike: 0, aim: 0 } },
};

/** What stays a figure's own whatever it holds: its stride, its reach, and what it sends when it holds no gun. */
const own = (also: Carriage = {}): Carriage => Object.fromEntries(Object.entries(also).filter(([k]) => k === 'stride' || k === 'swing' || k === 'fling'));

export interface Profile { name: string; known: boolean; carriage: Carriage; style: Style }

/** The profile of a figure by its file ("units/rifleman.glb"); one with no line stands and swings like anyone. held: how it moves with
 *  the weapons it has been given, in place of what its file holds (loadout.ts). */
export function profileOf(file: string, held?: Carriage): Profile {
  const name = file.replace(/^.*\//, '').replace(/(-bare)?\.glb$/, ''), e = FIGURES[name];
  if (e && held) return { name, known: true, carriage: { ...BODIES[e.body], ...own((e as Entry).also), ...held, armed: true }, style: STYLES[e.style] };
  return e ? { name, known: true, carriage: { ...BODIES[e.body], ...HOLDS[e.hold], ...e.also }, style: STYLES[e.style] } : { name, known: false, carriage: {}, style: usual };
}
