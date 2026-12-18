// What the page keeps between visits (P4): saved rosters as their file text, and the last play choices.
// Browser storage can be missing or refuse (private windows), so every use falls back to this page's memory.
const memory = new Map<string, string>();

function read(key: string): string | null {
  try { return localStorage.getItem(key) ?? memory.get(key) ?? null; } catch { return memory.get(key) ?? null; }
}

function write(key: string, value: string): void {
  memory.set(key, value);
  try { localStorage.setItem(key, value); } catch { /* kept in memory only */ }
}

export function savedRosters(): Record<string, string> {
  try { return JSON.parse(read('trenches.rosters') ?? '{}') as Record<string, string>; } catch { return {}; }
}

export function saveRoster(name: string, text: string): void {
  const all = savedRosters();
  all[name] = text;
  write('trenches.rosters', JSON.stringify(all));
}

export function deleteRoster(name: string): void {
  const all = savedRosters();
  delete all[name];
  write('trenches.rosters', JSON.stringify(all));
}

export interface PlayChoices { scenario: string; map: string; one: string; two: string }

export function playChoices(): PlayChoices {
  try { return { scenario: 'melee', map: '', one: '', two: '', ...(JSON.parse(read('trenches.play') ?? '{}') as Partial<PlayChoices>) }; } catch { return { scenario: 'melee', map: '', one: '', two: '' }; }
}

export function savePlayChoices(choices: PlayChoices): void {
  write('trenches.play', JSON.stringify(choices));
}

// How fast the battlefield plays what happened: full, fast or off.
export function animationSpeed(): string {
  const v = read('trenches.anim');
  return v === 'fast' || v === 'off' ? v : 'full';
}

export function setAnimationSpeed(speed: string): void { write('trenches.anim', speed); }
