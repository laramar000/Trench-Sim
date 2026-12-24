import type { BeatIn, Live } from './types';
import type { Playing } from './motion';
import { MOTIONS, type MotionName } from './motions/index';
import { FALLS } from './motions/states';

// Which motions a beat of the engine starts. The engine says what happened (kind), what the model was really doing (act) and
// with what (weapon); an "Act" is one that has no beat of its own (a spell, a reload). How a figure carries itself then decides how each looks (profile.ts). A rule is either a list of
// motions or a choice made from the beat; the most exact key wins: "kind:act:weapon", "kind:act", "kind::weapon", "kind".
type Rule = MotionName[] | ((b: BeatIn) => MotionName[]);
const RULES: Record<string, Rule> = {
  Glide: ['travel'],
  Turn: ['face'],
  Lean: ['lean'],
  Lunge: ['strike'],
  'Lunge::HeavyMelee': ['heavy'],
  'Lunge::Unarmed': ['clout'],
  'Lunge:Charge': ['barge'],
  // A blow that fails is turned, taken on the shield or swayed from.
  Strike: (b) => (b.hit ? [] : ['ward']),
  MuzzleFlash: ['shoot'],
  Flame: ['flame'],
  Recoil: ['kick'],
  Lob: ['throws'],
  // (Without a power it is the shock of a charge.)
  Flinch: (b) => [b.size < 1 ? 'shoved' : 'flinch'],
  Wound: (b) => [b.size >= 4 ? 'blasted' : b.size >= 3 ? 'reel' : b.size === 1 ? 'wince' : 'wound'],
  // What it does with its hands and body goes by the act, whichever beat carries it.
  Brace: ['hide'],
  'Brace:Aim': ['aim'],
  'Brace:Reload': ['reload'],
  DigIn: ['digIn'],
  Rally: ['command'],
  Reach: (b) => [helping(b) ? 'tend' : 'bandage'],
  Fall: (b) => [FALLS[b.cause ?? 'none']],
  // (The engine says whether it still stood: one already Down does not get up to fall again.)
  Casualty: (b) => [b.hit ? FALLS[b.cause ?? 'none'] : 'lieStill'],
  Rise: ['rise'],
  'Act:Shaken': ['shaken'],
  'Act:Steadied': ['steadied'],
  'Act:Flee': ['flee'],
  'Act:Victory': ['victory'],
  'Act:Defeat': ['defeat'],
  'Act:Plunge': ['plunge'],
  // The page's own (notice.ts).
  Duck: ['ducks'],
  Glance: ['glances'],
  // An attack that is spoken: no powder, no kick.
  'MuzzleFlash::Rite': ['invoke'],
  'Recoil::Rite': [],
};
/** The motions of the acts (StageCues.cs: StageAct) a beat of its own, or a Brace, DigIn, Rally or Reach, stands for. */
const ACTS: Record<string, Rule> = {
  Hide: ['hide'], Fortify: ['digIn'], SetMine: ['setMine'], Defuse: ['defuse'], Ram: ['ram'], Work: ['work'], Barricade: ['barricade'], Detonate: ['detonate'], Guard: ['guard'],
  Treat: (b) => [helping(b) ? 'tend' : 'bandage'], LayHands: (b) => [helping(b) ? 'layHands' : 'pray'], Torture: ['torture'], Sanctify: ['sanctify'],
  Cast: ['conjure'], Pray: ['pray'], Command: ['command'], Broken: ['broken'], Falter: ['falter'],
  Hexed: ['hexed'], Bled: ['drenched'], Blessed: ['blessed'], Mended: ['mended'], Warded: ['warded'], Vanish: ['vanish'], Driven: ['driven'],
};
const helping = (b: BeatIn): boolean => !!b.other && b.other !== b.model;
const OWN = new Set(['Act', 'Brace', 'DigIn', 'Rally', 'Reach']);

export function motionsFor(b: BeatIn): MotionName[] {
  const rule = RULES[`${b.kind}:${b.act ?? ''}:${b.weapon ?? ''}`] ?? RULES[`${b.kind}:${b.act ?? ''}`] ?? (OWN.has(b.kind) ? ACTS[b.act ?? ''] : undefined) ?? RULES[`${b.kind}::${b.weapon ?? ''}`] ?? RULES[b.kind];
  return typeof rule === 'function' ? rule(b) : rule ?? [];
}

/** The motions a beat starts, on the clock. planned: the beat's length before the page's own slowing; soonest: the first moment
 *  a wind-up may begin (the update's arrival); slow: that slowing. A beat of no length plays beside what follows, in its own time. */
export function direct(b: Live, planned: number, soonest: number, slow: number): Playing[] {
  return motionsFor(b).map((name) => {
    const motion = MOTIONS[name] as Playing['motion'], w = motion.times;
    if (!w) return { motion, beat: b, t0: b.t0, hit: b.t0, t1: b.t1 + (motion.settle ?? 0) * Math.min(1, planned / 0.3) * (b.seconds / Math.max(planned, 1e-6)) };
    if (planned === 0) return { motion, beat: b, hit: b.t0 + w.lead * slow, t0: b.t0, t1: b.t0 + (w.lead + w.tail) * slow };
    // How much shorter than its full length the beat came (Fast, a long update) is how much quicker the rest is.
    const pace = Math.min(1, Math.max(0.35, planned / w.full)) * (b.seconds / Math.max(planned, 1e-6)), hit = b.t0 + b.seconds * w.land;
    return { motion, beat: b, hit, t0: Math.max(soonest, hit - w.lead * pace), t1: hit + w.tail * pace };
  });
}
