/** Something a figure does now and then as it stands (clips/stand.ts). */
export type Fidget = 'scan' | 'heft' | 'inspect' | 'roll' | 'bow' | 'twitch' | 'peer' | 'flex' | 'sway' | 'shake' | 'sniff' | 'paw' | 'shudder';

/** A faction's bearing, as shares of the usual: how deep it breathes, how much its shoulders swing as it goes, and degrees it
 *  leans forward on the move. And standing: how it holds its trunk and its head (degrees, forward positive), how far its weight
 *  goes over, how much of the time it is up to something, and what it does by choice (else what goes with what it holds). */
export interface Style { breath: number; sway: number; lean: number; stoop: number; chin: number; shift: number; restless: number; habits: Fidget[] }

export const usual: Style = { breath: 1, sway: 1, lean: 0, stoop: 0, chin: 0, shift: 1, restless: 1, habits: [] };
export const STYLES = {
  // Drilled: upright, still, and it looks after its weapon.
  principality: { ...usual, stoop: -2, chin: -1, shift: 0.75, habits: ['scan', 'inspect'] },
  // Worn and devout: bent a little under it all, the head down, and down further in prayer.
  pilgrims: { ...usual, breath: 1.15, stoop: 4, chin: 6, habits: ['bow', 'roll'] },
  // Poised: the weight on one hip, the chin up.
  sultanate: { ...usual, breath: 0.85, stoop: -3, chin: -4, shift: 1.35, restless: 0.8, habits: ['scan', 'flex'] },
  // On the hunt: low, the chin up, hardly breathing (the Sultanate's Assassin).
  stalking: { ...usual, breath: 0.7, lean: 4, stoop: 2, chin: -5, restless: 0.8, habits: ['scan', 'peer'] },
  // Never at rest: hunched, the head thrust out, starting at nothing.
  heretics: { ...usual, breath: 1.35, sway: 1.1, stoop: 6, chin: -5, restless: 1.6, habits: ['twitch', 'peer'] },
  // Slack, swaying to something nobody else hears.
  cult: { ...usual, breath: 0.9, sway: 1.15, stoop: 3, chin: 4, shift: 1.4, habits: ['sway', 'twitch'] },
  // Proud: the chest out, slow, and in no hurry to look at anyone.
  court: { ...usual, breath: 1.1, sway: 0.9, stoop: -4, chin: -3, restless: 0.7, habits: ['flex', 'heft'] },
  none: usual,
} satisfies Record<string, Style>;
