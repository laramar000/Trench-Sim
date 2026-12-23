import * as THREE from 'three';

// The PlayStation-style figure shader (a port of client/shaders/psx_figure.gdshader; decoration only): vertices snap to
// a coarse screen grid, textures are mapped affine, colour is cut to few steps with an ordered dither, and the grimdark
// grade drains colour. A texel whose alpha is under 0.75 glows. `fade` dissolves the figure (docs/art-pipeline.md names
// the uniforms the client sets by name: albedo_tex, albedo_colour, glow, fade).
const vertex = /* glsl */ `
#include <common>
#include <skinning_pars_vertex>
uniform float snap_columns;
varying vec3 vAffine;
varying vec3 vNormal;
varying vec3 vViewNormal;
#ifdef USE_COLOR
varying vec3 vShade;
#endif
void main() {
#include <beginnormal_vertex>
#include <skinbase_vertex>
#include <skinnormal_vertex>
#include <begin_vertex>
#include <skinning_vertex>
  vec4 p = projectionMatrix * modelViewMatrix * vec4(transformed, 1.0);
  vec2 grid = vec2(snap_columns, snap_columns * 0.5625);
  p.xy = floor(p.xy / p.w * grid + 0.5) / grid * p.w;
  gl_Position = p;
  vAffine = vec3(uv * p.w, p.w);
  vNormal = normalize(mat3(modelMatrix) * objectNormal);
  vViewNormal = normalize(normalMatrix * objectNormal);
#ifdef USE_COLOR
  vShade = color.rgb;
#endif
}`;

const fragment = /* glsl */ `
uniform sampler2D albedo_tex;
uniform vec4 albedo_colour;
uniform float colour_steps;
uniform float dither;
uniform float grime_dark;
uniform float grime_desat;
uniform vec3 grime_tint;
uniform float glow;
uniform float fade;
uniform vec3 light_dir;
uniform float ambient;
uniform float fill;
uniform float rim;
varying vec3 vAffine;
varying vec3 vNormal;
varying vec3 vViewNormal;
#ifdef USE_COLOR
varying vec3 vShade;
#endif
float bayer4(vec2 f) {
  int x = int(mod(f.x, 4.0));
  int y = int(mod(f.y, 4.0));
  int i = x + y * 4;
  float m[16] = float[16](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);
  return m[i] / 16.0 - 0.5;
}
// The painting, the grade, the light and the colour steps are all worked in screen (sRGB) values, as the textures were
// painted. Stepping linear values crushed every dark cloth to black and turned khaki olive.
vec3 toScreen(vec3 c) {
  return mix(c * 12.92, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, step(vec3(0.0031308), c));
}
void main() {
  if (fade < 1.0 && bayer4(gl_FragCoord.xy) + 0.5 >= fade) discard;
  // Read a little finer than the usual mipmap level: the painted lines stay crisp from the table camera.
  vec4 tex = texture2D(albedo_tex, vAffine.xy / vAffine.z, -0.7) * albedo_colour;
#ifdef USE_COLOR
  tex.rgb *= vShade;
#endif
  vec3 screen = toScreen(tex.rgb);
  float grey = dot(screen, vec3(0.3, 0.59, 0.11));
  vec3 graded = mix(screen, vec3(grey), grime_desat) * grime_tint * grime_dark;
  vec3 n = normalize(vNormal);
  // A warm key light, and a cool fill from behind it so a figure's far side still shows its detail.
  float key = max(dot(n, light_dir), 0.0);
  float back = max(dot(n, normalize(vec3(-light_dir.x, 0.35, -light_dir.z))), 0.0);
  vec3 shade = vec3(ambient) + vec3(1.0, 0.95, 0.86) * key * (1.0 - ambient) + vec3(0.72, 0.82, 1.0) * back * fill;
  // A thin cold edge lifts the silhouette off the mud.
  float edge = pow(1.0 - clamp(abs(normalize(vViewNormal).z), 0.0, 1.0), 3.0);
  vec3 c = graded * shade + vec3(0.62, 0.68, 0.78) * edge * rim * (0.35 + grey);
  c += bayer4(gl_FragCoord.xy) * dither / colour_steps;
  float lit = step(0.75, tex.a);
  vec3 rgb = floor(clamp(c, 0.0, 1.0) * colour_steps + 0.5) / colour_steps * lit + screen * glow * (1.0 - lit);
  gl_FragColor = vec4(rgb, 1.0);
}`;

export interface PsxOptions { colour?: THREE.Color; texture: THREE.Texture | null; shaded: boolean }

export function psxMaterial(options: PsxOptions): THREE.ShaderMaterial {
  const texture = options.texture ?? white();
  texture.magFilter = THREE.NearestFilter;
  // Close up the texels stay square (the painted look); from a distance they blend through mipmaps instead of shimmering into mush.
  texture.minFilter = THREE.LinearMipmapLinearFilter;
  texture.generateMipmaps = true;
  texture.anisotropy = 8;
  texture.needsUpdate = true;
  const material = new THREE.ShaderMaterial({
    vertexShader: vertex,
    fragmentShader: fragment,
    uniforms: {
      albedo_tex: { value: texture },
      albedo_colour: { value: new THREE.Vector4(...(options.colour ? [options.colour.r, options.colour.g, options.colour.b] : [1, 1, 1]), 1) },
      snap_columns: { value: 1920 },
      colour_steps: { value: 32 },
      dither: { value: 0.35 },
      grime_dark: { value: 0.9 },
      grime_desat: { value: 0.3 },
      grime_tint: { value: new THREE.Vector3(1.0, 0.96, 0.9) },
      glow: { value: 1 },
      fade: { value: 1 },
      light_dir: { value: new THREE.Vector3(0.35, 0.8, 0.45).normalize() },
      ambient: { value: 0.62 },
      fill: { value: 0.28 },
      rim: { value: 0.3 },
    },
  });
  material.vertexColors = options.shaded;
  return material;
}

let whiteTexture: THREE.DataTexture | null = null;
function white(): THREE.Texture {
  whiteTexture ??= new THREE.DataTexture(new Uint8Array([255, 255, 255, 255]), 1, 1);
  whiteTexture.needsUpdate = true;
  return whiteTexture;
}
