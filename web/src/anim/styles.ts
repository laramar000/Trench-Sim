/** A faction's bearing, as shares of the usual: how deep it breathes, how much its shoulders swing as it goes, and degrees it
 *  leans forward on the move. */
export interface Style { breath: number; sway: number; lean: number }

export const usual: Style = { breath: 1, sway: 1, lean: 0 };
export const STYLES = {
  // Every faction still moves alike: these are the dials for telling them apart (docs/animation-suite.md, phase 2).
  principality: usual, pilgrims: usual, sultanate: usual, heretics: usual, cult: usual, court: usual, none: usual,
} satisfies Record<string, Style>;
