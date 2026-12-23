// Footsteps: where each foot is on the ground while a model moves. A foot that is down stays exactly where it was set down in
// the world, however fast the body goes; the faster it goes, the longer the strides and the shorter each foot is down (a
// walk becomes a run, a run a bounding one). Everything is worked out from how far the body has come. Display only.

const clamp01 = (p: number) => Math.min(1, Math.max(0, p));
const smooth = (p: number) => { const c = clamp01(p); return c * c * (3 - 2 * c); };

export interface Spot { x: number; z: number; yaw: number }
/** A foot now: its place on the ground (under the ankle), how high it is lifted, the heel's lift in degrees (below 0: the
 *  toes'), the way it points, and how flat it is set (0: as sculpted, 1: flat on its sole). */
export interface Foot extends Spot { lift: number; pitch: number; flat: number }

/** The strides of a move of a given length: how many slots (in each, one foot swings) and where they end along the way. */
export interface Strides { length: number; ends: number[]; step: number; hold: number }

/** `step`: the length wished for; `hold`: how far the body may pass over a foot that is down. */
export function strides(length: number, step: number, hold: number): Strides {
  const pairs = Math.max(1, Math.round(length / (2 * step))), slots = pairs * 2;
  // The first and last steps are shorter: it sets off and pulls up.
  const share = Array.from({ length: slots }, (_, i) => (slots > 2 && (i === 0 || i === slots - 1) ? 0.65 : 1)), all = share.reduce((a, b) => a + b, 0);
  const ends = [0];
  for (const s of share) ends.push(ends[ends.length - 1] + s / all * length);
  return { length, ends, step: length / all, hold };
}

/** How many slots have gone by when the body has come this far (3.5: in the middle of the fourth). */
export function slotAt({ ends }: Strides, gone: number): number {
  for (let i = 1; i < ends.length; i++) if (gone <= ends[i]) return i - 1 + (gone - ends[i - 1]) / Math.max(ends[i] - ends[i - 1], 1e-6);
  return ends.length - 1;
}

/** One foot. `turn` 0: it takes the first step, 1: the second. `under`: where it is set down as the body passes over (from
 *  how far along); `first` and `last`: where it stands before and after; `lead`: how far ahead of the body's middle that is. */
export function footAt(s: Strides, gone: number, turn: 0 | 1, under: (along: number) => Spot, first: Spot & { lead: number }, last: Spot & { lead: number }, lift: number): Foot {
  const { ends, length, hold } = s, swings = (ends.length - 1) / 2;
  const early = Math.max(0, (s.step - hold) / 2);
  let from: Spot = first, flatFrom = 0, downSince = -Infinity;
  for (let k = 0; k < swings; k++) {
    const j = turn + 2 * k, final = k === swings - 1;
    let off = Math.max(0, ends[j] - early), on = Math.min(length, ends[j + 1] + early);
    if (k === 0) off = Math.min(off, Math.max(0, first.lead + hold * 0.55));           // never left farther behind than the leg reaches
    if (final) on = Math.max(on, Math.min(length, length + last.lead - hold * 0.55));   // nor set down farther ahead
    const to: Spot = final ? last : under((ends[j + 1] + ends[j + 2]) / 2), flatTo = final ? 0 : 1;
    if (gone < off) {
      // Down. The heel comes up as the body goes past.
      const late = downSince === -Infinity ? (off > 0 ? gone / off : 0) : (gone - downSince) / Math.max(off - downSince, 1e-6);
      return { ...from, lift: 0, pitch: TOE_OFF * smooth((late - 0.5) / 0.5) * (flatFrom || 0.4), flat: flatFrom };
    }
    if (gone < on) {
      const q = (gone - off) / Math.max(on - off, 1e-6), w = smooth(q);
      return {
        x: from.x + (to.x - from.x) * w, z: from.z + (to.z - from.z) * w, yaw: mixYaw(from.yaw, to.yaw, w),
        lift: lift * Math.sin(Math.PI * Math.pow(q, 0.8)), pitch: TOE_OFF * (flatFrom || 0.4) * (1 - smooth(q * 1.5)) - 14 * flatTo * Math.sin(Math.PI * q) * q, flat: flatFrom + (flatTo - flatFrom) * w,
      };
    }
    from = to; flatFrom = flatTo; downSince = on;
  }
  return { ...from, lift: 0, pitch: 0, flat: flatFrom };
}
const TOE_OFF = 42;

/** A foot taking one step from one spot to another in its share of the time (from a to b of 0..1). */
export function stepTo(from: Spot, to: Spot, p: number, a: number, b: number, lift: number): Foot {
  const q = clamp01((p - a) / (b - a)), w = smooth(q);
  return { x: from.x + (to.x - from.x) * w, z: from.z + (to.z - from.z) * w, yaw: mixYaw(from.yaw, to.yaw, w), lift: lift * Math.sin(Math.PI * q), pitch: 14 * Math.sin(Math.PI * q) * (1 - q), flat: 0 };
}

export function mixYaw(a: number, b: number, p: number): number {
  let d = (b - a) % (Math.PI * 2);
  if (d > Math.PI) d -= Math.PI * 2;
  if (d < -Math.PI) d += Math.PI * 2;
  return a + d * p;
}
