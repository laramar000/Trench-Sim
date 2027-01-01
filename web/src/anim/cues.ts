import type { BeatIn } from './types';
import { weaponOf } from './weapons';

// What a beat sounds like and how hard it is felt, on the same clock as the figures: a sound or a jolt comes on the frame a
// blow lands or a shell bursts, never with the wind-up. sound.ts makes the noises, shake.ts moves the camera.

/** A sound of an update: which (sound.ts), and when (seconds from the update). */
export interface Planned { at: number; sound: string; seconds: number }

const weight = (b: Pick<BeatIn, 'size'>) => (b.size >= 1 ? b.size - 1 : 1);
/** What an act sounds like (rites and work are quiet; null: only what it wears moves). */
const ACTS: Record<string, string> = {
  Cast: 'cast', Pray: 'prayer', LayHands: 'prayer', Sanctify: 'bell', Broken: 'gutter', Hexed: 'whisper', Blessed: 'bell', Mended: 'cloth', Warded: 'ward', Bled: 'rain', Scorched: 'scorch', Vanish: 'whisper',
  Driven: 'drag', Fortify: 'spade', SetMine: 'setdown', Defuse: 'click', Ram: 'club', Work: 'drag', Barricade: 'heave', Detonate: 'fuse', Treat: 'cloth', Torture: 'grip', Command: 'call', Guard: 'cloth', Hide: 'cloth', Falter: 'stumble',
};
const STAGED = new Set(['Act', 'DigIn', 'Rally', 'Reach']);
const SHOTS = ['pistol', 'rifle', 'heavy', 'cannon'];

/** The sounds of an update's beats, in order. A shot sounds like the class of its weapon; else the weight of a shot or a blow is the
 *  engine's hit power (size - 1; 0 unknown). A bow (bow) is its string, not a report. swayed: whether a model that is missed goes out of the way of a blow (then nothing is struck). */
export function soundsFor(beats: BeatIn[], k: number, swayed: (model: string) => boolean = () => false, bow: (model: string) => boolean = () => false): Planned[] {
  const flames = new Set(beats.filter((b) => b.kind === 'Flame').map((b) => `${b.model}@${b.start}`));
  const blows = new Set(beats.filter((b) => b.kind === 'Strike').map((b) => b.start.toFixed(3)));
  const out: Planned[] = [];
  const noise = (b: BeatIn): string | null => {
    if (STAGED.has(b.kind)) return ACTS[b.act ?? ''] ?? null;
    if (['Wound', 'Fall', 'Casualty'].includes(b.kind) && (b.act === 'Hexed' || b.act === 'Bled' || b.act === 'Scorched')) return ACTS[b.act];
    switch (b.kind) {
      case 'MuzzleFlash': if (b.weapon === 'Rite') return 'utter'; if (bow(b.model)) return 'bow'; return flames.has(`${b.model}@${b.start}`) ? null : b.weapon ? weaponOf(b.weapon).sound : SHOTS[Math.min(3, weight(b))];
      case 'Flame': return 'flame';
      case 'Brace': return b.act === 'Reload' ? 'load' : b.act === 'Aim' ? 'ready' : ACTS[b.act ?? ''] ?? null;
      case 'Lunge': case 'Lob': return 'swing';
      case 'Strike': return !b.hit ? (swayed(b.model) ? null : 'parry') : b.weapon === 'Unarmed' ? 'flesh' : b.weapon === 'HeavyMelee' || weight(b) >= 2 ? 'club' : 'blade';
      case 'Impact': return 'club';
      case 'HitPuff': if (b.weapon === 'Flamethrower' || b.weapon === 'Grenade' || b.weapon === 'Launcher') return null; return blows.has(b.start.toFixed(3)) ? null : 'flesh';
      case 'DirtPuff': if (b.weapon === 'Flamethrower' || b.weapon === 'Grenade' || b.weapon === 'Launcher') return null; return blows.has(b.start.toFixed(3)) ? null : 'ricochet';
      case 'Explosion': case 'MineBlast': case 'MartyrBlast': return 'blast';
      case 'Glide': return 'steps';
      case 'Fall': return 'fall';
      case 'Casualty': return 'death';
      case 'Gas': return 'gas';
      case 'Fire': return 'fire';
      case 'Shrapnel': return 'parry';
      default: return null;
    }
  };
  for (const b of beats) {
    const sound = noise(b), at = b.start * k, seconds = b.seconds * k;
    if (!sound) continue;
    // Several of the same at once (a volley's blasts) is one louder sound, not a stack.
    if (sound !== 'steps' && out.some((p) => p.sound === sound && Math.abs(p.at - at) < 0.06)) continue;
    out.push({ at, sound, seconds });
  }
  return out;
}

/** How hard a beat jolts the camera as it begins (degrees, seen from close by); 0: not at all. Blasts do; a great weapon that
 *  lands and a charge that strikes home are just felt. */
export function joltOf(b: BeatIn): number {
  if (b.kind === 'Strike') return b.hit ? (b.weapon === 'HeavyMelee' || b.size >= 3 ? 0.16 : 0.09) : 0;
  if (b.kind === 'HitPuff') return b.hit ? 0.08 : 0;
  if (b.kind === 'Impact') return 0.12;
  if (b.kind === 'Casualty') return 0.18;
  return b.kind === 'Explosion' || b.kind === 'MartyrBlast' ? Math.min(0.5, 0.2 + 0.1 * b.size) : b.kind === 'MineBlast' ? 0.3 : 0;
}

/** A hit holds the picture for a split second. Display only: the rules and the dice are already settled. */
export function hitStop(b: BeatIn): boolean {
  return (b.kind === 'HitPuff' && b.hit) || (b.kind === 'Strike' && b.hit) || b.kind === 'Impact' || b.kind === 'Casualty';
}
