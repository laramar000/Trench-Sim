import * as THREE from 'three';
import type { Grade } from './theme';
import { worn } from './noise';
import { UnrealBloomPass } from 'three/examples/jsm/postprocessing/UnrealBloomPass.js';

// "High" graphics (docs/rendering.md): image-based lighting from a photographed sky (sky.ts; the generated one until it loads), physically based materials
// with normal and roughness maps made from the painted textures (which stay as they are, square texels and all), sun
// shadows, ambient occlusion for contact, haze, temporal anti-aliasing, motion blur from a velocity pass, bloom and
// filmic tone mapping. Decoration only. "Classic" is the look before this and does not touch any of it.

export const SUN = new THREE.Vector3(-20, 40, 10).normalize();

/**
 * The phone tier of High (a touch screen): the same sky, materials and sun shadows, but drawn straight to the screen
 * (no velocity, occlusion, anti-aliasing, motion blur, bloom or soft focus passes: about half the work), without the
 * derived normal and roughness maps, with a smaller shadow map. docs/rendering.md has the measurements.
 */
export const phoneTier = window.matchMedia('(pointer: coarse)').matches;
export const phone = { pixelRatio: 1.5, shadowSize: 1024, shadowType: THREE.PCFShadowMap as THREE.ShadowMapType };

/** An overcast, smoke-brown sky with a low warm sun, in real brightness ratios: what the materials are lit and mirrored by. */
export function sky(renderer: THREE.WebGLRenderer): THREE.Texture {
  const w = 256, h = 128, data = new Float32Array(w * h * 4);
  const zenith = new THREE.Vector3(0.42, 0.50, 0.66), horizon = new THREE.Vector3(0.80, 0.66, 0.48), ground = new THREE.Vector3(0.16, 0.11, 0.07);
  const d = new THREE.Vector3(), c = new THREE.Vector3();
  for (let y = 0; y < h; y++) {
    const lat = ((y + 0.5) / h - 0.5) * Math.PI;
    for (let x = 0; x < w; x++) {
      const lon = ((x + 0.5) / w - 0.5) * Math.PI * 2;
      d.set(Math.cos(lat) * Math.cos(lon), Math.sin(lat), Math.cos(lat) * Math.sin(lon));
      if (d.y >= 0) c.copy(horizon).lerp(zenith, Math.pow(d.y, 0.5)); else c.copy(horizon).multiplyScalar(0.45).lerp(ground, Math.min(1, -d.y * 4));
      c.multiplyScalar(1 + 0.12 * Math.sin(lon * 3 + lat * 7) * Math.sin(lon * 5 - lat * 11)); // uneven cloud
      const s = Math.max(0, d.dot(SUN));
      const sun = Math.pow(s, 600) * 18 + Math.pow(s, 12) * 0.45;
      const i = (y * w + x) * 4;
      data[i] = c.x + sun; data[i + 1] = c.y + sun * 0.85; data[i + 2] = c.z + sun * 0.62; data[i + 3] = 1;
    }
  }
  const t = new THREE.DataTexture(data, w, h, THREE.RGBAFormat, THREE.FloatType);
  t.mapping = THREE.EquirectangularReflectionMapping;
  t.needsUpdate = true;
  const pmrem = new THREE.PMREMGenerator(renderer);
  const env = pmrem.fromEquirectangular(t).texture;
  pmrem.dispose();
  t.dispose();
  return env;
}

// ---- materials ----

/** A normal map and a roughness map from a height field (0..1), tiling. */
function maps(height: Float32Array, w: number, h: number, strength: number, rough: (v: number) => number): { normal: THREE.DataTexture; roughness: THREE.DataTexture } {
  const n = new Uint8Array(w * h * 4), r = new Uint8Array(w * h * 4);
  const at = (x: number, y: number) => height[((y + h) % h) * w + ((x + w) % w)];
  for (let y = 0; y < h; y++) {
    for (let x = 0; x < w; x++) {
      const v = new THREE.Vector3((at(x - 1, y) - at(x + 1, y)) * strength, (at(x, y - 1) - at(x, y + 1)) * strength, 1).normalize();
      const i = (y * w + x) * 4;
      n[i] = (v.x * 0.5 + 0.5) * 255; n[i + 1] = (v.y * 0.5 + 0.5) * 255; n[i + 2] = (v.z * 0.5 + 0.5) * 255; n[i + 3] = 255;
      r[i] = r[i + 1] = r[i + 2] = Math.round(Math.min(1, Math.max(0, rough(at(x, y)))) * 255); r[i + 3] = 255;
    }
  }
  const make = (d: Uint8Array) => {
    const t = new THREE.DataTexture(d, w, h, THREE.RGBAFormat);
    t.wrapS = t.wrapT = THREE.RepeatWrapping;
    t.magFilter = THREE.LinearFilter;
    t.minFilter = THREE.LinearMipmapLinearFilter;
    t.generateMipmaps = true;
    t.anisotropy = 8;
    t.needsUpdate = true;
    return t;
  };
  return { normal: make(n), roughness: make(r) };
}

/** Fine grain for surfaces with no painting of their own (stone, timber, sacking, mud). */
let grain: { normal: THREE.DataTexture; roughness: THREE.DataTexture } | null = null;
function surfaceGrain(): { normal: THREE.DataTexture; roughness: THREE.DataTexture } {
  if (grain) return grain;
  const s = 128, height = new Float32Array(s * s);
  let seed = 7;
  const next = () => { seed = (seed * 48271) % 2147483647; return seed / 2147483647; };
  for (const [cells, weight] of [[8, 0.5], [32, 0.3], [128, 0.2]]) {
    const lattice = Array.from({ length: cells * cells }, next);
    for (let y = 0; y < s; y++) {
      for (let x = 0; x < s; x++) {
        const fx = (x / s) * cells, fy = (y / s) * cells, x0 = Math.floor(fx), y0 = Math.floor(fy);
        const l = (i: number, j: number) => lattice[(j % cells) * cells + (i % cells)];
        const top = THREE.MathUtils.lerp(l(x0, y0), l(x0 + 1, y0), fx - x0), bottom = THREE.MathUtils.lerp(l(x0, y0 + 1), l(x0 + 1, y0 + 1), fx - x0);
        height[y * s + x] += THREE.MathUtils.lerp(top, bottom, fy - y0) * weight;
      }
    }
  }
  return (grain = maps(height, s, s, 2.6, (v) => 0.72 + (0.5 - v) * 0.5));
}

interface Painted { normal: THREE.Texture | null; roughness: THREE.Texture | null; glow: THREE.Texture | null }
const painted = new Map<THREE.Texture, Painted | null>();

/** Normal, roughness and glow maps read out of a painted texture: its light strokes stand proud, its bright metal shines. */
function fromPainting(source: THREE.Texture): Painted | null {
  if (painted.has(source)) return painted.get(source)!;
  const image = source.image as (CanvasImageSource & { width: number; height: number }) | undefined;
  let made: Painted | null = null;
  if (image?.width) {
    // At most 1,024 px a side: the light needs no more, and a 2,048 px figure texture would cost four times the memory.
    const shrink = Math.min(1, 1024 / Math.max(image.width, image.height)), w = Math.round(image.width * shrink), h = Math.round(image.height * shrink);
    const canvas = document.createElement('canvas');
    canvas.width = w; canvas.height = h;
    const ctx = canvas.getContext('2d', { willReadFrequently: true })!;
    ctx.drawImage(image, 0, 0, w, h);
    const px = ctx.getImageData(0, 0, w, h).data;
    const height = new Float32Array(w * h), glow = new Uint8Array(w * h * 4);
    let glows = false;
    for (let i = 0; i < w * h; i++) {
      height[i] = (px[i * 4] * 0.3 + px[i * 4 + 1] * 0.59 + px[i * 4 + 2] * 0.11) / 255;
      glow[i * 4 + 3] = 255;
      // A texel whose alpha is under 0.75 glows (the figure builder's mark).
      if (px[i * 4 + 3] < 190 && px[i * 4 + 3] > 0) { glow.set(px.subarray(i * 4, i * 4 + 3), i * 4); glows = true; }
    }
    const m = phoneTier ? { normal: null, roughness: null } : maps(height, w, h, 1.4, (v) => 0.85 - v * 0.45);
    let g: THREE.DataTexture | null = null;
    if (glows) {
      g = new THREE.DataTexture(glow, w, h, THREE.RGBAFormat);
      g.colorSpace = THREE.SRGBColorSpace;
      g.needsUpdate = true;
    }
    for (const t of [m.normal, m.roughness, g]) {
      if (!t) continue;
      t.wrapS = source.wrapS; t.wrapT = source.wrapT; t.repeat.copy(source.repeat); t.offset.copy(source.offset); t.channel = source.channel;
    }
    made = { normal: m.normal, roughness: m.roughness, glow: g };
  }
  painted.set(source, made);
  return made;
}

/** A figure's texture read a little finer than the usual mipmap level, so its painted lines stay crisp from the table camera (as psx.ts does). */
export const crisp: THREE.Material['onBeforeCompile'] = (shader) => {
  shader.fragmentShader = shader.fragmentShader.replace('#include <map_fragment>', THREE.ShaderChunk.map_fragment.replace('texture2D( map, vMapUv )', 'texture2D( map, vMapUv, -0.5 )'));
};

export function standard(map: THREE.Texture | null, from: { color?: THREE.Color; vertexColors?: boolean; transparent?: boolean; opacity?: number; side?: THREE.Side; depthWrite?: boolean }): THREE.MeshStandardMaterial {
  const detail = map ? fromPainting(map) : null;
  const flat = phoneTier ? { normal: null, roughness: null } : detail ?? surfaceGrain();
  const m = new THREE.MeshStandardMaterial({
    map, color: from.color?.clone() ?? new THREE.Color(1, 1, 1), vertexColors: from.vertexColors ?? false,
    transparent: from.transparent ?? false, opacity: from.opacity ?? 1, side: from.side ?? THREE.FrontSide, depthWrite: from.depthWrite ?? true,
    normalMap: flat.normal, roughnessMap: flat.roughness, roughness: phoneTier ? 0.85 : 1, metalness: 0.06,
  });
  m.normalScale.setScalar(detail ? 0.6 : 0.8);
  if (detail?.glow) { m.emissive.set(1, 1, 1); m.emissiveMap = detail.glow; m.emissiveIntensity = 3; }
  return m;
}

/** Texture coordinates laid on flat from whichever side each face looks to, for the grain on untextured pieces. */
function boxUv(geometry: THREE.BufferGeometry): void {
  if (geometry.userData.boxUv) return;
  if (!geometry.getAttribute('normal')) geometry.computeVertexNormals();
  const p = geometry.getAttribute('position'), n = geometry.getAttribute('normal'), uv = new Float32Array(p.count * 2);
  for (let i = 0; i < p.count; i++) {
    const ax = Math.abs(n.getX(i)), ay = Math.abs(n.getY(i)), az = Math.abs(n.getZ(i));
    const [u, v] = ay >= ax && ay >= az ? [p.getX(i), p.getZ(i)] : ax >= az ? [p.getZ(i), p.getY(i)] : [p.getX(i), p.getY(i)];
    uv[i * 2] = u * 0.55; uv[i * 2 + 1] = v * 0.55;
  }
  geometry.setAttribute('uv', new THREE.BufferAttribute(uv, 2));
  geometry.userData.boxUv = true;
}

/** Every lit thing in a freshly built table: physically based materials, and it casts and takes shadows. */
export function upgrade(group: THREE.Object3D): void {
  group.traverse((o) => {
    if (!(o instanceof THREE.Mesh)) return;
    const old = o.material as THREE.Material;
    // The phone tier has no linear-light passes, so flat marks (rings, zones) keep their own colour as in Classic.
    if (phoneTier && old instanceof THREE.MeshBasicMaterial) old.toneMapped = false;
    // Light adds up differently in High, so a faint flat tint would glare: hold it to the Classic strength.
    if (!phoneTier && old instanceof THREE.MeshBasicMaterial && old.transparent && old.opacity <= 0.31 && !old.userData.dimmed) { old.opacity *= 0.4; old.userData.dimmed = true; }
    if (old instanceof THREE.MeshLambertMaterial) {
      // A see-through wash (a zone, a cloud) is a mark, not a surface: it stays flat and takes no light.
      if (old.transparent) { o.material = new THREE.MeshBasicMaterial({ map: old.map, color: old.color.clone().multiplyScalar(phoneTier ? 0.85 : 0.55), transparent: true, opacity: old.opacity * (phoneTier ? 1 : 0.85), side: old.side, depthWrite: old.depthWrite }); return; }
      if (!old.map) boxUv(o.geometry);
      o.material = standard(old.map, old);
      if (o.userData.worn) worn(o.material as THREE.MeshStandardMaterial, o.userData.worn);
      if (o.userData.sheen) (o.material as THREE.MeshStandardMaterial).roughness *= 1 - o.userData.sheen;   // rained on
    }
    const now = o.material as THREE.MeshStandardMaterial;
    if (now.isMeshStandardMaterial) {
      o.castShadow = !now.transparent && !o.userData.ground;   // flat ground would only shadow itself in stripes
      o.receiveShadow = true;
    }
  });
}

// ---- the air ----

// High's haze (the FogExp2 one; Classic's stays plain). The air takes on the sky's shade with distance, cooler in the middle
// distance, and lies thicker near the ground. The low layer begins past the table (at 0.55 of the haze's own reach, which
// board.ts keeps beyond the table's far edge however far back the camera stands), the same whichever side it is seen from.
const chunk = THREE.ShaderChunk as Record<string, string>, air = (name: string, find: string, put: string) => {
  if (!chunk[name].includes(find)) throw new Error(`three.js changed ${name}`);
  chunk[name] = chunk[name].replace(find, put);
};
air('fog_pars_vertex', 'varying float vFogDepth;', 'varying float vFogDepth; varying float vFogHigh;');
air('fog_vertex', 'vFogDepth = - mvPosition.z;', 'vFogDepth = - mvPosition.z; vFogHigh = cameraPosition.y + ( mvPosition.xyz * mat3( viewMatrix ) ).y;');
air('fog_pars_fragment', 'varying float vFogDepth;', 'varying float vFogDepth; varying float vFogHigh;');
air('fog_fragment', 'gl_FragColor.rgb = mix( gl_FragColor.rgb, fogColor, fogFactor );', `
  vec3 fogShade = fogColor;
  #ifdef FOG_EXP2
    float fogFar1 = fogDensity * vFogDepth;
    fogFactor = 1.0 - ( 1.0 - fogFactor ) * ( 1.0 - 0.5 * exp( - max( vFogHigh, 0.0 ) / 3.0 ) * smoothstep( 0.55, 1.1, fogFar1 ) );
    fogShade *= mix( vec3( 0.82, 0.93, 1.1 ), vec3( 1.0 ), smoothstep( 0.4, 1.3, fogFar1 ) );
  #endif
  gl_FragColor.rgb = mix( gl_FragColor.rgb, fogShade, fogFactor );`);

// ---- the frame ----

const quadVertex = /* glsl */ `varying vec2 vUv; void main() { vUv = uv; gl_Position = vec4(position.xy, 0.0, 1.0); }`;

function pass(fragmentShader: string, uniforms: Record<string, THREE.IUniform>, toneMapped = false): THREE.ShaderMaterial {
  return new THREE.ShaderMaterial({ vertexShader: quadVertex, fragmentShader, uniforms, depthTest: false, depthWrite: false, toneMapped });
}

// Darkening where surfaces meet, from the depth picture alone.
const occlusion = /* glsl */ `
uniform sampler2D depthTex; uniform mat4 projection; uniform mat4 unproject; uniform float frame; uniform vec2 size; varying vec2 vUv;
// Read at the middle of a full-size pixel: between two, rounding picks either and flat ground comes out striped.
vec3 view(vec2 at) { vec2 uv = (floor(at * size) + 0.5) / size; vec4 p = unproject * vec4(uv * 2.0 - 1.0, texture2D(depthTex, uv).x * 2.0 - 1.0, 1.0); return p.xyz / p.w; }
void main() {
  if (texture2D(depthTex, vUv).x >= 1.0) { gl_FragColor = vec4(1.0); return; }
  vec3 p = view(vUv);
  vec3 n = normalize(cross(dFdx(p), dFdy(p)));
  float turn = fract(52.9829189 * fract(dot(gl_FragCoord.xy + frame * 5.588, vec2(0.06711056, 0.00583715)))) * 6.2831853;
  float hidden = 0.0;
  for (int i = 0; i < 10; i++) {
    float t = (float(i) + 0.5) / 10.0, a = turn + float(i) * 2.399963;
    vec3 s = p + vec3(cos(a), sin(a), 0.0) * t * 0.7 + n * 0.3;
    vec4 c = projection * vec4(s, 1.0);
    vec3 found = view(c.xy / c.w * 0.5 + 0.5);
    vec3 to = found - p;
    float d = length(to);
    hidden += max(0.0, dot(n, to / max(d, 1e-4)) - 0.08) * smoothstep(1.4, 0.3, d);
  }
  gl_FragColor = vec4(vec3(clamp(1.0 - hidden * 0.2, 0.35, 1.0)), 1.0);
}`;

// Temporal anti-aliasing: each frame is drawn a fraction of a pixel aside and laid over the last ones, followed along
// each thing's own movement and held to the colours now around it, so nothing smears.
const resolve = /* glsl */ `
uniform sampler2D colourTex; uniform sampler2D aoTex; uniform sampler2D velocityTex; uniform sampler2D historyTex; uniform vec2 texel; uniform float keep; varying vec2 vUv;
void main() {
  float ao = 0.0;
  for (int i = 0; i < 4; i++) ao += texture2D(aoTex, vUv + vec2(float(i / 2) - 0.5, float(i - (i / 2) * 2) - 0.5) * texel * 2.0).r;
  ao *= 0.25;
  vec3 now = texture2D(colourTex, vUv).rgb, lo = now, hi = now;
  for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) {
    vec3 c = texture2D(colourTex, vUv + vec2(float(x), float(y)) * texel).rgb;
    lo = min(lo, c); hi = max(hi, c);
  }
  now *= ao; lo *= ao; hi *= ao;
  vec2 was = vUv - texture2D(velocityTex, vUv).xy;
  float use = (was.x < 0.0 || was.y < 0.0 || was.x > 1.0 || was.y > 1.0) ? 0.0 : keep;
  vec3 before = clamp(texture2D(historyTex, was).rgb, lo, hi);
  gl_FragColor = vec4(mix(now, before, use), 1.0);
}`;

const blur = /* glsl */ `
uniform sampler2D colourTex; uniform sampler2D velocityTex; varying vec2 vUv;
void main() {
  vec2 v = texture2D(velocityTex, vUv).xy * 0.45;
  float len = length(v);
  if (len > 0.025) v *= 0.025 / len;
  vec3 sum = vec3(0.0);
  for (int i = 0; i < 8; i++) sum += texture2D(colourTex, vUv + v * (float(i) / 7.0 - 0.5)).rgb;
  gl_FragColor = vec4(sum / 8.0, 1.0);
}`;

// Soft focus for the aim view. First a half-size picture of what is out of focus, gathered in a disc; near, sharp things
// do not spill into it. How far out of focus a point is comes from the depth picture: sharp at the target and a little
// either side, softer beyond, and only slightly soft right in front of the camera (the shooter's shoulder).
const focusOf = /* glsl */ `
uniform sampler2D depthTex; uniform float near; uniform float far; uniform float focus;
float coc(vec2 uv) {
  float z = texture2D(depthTex, uv).x * 2.0 - 1.0;
  float d = 2.0 * near * far / (far + near - z * (far - near));
  return max(smoothstep(focus + 2.0, focus * 1.6 + 14.0, d), 0.35 * (1.0 - smoothstep(focus * 0.15, focus * 0.5, d)));
}`;
const gather = /* glsl */ `
uniform sampler2D colourTex; uniform vec2 texel; uniform float radius; varying vec2 vUv;
${focusOf}
void main() {
  float mine = coc(vUv);
  vec3 sum = texture2D(colourTex, vUv).rgb; float total = 1.0;
  for (int i = 0; i < 24; i++) {
    float t = sqrt((float(i) + 0.5) / 24.0), a = float(i) * 2.399963;
    vec2 at = vUv + vec2(cos(a), sin(a)) * t * mine * radius * texel;
    float w = smoothstep(0.0, 0.5, coc(at) / max(mine, 0.001));
    sum += texture2D(colourTex, at).rgb * w; total += w;
  }
  gl_FragColor = vec4(sum / total, 1.0);
}`;
const soften = /* glsl */ `
uniform sampler2D colourTex; uniform sampler2D softTex; uniform float amount; varying vec2 vUv;
${focusOf}
void main() {
  vec3 sharp = texture2D(colourTex, vUv).rgb;
  gl_FragColor = vec4(mix(sharp, texture2D(softTex, vUv).rgb, smoothstep(0.02, 0.3, coc(vUv)) * amount), 1.0);
}`;

// The grade, in screen colours: earth, stone and cloth drained and tinted; what is plainly red, blue, gold or burning (team
// rings, zones, marks, blood, brass) is told apart by how far one channel stands off the others, and keeps its colour.
const graded = (name: string) => /* glsl */ `
vec3 ${name}(vec3 c, float mute, vec3 dark, vec3 light) {
  float top = max(max(c.r, c.g), max(c.b, 0.04)), l = dot(c, vec3(0.3, 0.59, 0.11));
  float red = smoothstep(0.28, 0.48, (c.r - max(c.g, c.b)) / top), blue = smoothstep(0.08, 0.26, (c.b - c.r) / top), gold = smoothstep(0.5, 0.68, (c.g - c.b) / top);
  float own = max(max(red, blue), gold);
  vec3 plain = mix(c, vec3(l), mute) * mix(dark, light, smoothstep(0.04, 0.5, l));
  vec3 kept = c * mix(vec3(1.0), vec3(1.02, 0.9, 0.9), red) * mix(vec3(1.0), vec3(0.99, 0.97, 1.0), gold);
  return mix(plain, kept, own);
}`;
const finish = /* glsl */ `
uniform sampler2D colourTex; uniform float frame; uniform float on; uniform float mute; uniform vec3 dark; uniform vec3 light; uniform float corner; varying vec2 vUv;
${graded('film')}
void main() {
  vec3 c = texture2D(colourTex, vUv).rgb;
  gl_FragColor = vec4(c * (1.0 - 0.28 * smoothstep(0.35, 0.95, length(vUv - 0.5) * 1.25) * (1.0 - on)), 1.0);
  #include <tonemapping_fragment>
  #include <colorspace_fragment>
  vec3 g = film(gl_FragColor.rgb, mute, dark, light);
  g = mix(g, g * g * (3.0 - 2.0 * g), 0.14);
  vec2 off = vUv - 0.5;
  g *= 1.0 - corner * smoothstep(0.36, 0.86, length(off * vec2(1.05, 1.15)));
  // Film grain: strongest in the middle tones, a dozen pictures a second.
  float grain = fract(sin(dot(floor(gl_FragCoord.xy / 1.5) + floor(frame / 5.0) * 17.0, vec2(12.9898, 78.233))) * 43758.5453) - 0.5, l = dot(g, vec3(0.3, 0.59, 0.11));
  g += grain * 0.034 * (0.35 + 2.6 * l * (1.0 - l));
  gl_FragColor.rgb = mix(gl_FragColor.rgb, g, on) + (fract(sin(dot(gl_FragCoord.xy + frame, vec2(12.9898, 78.233))) * 43758.5453) - 0.5) / 96.0;
}`;
// A phone draws straight to the screen: the same grade is part of the tone curve there (one middling setting for every sky), and
// the dark corners are laid over.
THREE.ShaderChunk.tonemapping_pars_fragment = THREE.ShaderChunk.tonemapping_pars_fragment.replace('vec3 CustomToneMapping( vec3 color ) { return color; }', `${graded('graded')}
vec3 CustomToneMapping( vec3 color ) { vec3 c = graded(sqrt(ACESFilmicToneMapping(color)), 0.35, vec3(0.94, 0.96, 0.99), vec3(1.05, 1.03, 0.97)); return c * c; }`);
const corners = /* glsl */ `
uniform float corner; varying vec2 vUv;
void main() {
  float grain = fract(sin(dot(floor(gl_FragCoord.xy / 2.0), vec2(12.9898, 78.233))) * 43758.5453);
  gl_FragColor = vec4(0.02, 0.018, 0.016, corner * smoothstep(0.36, 0.86, length((vUv - 0.5) * vec2(1.05, 1.15))) + 0.05 * grain);
}`;

// Where each point of the picture was a frame ago. Skinned figures use their pose now with their place then.
const velocityVertex = /* glsl */ `
#include <common>
#include <skinning_pars_vertex>
uniform mat4 previousModel; uniform mat4 previousViewProjection; uniform mat4 viewProjection;
varying vec4 vNow; varying vec4 vBefore;
void main() {
#include <skinbase_vertex>
#include <begin_vertex>
#include <skinning_vertex>
  vec4 local = vec4(transformed, 1.0);
  vNow = viewProjection * modelMatrix * local;
  vBefore = previousViewProjection * previousModel * local;
  gl_Position = projectionMatrix * modelViewMatrix * local;
}`;
const velocityFragment = /* glsl */ `
varying vec4 vNow; varying vec4 vBefore;
void main() { gl_FragColor = vec4((vNow.xy / vNow.w - vBefore.xy / vBefore.w) * 0.5, 0.0, 1.0); }`;

const JITTER = Array.from({ length: 8 }, (_, i) => {
  const halton = (n: number, base: number) => { let f = 1, r = 0; while (n > 0) { f /= base; r += f * (n % base); n = Math.floor(n / base); } return r; };
  return [halton(i + 1, 2) - 0.5, halton(i + 1, 3) - 0.5];
});

export class Pipeline {
  private colour!: THREE.WebGLRenderTarget;
  private velocity!: THREE.WebGLRenderTarget;
  private ao!: THREE.WebGLRenderTarget;
  private history: THREE.WebGLRenderTarget[] = [];
  private moved!: THREE.WebGLRenderTarget;
  private readonly bloom = new UnrealBloomPass(new THREE.Vector2(256, 256), 0.32, 0.45, 1.05);
  private readonly quad = new THREE.Mesh(new THREE.PlaneGeometry(2, 2));
  private readonly flat = new THREE.OrthographicCamera(-1, 1, 1, -1, 0, 1);
  private readonly occlusion = pass(occlusion, { depthTex: { value: null }, projection: { value: new THREE.Matrix4() }, unproject: { value: new THREE.Matrix4() }, frame: { value: 0 }, size: { value: new THREE.Vector2() } });
  private readonly resolve = pass(resolve, { colourTex: { value: null }, aoTex: { value: null }, velocityTex: { value: null }, historyTex: { value: null }, texel: { value: new THREE.Vector2() }, keep: { value: 0 } });
  private readonly blur = pass(blur, { colourTex: { value: null }, velocityTex: { value: null } });
  private readonly gather = pass(gather, { colourTex: { value: null }, depthTex: { value: null }, near: { value: 0 }, far: { value: 0 }, focus: { value: 0 }, texel: { value: new THREE.Vector2() }, radius: { value: 0 } });
  private readonly soften = pass(soften, { colourTex: { value: null }, softTex: { value: null }, depthTex: { value: null }, near: { value: 0 }, far: { value: 0 }, focus: { value: 0 }, amount: { value: 0 } });
  /** Made only while the soft focus shows. */
  private lens: { soft: THREE.WebGLRenderTarget; out: THREE.WebGLRenderTarget } | null = null;
  private softness = 0;
  private distance = 0;
  private last = 0;
  /** How far from the camera (inches, along its view) to keep sharp, or null for everything sharp. Set by the aim view. */
  focus: number | null = null;
  /** Set by the measuring script only: called after each pass, so each one can be timed. */
  mark: ((pass: string) => void) | null = null;
  private readonly finish = pass(finish, { colourTex: { value: null }, frame: { value: 0 }, on: { value: 0 }, mute: { value: 0 }, dark: { value: new THREE.Vector3(1, 1, 1) }, light: { value: new THREE.Vector3(1, 1, 1) }, corner: { value: 0 } }, true);
  private readonly corners = pass(corners, { corner: { value: 0 } });
  private readonly motion = new THREE.ShaderMaterial({
    vertexShader: velocityVertex, fragmentShader: velocityFragment, side: THREE.DoubleSide,
    uniforms: { previousModel: { value: new THREE.Matrix4() }, previousViewProjection: { value: new THREE.Matrix4() }, viewProjection: { value: new THREE.Matrix4() } },
  });
  private readonly previous = new THREE.Matrix4();
  private readonly hooked = new WeakSet<THREE.Object3D>();
  private readonly before = new WeakMap<THREE.Object3D, THREE.Matrix4>();
  private frame = 0;
  private fresh = true;
  private cleared = false;

  /** Left out of the movement picture (what falls and drifts has none worth following). */
  veil: THREE.Object3D | null = null;

  constructor(private readonly renderer: THREE.WebGLRenderer) { this.corners.transparent = true; }

  /** The colour grade to finish with; null for none (high contrast). */
  set grade(g: Grade | null) {
    const u = this.finish.uniforms;
    u.on.value = g ? 1 : 0;
    u.corner.value = this.corners.uniforms.corner.value = g?.corner ?? 0;
    if (!g) return;
    u.mute.value = g.mute; u.dark.value.set(...g.dark); u.light.value.set(...g.light);
  }

  resize(): void {
    if (phoneTier) { this.fresh = true; return; }   // nothing is drawn off screen
    const size = this.renderer.getDrawingBufferSize(new THREE.Vector2());
    const w = size.x, h = size.y;
    for (const t of [this.colour, this.velocity, this.ao, this.moved, ...this.history]) t?.dispose();
    const make = (tw: number, th: number, depth = false) => new THREE.WebGLRenderTarget(tw, th, { type: THREE.HalfFloatType, depthBuffer: depth });
    this.colour = make(w, h, true);
    this.colour.depthTexture = new THREE.DepthTexture(w, h);
    this.velocity = make(w, h, true);
    this.ao = make(Math.ceil(w / 2), Math.ceil(h / 2));
    this.history = [make(w, h), make(w, h)];
    this.moved = make(w, h);
    this.bloom.setSize(w, h);
    this.drop();
    this.resolve.uniforms.texel.value.set(1 / w, 1 / h);
    this.occlusion.uniforms.size.value.set(w, h);
    this.fresh = true;
  }

  private drop(): void {
    this.lens?.soft.dispose();
    this.lens?.out.dispose();
    this.lens = null;
  }

  /** Blurs what is away from the focus, easing in and out. Returns the picture to carry on with; costs nothing when off. */
  private soft(picture: THREE.WebGLRenderTarget, camera: THREE.PerspectiveCamera): THREE.WebGLRenderTarget {
    const now = performance.now(), step = Math.min(1, (now - this.last) / 350);
    this.last = now;
    if (this.focus !== null) this.distance = this.focus;
    this.softness = THREE.MathUtils.clamp(this.softness + (this.focus !== null ? step : -step), 0, 1);
    if (this.softness === 0) { this.drop(); return picture; }
    const w = this.colour.width, h = this.colour.height;
    this.lens ??= {
      soft: new THREE.WebGLRenderTarget(Math.ceil(w / 2), Math.ceil(h / 2), { type: THREE.HalfFloatType, depthBuffer: false }),
      out: new THREE.WebGLRenderTarget(w, h, { type: THREE.HalfFloatType, depthBuffer: false }),
    };
    for (const m of [this.gather, this.soften]) {
      m.uniforms.colourTex.value = picture.texture;
      m.uniforms.depthTex.value = this.colour.depthTexture;
      m.uniforms.near.value = camera.near;
      m.uniforms.far.value = camera.far;
      m.uniforms.focus.value = this.distance;
    }
    this.gather.uniforms.texel.value.set(1 / w, 1 / h);
    this.gather.uniforms.radius.value = h * 0.009; // the widest blur, the same share of any screen
    this.run(this.gather, this.lens.soft);
    this.soften.uniforms.softTex.value = this.lens.soft.texture;
    this.soften.uniforms.amount.value = this.softness;
    this.run(this.soften, this.lens.out);
    return this.lens.out;
  }

  private run(material: THREE.ShaderMaterial, to: THREE.WebGLRenderTarget | null): void {
    this.quad.material = material;
    this.renderer.setRenderTarget(to);
    this.renderer.render(this.quad, this.flat);
  }

  private velocities(scene: THREE.Scene, camera: THREE.PerspectiveCamera, steady: THREE.Matrix4): void {
    const r = this.renderer;
    scene.traverse((o) => {
      if (!(o instanceof THREE.Mesh) || this.hooked.has(o)) return;
      this.hooked.add(o);
      o.onBeforeRender = (_r, _s, _c, _g, material) => {
        if (material !== this.motion) return;
        this.motion.uniforms.previousModel.value.copy(this.before.get(o) ?? o.matrixWorld);
        this.motion.uniformsNeedUpdate = true;
      };
    });
    this.motion.uniforms.viewProjection.value.copy(steady);
    this.motion.uniforms.previousViewProjection.value.copy(this.previous);
    const background = scene.background, clear = r.getClearColor(new THREE.Color()), alpha = r.getClearAlpha();
    const veiled = this.veil?.visible ?? false;
    if (this.veil) this.veil.visible = false;
    scene.background = null;
    scene.overrideMaterial = this.motion;
    r.setClearColor(0x000000, 1);
    r.setRenderTarget(this.velocity);
    r.render(scene, camera);
    r.setClearColor(clear, alpha);
    scene.overrideMaterial = null;
    scene.background = background;
    if (this.veil) this.veil.visible = veiled;
    scene.traverse((o) => {
      if (!(o instanceof THREE.Mesh)) return;
      const kept = this.before.get(o);
      if (kept) kept.copy(o.matrixWorld); else this.before.set(o, o.matrixWorld.clone());
    });
  }

  /** `moving` is whether anything on the table is changing; when it and the camera are still, shadows and motion are not redrawn. */
  render(scene: THREE.Scene, camera: THREE.PerspectiveCamera, moving: boolean): void {
    const r = this.renderer, [jx, jy] = JITTER[this.frame % JITTER.length];
    if (phoneTier) {
      r.shadowMap.autoUpdate = false;
      if (this.fresh || moving) r.shadowMap.needsUpdate = true;
      r.setRenderTarget(null);
      r.render(scene, camera);
      if (this.corners.uniforms.corner.value > 0) {
        const clears = r.autoClear;
        r.autoClear = false;
        this.run(this.corners, null);
        r.autoClear = clears;
      }
      this.mark?.('scene and shadows');
      this.fresh = false;
      return;
    }
    const w = this.colour.width, h = this.colour.height;
    camera.updateMatrixWorld();
    const steady = new THREE.Matrix4().multiplyMatrices(camera.projectionMatrix, camera.matrixWorldInverse);
    if (this.fresh) this.previous.copy(steady);

    const still = !moving && !this.fresh && this.previous.equals(steady);
    r.shadowMap.autoUpdate = false;
    if (this.fresh || moving) r.shadowMap.needsUpdate = true;

    // 1. the picture, a fraction of a pixel aside
    camera.projectionMatrix.elements[8] += (2 * jx) / w;
    camera.projectionMatrix.elements[9] += (2 * jy) / h;
    camera.projectionMatrixInverse.copy(camera.projectionMatrix).invert();
    r.setRenderTarget(this.colour);
    r.render(scene, camera);
    this.mark?.('scene and shadows');
    this.occlusion.uniforms.depthTex.value = this.colour.depthTexture;
    this.occlusion.uniforms.projection.value.copy(camera.projectionMatrix);
    this.occlusion.uniforms.unproject.value.copy(camera.projectionMatrixInverse);
    this.occlusion.uniforms.frame.value = this.frame % 16;
    camera.updateProjectionMatrix();

    // 2. how everything moved since the last frame (nothing to draw when nothing did: the picture already says "no movement")
    if (!still || !this.cleared) this.velocities(scene, camera, steady);
    this.cleared = still;
    this.previous.copy(steady);
    this.mark?.('velocity');

    // 3. contact shading, anti-aliasing, motion blur, bloom, then film
    this.run(this.occlusion, this.ao);
    this.mark?.('occlusion');
    const [into, from] = [this.history[this.frame % 2], this.history[(this.frame + 1) % 2]];
    this.resolve.uniforms.colourTex.value = this.colour.texture;
    this.resolve.uniforms.aoTex.value = this.ao.texture;
    this.resolve.uniforms.velocityTex.value = this.velocity.texture;
    this.resolve.uniforms.historyTex.value = from.texture;
    this.resolve.uniforms.keep.value = this.fresh ? 0 : 0.88;
    this.run(this.resolve, into);
    this.mark?.('anti-aliasing');
    this.blur.uniforms.colourTex.value = into.texture;
    this.blur.uniforms.velocityTex.value = this.velocity.texture;
    this.run(this.blur, this.moved);
    this.mark?.('motion blur');
    // after anti-aliasing, so the blur never goes into the history it builds on
    const picture = this.soft(this.moved, camera);
    this.bloom.render(r, null as unknown as THREE.WebGLRenderTarget, picture, 0, false);
    this.mark?.('bloom');
    this.finish.uniforms.colourTex.value = picture.texture;
    this.finish.uniforms.frame.value = this.frame % 60;
    this.run(this.finish, null);
    this.mark?.('tone, vignette, grain');
    this.frame++;
    this.fresh = false;
  }
}
