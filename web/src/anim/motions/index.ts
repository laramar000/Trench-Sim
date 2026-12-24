import type { Motion } from '../motion';
import { bandage, barricade, defuse, detonate, digIn, guard, hide, ram, setMine, tend, torture, work } from './actions';
import { blessed, broken, command, conjure, drenched, driven, falter, hexed, invoke, layHands, mended, pray, sanctify, vanish, warded } from './casting';
import { defeat, ducks, flee, glances, plunge, shaken, steadied, victory } from './moods';
import { barge, clout, heavy, strike, ward } from './melee';
import { aim, flame, kick, reload, shoot, throws } from './ranged';
import { blasted, flinch, reel, shoved, wince, wound } from './reactions';
import { fallBlade, fallBlast, fallCrush, fallFire, fallGas, fallHeight, fallNone, fallRite, fallShot, lieStill, rise } from './states';
import { face, lean, travel } from './travel';

/** Every motion there is, by name. The bench stages them, the director (director.ts) picks among them. */
export const MOTIONS = { travel, face, lean, strike, heavy, clout, barge, ward, throws, shoot, flame, kick, aim, reload, conjure, flinch, shoved, wince, wound, reel, blasted,
  hide, digIn, setMine, defuse, ram, bandage, tend, torture, work, barricade, detonate, guard,
  pray, command, layHands, sanctify, broken, falter, hexed, drenched, blessed, mended, warded, vanish, driven, invoke,
  fallBlade, fallBlast, fallCrush, fallFire, fallGas, fallHeight, fallNone, fallRite, fallShot, lieStill, rise, shaken, steadied, flee, victory, defeat, ducks, glances, plunge } satisfies Record<string, Motion>;
export type MotionName = keyof typeof MOTIONS;
