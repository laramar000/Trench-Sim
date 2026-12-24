// What each class of weapon is like to use, by the class the rules give the attack (Client.Core/StageCues.cs), whatever the
// figure carries.

/** What firing a weapon of each class does to the one who fires: how hard it kicks (1: a rifle). */
export interface Weapon { kick: number }
const WEAPONS: Record<string, Weapon> = {
  Pistol: { kick: 0.7 }, Rifle: { kick: 1 }, Automatic: { kick: 0.8 }, Shotgun: { kick: 1.4 }, Heavy: { kick: 1.5 }, Launcher: { kick: 1.3 },
};
export const weaponOf = (weapon: string | null | undefined): Weapon => WEAPONS[weapon ?? ''] ?? WEAPONS.Rifle;
