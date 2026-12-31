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

// The roster open in the builder, kept after every change so closing the page does not drop it.
export function rosterDraft(): string | null { return read('trenches.rosterDraft'); }
export function saveRosterDraft(text: string): void { write('trenches.rosterDraft', text); }
export function clearRosterDraft(): void {
  memory.delete('trenches.rosterDraft');
  try { localStorage.removeItem('trenches.rosterDraft'); } catch { /* nothing kept */ }
}

// Who the match is against: the computer, someone at this screen, or someone online.
export type Against = 'computer' | 'screen' | 'online';
export interface PlayChoices { scenario: string; map: string; one: string; two: string; against: Against; ducats: number; glory: boolean }

export function playChoices(): PlayChoices {
  try {
    const kept = { scenario: 'melee', map: '', one: '', two: '', against: 'computer' as Against, ducats: 700, glory: false, ...(JSON.parse(read('trenches.play') ?? '{}') as Partial<PlayChoices>) };
    // Guns-only games are no longer offered: the same size and game with mixed warbands.
    kept.scenario = kept.scenario.replace(/^ranged(?=-|$)/, 'melee');
    return kept;
  } catch { return { scenario: 'melee', map: '', one: '', two: '', against: 'computer', ducats: 700, glory: false }; }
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

// Online (P8): the server's address, the code last typed and the roster chosen for "You play".
export interface OnlineChoices { url: string; roster: string; code: string; ducats: number; glory: boolean }

export function onlineChoices(): OnlineChoices {
  const base = { url: 'ws://localhost:5080/match', roster: '', code: '', ducats: 700, glory: false };
  try { return { ...base, ...(JSON.parse(read('trenches.online') ?? '{}') as Partial<OnlineChoices>) }; } catch { return base; }
}

export function saveOnlineChoices(choices: OnlineChoices): void {
  write('trenches.online', JSON.stringify(choices));
}

// Online (P8): the seat of the match being played, so closing the page does not lose it. The seat's token is a secret
// kept only here; the engine asks for it to be saved (trenchSeat) before the server stops accepting the old one.
export interface SavedSeat { server: string; code: string; matchId: string; seat: string; token: string }

export function savedSeat(): SavedSeat | null {
  try {
    const seat = JSON.parse(localStorage.getItem('trenches.seat') ?? 'null') as Partial<SavedSeat> | null;
    return seat && seat.server && seat.code && seat.matchId && seat.seat && seat.token ? seat as SavedSeat : null;
  } catch { return null; }
}

// "ok" only when the seat is really stored (not just kept in memory).
export function storeSeat(seat: SavedSeat): string {
  try { localStorage.setItem('trenches.seat', JSON.stringify(seat)); return 'ok'; } catch { return 'no'; }
}

export function forgetSeat(matchId?: string, seat?: string): void {
  try {
    const now = savedSeat();
    if (!now || ((matchId === undefined || now.matchId === matchId) && (seat === undefined || now.seat === seat))) localStorage.removeItem('trenches.seat');
  } catch { /* nothing kept */ }
}

// Text size and high contrast (the Godot client's accessibility settings), kept between visits.
export function textScale(): number { const v = Number(read('trenches.text')); return [1, 1.25, 1.5].includes(v) ? v : 1; }
export function setTextScale(v: number): void { write('trenches.text', String(v)); }
export function highContrast(): boolean { return read('trenches.contrast') === '1'; }
export function setHighContrast(on: boolean): void { write('trenches.contrast', on ? '1' : '0'); }

// Interface scale (buttons and panels, apart from the text size) and sound (off unless turned on), kept between visits.
export function interfaceScale(): number { const v = Number(read('trenches.scale')); return [1, 1.25, 1.5].includes(v) ? v : 1; }
export function setInterfaceScale(v: number): void { write('trenches.scale', String(v)); }
export function soundOn(): boolean { return read('trenches.sound') === '1'; }
export function setSoundOn(on: boolean): void { write('trenches.sound', on ? '1' : '0'); }

// Graphics: High or Classic. Until the player chooses: High on a computer with a graphics chip, Classic on a phone or where
// the browser draws in software.
export const highGraphics = (): boolean => {
  const chosen = read('trenches.graphics');
  if (chosen) return chosen === 'high';
  if (window.matchMedia('(pointer: coarse)').matches) return false;
  const gl = document.createElement('canvas').getContext('webgl2');
  const info = gl?.getExtension('WEBGL_debug_renderer_info');
  const chip = info ? String(gl!.getParameter(info.UNMASKED_RENDERER_WEBGL)) : '';
  gl?.getExtension('WEBGL_lose_context')?.loseContext();
  return !!gl && !/swiftshader|llvmpipe|software/i.test(chip);
};
// Weather (rain, snow, fog, and the smoke beyond the table): on unless the player turns it off.
export const weatherOn = (): boolean => read('trenches.weather') !== 'off';
export const setWeatherOn = (on: boolean): void => write('trenches.weather', on ? 'on' : 'off');
export const setHighGraphics = (on: boolean): void => write('trenches.graphics', on ? 'high' : 'classic');

// Campaigns, each as the engine's own text (docs/campaign.md), by a key of the page's.
export function savedCampaigns(): Record<string, string> {
  try { return JSON.parse(read('trenches.campaigns') ?? '{}') as Record<string, string>; } catch { return {}; }
}
export function saveCampaign(key: string, text: string | null): void {
  const all = savedCampaigns();
  if (text === null) delete all[key]; else all[key] = text;
  write('trenches.campaigns', JSON.stringify(all));
}
