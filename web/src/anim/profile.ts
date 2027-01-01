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
   *  swing over), thrust, or clawed. low: a thrust that comes down on smaller folk;
   *  on all fours, a long head that hangs low already, kept out of the ground, over paws that tread level. */
  blow?: Blow; low?: boolean;
  /** A shot. A gun: a long one to the shoulder, a heavy one from the hip, a pistol with that arm alone. No gun: a cast (the
   *  arm, or both, winds up and is flung forward and up, with no kick), or only a heave of the body. */
  shot?: Shot;
  /** It shoots a bow: no flash, smoke or spent case. */
  bow?: boolean;
  /** What a shot is for one that holds no gun: fire or light sent from what it holds, or a stone hurled by the free hand. */
  fling?: Fling;
  /** In a cast, what is held keeps its own way up (else it is swung upright, never levelled at the target). */
  asIs?: boolean;
  /** Carries a shield or board in the left hand: held out clear of the legs. */
  guard?: boolean;
  /** What it holds out so is a living thing: it wards nothing off with it. */
  perch?: boolean;
  /** How far its trunk and its head can bend, where they are one hull (1, as anyone, unless said). */
  bend?: [number, number];
  /** How far it leans down to a shorter foe, at most, in degrees (46). */
  stoop?: number;
  /** It lurches: thrown from leg to leg, its weight coming after it, one step longer in the falling than the other. */
  lurch?: boolean;
  /** Its mouth is a lance: whatever it holds, it strikes with that. Where the point is (up, ahead) as its file has it. */
  stings?: [number, number];
  /** On all fours like a great ape, its forelegs the longer: it rolls from paw to paw, bounds when it runs, rears to strike
   *  and comes down on its belly when it falls, whichever way it is thrown. */
  ape?: boolean;
  /** What it has on its back stands so far out from it (a share of its height): fallen on its back it lies propped on that, not sunk to it. */
  pack?: number;
  /** Dead, what it drops lies along its side, its middle so far off its trunk (a share of its height): a long weapon seen whole, not under it. */
  beside?: number;
  /** In heavy plate: a hit moves it less, and its hands do not reach its wounds. */
  stout?: boolean;
  /** What it holds lies on its shoulder: the leading hand keeps to it, and both go with the chest. */
  slung?: boolean;
  /** Shows every weapon it has (loadout.ts), so none is drawn from nowhere. */
  armed?: boolean;
  /** What it wears and bears stands this far (a share of its height) out from its trunk, before and behind: down, it rests
   *  on that, not sunk in the ground (clips/lying.ts: prop). */
  bulk?: number;
  /** What it lets go of comes to lie along its side, one thing on each, and never under it (long weapons and a wide coat). */
  lays?: boolean;
  /** A lean dog: its back works as it goes, it runs in bounds, and it springs to strike with what is in its jaws. */
  hound?: boolean;
  /** Its arm has grown into its gun: it is never let go of. */
  grown?: boolean;
  /** Its gun is a cannon: it does not lift it to its face to look it over (clips/stand.ts). */
  cannon?: boolean;
  /** Claws and gauntlets are part of the arm, not held. */
  bare?: boolean;
  /** The weapon's axis found from its shape points the wrong way, or is hidden by what hangs on it (then given). */
  flip?: boolean; dir?: [number, number, number];
}

const BODIES = {
  soldier: {},
  heavy: { stride: 0.8, stout: true },
  robed: { stride: 0.7 },
  shuffling: { stride: 0.5 },
  beast: { gait: 'fours', bare: true },
  floating: { gait: 'float' },
  /** A hull on two short iron legs. */
  hull: { stride: 0.62, stout: true, swing: 0.8, bend: [0.62, 0.22], bulk: 0.12 },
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
  'anti-tank-hunter': { body: 'soldier', hold: 'rifle', style: 'pilgrims' },   // (for hire: the Pilgrims' too)
  'ammunition-monk': { body: 'shuffling', hold: 'none', style: 'pilgrims', also: { two: true, bare: true, stride: 0.55, bulk: 0.22 } },   // (for hire too: both hands on his casket, which rides his chest; no weapon)
  'battlefield-sister': { body: 'robed', hold: 'oneHand', style: 'pilgrims', also: { stride: 0.5 } },   // (for hire; her long hem would dip under the ground in a longer stride)
  'combat-biologist': { body: 'robed', hold: 'oneHand', style: 'sultanate', also: { stride: 0.8, pack: 0.12, beside: 0.34 } },   // (for hire too)
  observer: { body: 'robed', hold: 'oneHand', style: 'pilgrims', also: { stride: 0.8, pack: 0.075 } },   // (for hire too)
  witchburner: { body: 'robed', hold: 'oneHand', style: 'pilgrims' },   // (for hire too)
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
  'plague-thrall': { body: 'shuffling', hold: 'claws', style: 'cult', also: { shot: 'none', fling: 'hurl', stride: 1, lurch: true, bulk: 0.1 } },   // (no weapon ever: it claws)
  'bloated-lord': { body: 'robed', hold: 'claws', style: 'cult', also: { fling: 'hurl', stride: 0.8, stout: true, stoop: 16, bulk: 0.12 } },
  'fly-herald': { body: 'floating', hold: 'claws', style: 'cult', also: { shot: 'none', fling: 'hurl', stings: [0.69, 0.56], pack: 0.2 } },   // (a gun or nothing in its hands; it fights with its mouth)
  amalgam: { body: 'heavy', hold: 'pistol', style: 'cult', also: { strike: 0, blow: 'claw', fling: 'hurl', grown: true, stride: 0.8, stoop: 14, bulk: 0.14, cannon: true } },   // (its right arm is its guns, its left its blades)
  praetor: { body: 'soldier', hold: 'oneHand', style: 'court', also: { fling: 'fire' } },
  sorcerer: { body: 'floating', hold: 'oneHand', style: 'court', also: { fling: 'fire' } },
  'shadow-hunter': { body: 'soldier', hold: 'pistol', style: 'court' },
  'hell-knight': { body: 'heavy', hold: 'twoHands', style: 'court', also: { fling: 'fire', stride: 0.9 } },
  'pit-locust': { body: 'beast', hold: 'none', style: 'court', also: { fling: 'fire', blow: 'claw', low: true, stout: true } },
  'chain-fiend': { body: 'soldier', hold: 'oneHand', style: 'court', also: { fling: 'hurl', stride: 0.8 } },
  'fallen-saint': { body: 'heavy', hold: 'oneHand', style: 'court', also: { fling: 'hurl', stoop: 14 } },
  // The Sultanate
  azeb: { body: 'soldier', hold: 'none', style: 'sultanate' },
  yuzbasi: { body: 'soldier', hold: 'none', style: 'sultanate', also: { stride: 0.8 } },
  sapper: { body: 'soldier', hold: 'none', style: 'sultanate' },
  janissary: { body: 'soldier', hold: 'none', style: 'sultanate' },
  'brazen-bull': { body: 'heavy', hold: 'none', style: 'sultanate', also: { stride: 0.85, stoop: 14, bulk: 0.14, cannon: true } },
  'alchemical-lion': { body: 'beast', hold: 'none', style: 'sultanate', also: { fling: 'hurl', blow: 'claw', low: true, ape: true } },
  assassin: { body: 'soldier', hold: 'none', style: 'stalking' },
  alchemist: { body: 'soldier', hold: 'none', style: 'sultanate', also: { fling: 'fire', stride: 0.85, pack: 0.115 } },
  'mamluk-faris': { body: 'soldier', hold: 'none', style: 'sultanate', also: { stride: 0.85, bulk: 0.08, lays: true } },
  // The Cult
  'corpse-guard': { body: 'heavy', hold: 'none', style: 'cult' },
  'plague-knight': { body: 'soldier', hold: 'none', style: 'cult', also: { stride: 0.95, pack: 0.1 } },
  'plague-hound': { body: 'beast', hold: 'none', style: 'cult', also: { fling: 'hurl', blow: 'claw', low: true, hound: true } },
  // The practice warbands
  rifleman: { body: 'soldier', hold: 'rifle', style: 'none' },
  skirmisher: { body: 'soldier', hold: 'rifle', style: 'none' },
  shield: { body: 'soldier', hold: 'shield', style: 'none', also: { fling: 'hurl' } },
  standard: { body: 'soldier', hold: 'none', style: 'none', also: { fling: 'light', two: true, flip: true, blow: 'stab', strike: 0, aim: 0 } },
};

/** What stays a figure's own whatever it holds: its stride, its reach, and what it sends when it holds no gun. */
const own = (also: Carriage = {}): Carriage => Object.fromEntries(Object.entries(also).filter(([k]) => k === 'stride' || k === 'swing' || k === 'fling' || k === 'stoop' || k === 'pack' || k === 'beside' || k === 'bulk' || k === 'cannon' || k === 'lays' || k === 'stings'));

export interface Profile { name: string; known: boolean; carriage: Carriage; style: Style }

/** The profile of a figure by its file ("units/rifleman.glb"); one with no line stands and swings like anyone. held: how it moves with
 *  the weapons it has been given, in place of what its file holds (loadout.ts). */
export function profileOf(file: string, held?: Carriage): Profile {
  const name = file.replace(/^.*\//, '').replace(/(-bare)?\.glb$/, ''), e = FIGURES[name];
  if (e && held) return { name, known: true, carriage: { ...BODIES[e.body], ...own((e as Entry).also), ...held, armed: true }, style: STYLES[e.style] };
  return e ? { name, known: true, carriage: { ...BODIES[e.body], ...HOLDS[e.hold], ...e.also }, style: STYLES[e.style] } : { name, known: false, carriage: {}, style: usual };
}
