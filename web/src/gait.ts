// Footsteps: where each foot is on the ground while a model moves. A foot that is down stays exactly where it was set down in
// the world, however fast the body goes. Steps keep an even beat in time, so they are short while the model gathers speed and
// pulls up and long between; the faster it goes, the shorter each foot is down (a walk becomes a run). Display only.

const clamp01 = (p: number) => Math.min(1, Math.max(0, p));
const smooth = (p: number) => { const c = clamp01(p); return c * c * (3 - 2 * c); };

export interface Spot { x: number; z: number; yaw: number; /** The ground's height there, over the model's own. */ h?: number; /** How flat a foot stands on it. */ set?: number }
/** A foot now: its place on the ground (under the ankle), how high it is lifted, the heel's lift in degrees (below 0: the
 *  toes'), the way it points, and how flat it is set (0: as sculpted, 1: flat on its sole). */
export interface Foot extends Spot { lift: number; pitch: number; flat: number }

/** The steps of a move: how many (in each, one foot swings), how far the body has come after so many of them (3.5: in the
 *  middle of the fourth), and by how much of a step a swing is longer than its own step at either end (above 0 both feet are
 *  off the ground for a moment: a run; below 0 both are down: a walk). */
export interface Steps { n: number; far: (u: number) => number; over: number }

/** step: a step at full speed (inches); hold: how far the body may pass over a foot that is down. */
export const overlap = (step: number, hold: number): number => Math.min(0.38, Math.max(-0.16, (1 - hold / Math.max(step, 1e-6)) / 2));

/** How a foot is picked up: how high, how far the heel comes up behind, and how much the toes point up as it lands (degrees). */
export interface Swing { lift: number; heel: number; toe: number; /** Drawn up from the ground, not snatched off it (1: a beast's long leg), and set down as gently too (2). */ soft?: 1 | 2 }

/** One foot, u steps in. `turn` 0: it takes the first step, 1: the second. `under`: where it is set down when the body is so
 *  far along; `first` and `last`: where it stands before and after. */
export function footAt({ n, far, over }: Steps, u: number, turn: 0 | 1, under: (along: number) => Spot, first: Spot, last: Spot, swing: Swing): Foot {
  let from: Spot = first, flat = first.set ?? 0, down = 0;
  for (let j: number = turn; j < n; j += 2) {
    const final = j + 2 >= n, off = Math.max(0, j - over), on = Math.min(n, j + 1 + over), next = Math.min(n, j + 2 - over);
    // Set down a little ahead of the body, and left when it is somewhat farther behind.
    const a = far(on), to = final ? last : under(a + (far(next) - a) * 0.44), flatTo = final ? 0 : 1;
    if (u < off) return { ...from, lift: 0, pitch: swing.heel * 0.62 * smooth(((u - down) / Math.max(off - down, 1e-6) - 0.45) / 0.55) * (flat || 0.4), flat };
    if (u < on) {
      const q = (u - off) / Math.max(on - off, 1e-6), w = smooth(q * 0.94 + 0.06 * q * q), up = swing.soft ? Math.sin(Math.PI * Math.pow(q, 0.85)) * smooth(q / 0.3) * (swing.soft === 2 ? smooth((1 - q) / 0.35) : 1) : Math.sin(Math.PI * Math.pow(q, 0.72)), h = (from.h ?? 0) + ((to.h ?? 0) - (from.h ?? 0)) * smooth(q * 1.6), uphill = Math.max(0.3, 1 - Math.max(0, (to.h ?? 0) - (from.h ?? 0)) / Math.max(swing.lift, 1e-6));   // (the rise is lift enough)
      // The heel goes on up behind for the first third, comes down as the knee passes, and the foot reaches for the ground.
      const heel = swing.heel * (flat || 0.4) * (0.62 + 0.38 * Math.sin(Math.PI * clamp01(q / 0.6))) * (1 - smooth((q - 0.18) / 0.5)) * (0.5 + 0.5 * uphill);
      return { x: from.x + (to.x - from.x) * w, z: from.z + (to.z - from.z) * w, yaw: mixYaw(from.yaw, to.yaw, w), h, lift: swing.lift * up * uphill * (final && n > 2 ? 0.7 : 1) + 0.12 * Math.abs((to.h ?? 0) - (from.h ?? 0)) * up,
        pitch: heel - swing.toe * flatTo * Math.sin(Math.PI * clamp01((q - 0.5) / 0.5) * 0.75), flat: flat + (flatTo - flat) * w };
    }
    from = to; flat = flatTo; down = on;
  }
  return { ...from, lift: 0, pitch: 0, flat };
}

/** A foot taking one step from one spot to another in its share of the time (from a to b of 0..1). */
export function stepTo(from: Spot, to: Spot, p: number, a: number, b: number, lift: number): Foot {
  const q = clamp01((p - a) / (b - a)), w = smooth(q);
  return { x: from.x + (to.x - from.x) * w, z: from.z + (to.z - from.z) * w, yaw: mixYaw(from.yaw, to.yaw, w), lift: lift * Math.sin(Math.PI * q), pitch: 14 * Math.sin(Math.PI * q) * (1 - q), flat: 0 };
}

export function mixYaw(a: number, b: number, p: number): number { return a + between(a, b) * p; }
/** The shortest way round from one facing to another (-pi to pi). */
export function between(a: number, b: number): number {
  const d = (b - a) % (Math.PI * 2);
  return d > Math.PI ? d - Math.PI * 2 : d < -Math.PI ? d + Math.PI * 2 : d;
}
