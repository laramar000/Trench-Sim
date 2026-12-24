import type { Carriage } from './profile';
import type { Side } from './pose';

// What you see is what it carries: which weapon models a figure is given for the battlekit the rules say it has, which of them
// is in which hand, and how it stands to hold them. Display only. The models are in client/assets/weapons/armoury.glb
// (tools/art/make_weapons.py), the bending of the figure to them in regrip.ts.

/** How a weapon is held: a long gun in both hands (a sniper's on one knee), a small gun, or one hand's weapon for close quarters. */
type Class = 'sniper' | 'pistol' | 'club';
/** Kit (its id in the roster) to a model in the armoury and its class. Kit that is not a weapon, or has no model yet, is not here. */
const KIT: Record<string, { model: string; as: Class }> = {
  'sniper-rifle': { model: 'sniper-rifle', as: 'sniper' },
  pistol: { model: 'pistol', as: 'pistol' },
  'trench-club': { model: 'trench-club', as: 'club' },
};
/** The figures that can be armed, by their file: the same one built with empty hands (make_figures.py: "-bare"), and its height in inches as
 *  the catalogue gives heights. The others are drawn as their file has them until they are gone over. */
const READY: Record<string, { file: string; height: number }> = {
  'units/blind-marksman.glb': { file: 'units/blind-marksman-bare.glb', height: 1.2 },
};

type Three = [number, number, number];
/** A fist: where it is, from its shoulder (outward, up, ahead, in arm's lengths), and which way what it holds points (outward, up, ahead). */
export interface Grip { at: Three; way: Three }
/** How it stands with it: on its feet or down on its right knee, the turn of chest and head (degrees of pitch, yaw to its left, roll), the fists. A hand
 *  with no grip of its own (null) is on the same weapon, where that says its other hand goes. */
export interface Stance { kneels?: boolean; chest: Three; head: Three; hand: [Grip | null, Grip | null] }
/** What a figure carries: the models in its left and right hand, what rides its belt, how it stands and how it moves. */
export interface Load { key: string; file: string; height: number; held: [string | null, string | null]; belt: string[]; stance: Stance; carriage: Carriage }

const STANCES = {
  /** On one knee behind a long rifle, the muzzle up and ahead, ready to come to the shoulder. */
  sniper: { kneels: true, chest: [4, -24, 0], head: [2, 20, 0], hand: [null, { at: [-0.12, -0.42, 0.34], way: [-0.16, 0.2, 1] }] },
  /** A pistol levelled from the hip, the club ready beside it. */
  pair: { chest: [3, -8, 0], head: [2, 8, 0], hand: [{ at: [0.16, -0.62, 0.44], way: [0.2, 0.92, 0.42] }, { at: [-0.04, -0.52, 0.56], way: [-0.1, 0.04, 1] }] },
  pistol: { chest: [3, -8, 0], head: [2, 8, 0], hand: [{ at: [0.24, -0.92, 0.12], way: [0, 0, 1] }, { at: [-0.04, -0.52, 0.56], way: [-0.1, 0.04, 1] }] },
  club: { chest: [3, -6, 0], head: [2, 6, 0], hand: [{ at: [0.2, -0.86, 0.26], way: [0, 0, 1] }, { at: [0.12, -0.56, 0.5], way: [0.15, 0.9, 0.42] }] },
} satisfies Record<string, Stance>;

/** What a figure is given for its kit; null: it is drawn as its file has it (not gone over yet, no weapon, or one with no model yet). */
export function loadOf(file: string, arms: readonly string[] | null | undefined): Load | null {
  const bare = READY[file];
  if (!bare || !arms || arms.length === 0 || arms.some((id) => !KIT[id])) return null;
  const kit = arms.map((id) => KIT[id]), first = (as: Class) => kit.find((k) => k.as === as);
  const gun = first('sniper'), pistol = first('pistol'), club = first('club'), key = `${file}|${[...arms].sort().join('+')}`;
  // A long gun takes both hands and the rest rides the belt; a small gun goes in the right hand and leaves the left for a blade.
  const load = (left: string | null, right: string | null, stance: Stance, carriage: Carriage): Load => {
    const spare = kit.map((k) => k.model);
    for (const m of [left, right]) if (m) spare.splice(spare.indexOf(m), 1);
    return { key, ...bare, held: [left, right], belt: spare, stance, carriage };
  };
  if (gun) return load(null, gun.model, STANCES.sniper as Stance, { two: true, blow: 'stab', shot: 'shoulder' });
  if (pistol && club) return load(club.model, pistol.model, STANCES.pair as Stance, { shot: 'arm', strike: 0 as Side, blow: 'chop' });
  if (pistol) return load(null, pistol.model, STANCES.pistol as Stance, { shot: 'arm' });
  return club ? load(null, club.model, STANCES.club as Stance, { shot: 'cast', fling: 'hurl', blow: 'chop' }) : null;
}
