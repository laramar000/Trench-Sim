import type { Motion } from '../motion';
import { swing } from '../clips';

// Spells and prayers.

/** A spell gathered before its roll: the arm (or both) winds up and is flung forward as the wait ends. One with a gun in its
 *  hands stands as it is. */
export const conjure: Motion = {
  layer: 'act', times: { full: 0.4, land: 0.8, lead: 0.32, tail: 0.4 },
  lay: (m, f) => (under, body) => (body.gun ? under : swing(under, body.clip('shoot'), m, f.t, 1 - (f.walk?.weight ?? 0))),
};
