import type { Motion } from '../motion';
import { brace, digIn, rally, reach } from './actions';
import { conjure } from './casting';
import { lunge, strike } from './melee';
import { aim, flame, kick, reload, shoot, throws } from './ranged';
import { flinch } from './reactions';
import { fall, lieStill, rise } from './states';
import { face, lean, travel } from './travel';

/** Every motion there is, by name. The bench stages them, the director (director.ts) picks among them. */
export const MOTIONS = { travel, face, lean, lunge, strike, throws, shoot, flame, kick, aim, reload, conjure, flinch, brace, digIn, rally, reach, fall, lieStill, rise } satisfies Record<string, Motion>;
export type MotionName = keyof typeof MOTIONS;
