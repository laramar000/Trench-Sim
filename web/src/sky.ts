import * as THREE from 'three';
import { RGBELoader } from 'three/examples/jsm/loaders/RGBELoader.js';
import { SUN } from './high';

// The photographed sky for High graphics (web/art/README.md): turned so its bright side is where the shadow sun stands,
// graded dark and brown, and faded into the haze at the horizon. One picture to look at, one (brighter, with the ground
// under it) to light and mirror by.

/** Where the photograph's brightest cloud is, as a fraction across it. */
const BRIGHT_AT = 0.467;

export interface Sky { environment: THREE.Texture; background: THREE.Texture; /** Grades the sky to look at for another table's haze (theme.ts); `even`: 0 for torn cloud, 1 for one grey lid. */ haze(colour: THREE.Color, even: number): void }

export async function photographedSky(renderer: THREE.WebGLRenderer, url: string): Promise<Sky> {
  const reply = await fetch(url);
  if (!reply.ok) throw new Error(`${url}: ${reply.status}`);
  const file = new RGBELoader().setDataType(THREE.FloatType).parse(await reply.arrayBuffer()) as { data: Float32Array; width: number; height: number };
  const { data, width: w, height: h } = file;

  const lum = (i: number) => data[i] * 0.2126 + data[i + 1] * 0.7152 + data[i + 2] * 0.0722;
  // The sky's own average brightness (rows near the top cover little of the dome, so they count for less).
  let sum = 0, weight = 0;
  for (let y = 0; y < h / 2; y++) {
    const area = Math.sin(((y + 0.5) / h) * Math.PI);
    for (let x = 0; x < w; x++) { sum += lum((y * w + x) * 4) * area; weight += area; }
  }
  const mean = sum / weight;

  const seen = new Uint16Array(w * h * 4), clouds = new Float32Array(w * h), light = new Float32Array(w * h * 4);
  const turn = BRIGHT_AT - (Math.atan2(SUN.z, SUN.x) / (Math.PI * 2) + 0.5);
  const d = new THREE.Vector3(), smooth = THREE.MathUtils.smoothstep, mix = THREE.MathUtils.lerp;
  const low = [0.62, 0.52, 0.40], top = [0.46, 0.52, 0.64], ground = [0.16, 0.11, 0.07];
  for (let y = 0; y < h; y++) {
    // Row 0 of this picture is straight down (the file's row 0 is straight up).
    const lat = ((y + 0.5) / h - 0.5) * Math.PI, from = h - 1 - y;
    for (let x = 0; x < w; x++) {
      const u = (x + 0.5) / w, lon = (u - 0.5) * Math.PI * 2;
      const at = (from * w + Math.floor((((u + turn) % 1) + 1) % 1 * w)) * 4;
      const cloud = lum(at) / mean, i = (y * w + x) * 4;
      d.set(Math.cos(lat) * Math.cos(lon), Math.sin(lat), Math.cos(lat) * Math.sin(lon));
      const s = Math.max(0, d.dot(SUN)), sun = Math.pow(s, 600) * 12 + Math.pow(s, 12) * 0.35;
      const up = Math.sqrt(Math.max(0, d.y)), below = smooth(-d.y, 0, 0.25);
      clouds[y * w + x] = Math.pow(cloud, 2.2);
      for (let k = 0; k < 3; k++) light[i + k] = mix(cloud * mix(low[k], top[k], up), ground[k], below) + (d.y > 0 ? sun * [1, 0.85, 0.62][k] : 0);
      light[i + 3] = 1;
    }
  }

  // To look at: cloud contrast raised, the haze's own shade low down and ashen higher, gone into the haze at the horizon.
  const half = THREE.DataUtils.toHalfFloat, background = new THREE.DataTexture(seen, w, h, THREE.RGBAFormat, THREE.HalfFloatType);
  background.mapping = THREE.EquirectangularReflectionMapping;
  background.magFilter = background.minFilter = THREE.LinearFilter;
  const haze = (colour: THREE.Color, even: number) => {
    const mist = [colour.r, colour.g, colour.b];
    for (let y = 0; y < h; y++) {
      const lat = ((y + 0.5) / h - 0.5) * Math.PI, up = Math.sqrt(Math.max(0, Math.sin(lat))), clear = smooth(lat, 0.01, 0.3);
      const shade = [0, 1, 2].map((k) => mix(mist[k] * 2.95, mix([0.13, 0.125, 0.13][k], mist[k] * 1.7, even), up) * clear), base = mist.map((m) => m * (1 - clear));
      for (let x = 0; x < w; x++) {
        const i = (y * w + x) * 4, dark = mix(clouds[y * w + x], 0.5, even * 0.85);
        for (let k = 0; k < 3; k++) seen[i + k] = half(base[k] + dark * shade[k]);
        seen[i + 3] = 15360;                                       // 1
      }
    }
    background.dispose();       // or the renderer keeps the cube it made of the last grading
    background.needsUpdate = true;
  };

  const picture = (pixels: Float32Array) => {
    const half = new Uint16Array(pixels.length);
    for (let i = 0; i < pixels.length; i++) half[i] = THREE.DataUtils.toHalfFloat(Math.min(pixels[i], 60000));
    const t = new THREE.DataTexture(half, w, h, THREE.RGBAFormat, THREE.HalfFloatType);
    t.mapping = THREE.EquirectangularReflectionMapping;
    t.magFilter = t.minFilter = THREE.LinearFilter;
    t.needsUpdate = true;
    return t;
  };
  const lit = picture(light), pmrem = new THREE.PMREMGenerator(renderer);
  const environment = pmrem.fromEquirectangular(lit).texture;
  pmrem.dispose();
  lit.dispose();
  return { environment, background, haze };
}
