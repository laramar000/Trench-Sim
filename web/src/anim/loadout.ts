import type { Carriage } from './profile';
import type { BeatIn } from './types';

// What you see is what it carries: which weapon models a figure is given for the battlekit the rules say it has, which of them
// is in which hand, which ride its belt or its back, how it stands to hold them, and what it draws for which attack. Display
// only. The models are in client/assets/weapons (tools/art/make_weapons.py), the bending of the figure to them in regrip.ts.

/** How a weapon is held. Guns: to the shoulder in both hands (a sniper's on one knee, where the figure can kneel), from the hip in
 *  both hands, over the shoulder, or in one hand. For close quarters: in one hand, or in both. */
type Class = 'sniper' | 'rifle' | 'hip' | 'tube' | 'pistol' | 'chain' | 'bomb' | 'sword' | 'club' | 'knife' | 'flail' | 'staff' | 'greatsword' | 'maul' | 'greataxe' | 'polearm' | 'greatflail' | 'claws' | 'spade' | 'shield' | 'grenade' | 'bow';
const list = (as: Class, ...ids: string[]): [string, Class][] => ids.map((id) => [id, as]);
/** The kit that has a model (its id in the roster is the model's name) and its class. Kit that is not a weapon is not here. */
const KIT = new Map<string, Class>([
  ...list('sniper', 'sniper-rifle'),
  ...list('rifle', 'bolt-action-rifle', 'semi-automatic-rifle', 'automatic-rifle', 'submachine-gun', 'shotgun', 'automatic-shotgun', 'heavy-shotgun', 'jezzail', 'rider-jezzail', 'masterwork-jezzail', 'siege-jezzail', 'musket', 'arquebus', 'blunderbuss', 'punt-gun', 'halberd-gun', 'grenade-launcher', 'ophidian-rifle', 'alaybozan', 'bow-of-the-mountain'),
  ...list('hip', 'anti-materiel-rifle', 'machine-gun', 'flamethrower', 'heavy-flamethrower', 'serpent-assault-gun', 'bound-gatling-gun'),
  ...list('tube', 'rocket-propelled-grenade'),
  ...list('pistol', 'pistol', 'bright-pistol', 'rider-pistol', 'automatic-pistol', 'silenced-pistol', 'flame-cannon', 'thunder-bombard', 'grand-cannon', 'mobile-grand-cannon', 'bull-cannon', 'bull-field-cannon', 'bull-bombard', 'bull-flame-cannon'), ...list('chain', 'tormentor-chain'), ...list('bomb', 'infernal-bomb', 'gas-bombs'),
  ...list('sword', 'sword-axe', 'shotel', 'kilij', 'broad-sabre', 'stinger-sword', 'headtaker', 'sacrificial-blade', 'barbed-sword', 'hour-knife'), ...list('club', 'saddle-axe', 'trench-club', 'donkeys-jawbone', 'gavel-of-justice'), ...list('knife', 'trench-knife', 'misericordia', 'mercy-blade', 'bayonet', 'assassins-dagger', 'golden-khanjar'), ...list('flail', 'flail-scourge'), ...list('staff', 'blasphemous-staff'),
  ...list('greatsword', 'great-sword-axe', 'rider-greatsword', 'tank-splitter-sword', 'forked-abyssal-sword', 'hellblade', 'titan-twin-blade', 'bull-cleaver'), ...list('maul', 'great-hammer-maul', 'anti-tank-hammer', 'coin-hammer'), ...list('greataxe', 'executioners-axe', 'lochaber-axe', 'bull-shovel'), ...list('polearm', 'torture-instrument', 'vivisector'), ...list('greatflail', 'iron-maiden-flail'), ...list('grenade', 'jaws-of-iron'), ...list('bow', 'bow-of-lethe'),
  ...list('polearm', 'polearm', 'barbed-spear', 'surgeons-glaive', 'rider-glaive', 'stinger-glaive'), ...list('greatflail', 'great-flail-scourge'), ...list('claws', 'abyssal-claws'), ...list('spade', 'shovel', 'bronze-shovel'),
  ...list('rifle', 'infested-rifle', 'putrid-shotgun', 'swarm-caster'), ...list('hip', 'corruption-belcher', 'viscera-cannon'), ...list('sword', 'plague-blade'), ...list('greataxe', 'plague-lords-axe'), ...list('shield', 'plague-shield'), ...list('grenade', 'parasite-grenades'),
  ...list('shield', 'trench-shield', 'heavy-ballistic-shield', 'holy-icon-shield', 'fire-shield', 'wall-shard-kalkan', 'bitten-shield', 'studded-shield', 'round-shield', 'lobed-shield'),
  ...list('grenade', 'frag-grenades', 'gas-grenades', 'incendiary-grenades', 'holy-grenade', 'molotov-cocktail', 'satchel-charge', 'demonic-aura-grenade', 'warcross'),
]);
/** The class of a model. */
export const KIND = (model: string): string => KIT.get(model) ?? 'knife';
/** A bayonet goes under the muzzle of a gun that has a lug for it. */
const BAYONET = 'bayonet';
/** What it can be fixed to (each has a lug); with none of them it is held like a knife. */
const FIXES = new Set(['bolt-action-rifle', 'semi-automatic-rifle', 'automatic-rifle', 'shotgun', 'automatic-shotgun', 'musket', 'infested-rifle', 'putrid-shotgun']);
/** Which file a model is in, for the page to fetch only what a match needs. */
const STRAPS = new Set(['holster', 'scabbard', 'frog', 'strap']);
const BLADES = new Set<Class>(['sword', 'club', 'knife', 'flail', 'staff', 'greatsword', 'maul', 'greataxe', 'polearm', 'greatflail', 'claws', 'spade']);
/** The Mamluk Faris's own. */
const FARIS = new Set(['rider-jezzail', 'rider-pistol', 'rider-greatsword', 'rider-glaive', 'saddle-axe', 'lobed-shield']);
/** The Court's own. */
const COURT = new Set(['ophidian-rifle', 'serpent-assault-gun', 'bound-gatling-gun', 'torture-instrument', 'iron-maiden-flail', 'jaws-of-iron', 'bow-of-lethe']);
const SULTANATE = new Set(['alaybozan', 'bow-of-the-mountain', 'flame-cannon', 'thunder-bombard', 'grand-cannon', 'mobile-grand-cannon', 'assassins-dagger', 'golden-khanjar', 'titan-twin-blade', 'vivisector', 'bronze-shovel', 'wall-shard-kalkan']);
/** The Cult's own. */
const CULT = new Set(['infested-rifle', 'putrid-shotgun', 'swarm-caster', 'corruption-belcher', 'viscera-cannon', 'plague-blade', 'plague-lords-axe', 'plague-shield', 'parasite-grenades']);
export const chestOf = (model: string): string => { const c = KIT.get(model); return `weapons/${STRAPS.has(model) ? 'straps' : model === 'barbed-sword' ? 'praetor' : model === 'mercy-blade' ? 'sister' : model === 'barbed-spear' ? 'observer' : model === 'surgeons-glaive' ? 'biologist' : model === 'gavel-of-justice' ? 'gavel' : model === 'bitten-shield' ? 'yuzbasi' : model === 'studded-shield' ? 'sapper' : model === 'round-shield' ? 'round-shield' : model.startsWith('bull-') ? 'brazen-bull' : model === 'hour-knife' || model === 'bright-pistol' ? 'assassin' : model === 'broad-sabre' ? 'alchemist' : FARIS.has(model) ? 'faris' : model.startsWith('stinger-') ? 'plague-knight' : COURT.has(model) ? 'court' : CULT.has(model) ? 'cult' : SULTANATE.has(model) ? 'sultanate' : model === BAYONET || (c && BLADES.has(c)) ? 'blades' : c === 'shield' || c === 'grenade' || c === 'bomb' ? 'shields' : 'armoury'}.glb`; };

/** The figures that are armed at run time, by their file. bare: another file of the same figure, built with empty hands and nothing cut away
 *  (make_figures.py: "-bare"), and its height in inches as the catalogue gives heights; it is stood on its feet or its knee here. The others
 *  stand as their file has them and only their arms and trunk are moved. Figures not here are drawn as their file has them. */
export interface Ready { /** Its left hand has a thing of its own (`palm`) that it keeps while one hand can do the work: the blade is on its belt while it shoots, the gun while it fights. */ burdened?: boolean; /** Between shots its long gun is slung on its back and its other weapons are in its hands. */ slings?: boolean; /** So big that it holds any gun in one hand, and what is on its back needs no strap. */ mighty?: boolean; /** Its fists stay on its forearms: they do not turn with what they hold, nor fall with it. */ fists?: boolean; /** Its blow with its great weapon, where that is not the class's. */ blow?: Carriage['blow']; /** Between shots its long gun lies across its shoulder, held by the stock; it aims it from the shoulder; and it fights with its fists, the gun on its back. */ porter?: Stance;  /** A weapon its left arm has grown into: the file's own Weapon part, always there and never let go of, so no model is given for it. */ grown?: string; /** It has no belt of its own: what hangs at its hips hangs from a strap round them. */ girdle?: boolean; /** What its file has in its hands that is no weapon (as `drops` tells): it hangs that at its belt. */ keeps?: (part: string, c: { x: number; y: number; z: number }) => boolean; /** Its own make of a weapon, drawn for the one it carries. */ own?: Record<string, string>; /** The parts of its file (by mesh) that are a living thing perched on it: on its left hand, held out like a shield, while that is free, else on its chest. It hops down as he falls. */ perches?: RegExp; /** What is in its file's left hand (by mesh), gone when it holds something there. */ palm?: RegExp; /** Which parts of its file (by mesh) are seen in a hold; all, unless said. */ shows?: (part: string, held: Held) => boolean; /** Where its left fist is with nothing in it. */ cups?: Grip; /** Where it holds a blade for one hand. */ raises?: Grip; /** Where it holds the one in its left hand, beside a pistol. */ offers?: Grip; /** Where it holds a pistol between shots. */ points?: Grip; /** Where its left fist is with a shield, where that is not before it. */ boards?: Grip; /** Between blows it leans on its weapon for one hand, the head on the ground: how it holds it then. It takes it up to go, to strike and to pronounce a rite. */ leans?: Grip; /** What it carries when nothing says (the practice warbands). */ usual?: string[]; bare?: { file: string; height: number }; /** Its weapons are made this much bigger, for one that is no ordinary man. */ big?: number; /** A pistol is made this much bigger again, to be seen in its fist, and what else is small (a knife, a grenade) half as much more. */ small?: number; /** It has a third hand, on its trunk, that holds what the other two do not: where that fist is in its file, and which way what it holds points. */ third?: { at: Three; way: Three }; /** How far out from its middle its skirts may reach where its belt hangs things (metres; else 0.34). */ girth?: number; /** It wields a great weapon, or a short gun, in one hand. */ strong?: boolean; /** What more of its file is part of what it held (by mesh and place). */ drops?: (part: string, c: { x: number; y: number; z: number }) => boolean; stances?: Partial<Record<Way, Partial<Stance>>> }
/** The Bull's arms, too thick to come in before it: the gun level by its hip, the cleaver low at its other side. */
const BULL = { level: { at: [0.44, -0.62, 0.14], way: [-0.1, 0, 1] }, low: { at: [0.5, -0.64, 0.24], way: [-0.04, 0.86, 0.44] }, free: { at: [0.52, -0.74, 0.24], way: [0, 0, 1] } } satisfies Record<string, Grip>;
const READY: Record<string, Ready> = {
  // The Principality
  'units/mechanized-heavy-infantry.glb': { big: 1.25, small: 2, strong: true, stances: { hip: { sculpted: true }, rifle: { sculpted: true }, tube: { sculpted: true } } },
  'units/shock-trooper.glb': {}, 'units/yeoman.glb': {}, 'units/combat-engineer.glb': {}, 'units/combat-medic.glb': {}, 'units/trench-cleric.glb': {},
  'units/lieutenant.glb': { drops: (part, c) => /Back|Accent/.test(part) && c.z < -0.05 && c.y < 0.93 },
  // Pilgrims
  'units/trench-pilgrim.glb': { drops: (part, c) => /Hip/.test(part) && c.y < 0.25 }, 'units/war-prophet.glb': {}, 'units/castigator.glb': {}, 'units/stigmatic-nun.glb': {}, 'units/holy-warrior.glb': {}, 'units/sanctified-giant.glb': { big: 1.2, small: 1.4 },
  // For hire
  'units/anti-tank-hunter.glb': { big: 1.3, strong: true, porter: { chest: [2, 6, 0], head: [2, -4, 0], hand: [{ at: [0.24, -0.9, 0.1], way: [0, 0, 1] }, { at: [0.7, -0.1, 0.34], way: [-0.86, 0.2, -0.46], by: [0, 0.03, -0.33] }] } },
  'units/battlefield-sister.glb': { own: { misericordia: 'mercy-blade' }, stances: { oneHand: { chest: [0, 0, 0], head: [0, 0, 0] } }, cups: { at: [0, 0, 0], way: [0, 0, 1], still: true }, raises: { at: [0, 0, 0], way: [-0.3, 1, 0.02], still: true } },   // (her arms stay folded, the blade upright)
  'units/observer.glb': { big: 1.12, strong: true, fists: true, own: { polearm: 'barbed-spear' }, blow: 'stab', raises: { at: [0.3, -0.72, 0.46], way: [-0.3, -0.36, 0.88] } },
  'units/combat-biologist.glb': { strong: true, fists: true, small: 1.3, girth: 0.5, own: { vivisector: 'surgeons-glaive' }, raises: { at: [0.42, -0.62, 0.5], way: [0.06, 1, 0.04] } },
  'units/witchburner.glb': { stances: { oneHand: { chest: [0, 0, 0], head: [0, 0, 0] } }, cups: { at: [0, 0, 0], way: [0, 0, 1], still: true }, leans: { at: [0, 0, 0], way: [0, -1, 0], still: true }, raises: { at: [0.16, -0.46, 0.5], way: [0.12, 0.95, 0.26], by: [0, 0, 0.3] } },
  // Heretics
  'units/heretic-trooper.glb': { drops: (part, c) => /Hip|Chest/.test(part) && Math.hypot(c.x - 0.092, (c.y - 0.735) / 2, c.z - 0.149) < 0.012 }, 'units/heretic-priest.glb': {}, 'units/brand-sworn-heavy-infantry.glb': { big: 1.15, small: 1.4 }, 'units/wretched.glb': {}, 'units/chorister.glb': { keeps: (part) => /Weapon2/.test(part) },
  'units/night-commando.glb': {}, 'units/bombard-witch.glb': {}, 'units/scripture-guardian.glb': { girdle: true, small: 1.6, keeps: (part, c) => /Chest/.test(part) && c.z > 0.2 && c.y > 0.55, drops: (part, c) => (/Chest/.test(part) && c.z > 0.2 && c.y > 0.55) || (/Accent/.test(part) && c.z > 0.2) }, 'units/barbed-wire-banshee.glb': { girdle: true, small: 1.4, drops: (part) => /Accent/.test(part) },
  // The Cult
  'units/corpse-guard.glb': { boards: { at: [0.5, -0.62, 0.26], way: [0.8, 0, 0.6] }, big: 1.2, small: 1.3, usual: ['plague-blade', 'plague-shield'] },
  'units/bloated-lord.glb': { boards: { at: [0.62, -0.6, 0.2], way: [0.85, 0, 0.5] }, big: 1.45, small: 1.9, strong: true },
  'units/plague-knight.glb': { big: 1.12, small: 1.4, usual: ['polearm'], stances: { polearm: { chest: [3, -12, 0], head: [2, 12, 0], hand: [null, { at: [0.30, -0.52, 0.50], way: [0.62, 0.74, 0.10] }] } }, own: { polearm: 'stinger-glaive', 'sword-axe': 'stinger-sword' } },
  // The Court
  'units/hell-knight.glb': { big: 1.15, small: 1.6, strong: true }, 'units/praetor.glb': { big: 1.15, small: 1.4, strong: true, own: { 'sword-axe': 'barbed-sword' }, palm: /Flame/, cups: { at: [0.51, -0.37, 0.42], way: [0, 0, 1], still: true }, raises: { at: [0.74, 0.11, 0.3], way: [0.16, 1, 0.1], still: true } }, 'units/sorcerer.glb': { big: 1.05, small: 1.3, girth: 0.62, keeps: (part) => /Weapon2/.test(part) }, 'units/shadow-hunter.glb': { grown: 'bow-of-lethe', stances: { bow: { chest: [0, 0, 0], head: [0, 0, 0] } } },
  // The Cult
  'units/fly-herald.glb': { fists: true, stances: { rifle: { chest: [0, 0, 0], head: [0, 0, 0] }, hip: { chest: [0, 0, 0], head: [0, 0, 0] }, tube: { chest: [0, 0, 0], head: [0, 0, 0] }, pistol: { chest: [0, 0, 0], head: [0, 0, 0] }, oneHand: { chest: [0, 0, 0], head: [0, 0, 0] } } },   // (its trunk is not turned: its wings go with it)
  // The Court, further
  'units/chain-fiend.glb': { big: 1.15, small: 1.6, strong: true }, 'units/fallen-saint.glb': { big: 1.9, small: 2, strong: true, third: { at: [0.436, 0.565, 0.195], way: [0.5, 0.6, 0.62] } },
  // The Sultanate
  'units/azeb.glb': {},
  'units/yuzbasi.glb': { big: 1.1, small: 1.4, strong: true, girth: 0.5, usual: ['great-sword-axe'], own: { 'trench-shield': 'bitten-shield' }, cups: { at: [0.5, 0, 0.4], way: [0, 1, 0], still: true }, perches: /Familiar|Perched/,
    // (His owl is on his fist while that is free, else on his shoulder; his shield is on his back unless it is on his arm.)
    shows: (part, h) => { const busy = !!h.held[0] || !!h.carriage.two; return /Familiar/.test(part) ? !busy : /Perched/.test(part) ? busy : /Slung/.test(part) ? h.held[0] !== 'bitten-shield' : true; } },
  'units/sapper.glb': { own: { 'trench-shield': 'studded-shield' } },
  'units/janissary.glb': { own: { 'sword-axe': 'kilij', 'trench-shield': 'round-shield' } },   // (a sabre and a round shield for the plain ones)
  // (What it has only for itself is made to its hand; its gun is level by its hip, its cleaver out at its side.)
  'units/brazen-bull.glb': { big: 2, strong: true, mighty: true, fists: true, usual: ['grand-cannon', 'titan-twin-blade'], own: { 'grand-cannon': 'bull-cannon', 'mobile-grand-cannon': 'bull-field-cannon', 'thunder-bombard': 'bull-bombard', 'flame-cannon': 'bull-flame-cannon', 'titan-twin-blade': 'bull-cleaver', 'bronze-shovel': 'bull-shovel' },
    stances: { pair: { chest: [2, -4, 0], head: [2, 4, 0], hand: [BULL.low, BULL.level] }, pistol: { chest: [2, -4, 0], head: [2, 4, 0], hand: [BULL.free, BULL.level] } }, cups: BULL.free, raises: { at: [0.46, -0.6, 0.42], way: [0.24, 0.72, 0.6] } },
  'units/assassin.glb': { small: 1.3, own: { 'assassins-dagger': 'hour-knife', pistol: 'bright-pistol' }, raises: { at: [0.34, -0.34, 0.62], way: [0.2, 0.8, 0.56] }, offers: { at: [0.4, -0.36, 0.68], way: [0.3, 0.6, 0.74] }, points: { at: [0.16, -0.46, 0.66], way: [-0.06, 0.02, 1] } },   // (a hooked dagger that cuts, held out before him)
  'units/alchemist.glb': { burdened: true, small: 1.35, own: { 'sword-axe': 'broad-sabre' }, stances: { pistol: { chest: [2, 34, 0], head: [2, -32, 0] } }, palm: /Flask/, cups: { at: [0.3, -0.1, 0.5], way: [0, 1, 0], still: true },
    // (The burning flask is on the left palm while that hand is free; else another, stoppered, hangs at the hip.)
    shows: (part, h) => !/Slung/.test(part) || !!h.held[0] || !!h.carriage.two },
  'units/mamluk-faris.glb': { slings: true, fists: true, big: 1.08, small: 1.7, shows: (part, h) => { const has = (m: string) => [...h.held, ...h.belt, ...h.back].includes(m); return /KitScabbard/.test(part) ? has('rider-greatsword') : /KitHolsters/.test(part) ? has('rider-pistol') : true; }, stances: { pair: { chest: [3, -4, 0], head: [2, 4, 0], hand: [{ at: [0.42, -0.62, 0.4], way: [0.46, 0.84, 0.28] }, { at: [0.2, -0.5, 0.5], way: [0.03, 0.05, 1] }] } }, own: { jezzail: 'rider-jezzail', pistol: 'rider-pistol', 'great-sword-axe': 'rider-greatsword', polearm: 'rider-glaive', 'sword-axe': 'saddle-axe', 'trench-shield': 'lobed-shield' } },
  // The practice warbands
  'units/rifleman.glb': { usual: ['bolt-action-rifle', 'trench-knife'] }, 'units/skirmisher.glb': { usual: ['pistol', 'sword-axe'] },
  'units/shield.glb': { usual: ['trench-shield', 'trench-club', 'pistol'], drops: (part, c) => /Accent/.test(part) && c.z > 0.19 },
  'units/blind-marksman.glb': { bare: { file: 'units/blind-marksman-bare.glb', height: 1.2 } },
};

type Three = [number, number, number];
/** A fist: where it is, from its shoulder (outward, up, ahead, in arm's lengths), and which way what it holds points (outward, up, ahead). fore: it
 *  holds a long gun by its fore-end. */
export interface Grip { at: Three; way: Three; fore?: boolean; /** This arm stays as its file has it; what it holds is turned with its flat to the front. */ still?: boolean; /** The point of it that is in the hand (as `off`), where that is not its grip. */ by?: Three }
/** How it stands with it: on its feet or down on its right knee, the turn of chest and head (degrees of pitch, yaw to its left, roll), the fists. A hand
 *  with no grip of its own (null) is on the same weapon, where that says its other hand goes. */
export interface Stance { kneels?: boolean; /** Both hands stay where its file has them on its own weapon, and the new one is laid through them. */ sculpted?: boolean; chest: Three; head: Three; hand: [Grip | null, Grip | null] }
/** One way it is found with its weapons: the models in its left and right hand, what rides its belt and its back, how it stands and how it moves. */
export interface Held { held: [string | null, string | null]; /** In a third hand. */ third?: string; belt: string[]; back: string[]; bayonet: boolean; stance: Stance; carriage: Carriage }
/** What a figure carries: how it is found (holds[0]), and with the other weapon drawn (holds[1], when it needs both hands for each); what it throws. */
export interface Load { key: string; file: string; height: number; ready: Ready; holds: Held[]; gun: number; melee: number; /** The one its pistol is fired from, where that is not `gun`. */ pistol?: number; throws: string | null; /** The bomb it hurls for its shots. */ hurls: string | null }

/** Every model a load shows. */
export const modelsOf = (load: Load): string[] => [...new Set([...load.holds.flatMap((h) => [...h.held, h.third ?? null, ...h.belt, ...h.back, h.bayonet ? BAYONET : null, ...h.belt.map((m) => wornIn(m)?.in ?? null), (h.back.length > 0 && !load.ready.mighty) || (load.ready.girdle && h.belt.length > 0) ? 'strap' : null]), load.throws].filter((m) => m !== null))];

/** What a weapon at the belt is worn in (tools/art/weapon_straps.py), and how wide, high and long that is made for it; null: it hangs by itself. */
export function wornIn(model: string): { in: string; size: Three } | null {
  switch (KIT.get(model)) {
    case 'pistol': return { in: 'holster', size: [1, 1, model === 'pistol' ? 1 : 1.35] };
    case 'sword': return { in: 'scabbard', size: [1, 0.8, 1] };
    case 'knife': return { in: 'scabbard', size: [0.9, 0.55, 0.6] };
    case 'club': case 'flail': return { in: 'frog', size: [1, 1, 1] };
    default: return null;
  }
}

const free: Grip = { at: [0.24, -0.92, 0.12], way: [0, 0, 1] }, board: Grip = { at: [0.12, -0.52, 0.5], way: [0.22, 0, 1] };
const blade: Grip = { at: [0.12, -0.56, 0.5], way: [0.15, 0.9, 0.42] }, level: Grip = { at: [-0.04, -0.52, 0.56], way: [-0.1, 0.04, 1] }, hanging: Grip = { at: [0.12, -0.6, 0.5], way: [0.1, 0.12, 1] };
const aloft: Grip = { at: [0.3, 0.72, 0.16], way: [0, 1, 0.06] };
const second: Grip = { at: [0.16, -0.62, 0.44], way: [0.2, 0.92, 0.42] }, trailed: Grip = { at: [0.16, -0.88, 0.2], way: [0.06, -0.42, 1], fore: true };
const WAYS = {
  sniper: { kneels: true, chest: [4, -24, 0], head: [2, 20, 0], hand: [null, { at: [-0.12, -0.42, 0.34], way: [-0.16, 0.2, 1] }] },
  /** A long gun at the ready: the butt under the arm, the muzzle ahead and a little down. */
  rifle: { chest: [5, -24, 0], head: [1, 22, 0], hand: [null, { at: [-0.14, -0.52, 0.42], way: [-0.24, -0.2, 1] }] },
  /** A heavy gun carried and fired from the hip. */
  hip: { chest: [3, -30, 0], head: [0, 27, 0], hand: [null, { at: [0.12, -0.66, 0.34], way: [-0.3, -0.08, 1] }] },
  tube: { chest: [2, -14, 0], head: [2, 12, 0], hand: [null, { at: [-0.05, -0.22, 0.42], way: [-0.04, 0.12, 1] }] },
  pistol: { chest: [3, -8, 0], head: [2, 8, 0], hand: [free, level] },
  pair: { chest: [3, -8, 0], head: [2, 8, 0], hand: [second, level] },
  oneHand: { chest: [3, -6, 0], head: [2, 6, 0], hand: [{ at: [0.2, -0.86, 0.26], way: [0, 0, 1] }, blade] },
  /** A great weapon in both hands, its head up over the right shoulder, the lower hand by the left hip. */
  great: { chest: [3, -12, 0], head: [2, 12, 0], hand: [null, { at: [0.02, -0.4, 0.44], way: [0.34, 0.86, 0.12] }] },
  polearm: { chest: [3, -12, 0], head: [2, 12, 0], hand: [null, { at: [0.0, -0.46, 0.56], way: [0.22, 0.9, 0.2] }] },
  flail: { chest: [4, -10, 0], head: [2, 8, 0], hand: [null, { at: [0.04, -0.5, 0.82], way: [0.5, 0.68, 0.5] }] },
  /** A bow in the left hand, the right by its string. */
  bow: { chest: [4, -26, 0], head: [2, 24, 0], hand: [{ at: [-0.08, -0.4, 0.62], way: [-0.12, -0.02, 1] }, { at: [-0.2, -0.42, 0.42], way: [-0.3, 0.1, 1] }] },
  claws: { chest: [8, 0, 0], head: [-4, 0, 0], hand: [{ at: [0.26, -0.72, 0.42], way: [0.1, -0.35, 1] }, { at: [0.26, -0.72, 0.42], way: [0.1, -0.35, 1] }] },
} satisfies Record<string, Stance>;
export type Way = keyof typeof WAYS;

const GUN_TWO = new Set<Class>(['sniper', 'rifle', 'hip', 'tube']), GUN_ONE = new Set<Class>(['pistol', 'chain', 'bomb']);
const TWO = new Set<Class>(['greatsword', 'maul', 'greataxe', 'polearm', 'greatflail']), ONE = new Set<Class>(['sword', 'club', 'knife', 'flail', 'staff']);
const BLOW: Partial<Record<Class, Carriage['blow']>> = { sword: 'slash', club: 'chop', knife: 'stab', flail: 'lash', staff: 'chop', greatsword: 'slash', maul: 'heave', greataxe: 'chop', polearm: 'chop', greatflail: 'lash', claws: 'claw' };
const HANGING = new Set<Class>(['flail', 'greatflail', 'chain']);

/** The practice list's kit, drawn as the common kit it stands for. */
const PRACTICE: Record<string, string> = { 'practice-rifle': 'bolt-action-rifle', 'practice-pistol': 'pistol', 'practice-carbine': 'semi-automatic-rifle', 'practice-bayonet': 'bayonet',
  'practice-club': 'trench-club', 'practice-maul': 'great-hammer-maul', 'practice-grenade': 'frag-grenades', 'practice-shield': 'trench-shield' };

/** What a figure is given for its kit; null: it is drawn as its file has it (not gone over, or a weapon with no model). With no weapon its hands are empty. */
export function loadOf(file: string, height: number, arms: readonly string[] | null | undefined): Load | null {
  const ready = READY[file];
  arms = (arms ?? ready?.usual)?.map((id) => PRACTICE[id] ?? id);
  if (!ready || !arms || arms.some((id) => !KIT.has(id))) return null;
  arms = arms.map((id) => ready.own?.[id] ?? id);
  const bayonet = arms.includes(BAYONET) && arms.some((id) => FIXES.has(id)), all = arms.filter((id) => id !== ready.grown && (!bayonet || id !== BAYONET)), as = (id: string | undefined) => (!id ? undefined : (ready.strong && id === 'submachine-gun') || (ready.mighty && GUN_TWO.has(KIT.get(id)!)) ? 'pistol' : KIT.get(id)!), of = (set: Set<Class>) => all.filter((id) => set.has(as(id)!));
  const [long] = of(GUN_TWO), small = of(GUN_ONE), great = ready.strong ? [] : of(TWO), one = of(ready.strong ? new Set([...TWO, ...ONE]) : ONE), [claws] = of(new Set(['claws'])), [shield] = of(new Set(['shield'])), [throws] = of(new Set(['grenade'])), [spade] = of(new Set(['spade']));
  const kneels = !!ready.bare;
  const stand = (way: Way, over: Partial<Stance> = {}): Stance => ({ ...(WAYS[way] as Stance), ...over, ...ready.stances?.[way] });
  const hands = (way: Way, left: Grip | null, right: Grip | null = (WAYS[way] as Stance).hand[1]): Stance => {
    const own = stand(way, { hand: ready.stances?.[way]?.hand ?? [left, right] });
    return ready.mighty && shield && left ? { ...own, hand: [{ ...left, at: [0.46, -0.6, 0.42] }, way === 'pair' ? BULL.level : right] } : own;   // (its shield clear of its belly)
  };
  const at = (id: string): Grip => (HANGING.has(as(id)!) ? hanging : as(id) === 'pistol' ? ready.points ?? level : as(id) === 'bomb' ? aloft : ready.raises ?? blade);
  /** The rest goes on the belt, what is too long for that on the back. */
  const hold = (left: string | null, right: string | null, stance: Stance, carriage: Carriage): Held => {
    const spare = [...all];
    for (const m of [left, right]) if (m) spare.splice(spare.indexOf(m), 1);
    const third = ready.third && (spare.find((m) => TWO.has(as(m)!)) ?? spare.find((m) => ONE.has(as(m)!)));
    if (third) spare.splice(spare.indexOf(third), 1);
    const back = spare.filter((m) => m === spade || GUN_TWO.has(as(m)!) || TWO.has(as(m)!) || as(m) === 'shield' || as(m) === 'staff');
    return { held: [left, right], ...(third && { third }), belt: spare.filter((m) => !back.includes(m)), back, bayonet, stance, carriage: ready.perches && !left && !carriage.two ? { ...carriage, guard: true, lob: 1, perch: true } : carriage };
  };
  const load = (holds: Held[], gun: number, melee: number): Load => ({ key: `${file}|${[...arms].sort().join('+')}`, ...(ready.bare ?? { file, height }), ready, holds, gun, melee, throws: throws ?? null, hurls: small.find((id) => as(id) === 'bomb') ?? null });
  const guarded: Carriage = shield ? { guard: true, lob: 1 } : {}, left = shield ?? null;
  /** With a weapon for one hand in the right, and in the left a shield, a second one, or (trailing) the long gun. */
  const close = (right: string, other: string | null): Held => hold(left ?? other, right,
    hands('oneHand', shield ? ready.boards ?? board : !other ? ready.cups ?? (WAYS.oneHand as Stance).hand[0] : other === long ? trailed : HANGING.has(as(other)!) ? hanging : second, at(right)), { ...guarded, blow: ready.blow ?? BLOW[as(right)!], shot: 'cast' });
  /** Both hands on a great weapon (one, with a shield: only the strong carry both). */
  const heavy = (m: string): Held => (shield ? hold(shield, m, hands('oneHand', ready.boards ?? board, at(m)), { ...guarded, blow: BLOW[as(m)!], shot: 'cast' })
    : hold(null, m, stand(as(m) === 'polearm' ? 'polearm' : as(m) === 'greatflail' ? 'flail' : 'great'), { two: true, blow: BLOW[as(m)!], shot: 'cast' }));
  const melee = (): Held | null => (claws ? { ...hold(claws, claws, stand('claws'), { blow: 'claw', shot: 'cast' }) } : great[0] ? heavy(great[0]) : one[0] ? close(one[0], ready.burdened ? null : one[1] ?? null) : null);

  const [bow] = of(new Set(['bow'])), grown = !!ready.grown && arms.includes(ready.grown);
  if (bow || grown) return load([hold(grown ? null : bow, one[0] ?? null, hands('bow', (WAYS.bow as Stance).hand[0], one[0] ? at(one[0]) : grown ? free : (WAYS.bow as Stance).hand[1]), { shot: 'arm', bow: true, aim: 0, strike: 1, lob: 1, blow: one[0] ? BLOW[as(one[0])!] : 'claw' })], 0, 0);
  if (long && ready.porter) return load([hold(null, long, ready.porter, { slung: true, shot: 'cast' }), hold(null, long, stand('rifle'), { two: true, blow: 'stab', shot: 'shoulder' }),
    hold(null, null, hands('oneHand', { at: [0.1, -0.5, 0.46], way: [0, 0, 1] }, { at: [0.12, -0.42, 0.5], way: [0, 0, 1] }), { shot: 'cast' })], 1, 2);
  if (long) {
    const way = as(long) as 'sniper' | 'rifle' | 'hip' | 'tube', stabs: Carriage = { blow: 'stab', ...(way === 'hip' && { low: true }) };
    const gun = shield ? hold(shield, long, { ...hands('rifle', board), sculpted: false }, { ...guarded, ...stabs, shot: 'arm' })
      : hold(null, long, stand(way === 'sniper' && !kneels ? 'rifle' : way), { two: true, ...stabs, shot: way === 'hip' ? 'hip' : 'shoulder' });
    // (A pistol goes with its blade: that one in the left hand, as when it has no long gun.)
    const pair = ready.slings && !shield && !great[0] && one[0] && as(small[0]) === 'pistol' ? hold(one[0], small[0], hands('pair', second, level), { shot: 'arm', blow: BLOW[as(one[0])!], strike: 0 }) : null;
    const other = pair ?? (claws || great[0] ? melee() : one[0] ? close(one[0], shield || ready.slings ? null : long) : null);
    if (other && ready.slings) return { ...load([other, gun], 1, 0), ...(pair && { pistol: 0 }) };
    return load(other ? [gun, other] : [gun], 0, other ? 1 : 0);
  }
  if (small[0]) {
    const shot: Carriage = as(small[0]) === 'chain' ? { shot: 'cast', fling: 'chain', lob: 1 } : as(small[0]) === 'bomb' ? { shot: 'cast', fling: 'hurl', lob: 1 } : { shot: 'arm' }, right = at(small[0]);
    const gun = (l: string | null, strike?: 0): Held => hold(left ?? l, small[0], hands(l || shield ? 'pair' : 'pistol', shield ? ready.boards ?? board : l ? (HANGING.has(as(l)!) ? hanging : as(l) === 'pistol' ? level : ready.offers ?? second) : ready.cups ?? free, right), { ...guarded, ...shot, blow: strike === 0 ? BLOW[as(l!)!] : 'chop', ...(strike === 0 && { strike }) });
    const other = claws || great[0] || ((shield || ready.burdened) && one[0]) ? melee() : null;
    if (other && as(small[0]) === 'bomb') return load([gun(null), other], 0, 1);
    if (other) return load([other, gun(null)], 1, 0);   // (it is known by its great weapon, or by its blade and shield)
    if (one[0] && !shield) return load([gun(one[0], 0)], 0, 0);
    return load([gun(shield || ready.burdened ? null : small[1] ?? null)], 0, 0);
  }
  if (ready.leans && one[0] && !shield && !great[0]) return load([hold(null, one[0], hands('oneHand', ready.cups ?? free, ready.leans), { shot: 'cast', slung: true }), close(one[0], null)], 1, 1);
  const only = melee() ?? (shield ? hold(shield, null, hands('oneHand', ready.boards ?? board, free), { ...guarded, shot: 'cast' }) : hold(null, null, hands('oneHand', ready.cups ?? free, ready.mighty ? ready.cups! : free), { shot: 'cast', bare: true }));
  return load([only], 0, 0);
}

const SMALL = new Set<Class>(['chain', 'knife', 'grenade']);
/** How much bigger than a man's a weapon is made for a figure. */
export const sizeOf = (load: Load, model: string): number => {
  const c = KIT.get(model)!, r = load.ready, small = r.small ?? 1;
  // (A gun at the hip, for one that grips it as sculpted: its fore grip comes to where that hand is.)
  return (r.big ?? 1) * (c === 'grenade' ? 1.2 : 1) * (c === 'pistol' ? small : SMALL.has(c) || (r.strong && model === 'submachine-gun') ? (1 + small) / 2 : c === 'hip' && r.stances?.hip?.sculpted ? 1.3 : c === 'rifle' && r.stances?.rifle?.sculpted ? 1.25 : 1);
};

/** Which of its holds a beat is done from, 'throw' for what it throws; null: whichever it is in. */
export function drawnFor(load: Load, b: BeatIn): number | 'throw' | null {
  if (b.weapon === 'Grenade' || b.kind === 'Lob') return load.throws ? 'throw' : null;
  if (b.kind === 'Lunge') return (b.weapon === 'Unarmed' && !load.ready.porter) || b.act === 'Charge' ? null : load.melee;
  if (b.kind === 'MuzzleFlash' || b.kind === 'Flame' || b.kind === 'Recoil' || (b.kind === 'Brace' && (b.act === 'Aim' || b.act === 'Reload'))) return b.weapon === 'Rite' && !load.ready.leans ? null : b.weapon === 'Pistol' ? load.pistol ?? load.gun : load.gun;
  return null;
}
