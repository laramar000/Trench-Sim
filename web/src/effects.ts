import * as THREE from 'three';

// Particle effects (smoke, fire, sparks, debris, dust): little painted squares, moved entirely on the graphics chip.
// A burst is one THREE.Points whose particles are fixed when it is built; playing it only sets one number, the age (0..1
// of the burst's life; below 0 nothing is drawn). Objects are pooled: one no longer in the scene is used again.
// Decoration only.

const CELL = 16, CELLS = 4;
export const PUFF = 0, FLAME = 1, GLOW = 2, CHIP = 3;

/** The painted sprites, made here: a ragged dithered puff, a flame tongue, a round glow and a chipped clod. */
function atlas(): THREE.DataTexture {
  const data = new Uint8Array(CELL * CELLS * CELL * 4);
  let seed = 11;
  const roll = () => { seed = (seed * 48271) % 2147483647; return seed / 2147483647; };
  for (let cell = 0; cell < CELLS; cell++) {
    for (let y = 0; y < CELL; y++) {
      for (let x = 0; x < CELL; x++) {
        const u = (x + 0.5) / CELL * 2 - 1, v = (y + 0.5) / CELL * 2 - 1; // v runs down the sprite
        const r = Math.hypot(u, v), dither = (x + y) % 2 ? 0.08 : -0.08, noise = roll();
        let alpha = 0, shade = 1;
        if (cell === PUFF) {
          const turn = Math.atan2(v, u), lumps = 0.09 * Math.sin(turn * 2 + 1) + 0.07 * Math.sin(turn * 5 + 2.3) + (noise - 0.5) * 0.25;
          alpha = r < 0.55 + lumps ? 1 : r < 0.8 + lumps + dither ? 0.55 : 0;
          shade = 0.82 + 0.18 * Math.max(0, -v - u * 0.4) + (noise - 0.5) * 0.3; // lit from above
        } else if (cell === FLAME) {
          const width = v > 0.2 ? Math.sqrt(Math.max(0, 1 - ((v - 0.2) / 0.8) ** 2)) * 0.7 : 0.7 * ((v + 1) / 1.2) ** 0.8;
          const off = Math.abs(u - 0.18 * Math.sin(v * 4)) - width - (noise - 0.5) * 0.2;
          alpha = off < -0.2 ? 1 : off < 0 ? 0.6 : 0;
          shade = 0.7 + 0.45 * Math.max(0, 1 - Math.hypot(u * 1.6, v - 0.35));
        } else if (cell === GLOW) {
          alpha = Math.round(Math.max(0, 1 - r + dither) ** 1.5 * 6) / 6;
        } else {
          alpha = Math.abs(u) + Math.abs(v) * 0.8 < 1.05 + (noise - 0.5) * 0.7 ? 1 : 0;
          shade = v < -0.1 ? 1.15 : 0.7;
        }
        const i = (y * CELL * CELLS + cell * CELL + x) * 4;
        data[i] = data[i + 1] = data[i + 2] = Math.min(255, Math.max(0, shade * 210));
        data[i + 3] = Math.round(Math.min(1, alpha) * 255);
      }
    }
  }
  const t = new THREE.DataTexture(data, CELL * CELLS, CELL, THREE.RGBAFormat);
  t.magFilter = t.minFilter = THREE.NearestFilter; // square texels
  t.needsUpdate = true;
  return t;
}

let sprites: THREE.DataTexture | null = null;
export const spriteAtlas = (): THREE.DataTexture => (sprites ??= atlas());

const vertex = /* glsl */ `
attribute vec3 velocity; attribute vec4 life; attribute vec4 look; attribute vec4 tint;
// life: birth, length, gravity, drag. look: size at birth, size at death, sprite, floor (lowest height).
uniform float age; uniform float loop; uniform float pixels; uniform float unit;
varying vec4 vTint; varying float vCell;
#include <fog_pars_vertex>
void main() {
  float s = loop > 0.5 ? fract((age - life.x) / life.y) * life.y : age - life.x;
  float k = s / life.y;
  if (age < 0.0 || s < 0.0 || k >= 1.0) { gl_Position = vec4(2.0, 2.0, 2.0, 1.0); gl_PointSize = 0.0; return; }
  float d = life.w;
  vec3 p = position + velocity * (d > 0.0 ? (1.0 - exp(-d * s)) / d : s);
  p.y = max(p.y - 0.5 * life.z * s * s, look.w);
  vec4 mvPosition = modelViewMatrix * vec4(p, 1.0);
  gl_Position = projectionMatrix * mvPosition;
  gl_PointSize = mix(look.x, look.y, 1.0 - (1.0 - k) * (1.0 - k)) * unit * pixels * projectionMatrix[1][1] / max(0.1, -mvPosition.z);
  vTint = vec4(tint.rgb, tint.a * min(1.0, k * 8.0) * (1.0 - k * k));
  vCell = look.z;
  #include <fog_vertex>
}`;
const fragment = /* glsl */ `
uniform sampler2D map;
varying vec4 vTint; varying float vCell;
#include <fog_pars_fragment>
void main() {
  vec4 t = texture2D(map, vec2((vCell + clamp(gl_PointCoord.x, 0.01, 0.99)) / ${CELLS}.0, gl_PointCoord.y));
  if (t.a * vTint.a < 0.02) discard;
  gl_FragColor = vec4(vTint.rgb * t.r * 1.2, t.a * vTint.a);
  #include <tonemapping_fragment>
  #include <colorspace_fragment>
  #include <fog_fragment>
}`;

/** One kind of particle in a burst. Ranges are [from, to]; times are fractions of the burst's life; lengths are inches. */
export interface Spray {
  n: number; cell: number; colours: number[]; alpha: number;
  size: [number, number]; grow: number;                   // size at birth (range), times this at death
  birth?: [number, number]; life: [number, number];
  speed: [number, number]; up?: [number, number];         // outward along the ground, and upward
  spread?: [number, number, number];                      // where they are born: a box round the middle
  along?: [number, number, number];                       // a push every particle shares (a jet)
  gravity?: number; drag?: number; floor?: number;
  inward?: number;                                        // drawn in towards the middle this many times over its life's second
}

export function particles(sprays: Spray[], seed: number): THREE.BufferGeometry {
  let s = seed * 7919 + 17;
  const roll = () => { s = (s * 48271) % 2147483647; return s / 2147483647; };
  const within = ([a, b]: [number, number]) => a + (b - a) * roll();
  const n = sprays.reduce((a, b) => a + b.n, 0);
  const position = new Float32Array(n * 3), velocity = new Float32Array(n * 3), life = new Float32Array(n * 4), look = new Float32Array(n * 4), tint = new Float32Array(n * 4);
  const c = new THREE.Color();
  let i = 0;
  for (const p of sprays) {
    for (let j = 0; j < p.n; j++, i++) {
      const [bx, by, bz] = p.spread ?? [0, 0, 0], [ax, ay, az] = p.along ?? [0, 0, 0];
      const angle = roll() * Math.PI * 2, speed = within(p.speed), size = within(p.size);
      const x = (roll() - 0.5) * bx, y = (roll() - 0.5) * by, z = (roll() - 0.5) * bz, to = p.inward ?? 0;
      position.set([x, y, z], i * 3);
      velocity.set([Math.cos(angle) * speed + ax - x * to, within(p.up ?? [0, 0]) + ay - y * to, Math.sin(angle) * speed + az - z * to], i * 3);
      life.set([within(p.birth ?? [0, 0]), within(p.life), p.gravity ?? 0, p.drag ?? 0], i * 4);
      look.set([size, size * p.grow, p.cell, p.floor ?? -100], i * 4);
      c.setHex(p.colours[j % p.colours.length]);
      tint.set([c.r, c.g, c.b, p.alpha], i * 4);
    }
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(position, 3));
  g.setAttribute('velocity', new THREE.BufferAttribute(velocity, 3));
  g.setAttribute('life', new THREE.BufferAttribute(life, 4));
  g.setAttribute('look', new THREE.BufferAttribute(look, 4));
  g.setAttribute('tint', new THREE.BufferAttribute(tint, 4));
  g.boundingSphere = new THREE.Sphere(new THREE.Vector3(), 1e5);
  return g;
}

const buffer = new THREE.Vector2();

export function points(geometry: THREE.BufferGeometry, additive: boolean, loop = false): THREE.Points {
  const material = new THREE.ShaderMaterial({
    vertexShader: vertex, fragmentShader: fragment, transparent: true, depthWrite: false, fog: true,
    blending: additive ? THREE.AdditiveBlending : THREE.NormalBlending,
    uniforms: { ...THREE.UniformsUtils.clone(THREE.UniformsLib.fog), map: { value: spriteAtlas() }, age: { value: -1 }, loop: { value: loop ? 1 : 0 }, pixels: { value: 400 }, unit: { value: 1 } },
  });
  const o = new THREE.Points(geometry, material);
  o.frustumCulled = false;
  const count = geometry.getAttribute('position').count;
  o.onBeforeRender = (renderer, _s, _c, _g, used) => {
    // High's movement pass draws the scene with one material for everything: particles stay out of it.
    geometry.setDrawRange(0, used === material ? count : 0);
    const target = renderer.getRenderTarget();
    material.uniforms.pixels.value = (target ? target.height : renderer.getDrawingBufferSize(buffer).y) / 2;
  };
  return o;
}

// ---- the recipes ----

const SMOKE = [0x56504a, 0x6a6258, 0x433e39], DIRT = [0x4a3826, 0x5e4830, 0x2e241a], DUST = [0x8a765a, 0x9c8a6a], FIRE = [0xff8a1e, 0xffb43c, 0xd8461a], HOT = [0xffe9a0, 0xffc050];

interface Recipe { additive: boolean; sprays: Spray[] }
const RECIPES = {
  // A shot: a few sparks and grit at the muzzle, then thin smoke that drifts up.
  muzzleSparks: { additive: true, sprays: [
    { n: 1, cell: GLOW, colours: [0xfff0b0], alpha: 0.9, size: [0.45, 0.45], grow: 0.5, life: [0.3, 0.3], speed: [0, 0] },
    { n: 8, cell: CHIP, colours: HOT, alpha: 1, size: [0.03, 0.05], grow: 0.4, life: [0.3, 0.7], speed: [0.4, 1.4], up: [-0.3, 0.9], gravity: 3 },
  ] },
  gunSmoke: { additive: false, sprays: [
    { n: 6, cell: PUFF, colours: [0xb0a898, 0x8c8478], alpha: 0.34, size: [0.08, 0.15], grow: 2.4, birth: [0, 0.2], life: [0.55, 0.8], speed: [0.05, 0.3], up: [0.2, 0.6], drag: 2 },
  ] },
  // A shot from one with no gun: fire or a pale light gathers where it is sent from, flies as a trail and breaks where it lands.
  castFire: { additive: true, sprays: [
    { n: 1, cell: GLOW, colours: [0xff8a30], alpha: 0.7, size: [0.55, 0.55], grow: 1.3, life: [0.5, 0.5], speed: [0, 0] },
    { n: 14, cell: FLAME, colours: FIRE, alpha: 0.75, size: [0.12, 0.2], grow: 0.5, birth: [0, 0.2], life: [0.35, 0.75], speed: [0.2, 0.8], up: [0.2, 1.2] },
    { n: 10, cell: CHIP, colours: HOT, alpha: 1, size: [0.025, 0.045], grow: 0.5, life: [0.5, 1], speed: [0.4, 1.3], up: [0.2, 1.6], gravity: 2 },
  ] },
  castLight: { additive: true, sprays: [
    { n: 1, cell: GLOW, colours: [0xffe9b8], alpha: 0.75, size: [0.65, 0.65], grow: 1.5, life: [0.6, 0.6], speed: [0, 0] },
    { n: 16, cell: CHIP, colours: [0xfff4d0, 0xf0cf80], alpha: 0.95, size: [0.025, 0.05], grow: 0.5, birth: [0, 0.2], life: [0.5, 0.8], speed: [0.2, 0.7], up: [0.1, 0.9], drag: 1 },
  ] },
  boltFire: { additive: true, sprays: [
    { n: 2, cell: GLOW, colours: [0xffa040, 0xffe0a0], alpha: 0.8, size: [0.28, 0.42], grow: 1, life: [1.5, 1.5], speed: [0, 0] },
    { n: 34, cell: FLAME, colours: FIRE, alpha: 0.8, size: [0.13, 0.22], grow: 0.4, birth: [0, 0.75], life: [0.2, 0.35], speed: [0, 0.35], up: [-0.1, 0.5], along: [0, 0, -3.6] },
  ] },
  boltLight: { additive: true, sprays: [
    { n: 2, cell: GLOW, colours: [0xffe9b8, 0xffffff], alpha: 0.85, size: [0.24, 0.4], grow: 1, life: [1.5, 1.5], speed: [0, 0] },
    { n: 30, cell: CHIP, colours: [0xfff4d0, 0xf0cf80], alpha: 0.9, size: [0.03, 0.06], grow: 0.4, birth: [0, 0.75], life: [0.2, 0.4], speed: [0, 0.3], up: [-0.1, 0.3], along: [0, 0, -3.6] },
  ] },
  // A hit: fine dark drops thrown on along +z, the way the hit was going, that fall and lie a moment; a breath of mist where it
  // went in and a few drops back towards where it came from. Never a blob over the target.
  gore: { additive: false, sprays: [
    { n: 20, cell: CHIP, colours: [0x7a1212, 0x4e0a0a, 0x8e1c18], alpha: 0.9, size: [0.018, 0.045], grow: 0.9, birth: [0, 0.05], life: [0.75, 0.95], speed: [0.05, 0.55], up: [-0.2, 1.9], along: [0, 0, 1.5], gravity: 9, drag: 1, floor: -0.82 },
    { n: 8, cell: CHIP, colours: [0x6a1010, 0x8a1a16], alpha: 0.85, size: [0.015, 0.035], grow: 0.9, life: [0.6, 0.9], speed: [0.1, 0.4], up: [0.1, 1.2], along: [0, 0, -0.7], gravity: 9, floor: -0.82 },
    { n: 3, cell: PUFF, colours: [0x6e1616], alpha: 0.3, size: [0.07, 0.11], grow: 2, life: [0.14, 0.22], speed: [0, 0.3], along: [0, 0, 0.8] },
  ] },
  dirt: { additive: false, sprays: [
    { n: 12, cell: CHIP, colours: DIRT, alpha: 0.9, size: [0.04, 0.09], grow: 0.8, life: [0.6, 1], speed: [0.2, 0.9], up: [0.6, 1.8], gravity: 5 },
    { n: 4, cell: PUFF, colours: DUST, alpha: 0.35, size: [0.15, 0.22], grow: 2, life: [0.7, 1], speed: [0.1, 0.4], up: [0.1, 0.4], drag: 1 },
  ] },
  clash: { additive: true, sprays: [
    { n: 1, cell: GLOW, colours: [0xf2ead8], alpha: 0.4, size: [0.24, 0.24], grow: 1.2, life: [0.3, 0.3], speed: [0, 0] },
    { n: 14, cell: CHIP, colours: [0xfff2c0, 0xffc860], alpha: 0.95, size: [0.018, 0.04], grow: 0.4, life: [0.4, 1], speed: [0.8, 2], up: [-0.4, 1.6], gravity: 4, drag: 1 },
  ] },
  dust: { additive: false, sprays: [
    { n: 14, cell: PUFF, colours: DUST, alpha: 0.36, size: [0.18, 0.3], grow: 2.2, birth: [0, 0.15], life: [0.55, 0.85], speed: [0.6, 1.5], up: [0.05, 0.4], drag: 2.5, spread: [0.4, 0.1, 0.4] },
  ] },
  shrapnel: { additive: false, sprays: [
    { n: 18, cell: CHIP, colours: [0x9a968e, 0x5a564e, 0xc8c2b4], alpha: 0.9, size: [0.03, 0.07], grow: 0.8, birth: [0, 0.15], life: [0.45, 0.85], speed: [0.8, 2.2], up: [-0.3, 1.2], gravity: 3 },
  ] },
  gas: { additive: false, sprays: [
    { n: 22, cell: PUFF, colours: [0x8a9a3a, 0x6e7e2e, 0xa6ac52], alpha: 0.3, size: [0.18, 0.3], grow: 2, birth: [0, 0.35], life: [0.45, 0.65], speed: [0.1, 0.5], up: [-0.1, 0.35], drag: 1, spread: [0.6, 0.6, 0.6] },
  ] },
  // A model alight: tongues of flame licking up from its feet, and dark smoke over it.
  burning: { additive: true, sprays: [
    { n: 48, cell: FLAME, colours: FIRE, alpha: 0.6, size: [0.22, 0.4], grow: 0.4, birth: [0, 0.65], life: [0.22, 0.35], speed: [0, 0.3], up: [1.4, 3.2], spread: [0.8, 0.8, 0.8] },
    { n: 10, cell: CHIP, colours: HOT, alpha: 0.9, size: [0.025, 0.045], grow: 0.5, birth: [0, 0.7], life: [0.2, 0.35], speed: [0.2, 0.8], up: [1.5, 3.5], spread: [0.4, 0.5, 0.4] },
  ] },
  burnSmoke: { additive: false, sprays: [
    { n: 12, cell: PUFF, colours: SMOKE, alpha: 0.34, size: [0.15, 0.24], grow: 2.6, birth: [0, 0.45], life: [0.4, 0.55], speed: [0.05, 0.25], up: [0.9, 1.8], spread: [0.3, 0.3, 0.3] },
  ] },
  // An explosion, in units of its radius: the flash, fire and sparks, then debris and rolling smoke.
  blastFlash: { additive: true, sprays: [
    { n: 1, cell: GLOW, colours: [0xffe0a0], alpha: 0.6, size: [1.5, 1.5], grow: 1.6, life: [0.18, 0.18], speed: [0, 0] },
    { n: 16, cell: FLAME, colours: FIRE, alpha: 0.5, size: [0.3, 0.55], grow: 1.5, birth: [0, 0.1], life: [0.25, 0.45], speed: [0.5, 2.4], up: [0.2, 2.6], drag: 5 },
    { n: 26, cell: CHIP, colours: HOT, alpha: 1, size: [0.035, 0.07], grow: 0.3, life: [0.35, 0.75], speed: [1.5, 4], up: [1, 4.5], gravity: 9, drag: 1.2, floor: 0 },
  ] },
  debris: { additive: false, sprays: [
    { n: 26, cell: CHIP, colours: DIRT, alpha: 0.95, size: [0.06, 0.14], grow: 0.9, life: [0.6, 1], speed: [0.5, 2.4], up: [1.6, 4.6], gravity: 9, drag: 0.5, floor: 0 },
    { n: 12, cell: PUFF, colours: DUST, alpha: 0.34, size: [0.35, 0.55], grow: 1.9, life: [0.45, 0.7], speed: [1.6, 3], up: [0, 0.25], drag: 3.5 },
  ] },
  rolling: { additive: false, sprays: [
    { n: 18, cell: PUFF, colours: SMOKE, alpha: 0.34, size: [0.4, 0.7], grow: 1.9, birth: [0.04, 0.22], life: [0.55, 0.78], speed: [0.2, 1.3], up: [0.5, 2], drag: 2.2, spread: [0.4, 0.2, 0.4] },
  ] },
  // Guns: +z is the way the barrel points, or the way out of what is struck.
  shotSparks: { additive: true, sprays: [
    { n: 9, cell: CHIP, colours: HOT, alpha: 1, size: [0.018, 0.034], grow: 0.4, life: [0.35, 0.9], speed: [0.1, 0.7], up: [-0.3, 0.6], along: [0, 0, 2.6], gravity: 3, drag: 2 },
  ] },
  shotSmoke: { additive: false, sprays: [
    { n: 5, cell: PUFF, colours: [0xb0a898, 0x958c80], alpha: 0.4, size: [0.07, 0.12], grow: 2.6, life: [0.3, 0.55], speed: [0.02, 0.16], up: [0.03, 0.2], along: [0, 0, 1.9], drag: 4.5, spread: [0.05, 0.04, 0.16] },
    { n: 6, cell: PUFF, colours: [0x9c9488, 0x7c756a], alpha: 0.26, size: [0.09, 0.15], grow: 2.8, birth: [0.03, 0.2], life: [0.55, 0.8], speed: [0.03, 0.18], up: [0.12, 0.34], along: [0, 0, 0.7], drag: 2, spread: [0.04, 0.05, 0.1] },
  ] },
  // A bullet into mud: a thin spout, clods that fall back, a low ring of dust.
  spout: { additive: false, sprays: [
    { n: 9, cell: PUFF, colours: DIRT, alpha: 0.6, size: [0.07, 0.12], grow: 2, life: [0.4, 0.7], speed: [0.02, 0.2], up: [1.2, 3], drag: 3.2, floor: 0 },
    { n: 16, cell: CHIP, colours: DIRT, alpha: 0.95, size: [0.025, 0.06], grow: 0.9, life: [0.5, 0.95], speed: [0.15, 0.8], up: [1, 2.9], gravity: 6, floor: 0 },
    { n: 6, cell: PUFF, colours: DUST, alpha: 0.3, size: [0.12, 0.18], grow: 2.2, birth: [0, 0.08], life: [0.6, 0.9], speed: [0.3, 0.6], up: [0.02, 0.15], drag: 2.4 },
  ] },
  // Into a wall or a parapet: dust and splinters thrown back out of it.
  chips: { additive: false, sprays: [
    { n: 7, cell: PUFF, colours: DUST, alpha: 0.42, size: [0.08, 0.13], grow: 2.6, life: [0.45, 0.85], speed: [0.05, 0.3], up: [-0.05, 0.3], along: [0, 0, 0.9], drag: 2.4 },
    { n: 14, cell: CHIP, colours: [0x8a8276, 0x5a5248, 0x6e5a40], alpha: 0.95, size: [0.02, 0.055], grow: 0.9, life: [0.4, 0.9], speed: [0.2, 0.9], up: [0, 1.3], along: [0, 0, 1.1], gravity: 5 },
  ] },
  glance: { additive: true, sprays: [
    { n: 7, cell: CHIP, colours: HOT, alpha: 1, size: [0.015, 0.03], grow: 0.4, life: [0.25, 0.7], speed: [0.3, 1.4], up: [0, 1.4], along: [0, 0, 1], gravity: 5 },
  ] },
  // Where a jet of flame ends: it breaks and licks up, and leaves greasy smoke.
  lick: { additive: true, sprays: [
    { n: 34, cell: FLAME, colours: FIRE, alpha: 0.6, size: [0.16, 0.32], grow: 0.4, birth: [0, 0.45], life: [0.25, 0.45], speed: [0.2, 0.9], up: [0.6, 2.2], spread: [0.5, 0.3, 0.5] },
    { n: 10, cell: CHIP, colours: HOT, alpha: 0.9, size: [0.02, 0.04], grow: 0.5, birth: [0, 0.6], life: [0.3, 0.4], speed: [0.2, 0.9], up: [1, 3] },
  ] },
  // Spells and prayers (anim/rites.ts). Drawn in to the hand as it is gathered: ash and a dull ember, a pale dust, sparks.
  gatherDark: { additive: false, sprays: [
    { n: 48, cell: PUFF, colours: [0x1c1618, 0x2c2024, 0x3a2224], alpha: 0.5, size: [0.24, 0.36], grow: 0.45, birth: [0, 0.6], life: [0.36, 0.42], speed: [0.02, 0.08], spread: [0.75, 0.75, 0.75], inward: 2.8 },
    { n: 22, cell: CHIP, colours: [0x9a2414, 0xd0481c], alpha: 1, size: [0.018, 0.034], grow: 0.6, birth: [0.1, 0.7], life: [0.25, 0.3], speed: [0, 0.05], spread: [0.6, 0.6, 0.6], inward: 3 },
  ] },
  gatherPale: { additive: true, sprays: [
    { n: 26, cell: CHIP, colours: [0xe8d8a8, 0xb89c60], alpha: 0.95, size: [0.018, 0.036], grow: 0.6, birth: [0, 0.7], life: [0.25, 0.3], speed: [0, 0.06], spread: [0.8, 0.8, 0.8], inward: 3 },
    { n: 1, cell: GLOW, colours: [0xe8cf90], alpha: 0.4, size: [0.16, 0.16], grow: 2.4, birth: [0.25, 0.25], life: [0.8, 0.8], speed: [0, 0] },
  ] },
  gatherFire: { additive: true, sprays: [
    { n: 24, cell: CHIP, colours: FIRE, alpha: 0.9, size: [0.014, 0.03], grow: 0.6, birth: [0, 0.7], life: [0.25, 0.3], speed: [0, 0.06], spread: [0.8, 0.8, 0.8], inward: 3 },
    { n: 16, cell: FLAME, colours: FIRE, alpha: 0.5, size: [0.07, 0.13], grow: 0.4, birth: [0.25, 0.78], life: [0.16, 0.22], speed: [0, 0.12], up: [0.2, 0.7], spread: [0.08, 0.04, 0.08] },
  ] },
  sendDark: { additive: false, sprays: [
    { n: 14, cell: PUFF, colours: [0x1c1618, 0x2e2024], alpha: 0.5, size: [0.08, 0.15], grow: 2, life: [0.4, 0.9], speed: [0.2, 0.9], up: [-0.1, 0.6], drag: 3 },
    { n: 12, cell: CHIP, colours: [0x8c2416, 0xb8401c], alpha: 0.95, size: [0.014, 0.03], grow: 0.5, life: [0.4, 0.9], speed: [0.3, 1.1], up: [0, 1], gravity: 2, drag: 1 },
  ] },
  wispDark: { additive: false, sprays: [
    { n: 2, cell: PUFF, colours: [0x181214], alpha: 0.7, size: [0.16, 0.22], grow: 1, life: [1.5, 1.5], speed: [0, 0] },
    { n: 30, cell: PUFF, colours: [0x1c1618, 0x2e2024, 0x4a2020], alpha: 0.5, size: [0.08, 0.14], grow: 0.8, birth: [0, 0.75], life: [0.25, 0.4], speed: [0, 0.3], up: [-0.1, 0.3], along: [0, 0, -3.2] },
    { n: 10, cell: CHIP, colours: [0xa8341c], alpha: 0.9, size: [0.015, 0.03], grow: 0.6, birth: [0, 0.75], life: [0.2, 0.35], speed: [0, 0.4], along: [0, 0, -3] },
  ] },
  /** Dust in a shaft of light, rising from a hand. */
  motes: { additive: true, sprays: [
    { n: 1, cell: GLOW, colours: [0xd8bc78], alpha: 0.32, size: [0.34, 0.34], grow: 1.4, life: [0.8, 0.8], speed: [0, 0] },
    { n: 18, cell: CHIP, colours: [0xeedcae, 0xc0a468], alpha: 0.8, size: [0.013, 0.026], grow: 0.6, birth: [0, 0.4], life: [0.4, 0.6], speed: [0.05, 0.3], up: [0.1, 0.6], spread: [0.18, 0.12, 0.18], drag: 1 },
  ] },
  /** The same, sinking about one who is blessed. */
  benison: { additive: true, sprays: [
    { n: 26, cell: CHIP, colours: [0xeedcae, 0xc0a468], alpha: 0.75, size: [0.013, 0.026], grow: 0.7, birth: [0, 0.4], life: [0.45, 0.6], speed: [0, 0.1], up: [-1.3, -0.6], spread: [0.8, 0.5, 0.8], drag: 1 },
    { n: 1, cell: GLOW, colours: [0xd8bc78], alpha: 0.1, size: [0.7, 0.7], grow: 1.2, life: [0.8, 0.8], speed: [0, 0] },
  ] },
  /** What was gathered goes out like a wet wick. */
  gutter: { additive: false, sprays: [
    { n: 12, cell: PUFF, colours: [0x4a4440, 0x2e2a28], alpha: 0.5, size: [0.05, 0.1], grow: 2.6, birth: [0, 0.3], life: [0.45, 0.65], speed: [0.05, 0.3], up: [0.15, 0.7], drag: 1.5 },
    { n: 10, cell: CHIP, colours: [0xb8501c, 0x702010], alpha: 0.95, size: [0.014, 0.028], grow: 0.4, life: [0.3, 0.7], speed: [0.2, 0.7], up: [-0.1, 0.5], gravity: 4 },
  ] },
  /** Smoke that crawls round a body and is drawn into it. */
  hex: { additive: false, sprays: [
    { n: 64, cell: PUFF, colours: [0x1a1416, 0x281c20, 0x3a1c1e], alpha: 0.46, size: [0.34, 0.52], grow: 0.8, birth: [0, 0.55], life: [0.36, 0.44], speed: [0.05, 0.25], up: [-0.1, 0.4], spread: [1.1, 1.3, 1.1], inward: 1.7 },
  ] },
  wardFlash: { additive: true, sprays: [
    { n: 1, cell: GLOW, colours: [0xe8d49c], alpha: 0.32, size: [0.32, 0.32], grow: 1.6, life: [0.35, 0.35], speed: [0, 0] },
    { n: 20, cell: CHIP, colours: [0xfff0c4, 0xc8a864], alpha: 0.95, size: [0.014, 0.032], grow: 0.4, life: [0.4, 1], speed: [0.5, 1.5], up: [-0.8, 1.1], gravity: 2, drag: 2 },
  ] },
  /** Thin dark drops falling straight, and where they strike. */
  bloodRain: { additive: false, sprays: [
    { n: 130, cell: CHIP, colours: [0x5a0c0c, 0x761414, 0x3e0808], alpha: 0.9, size: [0.02, 0.042], grow: 1, birth: [0, 0.55], life: [0.36, 0.42], speed: [0, 0.05], up: [-6.8, -5.4], spread: [1.3, 0.6, 1.3], floor: -2.36 },
    { n: 12, cell: PUFF, colours: [0x4e1010], alpha: 0.26, size: [0.08, 0.14], grow: 2, birth: [0.35, 0.7], life: [0.2, 0.28], speed: [0.05, 0.3], up: [-900, -900], spread: [0.9, 0.1, 0.9], floor: -2.32 },
  ] },
  /** A hard light come down on one figure: it stands a moment and what it touched burns. */
  scorch: { additive: true, sprays: [
    { n: 110, cell: GLOW, colours: [0xf0d49a], alpha: 0.13, size: [0.42, 0.56], grow: 0.6, birth: [0, 0.08], life: [0.34, 0.5], speed: [0, 0], spread: [0.05, 5, 0.05] },
    { n: 34, cell: FLAME, colours: FIRE, alpha: 0.55, size: [0.12, 0.24], grow: 0.4, birth: [0.06, 0.5], life: [0.25, 0.45], speed: [0.1, 0.5], up: [0.6, 2], spread: [0.5, 0.9, 0.5], floor: 0.05 },
    { n: 14, cell: CHIP, colours: HOT, alpha: 0.95, size: [0.015, 0.03], grow: 0.4, birth: [0.02, 0.3], life: [0.4, 0.6], speed: [0.4, 1.3], up: [0.5, 2.2], spread: [0.3, 1, 0.3], gravity: 3, floor: 0.03 },
  ] },
  /** Black smoke that closes over one who is gone when it thins. */
  shroud: { additive: false, sprays: [
    { n: 70, cell: PUFF, colours: [0x161214, 0x241e20, 0x322a2a], alpha: 0.66, size: [0.24, 0.42], grow: 1.5, birth: [0, 0.3], life: [0.4, 0.68], speed: [0.05, 0.4], up: [-0.2, 0.7], spread: [0.9, 1.5, 0.9], drag: 1.5 },
  ] },
  scrape: { additive: false, sprays: [
    { n: 9, cell: PUFF, colours: DUST, alpha: 0.32, size: [0.12, 0.2], grow: 2, birth: [0, 0.1], life: [0.5, 0.85], speed: [0.2, 0.7], up: [0.05, 0.3], drag: 2.4, spread: [0.25, 0.05, 0.25] },
    { n: 8, cell: CHIP, colours: DIRT, alpha: 0.95, size: [0.025, 0.055], grow: 0.9, life: [0.5, 0.9], speed: [0.2, 0.7], up: [0.4, 1.3], gravity: 6, floor: 0 },
  ] },
  /** A boot into wet mud, and into snow (weather.ts). */
  mudKick: { additive: false, sprays: [
    { n: 12, cell: CHIP, colours: [0x33271b, 0x48382a, 0x5a5048], alpha: 0.95, size: [0.03, 0.07], grow: 0.9, life: [0.6, 1], speed: [0.25, 0.9], up: [0.7, 1.7], gravity: 5, floor: 0.02 },
  ] },
  snowKick: { additive: false, sprays: [
    { n: 7, cell: PUFF, colours: [0xb8bec6, 0xa4abb4], alpha: 0.4, size: [0.08, 0.14], grow: 2, life: [0.6, 1], speed: [0.1, 0.45], up: [0.15, 0.5], drag: 1.5 },
    { n: 6, cell: CHIP, colours: [0xc4cad2], alpha: 0.9, size: [0.025, 0.05], grow: 0.8, life: [0.5, 0.9], speed: [0.2, 0.7], up: [0.5, 1.2], gravity: 4, floor: 0.02 },
  ] },
  /** Earth off a spade, thrown on along +z. */
  clods: { additive: false, sprays: [
    { n: 14, cell: CHIP, colours: DIRT, alpha: 1, size: [0.035, 0.085], grow: 0.9, life: [0.6, 1], speed: [0.05, 0.35], up: [1, 2], along: [0, 0, 1.3], gravity: 7, spread: [0.1, 0.04, 0.1], floor: -0.24 },
    { n: 4, cell: PUFF, colours: DUST, alpha: 0.3, size: [0.09, 0.14], grow: 2, life: [0.4, 0.7], speed: [0.05, 0.2], up: [0.5, 1], along: [0, 0, 0.8], drag: 2 },
  ] },
  fuse: { additive: true, sprays: [
    { n: 26, cell: CHIP, colours: HOT, alpha: 1, size: [0.012, 0.026], grow: 0.4, birth: [0, 0.75], life: [0.12, 0.24], speed: [0.3, 1.2], up: [0, 1.4], gravity: 3 },
  ] },
} satisfies Record<string, Recipe>;

export type RecipeName = keyof typeof RECIPES;
const shapes = new Map<RecipeName, THREE.BufferGeometry>();
const pool = new Map<RecipeName, THREE.Points[]>();
let turn = 0;

/** A burst of the named kind, not yet playing: place it, add it to the effects group and set its age. */
export function burst(name: RecipeName, at: THREE.Vector3, size = 1): THREE.Points {
  let free = pool.get(name);
  if (!free) pool.set(name, free = []);
  let o = free.find((x) => !x.parent);
  if (!o) {
    let g = shapes.get(name);
    if (!g) shapes.set(name, g = particles(RECIPES[name].sprays, shapes.size + 1));
    free.push(o = points(g, RECIPES[name].additive));
  }
  o.position.copy(at);
  o.scale.setScalar(size);
  o.rotation.set(0, (turn += 2.4), 0); // the same burst never looks quite the same twice
  const u = (o.material as THREE.ShaderMaterial).uniforms;
  u.age.value = -1;
  u.unit.value = size;
  return o;
}

export function setAge(o: THREE.Object3D, p: number): void {
  if (o instanceof THREE.Points) (o.material as THREE.ShaderMaterial).uniforms.age.value = p;
}

let jetShape: THREE.BufferGeometry | null = null;

/** A jet of flame one inch long along +z; point it at the target and stretch it to the range. */
export function flameJet(): THREE.Points {
  jetShape ??= particles([
    { n: 150, cell: FLAME, colours: FIRE, alpha: 0.75, size: [0.15, 0.24], grow: 3.2, birth: [0, 0.6], life: [0.3, 0.42], speed: [0, 0.3], up: [-0.1, 0.6], along: [0, 0, 2.8] },
    { n: 16, cell: PUFF, colours: SMOKE, alpha: 0.28, size: [0.2, 0.3], grow: 2.2, birth: [0.15, 0.55], life: [0.35, 0.45], speed: [0.05, 0.2], up: [0.4, 1.2], along: [0, 0, 2.1] },
  ], 99);
  return points(jetShape, false);
}
