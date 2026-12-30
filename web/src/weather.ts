import * as THREE from 'three';
import type { Scene } from './types';
import type { Theme } from './theme';
import { FLAME, GLOW, PUFF, CHIP, burst, particles, points, setAge, type Spray } from './effects';
import { phoneTier } from './high';
import { softNoise } from './noise';
import { spread } from './spread';
import { digs } from './trench';

// Weather over the table and the war beyond it. Which weather a match has is theme.ts's (skyOf); the wet or white ground and
// terrain are painted by ground.ts, kit.ts and trench.ts. Here: what falls (rain, snow, ash), where drops strike, thin mist
// near the ground, boot prints, ash and dust on the air of a dry day, wisps from the shell holes, and slow smoke with small fires among the ruins round the table. Decoration only: it hides no
// model, and is the same everywhere on the table so it never looks like something that blocks sight. Everything moves on the
// graphics chip: a frame only sets the time. What falls is drawn after the picture is finished, so High's smoothing does not
// wash it out.

// Drops and flakes live in a box in front of the camera that grows with the distance looked over; one that leaves it on one side comes in on the other.
const inBox = /* glsl */ `
attribute vec4 seed; attribute vec2 corner;
uniform float time; uniform float ratio; uniform vec3 centre; uniform vec3 box; uniform vec2 screen;
varying vec4 vTint;
vec3 placed(vec3 drift, out float edge) {
  vec3 q = fract(seed.xyz + drift - centre / box) - 0.5;
  edge = smoothstep(0.5, 0.36, max(abs(q.x), max(abs(q.y), abs(q.z))));
  return centre + q * box;
}`;
const rainVertex = /* glsl */ `${inBox}
void main() {
  float edge; float pace = time * (1.5 + 0.5 * seed.w);
  vec3 way = vec3(0.16, -1.0, 0.05), p = placed(way * pace, edge);
  vec4 a = projectionMatrix * viewMatrix * vec4(p, 1.0), b = projectionMatrix * viewMatrix * vec4(p - way * box.y * (0.028 + 0.02 * seed.w), 1.0);
  if (a.w < 0.3 || b.w < 0.3 || p.y < 0.0) { gl_Position = vec4(2.0, 2.0, 2.0, 1.0); return; }
  vec2 along = (b.xy / b.w - a.xy / a.w) * screen, side = normalize(vec2(-along.y, along.x) + 1e-5) * corner.x * ratio * (0.6 + 0.35 * seed.w);
  vec4 at = mix(a, b, corner.y);
  at.xy += side / screen * 2.0 * at.w * 0.5;
  gl_Position = at;
  vTint = vec4(0.72, 0.77, 0.82, (0.2 + 0.24 * seed.w) * edge * (1.0 - corner.y));
}`;
const flakeVertex = /* glsl */ `${inBox}
uniform float snow; uniform float embers;
void main() {
  float edge;
  vec3 sway = 0.012 * vec3(sin(time * (0.6 + seed.w) + seed.x * 40.0), 0.0, cos(time * (0.5 + seed.x) + seed.w * 40.0));
  vec3 p = placed(vec3(0.03, -0.075 - 0.05 * seed.w, 0.012) * time * (snow > 0.5 ? 1.0 : 0.3) + sway, edge);
  vec4 mv = viewMatrix * vec4(p, 1.0);
  gl_Position = projectionMatrix * mv;
  if (p.y < 0.0) gl_Position = vec4(2.0, 2.0, 2.0, 1.0);
  float near = clamp(1.2 - 1.2 * -mv.z / box.z, 0.0, 1.0);
  gl_PointSize = floor((1.6 + (snow > 0.5 ? 3.4 : 2.3) * near) * ratio + 0.5);
  vTint = snow > 0.5 ? vec4(0.88, 0.91, 0.95, (0.5 + 0.35 * near) * edge)
    // Mostly grey ash, a few flakes still glowing.
    : seed.w > 1.0 - embers ? vec4(1.0, 0.5, 0.16, edge * (0.45 + 0.3 * sin(time * 5.0 + seed.x * 60.0))) : vec4(vec3(0.5, 0.46, 0.41) * (0.7 + 0.7 * seed.x), 0.7 * edge);
}`;
const plainFragment = /* glsl */ `varying vec4 vTint; void main() { gl_FragColor = vTint; }`;

// Where drops strike: a ring that spreads, flat on the ground, with a small crown thrown up at first.
const splashVertex = /* glsl */ `
attribute vec4 beat; // when, how often, how wide, on water
uniform float time; uniform float pixels; varying float vAge; varying float vWater;
void main() {
  vWater = beat.w;
  vAge = fract(time / beat.y + beat.x) * beat.y / (beat.w > 0.5 ? 0.6 : 0.32);
  vec4 mv = viewMatrix * vec4(position, 1.0);
  mv.xyz *= 1.0 - 0.3 / length(mv.xyz);   // a little towards the eye, or the ground would cut it
  gl_Position = vAge < 1.0 ? projectionMatrix * mv : vec4(2.0, 2.0, 2.0, 1.0);
  gl_PointSize = min(64.0, beat.z * pixels * projectionMatrix[1][1] / max(0.1, -mv.z));
}`;
const splashFragment = /* glsl */ `
uniform float tilt; varying float vAge; varying float vWater;
void main() {
  vec2 q = (floor(gl_PointCoord * 18.0) + 0.5) / 9.0 - 1.0;   // square texels
  float r = length(vec2(q.x, q.y / tilt)), out_ = vAge * 0.85 + 0.1, ring = 1.0 - smoothstep(0.05, 0.16, abs(r - out_));
  float crown = vWater > 0.5 ? 0.0 : step(abs(abs(q.x) - 0.45 * vAge), 0.09) * step(abs(q.y + (1.0 - tilt * 0.7) * 1.6 * vAge * (1.0 - vAge) * 1.6), 0.09);
  float a = max(ring * (vWater > 0.5 ? 0.34 : 0.13), crown * 0.5) * (1.0 - vAge);
  if (a < 0.02) discard;
  gl_FragColor = vec4(0.66, 0.7, 0.74, a);
}`;

// Mist: level sheets of slow torn noise, thicker away from the table, thinner still when looked down through.
const mistVertex = /* glsl */ `varying vec3 vAt; void main() { vAt = position; gl_Position = projectionMatrix * viewMatrix * vec4(position, 1.0); }`;
const mistFragment = /* glsl */ `
uniform sampler2D noise; uniform float time; uniform vec2 table; uniform float down; uniform vec3 tint; varying vec3 vAt;
void main() {
  vec2 p = floor(vAt.xz * 5.0) / 5.0;
  float n = texture2D(noise, p / 34.0 + vec2(time * 0.0045, time * 0.0016) + vAt.y * 0.37).r * 0.62 + texture2D(noise, p / 13.0 + vec2(-time * 0.006, time * 0.004) + vAt.y * 0.71).r * 0.38;
  vec2 past = max(max(-vAt.xz, vAt.xz - table), 0.0);
  float off = smoothstep(0.0, 9.0, length(past)), rim = 1.0 - smoothstep(26.0, 58.0, length(past));
  float a = smoothstep(0.36, 0.74, n) * mix(0.15 * down, 0.5, off) * rim;
  float d = fract(dot(floor(gl_FragCoord.xy), vec2(0.5, 0.25)) + 0.125 * mod(floor(gl_FragCoord.y), 2.0)) - 0.5;
  gl_FragColor = vec4(tint, floor(a * 24.0 + 0.5 + d) / 24.0);
  #include <colorspace_fragment>
}`;

function seeded(count: number, corners: [number, number][]): THREE.BufferGeometry {
  const roll = spread('drops'), each = corners.length, seed = new Float32Array(count * each * 4), corner = new Float32Array(count * each * 2), index: number[] = [];
  for (let i = 0; i < count; i++) {
    const v = [roll(), roll(), roll(), roll()];
    corners.forEach((c, j) => { seed.set(v, (i * each + j) * 4); corner.set(c, (i * each + j) * 2); });
    if (each === 4) index.push(i * 4, i * 4 + 1, i * 4 + 2, i * 4 + 2, i * 4 + 1, i * 4 + 3);
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(new Float32Array(count * each * 3), 3));
  g.setAttribute('seed', new THREE.BufferAttribute(seed, 4));
  g.setAttribute('corner', new THREE.BufferAttribute(corner, 2));
  if (index.length) g.setIndex(index);
  return g;
}

/** A boot's sole, eight texels by sixteen: heel, waist, ball, soft at the rim. */
function soleTexture(): THREE.DataTexture {
  const rows = ['..####..', '.######.', '.######.', '..####..', '..+##+..', '...++...', '..+##+..', '.+####+.', '.######.', '########', '########', '########', '+######+', '.######.', '.+####+.', '..+##+..'], data = new Uint8Array(8 * 16 * 4);
  rows.forEach((row, y) => [...row].forEach((c, x) => data.set([255, 255, 255, c === '#' ? 255 : c === '+' ? 130 : 0], (y * 8 + x) * 4)));
  const t = new THREE.DataTexture(data, 8, 16);
  t.magFilter = THREE.NearestFilter;
  t.minFilter = THREE.LinearMipmapLinearFilter;
  t.generateMipmaps = true;
  t.needsUpdate = true;
  return t;
}

const PRINTS = phoneTier ? 240 : 700;

export class Weather {
  /** The smoke and fires beyond the table. */
  private readonly far = new THREE.Group();
  /** What lies and strikes on the table itself. */
  readonly near = new THREE.Group();
  private readonly fallen = new THREE.Scene();
  private readonly uniforms = {
    time: { value: 0 }, ratio: { value: 1 }, snow: { value: 0 }, embers: { value: 0.08 }, centre: { value: new THREE.Vector3() }, box: { value: new THREE.Vector3(1, 1, 1) }, screen: { value: new THREE.Vector2(1, 1) },
    pixels: { value: 400 }, tilt: { value: 1 }, down: { value: 1 }, table: { value: new THREE.Vector2() }, noise: { value: null as THREE.Texture | null }, tint: { value: new THREE.Color(0x8d918c) },
  };
  private looping: THREE.Points[] = [];
  /** Which way from the table's middle each smoke column stands (the first of `looping`). */
  private columns: THREE.Vector2[] = [];
  private readonly rain: THREE.Mesh;
  private readonly flakes: THREE.Points;
  private splashes: THREE.Points | null = null;
  private mist: THREE.Mesh | null = null;
  private readonly prints: THREE.InstancedMesh;
  private printed = 0;
  /** Places under water, in inches: no print stays there. */
  private water: [number, number][] = [];
  private kicks: { o: THREE.Points; t0: number }[] = [];
  private theme: Theme | null = null;
  private table = '';
  private wetted = '';
  enabled = false;

  constructor(stage: THREE.Scene) {
    this.rain = new THREE.Mesh(seeded(phoneTier ? 320 : 760, [[-1, 0], [1, 0], [-1, 1], [1, 1]]), this.material(rainVertex, plainFragment, false));
    this.flakes = new THREE.Points(seeded(phoneTier ? 260 : 620, [[0, 0]]), this.material(flakeVertex, plainFragment, false));
    this.rain.frustumCulled = this.flakes.frustumCulled = false;
    this.rain.visible = this.flakes.visible = false;
    this.fallen.add(this.rain, this.flakes);
    const sole = new THREE.PlaneGeometry(1, 1).rotateX(-Math.PI / 2).rotateY(Math.PI);
    this.prints = new THREE.InstancedMesh(sole, new THREE.MeshBasicMaterial({ map: soleTexture(), transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -3, polygonOffsetUnits: -3 }), PRINTS);
    this.prints.count = 0;
    this.prints.frustumCulled = false;
    this.prints.renderOrder = -1;
    this.near.add(this.prints);
    this.far.visible = this.near.visible = false;
    stage.add(this.far, this.near);
  }

  private material(vertexShader: string, fragmentShader: string, solid: boolean): THREE.ShaderMaterial {
    return new THREE.ShaderMaterial({ vertexShader, fragmentShader, uniforms: this.uniforms, transparent: true, depthTest: solid, depthWrite: false, side: THREE.DoubleSide });
  }

  /** Puts the smoke columns and fires round a table of this size (all well off it, mostly behind). */
  private round(width: number, depth: number, pits: [number, number][]): void {
    const key = `${width}x${depth} ${pits.join(' ')}`;
    if (this.table === key) return;
    this.table = key;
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
    // One column's share of a joint geometry.
    const part = (g: THREE.BufferGeometry, i: number, of: number) => {
      const own = new THREE.BufferGeometry(), n = g.getAttribute('position').count / of;
      for (const [name, a] of Object.entries(g.attributes)) own.setAttribute(name, new THREE.BufferAttribute((a.array as Float32Array).slice(i * n * a.itemSize, (i + 1) * n * a.itemSize), a.itemSize));
      own.boundingSphere = g.boundingSphere;
      return own;
    };
    const smoke = at(particles(many({ n: 34, cell: PUFF, colours: [0x6e665e, 0x57504a, 0x86796a], alpha: 0.42, size: [0.9, 1.5], grow: 3.4, birth: [0, 13], life: [13, 13], speed: [0, 0.15], up: [0.9, 1.2], along: [0.35, 0, 0.05], spread: [1, 1, 1] }, columns.length), 1), columns, 1.5);
    const flames = at(particles(many({ n: 16, cell: FLAME, colours: [0xff8a1e, 0xffb43c, 0xc83c14], alpha: 0.75, size: [0.6, 1.1], grow: 0.35, birth: [0, 1], life: [0.5, 1], speed: [0, 0.15], up: [0.7, 1.8], spread: [1.6, 0.3, 1.6] }, fires.length), 2), fires, 0.4);
    const glows = at(particles(many({ n: 2, cell: GLOW, colours: [0xff6a18], alpha: 0.3, size: [3.2, 4.2], grow: 1.15, birth: [0, 2], life: [1.3, 2], speed: [0, 0], spread: [0.5, 0, 0.5] }, fires.length), 3), fires, 0.8);
    const embers = at(particles(many({ n: phoneTier ? 8 : 18, cell: CHIP, colours: [0xffc050, 0xff7a20], alpha: 1, size: [0.07, 0.13], grow: 0.4, birth: [0, 5], life: [2.5, 5], speed: [0.1, 0.6], up: [0.8, 2.2], along: [0.7, 0, 0.1], spread: [1.2, 0.3, 1.2] }, fires.length), 4), fires, 0.8);
    this.columns = columns.map(([x, z]) => new THREE.Vector2(x - width / 2, z - depth / 2).normalize());
    this.looping = [...columns.map((_, i) => points(part(smoke, i, columns.length), false, true)), points(flames, true, true), points(glows, true, true), points(embers, true, true)];
    if (pits.length) {
      const wisps = at(particles(many({ n: phoneTier ? 7 : 12, cell: PUFF, colours: [0x6f6a62, 0x5a564f, 0x7d7264], alpha: 0.2, size: [0.35, 0.7], grow: 3, birth: [0, 9], life: [9, 9], speed: [0, 0.08], up: [0.3, 0.5], along: [0.16, 0, 0.03], spread: [1.1, 0.1, 1.1] }, pits.length), 5), pits, 0.1);
      this.looping.push(points(wisps, false, true));
    }
    this.far.add(...this.looping);
  }

  /** Sets the weather over a table just drawn. `pools`: places under water, as shares of its size (ground.ts). */
  over(scene: Scene, theme: Theme, pools: number[], pits: [number, number][] = []): void {
    const { width, depth } = scene, { sky } = theme;
    if (theme !== this.theme) { this.clear(); this.theme = theme; }
    this.water = Array.from({ length: pools.length / 2 }, (_, i) => [pools[i * 2] * width, pools[i * 2 + 1] * depth]);
    this.round(width, depth, pits);
    this.uniforms.table.value.set(width, depth);
    this.uniforms.snow.value = sky === 'snow' ? 1 : 0;
    this.rain.visible = sky === 'rain';
    this.flakes.visible = sky !== 'rain';
    // On a dry day a little ash and dust, more where the land burned.
    const burnt = theme.land === 'ash' || theme.land === 'scorched';
    this.flakes.geometry.setDrawRange(0, sky === 'snow' ? Infinity : (burnt ? 380 : 260) * (sky === 'fog' ? 0.5 : 1) * (phoneTier ? 0.4 : 1));
    this.uniforms.embers.value = theme.land === 'scorched' ? 0.16 : burnt ? 0.08 : 0.05;
    const ink = this.prints.material as THREE.MeshBasicMaterial;
    ink.color.setHex(sky === 'snow' ? 0x4c5563 : 0x17110b);
    ink.opacity = sky === 'snow' ? 0.62 : 0.6;

    const wet = sky === 'rain' ? `${theme.name} ${width}x${depth} ${scene.terrain.length}` : '';
    if (wet !== this.wetted) {
      this.wetted = wet;
      if (this.splashes) { this.near.remove(this.splashes); this.splashes.geometry.dispose(); (this.splashes.material as THREE.Material).dispose(); this.splashes = null; }
      if (wet) this.near.add(this.splashes = this.strikes(scene, pools));
    }
    if (this.mist) { this.mist.visible = sky === 'fog'; }
    else if (sky === 'fog') this.near.add(this.mist = this.sheets());
  }

  private strikes(scene: Scene, pools: number[]): THREE.Points {
    const roll = spread('strikes'), dug = digs(scene), at: number[] = [], beat: number[] = [], many = Math.round(Math.min(1, scene.width * scene.depth / 2304) * (phoneTier ? 600 : 2200));
    const put = (x: number, z: number, wide: number, water: boolean) => {
      const inside = (r: { x0: number; y0: number; x1: number; y1: number }) => x > r.x0 - 0.1 && x < r.x1 + 0.1 && z > r.y0 - 0.1 && z < r.y1 + 0.1;
      // None on what stands on the table; those in a trench strike its floor.
      if (scene.terrain.some((t) => !(t.depth > 0) && t.parts.some(inside))) return;
      const deep = Math.max(0, ...dug.filter((d) => inside(d.r)).map((d) => d.depth));
      at.push(x, 0.03 - deep, z);
      beat.push(roll(), 2.4 + 3 * roll(), wide, water ? 1 : 0);
    };
    for (let i = 0; i < many; i++) put(roll() * scene.width, roll() * scene.depth, 0.24 + 0.16 * roll(), false);
    for (let i = 0; i < pools.length && i < many * 0.8; i += 2) put(pools[i] * scene.width, pools[i + 1] * scene.depth, 0.36 + 0.36 * roll(), true);
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(at, 3));
    g.setAttribute('beat', new THREE.Float32BufferAttribute(beat, 4));
    const o = new THREE.Points(g, this.material(splashVertex, splashFragment, true));
    o.frustumCulled = false;
    o.renderOrder = -1;
    return o;
  }

  private sheets(): THREE.Mesh {
    this.uniforms.noise.value ??= softNoise();
    const at: number[] = [], { x: w, y: d } = this.uniforms.table.value, out = 60;
    for (const y of phoneTier ? [0.3, 0.9] : [0.22, 0.55, 1.1]) for (const [x, z] of [[-out, -out], [-out, d + out], [w + out, d + out], [-out, -out], [w + out, d + out], [w + out, -out]]) at.push(x, y, z);
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(at, 3));
    const o = new THREE.Mesh(g, this.material(mistVertex, mistFragment, true));
    o.frustumCulled = false;
    o.renderOrder = -1;    // under every mark and ring
    return o;
  }

  /** A foot set down: its print, and what it throws up. */
  step(x: number, y: number, z: number, yaw: number, tall: number): void {
    const sky = this.theme?.sky;
    if (!this.near.visible || (sky !== 'rain' && sky !== 'snow')) return;
    const long = tall * 0.2, m = new THREE.Matrix4().compose(new THREE.Vector3(x + Math.sin(yaw) * long * 0.2, y + 0.012 + 0.0004 * (this.printed % 8), z + Math.cos(yaw) * long * 0.2), new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0, 1, 0), yaw), new THREE.Vector3(long * 0.48, 1, long));
    if (y < -0.1 || !this.water.some(([a, b]) => Math.hypot(a - x, b - z) < 0.8)) {
      this.prints.setMatrixAt(this.printed % PRINTS, m);
      this.prints.instanceMatrix.needsUpdate = true;
      this.prints.count = Math.min(PRINTS, ++this.printed);
    }
    if (this.kicks.length >= 10) return;
    const o = burst(sky === 'rain' ? 'mudKick' : 'snowKick', new THREE.Vector3(x, y + 0.03, z), tall * 0.55);
    this.near.add(o);
    this.kicks.push({ o, t0: performance.now() });
  }

  /** Every print gone (a new match, another weather). */
  clear(): void {
    this.printed = this.prints.count = 0;
    for (const k of this.kicks) this.near.remove(k.o);
    this.kicks = [];
  }

  /** Called every frame, before the picture is drawn. */
  frame(camera: THREE.PerspectiveCamera, target: THREE.Vector3, ratio: number, hidden: boolean): void {
    const on = this.enabled && !hidden;
    this.far.visible = this.near.visible = on;
    if (!on) return;
    const now = performance.now(), t = (now / 1000) % 3600, u = this.uniforms, look = camera.getWorldDirection(new THREE.Vector3()), reach = THREE.MathUtils.clamp(camera.position.distanceTo(target) * 1.1, 12, 110);
    u.time.value = t;
    u.ratio.value = ratio;
    u.box.value.set(reach * Math.max(1, camera.aspect * 0.8), reach, reach * 1.1);
    u.centre.value.copy(camera.position).addScaledVector(look, reach * 0.5);
    u.screen.value.set(window.innerWidth * ratio, window.innerHeight * ratio);
    u.pixels.value = window.innerHeight * ratio / 2;
    u.tilt.value = Math.max(0.25, -look.y);
    u.down.value = 1 - 0.55 * THREE.MathUtils.smoothstep(-look.y, 0.6, 0.98);
    // A column between the camera and the table would hide models: it sinks away as the view comes round behind it.
    const from = new THREE.Vector2(camera.position.x - this.uniforms.table.value.x / 2, camera.position.z - this.uniforms.table.value.y / 2).divideScalar(Math.max(1, camera.position.distanceTo(target)));
    this.columns.forEach((c, i) => { (this.looping[i].material as THREE.ShaderMaterial).uniforms.unit.value = 1 - THREE.MathUtils.smoothstep(c.dot(from), 0.1, 0.5); });
    for (const o of this.looping) (o.material as THREE.ShaderMaterial).uniforms.age.value = t + 30;
    this.kicks = this.kicks.filter(({ o, t0 }) => {
      const p = (now - t0) / 600;
      setAge(o, p);
      if (p >= 1) this.near.remove(o);
      return p < 1;
    });
  }

  /** What falls, over the finished picture. */
  draw(renderer: THREE.WebGLRenderer, camera: THREE.Camera): void {
    if (!this.near.visible || (!this.rain.visible && !this.flakes.visible)) return;
    const clears = renderer.autoClear;
    renderer.autoClear = false;
    renderer.setRenderTarget(null);
    renderer.render(this.fallen, camera);
    renderer.autoClear = clears;
  }
}
