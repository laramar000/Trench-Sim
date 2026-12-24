import type { Motion } from '../motion';
import { brace, digIn, rally, reach } from './actions';
import { flame, kick, lunge, shoot, strike, throws } from './attacks';
import { conjure } from './casting';
import { flinch } from './reactions';
import { fall, lieStill, rise } from './states';
import { face, lean, travel } from './travel';

/** Every motion there is, by name. The bench stages them, the director (director.ts) picks among them. */
export const MOTIONS = { travel, face, lean, lunge, strike, throws, shoot, flame, kick, conjure, flinch, brace, digIn, rally, reach, fall, lieStill, rise } satisfies Record<string, Motion>;
export type MotionName = keyof typeof MOTIONS;
