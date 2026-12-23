import * as THREE from 'three';
import type { Scene } from './types';
import type { Coat } from './kit';
import { spread } from './spread';

// The look of a whole table: what the ground is, what lies on things and what the haze is. Chosen from the layout alone, so
// both players and every redraw see the same one. Decoration only: water, snow and ash here are never terrain.

export type ThemeName = 'mud' | 'ash' | 'snow' | 'scorched' | 'flooded';

export interface Theme {
  name: ThemeName;
  /** The ground's paint (0..255): the soil, how much it varies by patch, its stones. */
  soil: [number, number, number]; warm: [number, number, number]; stone: [number, number, number];
  /** How wet a spot must be to stand under water (lower: more water), the water's colour, and how smooth it is (0 a mirror). */
  wet: number; water: [number, number, number]; gloss: number;
  /** How much of the ground lies under snow or ash (0..1), and its colour. */
  cover: number; fall: [number, number, number];
  coat: Coat | null;
  /** The kit's own colours are multiplied by this. */
  tone: THREE.Color;
  /** Classic's ground picture is multiplied by this. */
  plain: THREE.Color;
  /** The haze: High's, and the plain backdrop's in Classic. */
  haze: number; flat: number;
  /** The rain (0..1) and whether snow falls in place of ash. */
  rain: boolean; snowfall: boolean;
  /** Fires smoulder on the table's wrecks and ruins. */
  smoulder: number;
}

const base: Theme = {
  name: 'mud', soil: [86, 64, 43], warm: [26, 18, 8], stone: [70, 66, 58], wet: 0.63, water: [30, 27, 23], gloss: 0.05, cover: 0, fall: [0, 0, 0],
  coat: null, tone: new THREE.Color(1.28, 1.28, 1.28), plain: new THREE.Color(1, 1, 1), haze: 0x4a3a2b, flat: 0x382b1f, rain: true, snowfall: false, smoulder: 0.1,
};

export const THEMES: Record<ThemeName, Theme> = {
  mud: base,
  ash: { ...base, name: 'ash', soil: [74, 68, 61], warm: [16, 13, 10], stone: [74, 72, 68], wet: 0.7, cover: 0.42, fall: [116, 111, 103], coat: { tile: 'top_ash', bare: 0.42 },
    tone: new THREE.Color(1.18, 1.17, 1.16), plain: new THREE.Color(1.1, 1.18, 1.3), haze: 0x47423c, flat: 0x34302b, rain: false, smoulder: 0.3 },
  snow: { ...base, name: 'snow', soil: [70, 57, 44], warm: [18, 14, 10], stone: [80, 80, 80], wet: 0.64, water: [70, 80, 88], gloss: 0.2, cover: 0.66, fall: [168, 172, 178], coat: { tile: 'top_snow', bare: 0.3 },
    tone: new THREE.Color(1.2, 1.22, 1.26), plain: new THREE.Color(2, 2.4, 3.1), haze: 0x595c60, flat: 0x45474a, rain: false, snowfall: true, smoulder: 0 },
  scorched: { ...base, name: 'scorched', soil: [47, 39, 33], warm: [30, 14, 6], stone: [54, 49, 45], wet: 0.74, cover: 0.3, fall: [24, 21, 19], coat: { tile: 'top_soot', bare: 0.5 },
    tone: new THREE.Color(1.02, 0.95, 0.88), plain: new THREE.Color(0.55, 0.5, 0.48), haze: 0x45291a, flat: 0x331d12, rain: false, smoulder: 0.6 },
  flooded: { ...base, name: 'flooded', soil: [74, 66, 46], warm: [14, 16, 6], stone: [62, 62, 52], wet: 0.53, water: [30, 34, 26], tone: new THREE.Color(1.16, 1.2, 1.1),
    plain: new THREE.Color(0.8, 0.95, 0.92), haze: 0x3d4036, flat: 0x2c2f27, smoulder: 0 },
};

/** A layout's own name: the table's size and every terrain piece's place. Nothing that changes during a match is in it. */
export function layoutOf(scene: Scene): string {
  return `${scene.width}x${scene.depth}|${scene.terrain.map((t) => `${t.id}:${t.profile}${t.height}/${t.depth}${t.smoke ? 's' : ''}:${t.parts.map((r) => `${r.x0},${r.y0},${r.x1},${r.y1}`).join(';')}`).join('|')}`;
}

export function themeOf(scene: Scene): Theme {
  const at = spread(`theme ${layoutOf(scene)}`)();
  return THEMES[at < 0.34 ? 'mud' : at < 0.52 ? 'flooded' : at < 0.68 ? 'ash' : at < 0.84 ? 'snow' : 'scorched'];
}
