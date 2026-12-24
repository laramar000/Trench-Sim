import { J } from '../../rig';
import { turn } from '../maths';
import { rest, type Pose, type Side } from '../pose';
import type { Build } from './build';

// Standing and going: the body over its feet (the feet themselves: gait.ts, feet.ts).

/** A walk under way: phase in steps (half cycles) times pi, a left step ending on every even one; weight fading it in and
 *  out, run 0 (walk) to 1 (charge), and how much of the time both feet are off the ground (0..1). */
export interface Walk { phase: number; weight: number; run: number; flight: number }

// Breathing: the chest swells and settles a little, the head keeps level.
export function breathe({ b, style }: Build, phase: number): Pose {
  const p = rest();
  if (phase === 0) return p;
  const s = Math.sin(phase) * style.breath, float = b.gait === 'float';
  p.chestQ.copy(turn(-1.3 * s, 0.8 * Math.sin(phase * 0.5)));
  p.headQ.copy(turn(1.1 * s, 0.9 * Math.sin(phase * 0.37)));
  p.hip.y = float ? 0.012 * s : 0.004 * s;
  return p;
}

// The stride of the body: the hips rise and fall with the steps and turn with the leading leg, the shoulders turn against
// them, free arms swing. (The feet themselves are set down in the world: gait.ts.)
export function stride(build: Build, { phase, run, flight }: Walk): Pose {
  const { R, axis, arm, style, b } = build, p = rest(), k = b.stride ?? 1, s = Math.sin(phase), c = Math.cos(phase);
  if (b.gait === 'float') {
    p.hipQ.copy(turn(7 + 5 * run, 0, 2.5 * s)); p.chestQ.copy(turn(4, 5 * s)); p.headQ.copy(turn(-8, -4 * s));
    p.hip.y = 0.02 * Math.sin(phase * 2);
    return p;
  }
  const L = build.leg, fours = b.gait === 'fours';
  const hipY = (R(J.HipL).y + R(J.HipR).y) / 2;
  const rise = fours ? 0 : Math.min(0.26, Math.max(-0.05, (0.92 - 0.04 * run) * L - hipY));   // a kneeling or crouching figure gets up to run
  // Walking it is highest over the foot that is down; running it is lowest there and highest in the air.
  p.hip.set(0, rise + L * k * Math.cos(phase * 2) * (-0.018 + (0.04 + 0.1 * flight) * Math.min(1, flight * 3)), 0);
  p.hipQ.copy(turn(fours ? 3 * Math.sin(phase * 2) : 5 + 3 * run, fours ? 0 : -7 * k * c, 2.5 * k * s));
  p.chestQ.copy(turn(fours ? -5 * Math.sin(phase * 2) : 6 + 4 * run + style.lean, fours ? 0 : 15 * k * c * style.sway, -3.5 * k * s));
  p.headQ.copy(turn(fours ? 0 : -8 - 5 * run, fours ? 0 : -8 * k * c, 1 * k * s));
  if (fours) return p;
  for (const i of [0, 1] as Side[]) {
    const fore = i === 0 ? -c : c;   // the arm swings against its own leg
    if (b.two) {
      p.hand[i].q.copy(turn(4 * Math.sin(phase * 2), 0)); p.hand[i].p.set(0, 0.012 * Math.sin(phase * 2 + 1), 0);
    } else {
      const swing = arm[i] * (axis[i] ? 0.1 : 0.3) * k * fore;
      p.hand[i].p.set(0, Math.abs(swing) * 0.35, swing);
      if (b.guard && i === 0) { p.hand[0].p.set(0, 0.05, 0.1); p.hand[0].q.copy(turn(-10)); continue; }
      p.hand[i].q.copy(turn(-14 * k * fore * (axis[i] ? 0.5 : 1), 0));
    }
  }
  return p;
}
