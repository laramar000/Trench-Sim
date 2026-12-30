import * as THREE from 'three';
import { FLAME, GLOW, PUFF, CHIP, particles, points, type Spray } from './effects';

// Weather and the war beyond the table: thin rain and drifting ash laid over the picture, and slow smoke columns with
// small fires among the ruins round the table. Decoration only. Everything moves on the graphics chip: a frame only sets
// the time. Rain and ash are drawn after the picture is finished, so High's smoothing does not wash them out.

const rainVertex = /* glsl */ `
attribute vec4 seed; attribute float tail; uniform float time; uniform float turn; varying float vAlpha;
void main() {
  float y = 1.15 - fract(seed.y + time * (0.75 + 0.45 * seed.w)) * 2.3 + tail * (0.05 + 0.05 * seed.w);
  float x = fract(seed.x + turn + time * 0.04) * 2.4 - 1.2 - y * 0.09 - tail * 0.005;
  vAlpha = (0.08 + 0.2 * seed.w) * (1.0 - tail);
  gl_Position = vec4(x, y, 0.0, 1.0);
}`;
const rainFragment = /* glsl */ `varying float vAlpha; void main() { gl_FragColor = vec4(0.72, 0.76, 0.8, vAlpha); }`;
const ashVertex = /* glsl */ `
attribute vec4 seed; uniform float time; uniform float turn; uniform float ratio; uniform float snow; varying vec4 vTint;
void main() {
  float y = 1.1 - fract(seed.y + time * (0.012 + 0.02 * seed.w)) * 2.2;
  float x = fract(seed.x + turn * 2.0 + time * (0.008 + 0.012 * seed.z)) * 2.4 - 1.2 + 0.03 * sin(time * (0.5 + seed.z) + seed.y * 40.0);
  // Mostly grey flakes, a few still glowing.
  vTint = seed.z > 0.92 ? vec4(1.0, 0.5, 0.16, 0.45 + 0.3 * sin(time * 5.0 + seed.x * 60.0)) : vec4(vec3(0.35 + 0.4 * seed.w), 0.4);
  if (snow > 0.5) vTint = vec4(0.86, 0.89, 0.93, 0.4 + 0.3 * seed.w);
  gl_PointSize = floor(2.0 + 2.0 * seed.w) * ratio;
  gl_Position = vec4(x, y, 0.0, 1.0);
}`;
const ashFragment = /* glsl */ `varying vec4 vTint; void main() { gl_FragColor = vTint; }`;

function seeds(count: number, each: number): THREE.BufferGeometry {
  let s = 4242;
  const roll = () => { s = (s * 48271) % 2147483647; return s / 2147483647; };
  const seed = new Float32Array(count * each * 4), tail = new Float32Array(count * each);
  for (let i = 0; i < count; i++) {
    const v = [roll(), roll(), roll(), roll()];
    for (let j = 0; j < each; j++) { seed.set(v, (i * each + j) * 4); tail[i * each + j] = j; }
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(new Float32Array(count * each * 3), 3));
  g.setAttribute('seed', new THREE.BufferAttribute(seed, 4));
  g.setAttribute('tail', new THREE.BufferAttribute(tail, 1));
  return g;
}

export class Weather {
  private readonly far = new THREE.Group();
  private readonly over = new THREE.Scene();
  private readonly flat = new THREE.OrthographicCamera(-1, 1, 1, -1, 0, 1);
  private readonly uniforms = { time: { value: 0 }, turn: { value: 0 }, ratio: { value: 1 }, snow: { value: 0 } };
  private looping: THREE.Points[] = [];
  private readonly rain: THREE.LineSegments;
  private table = '';
  enabled = false;

  constructor(stage: THREE.Scene) {
    const material = (vertexShader: string, fragmentShader: string) => new THREE.ShaderMaterial({ vertexShader, fragmentShader, uniforms: this.uniforms, transparent: true, depthTest: false, depthWrite: false });
    const rain = new THREE.LineSegments(seeds(320, 2), material(rainVertex, rainFragment));
    const ash = new THREE.Points(seeds(110, 1), material(ashVertex, ashFragment));
    rain.frustumCulled = ash.frustumCulled = false;
    this.over.add(rain, ash);
    this.rain = rain;
    this.far.visible = false;
    stage.add(this.far);
  }

  /** Puts the smoke columns and fires round a table of this size (all well off it, mostly behind). */
  round(width: number, depth: number): void {
    if (this.table === `${width}x${depth}`) return;
    this.table = `${width}x${depth}`;
    for (const o of this.looping) { o.geometry.dispose(); (o.material as THREE.Material).dispose(); this.far.remove(o); }
    const columns: [number, number][] = [[width * 0.1, -6.5], [width * 0.7, -9], [width + 8, depth * 0.25], [-9, depth * 0.5]];
    const fires: [number, number][] = [[width * 0.24, -4.6], [width * 0.81, -5.2], [-5.5, depth * 0.22], [width + 5.5, depth * 0.62], [width * 0.1, -6.5]];
    // Each particle is born at its own time in the loop; positions are the spread plus the fire's place.
    const at = (g: THREE.BufferGeometry, places: [number, number][], y: number) => {
      const p = g.getAttribute('position'), each = p.count / places.length;
      for (let i = 0; i < p.count; i++) { const [x, z] = places[Math.floor(i / each)]; p.setXYZ(i, p.getX(i) + x, p.getY(i) + y, p.getZ(i) + z); }
      return g;
    };
    const many = (spray: Spray, places: number) => Array.from({ length: places }, () => spray);
    // One a column, so that one standing between the camera and the table can be left out.
    const smoke = columns.map((column, i) => at(particles(many({ n: 34, cell: PUFF, colours: [0x6e665e, 0x57504a, 0x86796a], alpha: 0.42, size: [0.9, 1.5], grow: 3.4, birth: [0, 13], life: [13, 13], speed: [0, 0.15], up: [0.9, 1.2], along: [0.35, 0, 0.05], spread: [1, 1, 1] }, 1), 11 + i), [column], 1.5));
    const flames = at(particles(many({ n: 16, cell: FLAME, colours: [0xff8a1e, 0xffb43c, 0xc83c14], alpha: 0.75, size: [0.6, 1.1], grow: 0.35, birth: [0, 1], life: [0.5, 1], speed: [0, 0.15], up: [0.7, 1.8], spread: [1.6, 0.3, 1.6] }, fires.length), 2), fires, 0.4);
    const glows = at(particles(many({ n: 2, cell: GLOW, colours: [0xff6a18], alpha: 0.3, size: [3.2, 4.2], grow: 1.15, birth: [0, 2], life: [1.3, 2], speed: [0, 0], spread: [0.5, 0, 0.5] }, fires.length), 3), fires, 0.8);
    const embers = at(particles(many({ n: 8, cell: CHIP, colours: [0xffc050, 0xff7a20], alpha: 1, size: [0.08, 0.13], grow: 0.5, birth: [0, 3], life: [2, 3], speed: [0.1, 0.5], up: [0.8, 2], along: [0.3, 0, 0], spread: [1.2, 0.3, 1.2] }, fires.length), 4), fires, 0.8);
    const columnsOfSmoke = smoke.map((g, i) => { const p = points(g, false, true); p.userData.off = [columns[i]![0] - width / 2, columns[i]![1] - depth / 2, Math.min(width, depth) / 2]; return p; });
    this.looping = [...columnsOfSmoke, points(flames, true, true), points(glows, true, true), points(embers, true, true)];
    this.far.add(...this.looping);
  }

  /** What falls on this table (theme.ts): rain with the ash, or snow in its place. */
  sky(rain: boolean, snow: boolean): void { this.rain.visible = rain; this.uniforms.snow.value = snow ? 1 : 0; }

  /** Called every frame, before the picture is drawn. */
  frame(camera: THREE.Camera, ratio: number, hidden: boolean): void {
    const on = this.enabled && !hidden;
    this.far.visible = on;
    if (!on) return;
    const t = (performance.now() / 1000) % 3600;
    this.uniforms.time.value = t;
    this.uniforms.turn.value = Math.atan2(camera.matrixWorld.elements[8], camera.matrixWorld.elements[10]) / (Math.PI * 2);
    this.uniforms.ratio.value = ratio;
    const x = camera.matrixWorld.elements[8]!, z = camera.matrixWorld.elements[10]!, long = Math.hypot(x, z) || 1;
    for (const o of this.looping) { const off = o.userData.off as number[] | undefined; if (off) o.visible = (off[0]! * x + off[1]! * z) / long < off[2]!; }
    for (const o of this.looping) (o.material as THREE.ShaderMaterial).uniforms.age.value = t + 30;
  }

  /** Rain and ash over the finished picture. */
  draw(renderer: THREE.WebGLRenderer): void {
    if (!this.far.visible) return;
    const clears = renderer.autoClear;
    renderer.autoClear = false;
    renderer.setRenderTarget(null);
    renderer.render(this.over, this.flat);
    renderer.autoClear = clears;
  }
}
