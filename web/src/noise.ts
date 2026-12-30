import * as THREE from 'three';
import { spread } from './spread';

// Slow noise made in code: for the mist, and to vary the ground and what stands on it by place, so no painted tile is seen to repeat.

let kept: THREE.DataTexture | null = null;

/** Soft noise that repeats, 0..1 about a half. */
export function softNoise(): THREE.DataTexture {
  if (kept) return kept;
  const n = 128, roll = spread('mist'), data = new Uint8Array(n * n * 4), v = new Float32Array(n * n);
  for (const [cells, weight] of [[4, 0.5], [9, 0.3], [21, 0.2]]) {
    const own = Float32Array.from({ length: cells * cells }, roll), at = (i: number, j: number) => own[(j % cells) * cells + (i % cells)];
    for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) {
      const a = x / n * cells, b = y / n * cells, i = Math.floor(a), j = Math.floor(b), s = THREE.MathUtils.smoothstep(a - i, 0, 1), t = THREE.MathUtils.smoothstep(b - j, 0, 1);
      v[y * n + x] += weight * ((at(i, j) * (1 - s) + at(i + 1, j) * s) * (1 - t) + (at(i, j + 1) * (1 - s) + at(i + 1, j + 1) * s) * t);
    }
  }
  for (let i = 0; i < n * n; i++) data.fill(Math.round(v[i] * 255), i * 4, i * 4 + 4);
  const t = new THREE.DataTexture(data, n, n);
  t.wrapS = t.wrapT = THREE.RepeatWrapping;
  t.magFilter = t.minFilter = THREE.LinearFilter;
  t.minFilter = THREE.LinearMipmapLinearFilter;
  t.generateMipmaps = true;
  t.needsUpdate = true;
  return (kept = t);
}

/** Varies a surface by where on the table it is: light and dark, rust and cold patches, and mud drawn up its foot. `much`: 1 is full strength. */
export function worn(m: THREE.MeshStandardMaterial, much: number): void {
  m.onBeforeCompile = (shader) => {
    shader.uniforms.wornNoise = { value: softNoise() };
    shader.uniforms.wornMuch = { value: much };
    shader.vertexShader = shader.vertexShader.replace('#include <common>', '#include <common>\nvarying vec3 vWorn;')
      .replace('#include <begin_vertex>', '#include <begin_vertex>\nvWorn = (modelMatrix * vec4(position, 1.0)).xyz;');
    shader.fragmentShader = shader.fragmentShader.replace('#include <common>', '#include <common>\nvarying vec3 vWorn; uniform sampler2D wornNoise; uniform float wornMuch;')
      .replace('#include <map_fragment>', `#include <map_fragment>
  {
    float wide = texture2D(wornNoise, vWorn.xz / 43.0 + 0.13).r, near = texture2D(wornNoise, (vWorn.zx + vWorn.y * vec2(0.7, 1.3)) / 11.3).r;
    float shade = smoothstep(0.3, 0.7, wide) * 0.55 + smoothstep(0.3, 0.7, near) * 0.45;
    float foot = step(0.03, vWorn.y) * smoothstep(0.7 * near + 0.2, 0.0, vWorn.y);
    vec3 by = mix(vec3(0.7, 0.72, 0.74), vec3(1.14, 1.1, 1.05), shade) * mix(vec3(1.0), vec3(1.12, 0.94, 0.84), smoothstep(0.52, 0.7, near));
    diffuseColor.rgb *= mix(vec3(1.0), by * mix(vec3(1.0), vec3(0.62, 0.55, 0.48), foot), wornMuch);
  }`);
  };
  m.customProgramCacheKey = () => 'worn';
}
