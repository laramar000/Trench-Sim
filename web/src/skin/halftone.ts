import niche from './img/niche.webp';
import { portrait } from '../portraits';

// The poster's look for a figure: its own render cut to flat inks (black, a halftone of brown or red, bone lights) with a
// bone line round it, as tools/art/ui/poster.js does for the menu.
const INK = [23, 17, 13], BONE = [221, 205, 166], RED = [148, 40, 26], MID = [165, 121, 58];
const made = new Map<string, Promise<string | null>>();

function cut(image: HTMLImageElement): string {
  const [W, H] = [image.width, image.height], c = document.createElement('canvas');
  c.width = W; c.height = H;
  const g = c.getContext('2d', { willReadFrequently: true })!;
  g.drawImage(image, 0, 0);
  const D = g.getImageData(0, 0, W, H).data, out = g.createImageData(W, H), O = out.data;
  const solid = (i: number) => D[i * 4 + 3] > 110;
  const light = (i: number) => D[i * 4] * 0.35 + D[i * 4 + 1] * 0.5 + D[i * 4 + 2] * 0.15;
  const tones: number[] = [];
  for (let i = 0; i < W * H; i += 7) if (solid(i)) tones.push(light(i));
  tones.sort((a, b) => a - b);
  const low = tones[(tones.length * 0.45) | 0] ?? 0, high = Math.max(low + 1, tones[(tones.length * 0.86) | 0] ?? 1);
  const ring = Array.from({ length: 12 }, (_v, k) => [Math.round(Math.cos(k / 1.9) * 2.4), Math.round(Math.sin(k / 1.9) * 2.4)]);
  for (let y = 0; y < H; y++) {
    for (let x = 0; x < W; x++) {
      const i = y * W + x;
      let ink: number[] | null = null;
      if (solid(i)) {
        const tone = (light(i) - low) / (high - low), dot = (Math.sin((x + y) * 0.75) * Math.sin((x - y) * 0.75) + 1) / 2;
        const colour = D[i * 4] > D[i * 4 + 1] * 1.45 && D[i * 4] > 70 ? RED : MID;
        ink = tone > 1 ? BONE : tone > 0.52 || tone + (dot - 0.5) * 0.75 > 0.22 ? colour : INK;
      } else if (ring.some(([a, b]) => x + a >= 0 && y + b >= 0 && x + a < W && y + b < H && solid((y + b) * W + x + a))) ink = BONE;
      if (ink) { O[i * 4] = ink[0]; O[i * 4 + 1] = ink[1]; O[i * 4 + 2] = ink[2]; O[i * 4 + 3] = 255; }
    }
  }
  g.putImageData(out, 0, 0);
  return c.toDataURL();
}

/** The figure in the poster's inks, made once; null where the unit has no figure. */
export function poster(unit: string, arms: string[]): Promise<string | null> {
  const key = `${unit}|${arms.join(' ')}`;
  let picture = made.get(key);
  if (!picture) {
    picture = portrait(unit, arms).then((url) => (url ? new Promise<string | null>((done) => {
      const image = new Image();
      image.onload = () => done(cut(image));
      image.onerror = () => done(null);
      image.src = url;
    }) : null));
    made.set(key, picture);
  }
  return picture;
}

const ARCH = 'M3 195V84C3 44 42 18 75 3C108 18 147 44 147 84V195Z';
/** The arched window with its red sky (its clip, #arch, is in index.html); fillPosters puts the figure in it. */
export const nicheSvg = (unit: string, arms: string[]): string => `<svg class="niche" viewBox="0 0 150 198" data-unit="${unit.replace(/"/g, '&quot;')}" data-arms="${arms.join(' ')}" aria-hidden="true">
  <g clip-path="url(#arch)"><image href="${niche}" width="150" height="198" preserveAspectRatio="none"/><image class="figure" x="-40" y="2" width="230" height="307"/></g><path d="${ARCH}" fill="none" stroke="#17110d" stroke-width="5"/></svg>`;

// Pictures arrive after the page is drawn.
export function fillPosters(root: HTMLElement): void {
  root.querySelectorAll<SVGSVGElement>('svg.niche').forEach((svg) => {
    void poster(svg.dataset.unit!, (svg.dataset.arms ?? '').split(' ').filter(Boolean)).then((url) => { if (url) svg.querySelector('.figure')!.setAttribute('href', url); });
  });
}
