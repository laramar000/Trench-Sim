import * as THREE from 'three';
import { worn } from './noise';
import { spread } from './spread';
import { THEMES, type Theme } from './theme';

// The High graphics ground: churned mud with wheel ruts, boot prints, stones and standing water, painted in code at the
// same square-texel density as the rest of the art. Puddles are smooth and dark, so they mirror the sky. Decoration
// only: nothing here is read by any rule, and a puddle is not terrain.

export interface Mud {
  map: THREE.Texture; rough: THREE.Texture | null; normal: THREE.Texture | null;
  /** Some places under water, as shares of the picture's width and depth (x, y, x, y...). */
  pools: number[];
}

const PER_INCH = 22;
const made = new Map<string, Mud>();

/** Clods and cracks (client/assets/ground/relief.png, eight inches a side), as heights about 0; without it the mud is only softer. */
let relief: { data: Float32Array; size: number } | null = null;
export function setRelief(image: CanvasImageSource & { width: number }): void {
  if (relief) return;
  const c = document.createElement('canvas'), size = c.width = c.height = image.width, ctx = c.getContext('2d')!;
  ctx.drawImage(image, 0, 0);
  const px = ctx.getImageData(0, 0, size, size).data;
  relief = { size, data: Float32Array.from({ length: size * size }, (_, i) => px[i * 4] / 255 - 0.5) };
  for (const old of made.values()) { old.map.dispose(); old.rough?.dispose(); old.normal?.dispose(); }
  made.clear();
}

/** Smooth noise 0..1 on a lattice that repeats after `px` x `py` cells, so a tile built from it has no seam. */
function lattice(roll: () => number, px: number, py: number): (x: number, y: number) => number {
  const v = Float32Array.from({ length: px * py }, roll);
  const at = (x: number, y: number) => v[((y % py) + py) % py * px + ((x % px) + px) % px];
  return (x, y) => {
    const x0 = Math.floor(x), y0 = Math.floor(y), tx = x - x0, ty = y - y0;
    const sx = tx * tx * (3 - 2 * tx), sy = ty * ty * (3 - 2 * ty);
    const a = at(x0, y0) + (at(x0 + 1, y0) - at(x0, y0)) * sx, b = at(x0, y0 + 1) + (at(x0 + 1, y0 + 1) - at(x0, y0 + 1)) * sx;
    return a + (b - a) * sy;
  };
}

const smooth = (a: number, b: number, v: number) => { const t = Math.min(1, Math.max(0, (v - a) / (b - a))); return t * t * (3 - 2 * t); };

/** A mud picture `width` x `depth` inches. With `tile` it repeats without a seam and has no ruts (for the land round the table). `plain`: for
 *  Classic, coarser and the painting alone, the sky painted into its puddles. */
export function mud(width: number, depth: number, tile = false, theme: Theme = THEMES.mud, plain = false): Mud {
  const key = `${width}x${depth}${tile ? 't' : ''}${plain ? 'p' : ''}${theme === THEMES.mud ? '' : ` ${theme.name}`}`;
  const kept = made.get(key);
  if (kept) return kept;
  if (made.size > 6) { for (const old of made.values()) { old.map.dispose(); old.rough?.dispose(); old.normal?.dispose(); } made.clear(); }
  const roll = spread(`mud-${key}`);
  const fine_ = plain ? 14 : PER_INCH, w = Math.min(1280, Math.round(width * fine_)), h = Math.min(1280, Math.round(depth * fine_));
  const height = new Float32Array(w * h), water = new Float32Array(w * h);
  // Noise in inches: cells of the given size, repeating over the whole picture.
  const octave = (cell: number) => {
    const nx = Math.max(1, Math.round(width / cell)), ny = Math.max(1, Math.round(depth / cell)), n = lattice(roll, nx, ny);
    return (x: number, y: number) => n((x / w) * nx, (y / h) * ny);
  };
  const big = octave(9), mid = octave(3), small = octave(0.8), fine = octave(0.22), pool = octave(theme.sky === 'rain' ? 3.2 : 5), poolEdge = octave(theme.sky === 'rain' ? 0.9 : 1.3);
  for (let y = 0; y < h; y++) {
    for (let x = 0; x < w; x++) {
      const i = y * w + x;
      height[i] = big(x, y) * 0.34 + mid(x, y) * 0.3 + small(x, y) * 0.24 + fine(x, y) * 0.12;
      // (Fainter in some patches than in others, and by table inches whatever the picture's own fineness.)
      if (relief) height[i] += relief.data[Math.floor(y / fine_ * PER_INCH) % relief.size * relief.size + Math.floor(x / fine_ * PER_INCH) % relief.size] * (0.12 + 0.34 * mid(x, y));
    }
  }
  const dent = (cx: number, cy: number, rx: number, ry: number, turn: number, down: number) => {
    const r = Math.ceil(Math.max(rx, ry)), c = Math.cos(turn), s = Math.sin(turn);
    for (let dy = -r; dy <= r; dy++) {
      for (let dx = -r; dx <= r; dx++) {
        const u = (dx * c + dy * s) / rx, v = (-dx * s + dy * c) / ry, d = u * u + v * v;
        if (d >= 1) continue;
        const x = (Math.round(cx) + dx + w) % w, y = (Math.round(cy) + dy + h) % h;
        height[y * w + x] += down * (d < 0.6 ? 1 : (1 - d) / 0.4);
      }
    }
  };
  if (!tile) {
    // Wheel ruts: pairs of grooves that wander across the table, with a ridge of thrown mud beside each.
    for (let k = 0; k < 3; k++) {
      const across = roll() < 0.5, wander = lattice(roll, 6, 1);
      const base = (0.18 + 0.64 * roll()) * (across ? h : w), length = across ? w : h;
      for (let t = 0; t < length; t += 2) {
        const mid2 = base + (wander((t / length) * 6, 0) - 0.5) * 7 * PER_INCH;
        for (const side of [-0.75, 0.75]) {
          const o = mid2 + side * PER_INCH;
          const x = across ? t : o, y = across ? o : t;
          if (x < 0 || y < 0 || x >= w || y >= h) continue;
          dent(x, y, 5, 5, 0, -0.022);
          for (const lip of [-8, 8]) dent(across ? x : x + lip, across ? y + lip : y, 3, 3, 0, 0.006);
        }
      }
    }
    // Boot prints in short trails, and loose stones.
    for (let k = 0; k < (width * depth) / 40; k++) {
      let x = roll() * w, y = roll() * h;
      const way = roll() * Math.PI * 2;
      for (let step = 0; step < 6; step++) {
        const side = step % 2 ? 0.16 : -0.16;
        dent(x + Math.cos(way + Math.PI / 2) * side * PER_INCH, y + Math.sin(way + Math.PI / 2) * side * PER_INCH, 0.19 * PER_INCH, 0.09 * PER_INCH, way, -0.07);
        x += Math.cos(way) * 0.55 * PER_INCH; y += Math.sin(way) * 0.55 * PER_INCH;
      }
    }
  }
  const stone = new Uint8Array(w * h);
  for (let k = 0; k < width * depth * 0.45; k++) {
    // Lopsided pebbles, a few texels across: a small round one would be a plus sign.
    const x = Math.floor(roll() * w), y = Math.floor(roll() * h), wide = 0.8 + roll() * roll() * 2.6, deep = wide * (0.5 + 0.4 * roll()), ox = roll() - 0.5, oy = roll() - 0.5, r = Math.ceil(wide);
    for (let dy = -r; dy <= r; dy++) for (let dx = -r; dx <= r; dx++) {
      const off = ((dx + ox) / wide) ** 2 + ((dy + oy + dx * 0.3) / deep) ** 2;
      if (off > 1) continue;
      const i = ((y + dy + h) % h) * w + ((x + dx + w) % w);
      stone[i] = 1; height[i] += 0.04 * (1 - off * 0.8);
    }
  }
  // Water stands where the ground is low inside the wet patches.
  for (let y = 0; y < h; y++) {
    for (let x = 0; x < w; x++) {
      const i = y * w + x;
      const wet = pool(x, y) * 0.78 + poolEdge(x, y) * 0.22 + (0.52 - height[i]) * 0.45;
      water[i] = smooth(theme.wet, theme.wet + 0.04, wet);
    }
  }
  const canvas = (paint: (i: number, out: Uint8ClampedArray, o: number, x: number, y: number) => void) => {
    const c = document.createElement('canvas');
    c.width = w; c.height = h;
    const ctx = c.getContext('2d')!, img = ctx.createImageData(w, h);
    for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) { const i = y * w + x; img.data[i * 4 + 3] = 255; paint(i, img.data, i * 4, x, y); }
    ctx.putImageData(img, 0, 0);
    const t = new THREE.CanvasTexture(c);
    t.wrapS = t.wrapT = THREE.RepeatWrapping;
    t.anisotropy = 8;
    return t;
  };
  const tint = octave(6), speck = octave(0.09), lie = octave(4), lieEdge = octave(0.7);
  // Snow, ash or soot lies in drifts: thick in some patches, trodden through in others, never on open water.
  const fallen = (i: number, x: number, y: number) => theme.cover ? smooth(1 - theme.cover - 0.1, 1 - theme.cover + 0.12, (theme.land === 'snow' ? lie(x, y) * 0.3 + lieEdge(x, y) * 0.34 + speck(x, y) * 0.06 + height[i] * 0.72 - 0.16 : lie(x, y) * 0.5 + lieEdge(x, y) * 0.22 + height[i] * 0.62 - 0.12)) * (1 - water[i]) : 0;
  const map = canvas((i, out, o, x, y) => {
    const v = 0.58 + (height[i] - 0.5) * 0.9 + (speck(x, y) - 0.5) * 0.35, warm = tint(x, y);
    // Three muds (umber, ochre clay, grey silt), mixed by patch, darkened as they get wet, then stepped like a painted picture.
    let r = (theme.soil[0] + theme.warm[0] * warm) * v + 8, g = (theme.soil[1] + theme.warm[1] * warm) * v + 7, b = (theme.soil[2] + theme.warm[2] * warm) * v + 6;
    if (stone[i]) { r = r * 0.35 + theme.stone[0] * (0.4 + 0.6 * v); g = g * 0.35 + theme.stone[1] * (0.4 + 0.6 * v); b = b * 0.35 + theme.stone[2] * (0.4 + 0.6 * v); }
    const damp = smooth(0.55, 0.3, height[i]) * 0.3 + water[i] * 0.55;
    r *= 1 - damp; g *= 1 - damp; b *= 1 - damp * 0.9;
    if (water[i] > 0 && plain) { const lit = smooth(0.35, 0.75, tint(x, y * 2.5) * 0.6 + poolEdge(x, y) * 0.4) * 62, to = water[i] * 0.85; r += (theme.water[0] + lit - r) * to; g += (theme.water[1] + lit * 1.04 - g) * to; b += (theme.water[2] + lit * 1.08 - b) * to; }
    else if (water[i] > 0) { r += (theme.water[0] - r) * water[i] * 0.6; g += (theme.water[1] - g) * water[i] * 0.6; b += (theme.water[2] - b) * water[i] * 0.6; }
    const cover = fallen(i, x, y), lay = theme.land === 'snow' ? 0.5 + 0.86 * v : 0.8 + 0.4 * v;
    if (cover > 0) { r += (theme.fall[0] * lay - r) * cover; g += (theme.fall[1] * lay - g) * cover; b += (theme.fall[2] * lay - b) * cover; }
    const step = (c: number) => Math.round(c / 7) * 7;
    out[o] = step(r); out[o + 1] = step(g); out[o + 2] = step(b);
  });
  map.colorSpace = THREE.SRGBColorSpace;
  map.magFilter = THREE.NearestFilter;
  const pools: number[] = [], seek = spread(`pools-${key}`);
  for (let k = 0; k < 6000 && pools.length < 600; k++) { const x = Math.floor(seek() * w), y = Math.floor(seek() * h); if (water[y * w + x] > 0.9) pools.push(x / w, y / h); }
  if (plain) { const out = { map, rough: null, normal: null, pools }; made.set(key, out); return out; }
  const rough = canvas((i, out, o, x, y) => {
    const dry = 0.93 - theme.sheen * 0.75 - smooth(0.55, 0.3, height[i]) * 0.35 + (speck(x, y) - 0.5) * 0.12;
    out[o] = out[o + 1] = out[o + 2] = 255 * (dry + (Math.max(0.05, theme.gloss) - dry) * water[i]);
  });
  const level = (x: number, y: number) => { const i = ((y + h) % h) * w + ((x + w) % w); return height[i] * (1 - water[i]) + 0.4 * water[i]; };
  const normal = canvas((_i, out, o, x, y) => {
    const n = new THREE.Vector3((level(x - 1, y) - level(x + 1, y)) * 5, (level(x, y + 1) - level(x, y - 1)) * 5, 1).normalize();
    out[o] = (n.x * 0.5 + 0.5) * 255; out[o + 1] = (n.y * 0.5 + 0.5) * 255; out[o + 2] = (n.z * 0.5 + 0.5) * 255;
  });
  const out = { map, rough, normal, pools };
  made.set(key, out);
  return out;
}

/** For High; varied by place on the table as well, so a tile laid many times is not seen to repeat. */
export function mudMaterial(m: Mud, shade = 1, much = 1): THREE.MeshStandardMaterial {
  const made = new THREE.MeshStandardMaterial({ map: m.map, roughnessMap: m.rough, normalMap: m.normal, roughness: 1, metalness: 0, color: new THREE.Color(shade, shade, shade), side: THREE.DoubleSide });
  worn(made, much);
  return made;
}
