import type { Carriage } from './profile';
import { across, type Side } from './pose';

// What each class of weapon is like to use, by the class the rules give the attack (Client.Core/StageCues.cs), whatever the
// figure carries. Times are engine seconds, as in Client.Core/Choreography.cs.

/** kick: how hard it throws the firer back, climb: how far the muzzle jumps (1: a rifle), settle: seconds until it is steady
 *  again; rounds and gap: how many it lets off for one attack, and how far apart; bolt: worked by hand after each shot. */
export interface Weapon {
  kick: number; climb: number; settle: number; rounds: number; gap: number; bolt: boolean;
  /** What is seen: the flash's and the smoke's size (1: a rifle), what flies, and what drops out of the breech. */
  flash: number; smoke: number; flies: 'round' | 'pellets' | 'shell'; drops: 'brass' | 'hull' | null;
  /** The sound of one round (sound.ts). */
  sound: string;
}
const rifle: Weapon = { kick: 1, climb: 1, settle: 0.24, rounds: 1, gap: 0, bolt: true, flash: 1, smoke: 1, flies: 'round', drops: 'brass', sound: 'rifle' };
const WEAPONS: Record<string, Weapon> = {
  Rifle: rifle,
  Pistol: { ...rifle, kick: 0.6, climb: 1.2, settle: 0.18, bolt: false, flash: 0.7, smoke: 0.7, sound: 'pistol' },
  Automatic: { ...rifle, kick: 0.5, climb: 0.55, settle: 0.13, rounds: 3, gap: 0.05, bolt: false, flash: 0.8, smoke: 0.7, sound: 'burst' },
  Shotgun: { ...rifle, kick: 1.35, climb: 1.3, settle: 0.32, bolt: false, flash: 1.35, smoke: 1.7, flies: 'pellets', drops: 'hull', sound: 'shotgun' },
  Heavy: { ...rifle, kick: 1.5, climb: 1, settle: 0.36, bolt: false, flash: 1.6, smoke: 1.8, sound: 'heavy' },
  Launcher: { ...rifle, kick: 1.3, climb: 1.4, settle: 0.4, bolt: false, flash: 0.8, smoke: 2.4, flies: 'shell', drops: null, sound: 'launcher' },
};
export const weaponOf = (weapon: string | null | undefined): Weapon => WEAPONS[weapon ?? ''] ?? rifle;

/** How far a gun is thrown off its aim (0..1) so long after the shot: at once, then back to the aim and at rest. */
export function jolt(w: Weapon, after: number): number {
  let most = 0;
  for (let i = 0; i < w.rounds; i++) {
    const t = after - i * w.gap;
    if (t > 0) most = Math.max(most, t < 0.016 ? t / 0.016 : Math.exp(-5 * (t - 0.016) / w.settle) * (1 + 1.5 * (t - 0.016) / w.settle));
  }
  return most;
}

const GUNS = new Set(['Pistol', 'Rifle', 'Automatic', 'Shotgun', 'Heavy', 'Launcher', 'Flamethrower']);
/** The hand that draws a small gun for a shot, for one whose figure shows none but who really fires one (else null: it holds
 *  its gun, has no hand free, or sends what it sends without). */
export function sidearm(b: Carriage, weapon: string | null | undefined): Side | null {
  if (b.armed || !GUNS.has(weapon ?? '') || b.shot === 'shoulder' || b.shot === 'hip' || b.shot === 'arm' || b.gait || b.shot === 'none') return null;
  return b.lob ?? across(b.aim ?? 1);
}
