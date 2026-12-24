import { V, turn } from '../maths';
import { out, rest, type Clip } from '../pose';
import { aimSide, key, keys, shielded, type Build } from './build';

/** A cast: the arm, or both, wound up (0) and flung forward (1); or, with nothing to raise, a heave of the whole body. */
export function cast(build: Build): Clip {
  const { b } = build, side = aimSide(b), o = out(side);
  if (b.shot === 'none') {
    // Drawn back, then heaved forward.
    const a = rest(), k = rest();
    a.chestQ.copy(turn(-6)); a.hip.z = -0.02; k.chestQ.copy(turn(12)); k.hip.z = 0.035;
    return [{ at: 0, pose: a }, { at: 1, pose: k }];
  }
  const way = (x: number, y: number, z: number) => (b.asIs ? null : V(x, y, z));
  const made = keys(build, [
    key(turn(-7, o * 20), turn(-2, o * 7), V(0, -0.01, -0.025), b.two ? V(-0.22, -0.05, 0.35) : V(0.25, 0.4, 0.05), way(0.1, 1, -0.35), 0),
    key(turn(10, -o * 10), turn(3, -o * 4), V(0, -0.025, 0.05), b.two ? V(-0.15, 0.4, 0.55) : V(-0.1, 0.25, 0.82), way(0, 0.85, 0.5), 1),
  ], side);
  for (const m of made) {
    m.pose.headQ.copy(turn(-2, -o * 6));
    if (b.guard) shielded(m.pose);
  }
  return made;
}
