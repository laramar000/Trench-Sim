import * as THREE from 'three';
import type { Scene } from './types';
import type { Coat } from './kit';
import { spread } from './spread';

// The look of a whole table: the land (from the layout alone) and the weather over it (from the match alone), so both players
// and every redraw see the same one. Decoration only: water, snow, mist and ash here are never terrain and hide nothing.

export type ThemeName = 'mud' | 'ash' | 'snow' | 'scorched' | 'flooded';
export type Sky = 'clear' | 'rain' | 'snow' | 'fog';

export interface Theme {
  /** The land with its weather: a different one is a different picture. */
  name: string; land: ThemeName; sky: Sky;
  /** The ground's paint (0..255): the soil, how much it varies by patch, its stones. */
  soil: [number, number, number]; warm: [number, number, number]; stone: [number, number, number];
  /** How wet a spot must be to stand under water (lower: more water), the water's colour, and how smooth it is (0 a mirror). */
  wet: number; water: [number, number, number]; gloss: number;
  /** How much of the ground lies under snow or ash (0..1), and its colour. */
  cover: number; fall: [number, number, number];
  coat: Coat | null;
  /** The kit's own colours are multiplied by this. */
  tone: THREE.Color;
  /** The haze, and the plain backdrop's colour. */
  haze: number; flat: number;
  /** How thick the haze is, and how strong the sun (its share of a dry day's). */
  thick: number; sun: number;
  /** How far the sky is one even grey lid (0: torn cloud, 1: no cloud to be told from another). */
  lid: number;
  /** How far everything shines with wet (0: dry). */
  sheen: number;
  /** High's colour grade: how far plain earth is drained (0..1), what the darks and the lights are multiplied by, and how dark the corners. Team colours, blood, gold and fire keep their own. */
  grade: Grade;
}
export interface Grade { mute: number; dark: [number, number, number]; light: [number, number, number]; corner: number }

const base: Theme = {
  name: 'mud', land: 'mud', sky: 'clear', soil: [86, 64, 43], warm: [26, 18, 8], stone: [54, 50, 43], wet: 0.63, water: [30, 27, 23], gloss: 0.05, cover: 0, fall: [0, 0, 0],
  coat: null, tone: new THREE.Color(1.28, 1.28, 1.28), haze: 0x4a3a2b, flat: 0x382b1f, thick: 0.0078, sun: 1, lid: 0, sheen: 0, grade: { mute: 0.4, dark: [1.06, 1.06, 1.08], light: [1.02, 0.98, 0.9], corner: 0.48 },
};

export const THEMES: Record<ThemeName, Theme> = {
  mud: base,
  ash: { ...base, name: 'ash', land: 'ash', soil: [74, 68, 61], warm: [16, 13, 10], stone: [56, 54, 50], wet: 0.7, cover: 0.46, fall: [80, 76, 70], coat: { tile: 'top_ash', bare: 0.42 },
    tone: new THREE.Color(1.18, 1.17, 1.16), haze: 0x47423c, flat: 0x34302b, grade: { mute: 0.45, dark: [0.92, 0.94, 0.97], light: [1.06, 1.03, 0.97], corner: 0.5 } },
  snow: { ...base, name: 'snow', land: 'snow', sky: 'snow', soil: [70, 57, 44], warm: [18, 14, 10], stone: [62, 61, 60], wet: 0.84, water: [104, 112, 120], gloss: 0.25, cover: 0.76, fall: [138, 144, 153], coat: { tile: 'top_snow', bare: 0.08 },
    tone: new THREE.Color(1.2, 1.22, 1.26), haze: 0x6a6e73, flat: 0x55585c, thick: 0.009, sun: 0.8, lid: 0.65, grade: { mute: 0.3, dark: [0.9, 0.95, 1.04], light: [0.98, 0.98, 0.96], corner: 0.42 } },
  scorched: { ...base, name: 'scorched', land: 'scorched', soil: [54, 45, 38], warm: [32, 15, 6], stone: [38, 34, 31], wet: 0.74, cover: 0.3, fall: [24, 21, 19], coat: { tile: 'top_soot', bare: 0.5 },
    tone: new THREE.Color(1.2, 1.1, 1.02), haze: 0x45291a, flat: 0x331d12, grade: { mute: 0.25, dark: [0.98, 0.92, 0.9], light: [1.1, 1.0, 0.88], corner: 0.52 } },
  flooded: { ...base, name: 'flooded', land: 'flooded', soil: [74, 66, 46], warm: [14, 16, 6], stone: [50, 50, 42], wet: 0.58, water: [30, 34, 26], tone: new THREE.Color(1.16, 1.2, 1.1),
    haze: 0x3d4036, flat: 0x2c2f27, grade: { mute: 0.45, dark: [0.9, 0.97, 0.94], light: [1.04, 1.04, 0.93], corner: 0.5 } },
};

/** A layout's own name: the table's size and every terrain piece's place. Nothing that changes during a match is in it. */
export function layoutOf(scene: Scene): string {
  return `${scene.width}x${scene.depth}|${scene.terrain.map((t) => `${t.id}:${t.profile}${t.height}/${t.depth}${t.smoke ? 's' : ''}:${t.parts.map((r) => `${r.x0},${r.y0},${r.x1},${r.y1}`).join(';')}`).join('|')}`;
}

const made = new Map<string, Theme>();
/** Rain turns any land to mud: darker and shining, water in every hollow, ash washed thin. */
function rained(t: Theme): Theme {
  return { ...t, name: `${t.land} rain`, sky: 'rain', soil: [t.soil[0] * 0.8, t.soil[1] * 0.76, t.soil[2] * 0.74], wet: t.wet - 0.03, water: [52, 54, 54], gloss: 0.04, cover: t.cover * 0.4,
    coat: t.coat && { ...t.coat, bare: 0.8 }, tone: t.tone.clone().multiplyScalar(0.8), haze: 0x3a3b3a, flat: 0x2b2a28, thick: 0.0095, sun: 0.5, lid: 0.4, sheen: 0.45, grade: { mute: 0.42, dark: [1.2, 1.24, 1.3], light: [1.2, 1.18, 1.14], corner: 0.42 } };
}
/** Fog greys the light and the distance; on the table it is only thin wisps (weather.ts). */
function fogged(t: Theme): Theme {
  return { ...t, name: `${t.land} fog`, sky: 'fog', gloss: 0.34, haze: 0x64665f, flat: 0x4c4e49, thick: 0.0105, sun: 0.45, lid: 0.9, sheen: 0.15, grade: { mute: 0.5, dark: [0.96, 0.98, 0.96], light: [1.03, 1.03, 0.97], corner: 0.42 } };
}

/** The weather of a match, from its own name (its seed, or the code both players share): the same for both, on every redraw and
 *  after a rejoin. Nameless tables are dry. */
export function skyOf(match: string): Sky {
  if (!match) return 'clear';
  const at = spread(`weather ${match}`)();
  return at < 0.4 ? 'clear' : at < 0.62 ? 'rain' : at < 0.82 ? 'snow' : 'fog';
}

export function themeOf(scene: Scene, sky: Sky = 'clear'): Theme {
  if (sky === 'snow') return THEMES.snow;
  const at = spread(`theme ${layoutOf(scene)}`)();
  return weathered(THEMES[at < 0.4 ? 'mud' : at < 0.6 ? 'flooded' : at < 0.8 ? 'ash' : 'scorched'], sky);
}

/** A land under a sky (one object each, so the same look is the same theme). */
export function weathered(land: Theme, sky: Sky): Theme {
  if (sky === 'snow') return THEMES.snow;
  if (sky === 'clear') return land;
  const key = `${land.name} ${sky}`;
  let t = made.get(key);
  if (!t) made.set(key, t = sky === 'rain' ? rained(land) : fogged(land));
  return t;
}
