import type { Terrain } from './types';

// What a terrain piece is and what it does, in words: the rules engine's own label for the piece, plus a plain line for each
// effect. Display only; the rules decide (docs/interpretations.md: U8 Difficult, U26 Dangerous, U80-U83 trenches, U133 smoke).
export interface TerrainInfo { title: string; lines: string[] }

// A trench's depth to the quarter inch (1.0, 1.25), as the engine's own words have it (BoardScene.Deep).
const deep = (d: number): string => Number.isInteger(d * 10) ? d.toFixed(1) : d.toFixed(2);

export function describeTerrain(t: Terrain): TerrainInfo {
  const words = t.label.toLowerCase();
  const lines: string[] = [];
  let title: string;
  if (t.raised) {
    title = `${t.bridge ? 'Bridge' : 'Raised ground'}, ${t.height.toFixed(1)}" high`;
    lines.push(t.bridge ? 'Models cross it from its ends and pass under it between its long sides.' : 'Models walk up and down its sides freely.');
  } else if (t.sheer) {
    title = `Hill, ${t.height.toFixed(1)}" high`;
    lines.push('Sheer sides: climbing one is a Risky roll.');
  } else if (t.tower) {
    title = `${t.id.startsWith('wagon') ? 'Wagon' : 'Tower'}, ${t.height.toFixed(1)}" high`;
    lines.push(t.label);
  } else if (t.smoke) {
    title = 'Smoke';
    lines.push(t.label);
  } else if (t.trench || t.depth > 0) {
    title = `${t.fireStep ? 'Fire step' : 'Trench'}, ${deep(t.depth)}" deep`;
    lines.push(t.label);
  } else {
    title = t.platform ? 'Platform' : t.profile === 'low' ? 'Low terrain' : t.profile === 'cover' ? 'Cover' : 'Wall';
    if (t.platform) lines.push('High ground: models can stand on top of it. It blocks sight from the ground.');
    else if (t.profile === 'low') lines.push('No effect on line of sight. Never gives cover.');
    else if (t.profile === 'cover') lines.push('Never blocks line of sight. Can give cover: -1 DICE to Ranged Attacks at a model behind it.');
    else lines.push('Blocks line of sight and can give cover. Models cannot enter it.');
  }
  if (/\bdifficult\b/.test(words)) lines.push('Difficult: every 1" moved through it counts as 2".');
  if (/\bdangerous\b/.test(words)) lines.push('Dangerous: marked on the table, but it has no effect in this build yet.');
  if (/\bimpassable\b/.test(words)) lines.push('Impassable: models cannot move through it.');
  if (t.objective) lines.push(`Objective${t.controller ? `, held by Seat ${t.controller === 'one' ? 'A' : t.controller === 'two' ? 'B' : t.controller}` : ''}: the scenario scores it; the side with more models on it controls it.`);
  if (t.ladders.length) lines.push(`Ladders on the ${t.ladders.map((l) => l.side.toLowerCase()).join(' and ')} side${t.ladders.length > 1 ? 's' : ''}.`);
  return { title, lines };
}
