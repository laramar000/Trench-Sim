import type { Mood } from './clips/stand';
import { BLASTS } from './fx';
import type { BeatIn, Unit } from './types';

// What the models that are not in it make of an update: those near a blast flinch from it, those near one of their own who goes down
// look round at him. The engine says nothing of it: it is only show, it moves nobody, and what a model does itself comes first.

/** The spirits an act leaves a model in (null: as ever). */
export const MOODS: Record<string, Mood | null> = { Shaken: 'shaken', Steadied: null, Flee: 'lost', Defeat: 'lost', Victory: 'won' };

/** How far off a blast's edge, and one of its own going down, is noticed (inches). */
const HEARD = 7, SEEN = 7;
const beat = (kind: string, model: string, start: number, at: { x: number; y: number }, size: number): BeatIn => ({ kind, start, seconds: 0, model, other: null, hit: true, path: null, charging: null, from: null, at, size });

export function notices(beats: BeatIn[], units: Unit[]): BeatIn[] {
  const made: BeatIn[] = [], up = units.filter((u) => u.rig && !u.lying && !u.fallen), unit = (id: string) => units.find((u) => u.id === id);
  // Not while it is busy, nor just before: a look round must not run into its own shot. (Its own moods come after.)
  const free = (id: string, from: number, to: number) => ![...beats, ...made].some((b) => b.model === id && b.start < to && b.start + Math.max(b.seconds, 0.35) > from - 0.1) && !beats.some((b) => b.act === 'Flee' && b.model === id);
  for (const b of beats) {
    if (BLASTS.has(b.kind)) {
      const at = b.at ?? unit(b.model);
      if (at) for (const u of up) {
        const far = Math.hypot(u.x - at.x, u.y - at.y) - b.size;
        if (far < HEARD && free(u.id, b.start, b.start + 0.7)) made.push(beat('Duck', u.id, b.start + Math.max(0, far) * 0.012, { x: at.x, y: at.y }, Math.min(1, Math.max(0, 1 - far / HEARD))));
      }
    } else if (b.kind === 'Casualty' || b.kind === 'Fall') {
      const one = unit(b.model);
      if (one) for (const u of up.filter((o) => o.id !== one.id && o.side === one.side).map((o) => ({ o, far: Math.hypot(o.x - one.x, o.y - one.y) })).filter((x) => x.far < SEEN).sort((a, z) => a.far - z.far).slice(0, 3)) {
        const start = b.start + 0.1 + u.far * 0.025;
        if (free(u.o.id, start, start + 0.8)) made.push(beat('Glance', u.o.id, start, { x: one.x, y: one.y }, 1));
      }
    }
  }
  return made;
}
