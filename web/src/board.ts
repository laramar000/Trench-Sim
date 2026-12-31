import { ahead, beyond, ringRound, slab, wallRound, yawOf, type Oval } from './oval';
import * as THREE from 'three';
import { Pieces, ladder, rough, ruin, ruinBody, sandbags, tower as towerDress } from './dress';
import { dressTable } from './build';
import { surroundings } from './scenery';
import { THEMES, skyOf, themeOf, weathered, type Sky, type Theme } from './theme';
import { spread } from './spread';
import { Kit } from './kit';
import { around, brinks, parapets, digs, earthworks, holed } from './trench';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { clone as cloneSkinned } from 'three/examples/jsm/utils/SkeletonUtils.js';
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js';
import { CSS2DObject, CSS2DRenderer } from 'three/examples/jsm/renderers/CSS2DRenderer.js';
import { psxMaterial } from './psx';
import { Pipeline, SUN, crisp, phone, phoneTier, sky, standard, upgrade } from './high';
import { highGraphics } from './store';
import { photographedSky, type Sky as Photo } from './sky';
import { mud, mudMaterial, setRelief } from './ground';
import { raisedGround } from './raised';
import type { Model, Rect, Scene, Terrain } from './types';
import { Animator, type Unit } from './anim/animator';
import { addMarkers } from './markers';
import { Weather } from './weather';
import { weatherOn } from './store';
import { Rig } from './rig';
import { chestOf, loadOf, modelsOf, type Load } from './anim/loadout';
import { regrip, thrown } from './anim/regrip';
import { Dragon } from './dragon';

// The battlefield drawn from the rules engine's board description: ground, zones, terrain, models. Inches in the scene,
// x along the table, z down it (the table's y), height up. Decoration only: nothing here decides anything.
interface Catalog { entries: Record<string, string | { file: string; height?: number }> }

const SEAT = { one: new THREE.Color().setRGB(0.36, 0.56, 0.92, THREE.SRGBColorSpace), two: new THREE.Color().setRGB(0.86, 0.30, 0.26, THREE.SRGBColorSpace) };

// Grimdark: seat colours drawn on the figures drain toward grey and darken (BoardView.Grimdark in the Godot client).
function grimdark(c: THREE.Color): THREE.Color {
  const s = new THREE.Color().copy(c).convertLinearToSRGB();
  const grey = 0.3 * s.r + 0.59 * s.g + 0.11 * s.b;
  return new THREE.Color().setRGB(
    (s.r + (grey - s.r) * 0.45) * 0.6, (s.g + (grey - s.g) * 0.45) * 0.6, (s.b + (grey - s.b) * 0.45) * 0.6, THREE.SRGBColorSpace);
}

/** How far over the view can be leant (from straight down): low enough to look along the table, never to the ground. */
const MAX_TILT = Math.PI * 0.42;

/** How much larger than the catalogue height the figures are drawn (display only). */
const FIGURE_SCALE = 1.3;

export class Board {
  readonly renderer: THREE.WebGLRenderer;
  readonly camera: THREE.PerspectiveCamera;
  readonly controls: OrbitControls;
  readonly stage = new THREE.Scene();
  private readonly loader = new GLTFLoader();
  private readonly textures = new THREE.TextureLoader();
  private catalog: Catalog = { entries: {} };
  private readonly figures = new Map<string, Promise<THREE.Group | null>>();
  private content = new THREE.Group();
  /** The modelled terrain pieces; null until loaded, or if the file is missing (then plain boxes are drawn). */
  private kit: Kit | null = null;
  private sceneToken = 0;
  private readonly labels = new CSS2DRenderer();
  private readonly facing = new Map<string, number>();
  private readonly lastAt = new Map<string, { x: number; y: number }>();
  /** Every model drawn now, as the animator poses it. */
  private units = new Map<string, Unit>();
  readonly animator: Animator;
  readonly weather: Weather;
  private scene: Scene | null = null;
  private readonly picks: { id: string; x: number; y: number; radius: number; oval?: Oval | null; standing: number; tag: HTMLElement }[] = [];
  private readonly ray = new THREE.Raycaster();
  /** The model picked by clicking its base (display only: picking decides nothing). */
  selected: string | null = null;
  private readonly surfaces: THREE.Object3D[] = [];
  /** How many figures stood in the last drawn scene, how many fell back to a plain shape (for the page's checks). */
  stats = { figures: 0, plain: 0, terrain: 0, models: 0 };

  private readonly ambient = new THREE.AmbientLight(0xffffff, 1.6);
  private readonly sun = new THREE.DirectionalLight(0xfff0d8, 2.2);
  private readonly pipeline: Pipeline;
  private environment: THREE.Texture | null = null;
  /** The photographed sky, once it has loaded (High only); until then, or if it cannot, the generated one lights the table. */
  private photo: Photo | null = null;
  private photoAsked = false;
  private highContrast = false;
  /** "High" graphics (docs/rendering.md); false is the look before it. */
  high = highGraphics();

  constructor(readonly canvas: HTMLCanvasElement, private readonly base: string) {
    this.renderer = new THREE.WebGLRenderer({ canvas, antialias: true });
    // Never draw below 1.5x (a plain screen is supersampled, so small figures keep their detail).
    this.renderer.setPixelRatio(Math.min(Math.max(window.devicePixelRatio, 1.5), 2));
    this.stage.fog = new THREE.Fog(0x382b1f, 45, 170); // haze toward the mud colour, so the ruins round the table fade
    this.stage.background = new THREE.Color(0x382b1f); // a mud shade behind the table, the same as the Godot client's (0.22, 0.17, 0.12)
    this.camera = new THREE.PerspectiveCamera(40, 1, 0.5, 400);
    this.controls = new OrbitControls(this.camera, canvas);
    this.controls.enableDamping = true;
    this.controls.maxPolarAngle = MAX_TILT;
    this.controls.screenSpacePanning = false;   // pan along the ground, so no angle can drag the view under it
    this.stage.add(this.ambient);
    this.sun.position.set(-20, 40, 10);
    this.stage.add(this.sun, this.sun.target);
    this.stage.add(this.content);
    this.animator = new Animator(this.stage);
    this.weather = new Weather(this.stage);
    this.weather.enabled = weatherOn();
    this.animator.onStep = (x, y, z, yaw, tall) => this.weather.step(x, y, z, yaw, tall);
    const overlay = this.labels.domElement;
    overlay.style.cssText = 'position:fixed;left:0;top:0;pointer-events:none;overflow:hidden;';
    document.body.appendChild(overlay);
    window.addEventListener('resize', () => this.resize());
    this.renderer.localClippingEnabled = true;
    this.pipeline = new Pipeline(this.renderer);
    this.pipeline.veil = this.weather.near;
    this.look();
    // Left drag pans, right drag orbits, the wheel zooms; a left click acts, a right click that did not drag cancels.
    // One finger pans; two fingers are read here (gestures), as a map app does: pinch, twist and tilt.
    this.controls.touches = { ONE: THREE.TOUCH.PAN, TWO: null };
    this.controls.mouseButtons = { LEFT: THREE.MOUSE.PAN, MIDDLE: THREE.MOUSE.DOLLY, RIGHT: THREE.MOUSE.ROTATE };
    // A drag, orbit or zoom by the player leaves the model that was being followed.
    this.controls.addEventListener('start', () => { this.watching = null; });
    canvas.addEventListener('contextmenu', (e) => e.preventDefault());
    let down = { x: 0, y: 0 };
    let dragged = false;   // moved since the press, even if it came back: a drag, not a click
    // A finger cannot hover: holding it still on terrain for half a second shows what the piece is, until the next touch.
    let hold: ReturnType<typeof setTimeout> | null = null;
    const stopHold = (): void => { if (hold) { clearTimeout(hold); hold = null; } };
    const gesturing = this.gestures();
    canvas.addEventListener('pointerdown', (e) => {
      if (e.pointerType === 'touch' && gesturing()) { stopHold(); this.onTerrain(null, 0, 0); return; }
      down = { x: e.clientX, y: e.clientY };
      dragged = false;
      if (e.pointerType !== 'touch') return;
      this.onTerrain(null, 0, 0);
      stopHold();
      const x = e.clientX, y = e.clientY;
      hold = setTimeout(() => { hold = null; const at = this.pointAt(x, y); if (at && !at.model) this.onTerrain(this.terrainAt(at.x, at.y), x, y); }, 500);
    });
    canvas.addEventListener('pointercancel', stopHold);
    let lastUp = { t: -1e9, x: 0, y: 0 };
    canvas.addEventListener('pointerup', (e) => {
      stopHold();
      // A finger of a two-finger gesture lifting is never a tap.
      if ((e.pointerType === 'touch' && gesturing()) || dragged || Math.hypot(e.clientX - down.x, e.clientY - down.y) >= 5) return;
      if (e.button === 2) this.onRightClick();
      else if (e.button === 0) {
        // (When it was pressed, not when a busy page got round to it.)
        const now = e.timeStamp, second = now - lastUp.t < 400 && Math.hypot(e.clientX - lastUp.x, e.clientY - lastUp.y) < 8;
        lastUp = second ? { t: -1e9, x: 0, y: 0 } : { t: now, x: e.clientX, y: e.clientY };
        const at = this.tagAt(e.clientX, e.clientY) ?? this.pointAt(e.clientX, e.clientY);
        if (!at) return;
        if (second) this.onDoubleClick(at); // the second press of a double-click is never a click
        else this.onClick(at, e.shiftKey);
      }
    });
    let hoverAt = '';
    canvas.addEventListener('pointermove', (e) => {
      if (e.buttons !== 0 && Math.hypot(e.clientX - down.x, e.clientY - down.y) >= 5) dragged = true;
      if (hold && Math.hypot(e.clientX - down.x, e.clientY - down.y) >= 8) stopHold();
      if (e.pointerType === 'touch' || e.buttons !== 0) return;
      const at = this.pointAt(e.clientX, e.clientY);
      this.onTerrain(at && !at.model ? this.terrainAt(at.x, at.y) : null, e.clientX, e.clientY);
      const key = at ? `${Math.round(at.x * 10)},${Math.round(at.y * 10)}` : '';
      if (at && key !== hoverAt) { hoverAt = key; this.onHover(at); }
    });
    canvas.addEventListener('pointerleave', (e) => { if (e.pointerType !== 'touch') this.onTerrain(null, 0, 0); });
    this.loop();
  }

  /** Two fingers on the table: pinch to zoom, twist to turn, both dragged up or down to tilt; whatever is between them stays
   *  between them. Returns whether a gesture is on, or was and a finger is still down (so no tap comes of it). */
  private gestures(): () => boolean {
    const fingers = new Map<number, { x: number; y: number; fromX: number; fromY: number }>();
    let kind: 'tilt' | 'free' | null = null, held = false, twisted = 0, turning = false;
    const pair = () => { const [a, b] = [...fingers.values()]; return { x: (a!.x + b!.x) / 2, y: (a!.y + b!.y) / 2, far: Math.hypot(b!.x - a!.x, b!.y - a!.y), angle: Math.atan2(b!.y - a!.y, b!.x - a!.x) }; };
    const restart = (): void => { kind = null; twisted = 0; turning = false; for (const f of fingers.values()) { f.fromX = f.x; f.fromY = f.y; } };
    this.canvas.addEventListener('pointerdown', (e) => {
      if (e.pointerType !== 'touch') return;
      if (e.isPrimary) { fingers.clear(); held = false; }
      fingers.set(e.pointerId, { x: e.clientX, y: e.clientY, fromX: e.clientX, fromY: e.clientY });
      if (fingers.size > 1) { held = true; restart(); }
    });
    this.canvas.addEventListener('pointermove', (e) => {
      const f = fingers.get(e.pointerId);
      if (!f) return;
      if (fingers.size !== 2 || !this.controls.enabled) { f.x = e.clientX; f.y = e.clientY; return; }
      const was = pair();
      f.x = e.clientX; f.y = e.clientY;
      const now = pair();
      if (!kind) {
        // Read once both have moved a little, or one a lot: side by side and going the same way up or down is a tilt.
        const [a, b] = [...fingers.values()].map((q) => ({ dx: q.x - q.fromX, dy: q.y - q.fromY, far: Math.hypot(q.x - q.fromX, q.y - q.fromY) }));
        if (Math.min(a!.far, b!.far) < 8 && Math.max(a!.far, b!.far) < 30) return;
        const beside = Math.abs(Math.sin(now.angle)) < 0.7, upright = [a!, b!].every((q) => Math.abs(q.dy) > 1.5 * Math.abs(q.dx));
        kind = beside && upright && a!.dy * b!.dy > 0 ? 'tilt' : 'free';
      }
      if (kind === 'tilt') { this.tilt((was.y - now.y) / this.canvas.clientHeight * Math.PI * 1.5); return; }
      // A small twist is taken for an unsteady pinch.
      let twist = now.angle - was.angle;
      twist -= Math.round(twist / (Math.PI * 2)) * Math.PI * 2;
      twisted += twist;
      turning ||= Math.abs(twisted) > 0.14;
      this.grab(was, now, was.far > 0 && now.far > 0 ? was.far / now.far : 1, turning ? -twist : 0);
    });
    const lift = (e: PointerEvent): void => { if (fingers.delete(e.pointerId)) restart(); };
    // On the window, so it is heard after the canvas's own tap handler; `held` stays until the next first finger.
    this.canvas.addEventListener('pointercancel', lift);
    window.addEventListener('pointerup', lift);
    return () => held;
  }

  /** The point of the ground under a place on the page (what the camera looks at, when that is sky). */
  private groundAt(x: number, y: number): THREE.Vector3 {
    const rect = this.canvas.getBoundingClientRect();
    this.camera.updateMatrixWorld();
    this.ray.setFromCamera(new THREE.Vector2(((x - rect.left) / rect.width) * 2 - 1, -((y - rect.top) / rect.height) * 2 + 1), this.camera);
    const hit = this.ray.ray.intersectPlane(new THREE.Plane(new THREE.Vector3(0, 1, 0), 0), new THREE.Vector3());
    return hit && hit.distanceTo(this.camera.position) < this.camera.position.distanceTo(this.controls.target) * 3 ? hit : this.controls.target.clone();
  }

  /** Carries the ground under `from` to `to`, scaled by `by` and turned by `angle` about it. */
  private grab(from: { x: number; y: number }, to: { x: number; y: number }, by: number, angle: number): void {
    const t = this.controls.target, at = this.groundAt(from.x, from.y), up = new THREE.Vector3(0, 1, 0);
    const dist = this.camera.position.distanceTo(t), k = THREE.MathUtils.clamp(dist * by, Math.min(dist, 6), Math.max(dist, 220)) / dist;
    for (const p of [this.camera.position, t]) p.sub(at).applyAxisAngle(up, -angle).multiplyScalar(k).add(at);
    this.camera.lookAt(t);
    const slid = at.sub(this.groundAt(to.x, to.y));
    slid.y = 0;
    this.camera.position.add(slid);
    t.add(slid);
    this.controls.update();
  }

  /** Leans the view further over (positive) or back toward straight down, about what it looks at. */
  private tilt(by: number): void {
    const t = this.controls.target, off = new THREE.Spherical().setFromVector3(this.camera.position.clone().sub(t));
    off.phi = THREE.MathUtils.clamp(off.phi + by, 0.01, this.controls.maxPolarAngle);
    this.camera.position.setFromSpherical(off).add(t);
    this.controls.update();
  }

  /** Spends what is left of a drag's glide, so that a view set by hand stays where it is put. */
  private settle(): void {
    this.controls.enableDamping = false;
    this.controls.update();
    this.controls.enableDamping = true;
  }

  private loop(): void {
    this.renderer.setAnimationLoop(() => { this.animator.frame(); this.beast?.frame(this.animator.idle); this.pulse(); this.cameraStep(); this.follow(); this.controls.update(); this.sightStep(); this.aimReticle(); this.draw(); this.labels.render(this.stage, this.camera); this.onFrame(); });
  }

  /** The haze over the table is never thicker for standing farther back (an upright phone), so it hides nothing on it. */
  private clearView(): void {
    const { thick } = this.theme, fog = this.stage.fog, back = this.highContrast ? 1 : Math.max(1, this.camera.position.distanceTo(this.controls.target) / 50);
    if (fog instanceof THREE.FogExp2) fog.density = thick / back;
    else if (fog instanceof THREE.Fog) { fog.near = 45 * back; fog.far = 170 * back; }
  }

  private draw(): void {
    this.clearView();
    const steady = this.animator.shake.apply(this.camera, performance.now() / 1000);
    this.weather.frame(this.camera, this.controls.target, this.renderer.getPixelRatio(), this.highContrast);
    if (this.high) { this.pipeline.focus = this.focusAt(); this.pipeline.render(this.stage, this.camera, this.animator.moving); }
    else { this.renderer.setRenderTarget(null); this.renderer.render(this.stage, this.camera); }
    this.weather.draw(this.renderer, this.camera);
    steady();
  }

  /** Lights, sky, shadows and tone mapping for the chosen graphics. */
  private look(): void {
    const high = this.high;
    // Classic supersamples from 1.5x; High anti-aliases over time, so it draws at the screen's own size up to 1.5x.
    this.renderer.setPixelRatio(high ? Math.min(window.devicePixelRatio, phoneTier ? phone.pixelRatio : 1.5) : Math.min(Math.max(window.devicePixelRatio, 1.5), 2));
    this.renderer.toneMappingExposure = 1.15;
    this.renderer.shadowMap.enabled = high;
    this.renderer.shadowMap.type = phoneTier ? phone.shadowType : THREE.PCFSoftShadowMap;
    this.environment ??= high ? sky(this.renderer) : null;
    this.stage.environment = high ? this.photo?.environment ?? this.environment : null;
    this.lights();
    this.sun.castShadow = high;
    const shadow = phoneTier ? phone.shadowSize : 2048;
    this.sun.shadow.mapSize.set(shadow, shadow);
    this.sun.shadow.bias = -0.0004;
    this.sun.shadow.normalBias = 0.03;
    this.backdrop();
    if (high && !this.photoAsked) {
      this.photoAsked = true;
      photographedSky(this.renderer, `${this.base}sky/overcast.hdr`)
        .then((photo) => { this.photo = photo; if (this.high) this.stage.environment = photo.environment; this.backdrop(); })
        .catch((e) => console.warn('The photographed sky did not load; the generated one stays.', e));
    }
    this.resize();
  }

  /** How bright it is under this sky: less sun and more even light when it is overcast. */
  private lights(): void {
    this.pipeline.grade = this.highContrast ? null : this.theme.grade;
    this.renderer.toneMapping = !this.high ? THREE.NoToneMapping : phoneTier && !this.highContrast ? THREE.CustomToneMapping : THREE.ACESFilmicToneMapping;
    const { sky, sun } = this.theme, snow = sky === 'snow';
    this.stage.environmentIntensity = snow ? 0.8 : sky === 'fog' ? 0.95 : sky === 'rain' ? 0.8 : 0.85;
    this.ambient.intensity = this.high ? 0 : snow ? 1.5 : sky === 'fog' ? 1.75 : sky === 'rain' ? 1.45 : 1.6;
    this.sun.intensity = (this.high ? 2.6 : 2.2) * (this.high ? sun : 0.5 + sun / 2);
    this.sun.color.setHex(sky === 'clear' ? 0xfff0d8 : 0xe9edf2);
  }

  /** The name of the match (its seed or code), from which its weather comes; '' for a table without one. */
  private match = '';
  /** A weather asked for by name, whatever the match says (a developer's: ?weather=). */
  forced: Sky | null = null;
  /** How strongly surfaces vary by place (noise.ts); less under snow, which would look dirty. */
  private get worn(): number { return this.theme.sky === 'snow' ? 0.45 : 1; }
  get sky(): Sky { return !this.weather.enabled || this.highContrast ? 'clear' : this.forced ?? skyOf(this.match); }

  /** Weather on or off: the table is drawn again in it. */
  async setWeather(on: boolean): Promise<void> {
    this.weather.enabled = on;
    if (this.scene) await this.show(this.scene);
  }

  /** The sun and its shadow cover the table. */
  private sunOver(scene: Scene): void {
    const centre = new THREE.Vector3(scene.width / 2, 0, scene.depth / 2), reach = Math.hypot(scene.width, scene.depth) / 2 + 4;
    this.sun.target.position.copy(centre);
    this.sun.position.copy(centre).addScaledVector(SUN, reach * 2);
    const c = this.sun.shadow.camera;
    c.left = c.bottom = -reach;
    c.right = c.top = reach;
    c.near = 1;
    c.far = reach * 4;
    c.updateProjectionMatrix();
  }

  /** Switches between Classic and High and redraws the table. */
  async setGraphics(high: boolean): Promise<void> {
    if (high === this.high) return;
    this.high = high;
    this.figures.clear(); this.loads.clear();
    this.look();
    if (this.scene) await this.show(this.scene);
  }

  /** What a frame of the table now shown costs in each mode, in milliseconds (the graphics chip is waited for). */
  async measure(frames = 40): Promise<{ high: boolean; ms: number; calls: number; triangles: number }[]> {
    const was = this.high, found = [];
    const gl = this.renderer.getContext(), pixel = new Uint8Array(4);
    this.renderer.setAnimationLoop(null);
    for (const high of [false, true]) {
      await this.setGraphics(high);
      this.renderer.info.autoReset = false;
      for (let i = 0; i < 4; i++) this.draw();
      gl.readPixels(0, 0, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, pixel);
      this.renderer.info.reset();
      const start = performance.now();
      // The view drifts, as when it is being dragged: the dearest case for High.
      const home = this.camera.position.clone();
      for (let i = 0; i < frames; i++) { this.camera.position.x = home.x + Math.sin(i / 6) * 0.4; this.draw(); gl.readPixels(0, 0, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, pixel); }
      this.camera.position.copy(home);
      found.push({ high, ms: (performance.now() - start) / frames, calls: Math.round(this.renderer.info.render.calls / frames), triangles: Math.round(this.renderer.info.render.triangles / frames) });
      this.renderer.info.autoReset = true;
    }
    await this.setGraphics(was);
    this.loop();
    return found;
  }

  async load(): Promise<void> {
    this.catalog = await (await fetch(`${this.base}assets/catalog.json`)).json() as Catalog;
    this.kit = await Kit.load(`${this.base}assets/terrain/kit.glb`);
  }

  resize(): void {
    const w = window.innerWidth, h = window.innerHeight;
    this.renderer.setSize(w, h, false);
    // setSize(.., false) leaves the style alone, so with a pixel ratio above 1 the canvas would be drawn that much larger than the window.
    this.canvas.style.width = `${w}px`;
    this.canvas.style.height = `${h}px`;
    this.labels.setSize(w, h);
    this.camera.aspect = w / h;
    this.camera.updateProjectionMatrix();
    this.pipeline?.resize();
  }

  /** Looks at a table point (inches) without changing the camera's angle or distance. */
  centreAt(x: number, y: number): void {
    const target = new THREE.Vector3(x, 0, y);
    this.camera.position.add(target.clone().sub(this.controls.target));
    this.controls.target.copy(target);
    this.controls.update();
  }

  /** The model the camera is following while it acts; null when the player has the camera. */
  private watching: string | null = null;

  /** Centres on a model and follows it while its action plays. The aim view keeps the camera. */
  watch(id: string): void {
    if (this.aim) return;
    this.watching = id;
    this.follow();
  }

  /** Where the camera is looking, in table inches. */
  looking(): { x: number; y: number } { return { x: this.controls.target.x, y: this.controls.target.z }; }

  /** Keeps the followed model under the camera while it moves, then lets the camera stay where the action ended. */
  private follow(): void {
    if (!this.watching || this.aim || this.tween) return;
    const u = this.units.get(this.watching);
    if (u) this.centreAt(u.group.position.x, u.group.position.z);
    if (!this.animator.moving) this.watching = null;
  }

  /** Looks at the middle of the table without changing the camera's angle or distance. */
  centre(scene: Scene): void { this.centreAt(scene.width / 2, scene.depth / 2); }

  /** Angled, facing north, the whole table (the Godot client's Reset view). Fit does the same: it undoes any orbit. */
  fit(scene: Scene): void { this.resetView(scene); }
  resetView(scene: Scene): void { this.watching = null; this.topDown = false; this.settle(); this.frame(scene); }

  private frame(scene: Scene): void {
    const cx = scene.width / 2, cz = scene.depth / 2;
    const reach = Math.max(scene.width, scene.depth);
    const dx = 0, dz = 1;
    // Stand just far enough back that the whole table is in the picture, clear of the top bar, at any window shape.
    const lean = this.topDown ? 0.01 / (reach * 1.5) : 0.9;
    const corners = [0, scene.width].flatMap((x) => [0, scene.depth].map((z) => new THREE.Vector3(x, 0, z)));
    // Towers, banks and wagons stand above the table: their tops belong in the picture too.
    for (const { area, height } of scene.terrain) if (height > 3) for (const x of [area.x0, area.x1]) corners.push(new THREE.Vector3(x, height, area.y0), new THREE.Vector3(x, height, area.y1));
    if (scene.dragon) corners.push(new THREE.Vector3(scene.dragon.x, 6, scene.dragon.y));
    const target = new THREE.Vector3(cx, 0, cz), away = new THREE.Vector3(dx * lean, 1, dz * lean).normalize();
    const look = (dist: number): { min: number; max: number; wide: number } => {
      this.camera.position.copy(target).addScaledVector(away, dist);
      this.camera.lookAt(target);
      this.camera.updateMatrixWorld();
      const p = corners.map((c) => c.clone().project(this.camera));
      return { min: Math.min(...p.map((q) => q.y)), max: Math.max(...p.map((q) => q.y)), wide: Math.max(...p.map((q) => Math.abs(q.x))) };
    };
    let near = reach * 0.3, far = reach * 8;
    for (let pass = 0; pass < 3; pass++) {
      near = reach * 0.3; far = reach * 8;
      for (let i = 0; i < 30; i++) {
        const mid = (near + far) / 2, seen = look(mid);
        if (seen.wide <= 0.97 && seen.max - seen.min <= 1.78) far = mid; else near = mid;
      }
      // Slide the view so the table sits between the bottom edge and the top bar.
      const seen = look(far), slide = ((seen.max + seen.min) / 2 + 0.06) * far * Math.tan(this.camera.fov * Math.PI / 360) / away.y;
      target.x -= dx * slide; target.z -= dz * slide;
    }
    look(far);
    this.controls.target.copy(target);
    this.controls.update();
  }

  private topDown = false;

  /** What the last double-click centred on, to tell a second one on the same thing (it zooms in). */
  private focusKey: string | null = null;

  /** A double-click: centre on a model or an objective keeping the zoom; on what is already centred, zoom in a step (down to 8 inches). */
  focus(key: string, x: number, y: number): void {
    this.watching = null;
    const t = this.controls.target;
    const centred = this.focusKey === key && Math.hypot(t.x - x, t.z - y) < 0.3;
    this.centreAt(x, y);
    this.focusKey = key;
    if (!centred) return;
    const off = this.camera.position.clone().sub(this.controls.target), dist = off.length();
    if (dist > 8) { off.multiplyScalar(Math.max(8, dist * 0.6) / dist); this.camera.position.copy(this.controls.target).add(off); this.controls.update(); }
  }

  /** The arrow keys: pan along the table as the screen sees it (up is away from the camera). */
  pan(right: number, away: number): void {
    this.watching = null;
    const f = new THREE.Vector3(this.controls.target.x - this.camera.position.x, 0, this.controls.target.z - this.camera.position.z);
    if (f.lengthSq() < 1e-6) f.set(0, 0, -1);
    f.normalize();
    const move = new THREE.Vector3(-f.z * right + f.x * away, 0, f.x * right + f.z * away);
    this.camera.position.add(move);
    this.controls.target.add(move);
    this.controls.update();
  }

  /** Q and E: turn the view a quarter turn round what it looks at. */
  turn(quarters: number): void {
    this.watching = null;
    const t = this.controls.target, a = quarters * Math.PI / 2, c = Math.cos(a), s = Math.sin(a);
    const ox = this.camera.position.x - t.x, oz = this.camera.position.z - t.z;
    this.camera.position.x = t.x + ox * c - oz * s;
    this.camera.position.z = t.z + ox * s + oz * c;
    this.controls.update();
  }

  /** T: top-down or angled, looking at the same place from the same distance. */
  toggleTop(): void {
    const t = this.controls.target, off = this.camera.position.clone().sub(t), dist = off.length();
    this.topDown = !this.topDown;
    const flat = Math.hypot(off.x, off.z) || 1;
    const lean = this.topDown ? 0.02 : 0.74; // horizontal share of the distance: nearly none from above, as the starting view otherwise
    const horiz = dist * lean, height = Math.sqrt(Math.max(0, dist * dist - horiz * horiz));
    this.camera.position.set(t.x + off.x / flat * horiz, t.y + height, t.z + off.z / flat * horiz);
    this.controls.update();
  }

  /** + and -: closer or further, towards what the camera looks at. */
  zoom(factor: number): void {
    this.watching = null;
    const t = this.controls.target;
    this.camera.position.sub(t).multiplyScalar(factor).add(t);
    this.controls.update();
  }

  async show(scene: Scene): Promise<void> {
    const token = ++this.sceneToken;
    const group = new THREE.Group();
    this.scene = scene;
    this.stats = { figures: 0, plain: 0, terrain: scene.terrain.length, models: scene.models.length };
    this.picks.length = 0;
    this.pulses.length = 0;
    this.surfaces.length = 0;
    const sky = this.sky, theme = this.high ? themeOf(scene, sky) : weathered(THEMES.mud, sky);   // Classic has the one land
    if (theme !== this.theme) { this.theme = theme; this.backdrop(); this.lights(); }
    await this.ground(group, scene);
    group.traverse((o) => { o.userData.ground = true; });   // the ground takes shadows and throws none
    this.zones(group, scene);
    // Raised ground is drawn as earth; what stands on it is drawn that much higher.
    const onGround = new Map<number, typeof scene.terrain>();
    scene.terrain.forEach((t) => {
      if (t.raised || t.sheer) { this.mound(group, t, scene); return; }
      const base = t.base ?? 0;
      onGround.set(base, [...(onGround.get(base) ?? []), t]);
    });
    for (const [base, pieces] of onGround) {
      const upon = new THREE.Group();
      upon.position.y = base;
      group.add(upon);
      pieces.forEach((t) => this.terrain(upon, t, scene));
      if (this.kit) upon.add(dressTable(this.kit, { ...scene, terrain: pieces }, theme));
    }
    const land = surroundings(this.kit, scene, this.theme, this.high ? () => mudMaterial(mud(32, 32, true, this.theme), 1, this.worn) : sky === 'clear' ? null : () => new THREE.MeshLambertMaterial({ map: mud(32, 32, true, this.theme, true).map }), this.high);
    group.add(land);
    group.traverse((o) => { o.userData.worn = this.worn; });   // the land and what is built on it, no figure or mark
    for (const c of scene.craters) this.disc(group, c.x, c.y, c.radius, -0.02, 0x2a2118, 1, `Pit ${c.depth.toFixed(1)}"`);
    for (const m of scene.mines) this.disc(group, m.x, m.y, m.radius, 0.03, 0x8a2a1c, 1, `M${m.id.split('-').pop()}${m.known === 'dud' ? ' dud' : m.known === 'live' ? ' live' : ''}`);
    for (const g of scene.gasClouds) this.disc(group, g.x, g.y, g.reach, 0.05, 0x7a9a3a, 0.25, 'Gas');
    for (const c of scene.caches) this.crate(group, c.x, c.y, c.destroyed, `C${c.id.split('-').pop()}${c.destroyed ? ' x' : ''}`);
    for (const r of scene.relics) this.pillar(group, r.x, r.y, 0.7, 0xc9b27a, `R${r.id.split('-').pop()}`);
    for (const s of scene.samples) if (s.count) this.pillar(group, s.x + (s.carried ? 0.6 : 0), s.y, s.carried ? 0.5 : 0.3, s.crate ? 0x9a7a3a : 0x7fbf5a, `${s.crate ? 'Crate' : 'Ichor'}${s.count > 1 || !s.crate ? ` ${s.count}` : ''}`);
    for (const sh of scene.shrines) this.pillar(group, sh.x, sh.y, sh.height, sh.seat === 'one' ? 0x3a4f7a : 0x7a3a34, sh.mark, sh.radius);
    this.links(group, scene);
    this.facings(scene);
    this.units = new Map();
    const beast = scene.dragon ? await this.dragon(group, scene, scene.dragon) : null;
    if (token !== this.sceneToken) return;
    this.beast = beast;
    await Promise.all([...scene.models.map((m) => this.model(group, scene, m, true)), ...scene.fallen.map((m) => this.model(group, scene, m, false))]);
    if (token !== this.sceneToken) return;
    if (this.high) upgrade(group);
    this.clearSight(land);
    if (this.beast) group.add(this.beast.holder);
    this.sunOver(scene);
    this.weather.over(scene, this.theme, this.high || sky !== 'clear' ? mud(scene.width, scene.depth, false, this.theme, !this.high).pools : [], land.userData.pits);
    this.onSky(sky);
    this.stage.remove(this.content);
    this.content.traverse((o) => { if (o instanceof THREE.Mesh && !o.userData.shared) o.geometry.dispose(); });
    this.content.traverse((o) => { if (o instanceof CSS2DObject) o.element.remove(); });
    this.content = group;
    this.stage.add(group);
    const dug = digs(scene);
    this.animator.level = (x, y) => { let deep = 0; for (const { r, depth } of dug) if (depth > deep && x > r.x0 && x < r.x1 && y > r.y0 && y < r.y1) deep = depth; return -deep; };
    this.animator.brinks = brinks(scene); this.animator.low = parapets(scene);
    this.animator.bind(this.units);
    this.mark();
  }

  /** Called with the weather each time the table is drawn. */
  onSky: (sky: Sky) => void = () => {};
  // What of the land round the table stands on the camera's side of it and taller than a man is left out of the picture,
  // so no ruin comes between the player and the table however the view is turned. (Cut: beyond the edge AND above 3".)
  private readonly sight = [new THREE.Plane(), new THREE.Plane(new THREE.Vector3(0, -1, 0), 3)];
  private clearSight(land: THREE.Object3D): void {
    land.traverse((o) => {
      if (!(o instanceof THREE.Mesh) || o.userData.ground) return;
      const m = o.material as THREE.Material;
      m.clippingPlanes = this.sight;
      m.clipIntersection = true;
      m.clipShadows = false;
    });
  }
  private sightStep(): void {
    if (!this.scene) return;
    const w = this.scene.width / 2, d = this.scene.depth / 2;
    const x = this.camera.position.x - this.controls.target.x, z = this.camera.position.z - this.controls.target.z, long = Math.hypot(x, z) || 1;
    const nx = x / long, nz = z / long, edge = w * Math.abs(nx) + d * Math.abs(nz) + 1;
    this.sight[0]!.normal.set(-nx, 0, -nz);
    this.sight[0]!.constant = nx * w + nz * d + edge;
  }

  private beast: Dragon | null = null;
  /** Dragon Hunt: its base, and the Dragon on it (dragon.ts), the same beast from one table to the next. */
  private async dragon(group: THREE.Group, scene: Scene, d: NonNullable<Scene['dragon']>): Promise<Dragon | null> {
    this.disc(group, d.x, d.y, d.radius, 0.03, 0x5a1e14, 0.75, `Dragon${d.markers ? ` ●${d.markers}` : ''}${d.undying ? ` ${d.undying}/3` : ''}`);
    const root = await this.figure('units/dragon.glb');
    if (!root) return null;
    const beast = this.beast?.root === root ? this.beast : new Dragon(root);
    beast.place(d, scene, this.animator.idle);
    return beast;
  }

  /** What a left click lands on: a model's base (its centre, so the rules' own "model at" test finds it) or the surface point. */
  pointAt(clientX: number, clientY: number): { x: number; y: number; model: string | null } | null {
    const rect = this.canvas.getBoundingClientRect();
    this.ray.setFromCamera(new THREE.Vector2(((clientX - rect.left) / rect.width) * 2 - 1, -((clientY - rect.top) / rect.height) * 2 + 1), this.camera);
    let best: { id: string; x: number; y: number; d: number } | null = null;
    for (const p of this.picks) {
      const hit = this.ray.ray.intersectPlane(new THREE.Plane(new THREE.Vector3(0, 1, 0), -(p.standing + 0.6)), new THREE.Vector3());
      if (!hit) continue;
      const d = Math.hypot(hit.x - p.x, hit.z - p.y);
      if (beyond(p, hit.x - p.x, hit.z - p.y) <= 0.35 && (!best || d < best.d)) best = { id: p.id, x: p.x, y: p.y, d };
    }
    if (best) return { x: best.x, y: best.y, model: best.id };
    const hits = this.ray.intersectObjects(this.surfaces, false);
    const hit = hits[0]?.point ?? this.ray.ray.intersectPlane(new THREE.Plane(new THREE.Vector3(0, 1, 0), 0), new THREE.Vector3());
    return hit ? { x: hit.x, y: hit.z, model: null } : null;
  }

  /** The model whose name tag is drawn on top at a place on the page, while its tag counts as the model (tagsClick). */
  private tagAt(clientX: number, clientY: number): { x: number; y: number; model: string } | null {
    if (!this.tagsClick()) return null;
    let best: { x: number; y: number; model: string } | null = null, top = -Infinity;
    for (const p of this.picks) {
      const r = p.tag.getBoundingClientRect(), z = Number(p.tag.style.zIndex);
      if (r.width > 0 && clientX >= r.left && clientX <= r.right && clientY >= r.top && clientY <= r.bottom && z > top) { top = z; best = { x: p.x, y: p.y, model: p.id }; }
    }
    return best;
  }

  /** Where on the page a model's head is now, as it is drawn (mid-walk too); null when it is not on screen. */
  headOf(id: string): { x: number; y: number } | null {
    const u = this.units.get(id);
    return u ? this.project(u.group.position.x, u.group.position.y + (u.lying ? 1.1 : 2.4), u.group.position.z) : null;
  }

  /** Called after every drawn frame (the page keeps its panels beside the models with it). */
  onFrame: () => void = () => {};
  /** The terrain piece under the pointer (null: none), with the pointer's place on the page. */
  onTerrain: (piece: Terrain | null, clientX: number, clientY: number) => void = () => {};

  /** The terrain piece at a table point: the smallest one whose parts hold it (a tower over the ground it stands on). */
  terrainAt(x: number, y: number): Terrain | null {
    let best: Terrain | null = null, bestArea = Infinity;
    for (const t of this.scene?.terrain ?? []) {
      const parts = t.parts.length ? t.parts : [t.area];
      if (!parts.some((r) => x >= r.x0 && x <= r.x1 && y >= r.y0 && y <= r.y1)) continue;
      const area = t.area.width * t.area.depth;
      if (area < bestArea) { best = t; bestArea = area; }
    }
    return best;
  }

  /** Where a point of the table is on the page (client pixels), or null when it is behind the camera or off the board. */
  project(x: number, y: number, z: number): { x: number; y: number } | null {
    const v = new THREE.Vector3(x, y, z).project(this.camera);
    if (v.z > 1 || Math.abs(v.x) > 1.2 || Math.abs(v.y) > 1.2) return null;
    const rect = this.canvas.getBoundingClientRect();
    return { x: rect.left + ((v.x + 1) / 2) * rect.width, y: rect.top + ((1 - v.y) / 2) * rect.height };
  }

  onClick: (at: { x: number; y: number; model: string | null }, shift: boolean) => void = () => {};
  /** Whether a click on a name tag is a click on its model now (the page says). */
  tagsClick: () => boolean = () => false;
  onRightClick: () => void = () => {};
  onDoubleClick: (at: { x: number; y: number; model: string | null }) => void = () => {};
  onHover: (at: { x: number; y: number }) => void = () => {};

  private ring: THREE.Mesh | null = null;
  private readonly pulses: THREE.Mesh[] = [];
  private ringMaterial: THREE.MeshBasicMaterial | null = null;
  /** Rings the model the screen has selected (the screen decides which). */
  setSelected(id: string | null): void {
    this.selected = id;
    this.mark();
  }

  private pointed: { mesh: THREE.Mesh; until: number }[] = [];
  /** Rings the models a log row names for 2.5 s (the Godot client's PointOut); the camera moves only if one is off the screen. */
  pointOut(ids: string[]): void {
    for (const r of this.pointed) r.mesh.parent?.remove(r.mesh);
    this.pointed = [];
    let off = false;
    for (const id of ids) {
      const p = this.picks.find((q) => q.id === id);
      if (!p) continue;
      const mesh = new THREE.Mesh(ringRound(p, 0.1, 0.3), new THREE.MeshBasicMaterial({ color: 0xff7a5a, side: THREE.DoubleSide, transparent: true, opacity: 0.9 }));
      mesh.rotation.x = -Math.PI / 2;
      mesh.position.set(p.x, p.standing + 0.12, p.y);
      this.content.add(mesh);
      this.pointed.push({ mesh, until: performance.now() + 2500 });
      const s = this.project(p.x, p.standing, p.y);
      if (!s || s.x < 0 || s.y < 0 || s.x > innerWidth || s.y > innerHeight) off = true;
    }
    if (off && this.pointed.length) { const first = this.picks.find((q) => q.id === ids[0]); if (first) this.centreAt(first.x, first.y); }
    window.setTimeout(() => { const now = performance.now(); this.pointed = this.pointed.filter((r) => { if (r.until > now) return true; r.mesh.parent?.remove(r.mesh); return false; }); }, 2600);
  }

  // ---- aim view: over the shooter's shoulder, looking at the target, as XCOM does ----
  private tween: { t0: number; seconds: number; fromPos: THREE.Vector3; fromTarget: THREE.Vector3; toPos: THREE.Vector3; toTarget: THREE.Vector3 } | null = null;
  private aim: { shooter: string; target: string; saved: { pos: THREE.Vector3; target: THREE.Vector3; maxPolar: number } } | null = null;
  private reticle: HTMLElement | null = null;

  get aiming(): boolean { return this.aim !== null; }
  get aimTarget(): string | null { return this.aim?.target ?? null; }

  private cameraStep(): void {
    const w = this.tween;
    if (!w) return;
    const p = Math.min(1, (performance.now() / 1000 - w.t0) / w.seconds), k = p * p * (3 - 2 * p);
    this.camera.position.lerpVectors(w.fromPos, w.toPos, k);
    this.controls.target.lerpVectors(w.fromTarget, w.toTarget, k);
    if (p >= 1) this.tween = null;
  }

  /** Where the camera stands to look from a shooter's shoulder at a target: a little behind and to the right, above the shoulder. */
  private shoulder(shooter: string, target: string): { pos: THREE.Vector3; look: THREE.Vector3 } | null {
    const a = this.units.get(shooter), z = this.units.get(target);
    if (!a || !z) return null;
    const dx = z.x - a.x, dy = z.y - a.y, n = Math.hypot(dx, dy) || 1, fx = dx / n, fy = dy / n;
    const eye = a.standing + 0.06 + a.tall * 0.9;
    // Stands further back for a distant or a big shooter so the target stays in the frame, and never closer than the shooter's own base.
    const back = Math.max(a.tall * 1.1 + 0.9, Math.min(3.4, 1.5 + n * 0.1)), side = 0.45 + a.tall * 0.2;
    // Right of the firing line is (−fy, fx) seen from above with x east and y south (the table's own axes).
    const pos = new THREE.Vector3(a.x - fx * back - fy * side, eye + 0.55 + a.tall * 0.25, a.y - fy * back + fx * side);
    const look = new THREE.Vector3(z.x, z.standing + 0.06 + z.tall * 0.55, z.y);
    return { pos, look };
  }

  /** Enters the aim view, or moves it to another target. Returns false when either model is not on the table. */
  aimAt(shooter: string, target: string): boolean {
    const view = this.shoulder(shooter, target);
    if (!view) return false;
    if (!this.aim) {
      this.aim = { shooter, target, saved: { pos: this.camera.position.clone(), target: this.controls.target.clone(), maxPolar: this.controls.maxPolarAngle } };
      this.settle();
      this.aim.saved.pos.copy(this.camera.position);
      this.aim.saved.target.copy(this.controls.target);
      this.controls.enabled = false;
      this.controls.maxPolarAngle = Math.PI * 0.62;
      document.body.classList.add('aiming');
      if (this.ring) this.ring.visible = false;
    } else { this.showShooter(true); this.aim.shooter = shooter; this.aim.target = target; }
    this.tween = { t0: performance.now() / 1000, seconds: 0.45, fromPos: this.camera.position.clone(), fromTarget: this.controls.target.clone(), toPos: view.pos, toTarget: view.look };
    return true;
  }

  /** Back to the camera the player had. */
  leaveAim(): void {
    const a = this.aim;
    if (!a) return;
    this.showShooter(true);
    this.aim = null;
    this.controls.enabled = true;
    this.controls.maxPolarAngle = a.saved.maxPolar;
    document.body.classList.remove('aiming');
    if (this.ring) this.ring.visible = true;
    if (this.reticle) this.reticle.style.display = 'none';
    this.tween = { t0: performance.now() / 1000, seconds: 0.45, fromPos: this.camera.position.clone(), fromTarget: this.controls.target.clone(), toPos: a.saved.pos, toTarget: a.saved.target };
  }

  /** The shooter stays in the picture at the edge of the frame; it is only hidden while the camera is still inside it, so it never blocks the view. */
  private showShooter(on: boolean): void { const u = this.aim ? this.units.get(this.aim.shooter) : null; if (u) u.group.visible = on; }

  /** High's soft focus while aiming: how far along the view the target stands. */
  private focusAt(): number | null {
    const z = this.aim && this.units.get(this.aim.target);
    if (!z) return null;
    return new THREE.Vector3(z.x, z.standing + 0.06 + z.tall * 0.55, z.y).sub(this.camera.position).dot(this.camera.getWorldDirection(new THREE.Vector3()));
  }

  /** The cross-hair on the target's chest while aiming. */
  private aimReticle(): void {
    if (!this.aim) return;
    const me = this.units.get(this.aim.shooter);
    if (me) me.group.visible = Math.hypot(this.camera.position.x - me.x, this.camera.position.z - me.y) > 0.9 + me.tall * 0.25;
    if (!this.reticle) {
      this.reticle = document.createElement('div');
      this.reticle.id = 'reticle';
      this.reticle.innerHTML = '<i></i><i></i><i></i><i></i>';
      document.body.appendChild(this.reticle);
    }
    const z = this.units.get(this.aim.target);
    const at = z ? this.project(z.x, z.standing + 0.06 + z.tall * 0.55, z.y) : null;
    this.reticle.style.display = at ? 'block' : 'none';
    if (at) this.reticle.style.transform = `translate(${at.x}px, ${at.y}px)`;
  }

  /** High contrast draws black behind the table, as the Godot client does. */
  setHighContrast(on: boolean): void {
    const was = this.sky;
    this.highContrast = on;
    this.backdrop();
    this.lights();
    if (this.scene && this.sky !== was) void this.show(this.scene);
  }

  /** How this table looks (theme.ts), from its layout. */
  private theme: Theme = THEMES.mud;
  /** The theme the photographed sky is graded for. */
  private hazed: Theme | null = null;

  /** What is behind the table and the haze toward it. */
  private backdrop(): void {
    const on = this.highContrast, flat = on ? 0x000000 : this.theme.flat;
    if (this.high && this.photo && this.hazed !== this.theme) { this.hazed = this.theme; this.photo.haze(new THREE.Color(this.theme.haze), this.theme.lid); }
    this.stage.background = !on && this.high && this.photo ? this.photo.background : new THREE.Color(flat);
    this.stage.fog = !on && this.high ? new THREE.FogExp2(this.theme.haze, this.theme.thick) : new THREE.Fog(flat, 45, 170);
  }

  /** The selected ring breathes and the active model's rim glows, slowly (decoration). */
  private pulse(): void {
    const k = 0.55 + 0.45 * Math.sin(performance.now() / 1000 * 3.2);
    if (this.ringMaterial) this.ringMaterial.opacity = 0.5 + 0.5 * k;
    for (const r of this.pulses) { if (!r.parent) continue; const m = r.material as THREE.MeshBasicMaterial; m.color.copy(r.userData.base as THREE.Color).multiplyScalar(0.7 + 0.6 * k); }
  }

  mark(): void {
    if (this.ring) { this.ring.parent?.remove(this.ring); this.ring = null; this.ringMaterial = null; }
    const p = this.picks.find((q) => q.id === this.selected);
    if (!p) return;
    this.ringMaterial = new THREE.MeshBasicMaterial({ color: 0xffe08a, side: THREE.DoubleSide, transparent: true });
    const ring = new THREE.Mesh(ringRound(p, 0.14, 0.3), this.ringMaterial);
    ring.rotation.x = -Math.PI / 2;
    ring.position.set(0, 0.1, 0);
    // A soft light column over the selected model, so it stands out from the others.
    const column = new THREE.Mesh(wallRound(p, 0.1, 2.2), new THREE.MeshBasicMaterial({ color: 0xffe08a, transparent: true, opacity: this.high ? 0.06 : 0.16, side: THREE.DoubleSide, depthWrite: false }));
    column.position.set(0, 1.1, 0);
    const holder = new THREE.Group();
    holder.position.set(p.x, p.standing, p.y);
    holder.add(ring, column);
    holder.visible = !this.aim; // the camera stands next to it while aiming
    this.ring = holder as unknown as THREE.Mesh;
    this.content.add(holder);
  }

  /** Facing is kept between redraws: the way a model last moved, else toward the middle of the table (the Godot client's rule). */
  private facings(scene: Scene): void {
    for (const m of scene.models) {
      const before = this.lastAt.get(m.id);
      // A figure on an oval base looks the way the rules say the base points.
      if (m.oval) { this.facing.set(m.id, yawOf(m.oval)); this.lastAt.set(m.id, { x: m.x, y: m.y }); continue; }
      if (before && Math.hypot(m.x - before.x, m.y - before.y) > 0.05) this.facing.set(m.id, Math.atan2(m.x - before.x, m.y - before.y));
      else if (!this.facing.has(m.id)) this.facing.set(m.id, Math.atan2(scene.width / 2 - m.x, scene.depth / 2 - m.y));
      this.lastAt.set(m.id, { x: m.x, y: m.y });
    }
  }

  /** Where a model is drawn right now (for the page's checks): its place, facing and how far it has tipped over. */
  poseOf(id: string): { x: number; z: number; yaw: number; tilt: number } | null {
    const u = this.units.get(id);
    return u ? { x: u.group.position.x, z: u.group.position.z, yaw: u.pivot.rotation.y, tilt: -u.copy.rotation.x / (Math.PI / 2) } : null;
  }

  /** A new match (by its name: `match`): nothing of the last one is remembered. */
  reset(match = ''): void { this.match = match; this.weather.clear(); this.facing.clear(); this.lastAt.clear(); this.selected = null; this.animator.reset(); }

  private label(group: THREE.Object3D, text: string, x: number, y: number, z: number, cls = 'tag'): HTMLElement {
    const div = document.createElement('div');
    div.className = cls;
    div.textContent = text;
    const tag = new CSS2DObject(div);
    tag.position.set(x, y, z);
    group.add(tag);
    return div;
  }

  private links(group: THREE.Group, scene: Scene): void {
    for (const l of scene.links) {
      const a = scene.models.find((m) => m.id === l.one), b = scene.models.find((m) => m.id === l.two);
      if (!a || !b) continue;
      const line = new THREE.Line(new THREE.BufferGeometry().setFromPoints([new THREE.Vector3(a.x, a.standing + 0.15, a.y), new THREE.Vector3(b.x, b.standing + 0.15, b.y)]),
        new THREE.LineBasicMaterial({ color: 0xff7a3a }));
      group.add(line);
    }
  }

  private crate(group: THREE.Group, x: number, z: number, destroyed: boolean, text: string): void {
    const mesh = new THREE.Mesh(new THREE.BoxGeometry(0.9, destroyed ? 0.15 : 0.7, 0.9), new THREE.MeshLambertMaterial({ color: destroyed ? 0x3a2f22 : 0x9a7a3a }));
    mesh.position.set(x, destroyed ? 0.08 : 0.35, z);
    group.add(mesh);
    this.label(group, text, x, 1.0, z);
  }

  private pillar(group: THREE.Group, x: number, z: number, height: number, colour: number, text: string, radius = 0.45): void {
    const mesh = new THREE.Mesh(new THREE.CylinderGeometry(radius - 0.1, radius, height, 10), new THREE.MeshLambertMaterial({ color: colour }));
    const rise = this.riseAt(x, z);
    mesh.position.set(x, rise + height / 2, z);
    group.add(mesh);
    this.label(group, text, x, rise + height + 0.4, z);
  }

  /** The table, with the trenches cut out as real pits: the floor lies below the ground and the sides stand between. */
  private async ground(group: THREE.Group, scene: Scene): Promise<void> {
    const dug = digs(scene);
    // The pointer lands on the rules' own shape: the ground up to the very edge, and each floor.
    const lands = new THREE.BufferGeometry();
    lands.setAttribute('position', new THREE.Float32BufferAttribute(around({ x0: 0, y0: 0, x1: scene.width, y1: scene.depth }, dug, 0, (depth) => -depth), 3));
    const under = new THREE.Mesh(lands, new THREE.MeshBasicMaterial({ side: THREE.DoubleSide }));
    under.visible = false;
    this.surfaces.push(under);
    group.add(under);
    await this.texture(`${this.base}assets/ground/relief.png`).then((t) => setRelief(t.image as HTMLImageElement), () => {});
    const file = this.fileOf('ground');
    const texture = file ? await this.texture(`${this.base}assets/${file}`) : null;
    const make = (positions: number[], colour: number): THREE.Mesh => {
      const g = new THREE.BufferGeometry();
      g.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
      // Classic clear weather used to tile the ground picture every 6 inches, so its pale blotch repeated in a grid.
      // One copy covers the table. High replaces these UVs.
      const tile = this.high ? 6 : Math.max(scene.width, scene.depth);
      g.setAttribute('uv', new THREE.Float32BufferAttribute(Array.from({ length: positions.length / 3 }, (_, i) => [positions[i * 3] / tile, (positions[i * 3 + 2] + positions[i * 3 + 1]) / tile]).flat(), 2));
      g.computeVertexNormals();
      return new THREE.Mesh(g, new THREE.MeshLambertMaterial({ color: texture ? colour : 0x4a3f2e, map: texture, side: THREE.DoubleSide }));
    };
    // High, and Classic in any weather: one mud picture over the whole table (ruts and puddles), laid by table position.
    const table = this.high || this.theme.sky !== 'clear' ? mud(scene.width, scene.depth, false, this.theme, !this.high) : null;
    const laid = (positions: number[], colour: number, shade: number) => {
      const mesh = make(positions, colour);
      if (!table) return mesh;
      const at = mesh.geometry.getAttribute('position'), uv = mesh.geometry.getAttribute('uv');
      for (let i = 0; i < at.count; i++) uv.setXY(i, at.getX(i) / scene.width, 1 - at.getZ(i) / scene.depth);
      mesh.material = this.high ? mudMaterial(table, shade, this.worn) : new THREE.MeshLambertMaterial({ map: table.map, side: THREE.DoubleSide });
      return mesh;
    };
    group.add(laid(holed(scene, dug), 0xffffff, 1));
    if (dug.length) group.add(earthworks(scene, this.theme, this.high));
  }

  private zones(group: THREE.Group, scene: Scene): void {
    for (const z of scene.zones) {
      const seat = z.seatLetter === 'A' ? SEAT.one : z.seatLetter === 'B' ? SEAT.two : new THREE.Color(0x888888);
      // Laid down into the trenches, not over them, and fainter there.
      const all = around(z.area, digs(scene), 0, (depth) => 0.02 - depth);
      for (const down of [false, true]) {
        const at = all.filter((_, i) => (all[i - i % 18 + 1] < 0) === down);
        if (!at.length) continue;
        const laid = new THREE.BufferGeometry();
        laid.setAttribute('position', new THREE.Float32BufferAttribute(at, 3));
        const plane = new THREE.Mesh(laid, new THREE.MeshBasicMaterial({ color: seat, transparent: true, opacity: (down ? 0.06 : 0.16) * (this.theme.sky === 'snow' ? 1.9 : 1), depthWrite: false }));
        plane.position.y = 0.015;
        group.add(plane);
      }
      this.label(group, z.short, z.area.centreX, 0.1, z.area.y0 + 1, 'tag zone');
    }
  }

  /** Raised ground and bridges (rules U197). */
  private mound(group: THREE.Group, t: Terrain, scene: Scene): void {
    const under = scene.models.some((m) => m.under && m.x > t.area.x0 && m.x < t.area.x1 && m.y > t.area.y0 && m.y < t.area.y1);
    const earth = this.high ? mudMaterial(mud(32, 32, true, this.theme), 0.95, this.worn) : new THREE.MeshLambertMaterial({ color: 0xffffff, map: mud(32, 32, true, this.theme, this.theme.sky !== 'clear').map, side: THREE.DoubleSide });
    earth.side = THREE.DoubleSide;
    const drawn = raisedGround(t, scene, earth, under);
    group.add(drawn.group);
    this.surfaces.push(...drawn.surfaces);
  }

  /** How high the raised ground is at a table point (0 off it). */
  private riseAt(x: number, y: number): number {
    return Math.max(0, ...(this.scene?.terrain ?? []).filter((t) => t.raised && x > t.area.x0 && x < t.area.x1 && y > t.area.y0 && y < t.area.y1).map((t) => t.height));
  }

  private terrain(group: THREE.Group, t: Terrain, scene: Scene): void {
    const tower = t.ladders.length > 0;
    const key = tower ? 'terrain:Tower' : t.profile === 'low' ? 'terrain:Low' : t.profile === 'cover' ? 'terrain:Cover' : 'terrain:Wall';
    const file = this.fileOf(key);
    const trench = t.depth > 0;
    const top = trench ? 0 : Math.max(t.height, 0.05);
    // The solid body the rules see (a box of the footprint, inset where the dressing stands proud), textured as before.
    const solid = (part: Rect, height: number, inset: number, pick: boolean): void => {
      const colour = t.smoke ? 0xb0b0b0 : t.objective ? 0xb89a52 : 0x7d7566;
      const material = new THREE.MeshLambertMaterial({ color: colour, transparent: t.smoke || !pick, opacity: !pick ? 0 : t.smoke ? 0.4 : 1, depthWrite: !t.smoke && pick });
      const w = Math.max(0.05, part.width - 2 * inset), d = Math.max(0.05, part.depth - 2 * inset);
      const mesh = new THREE.Mesh(new THREE.BoxGeometry(w, height, d), material);
      mesh.position.set(part.centreX, height / 2, part.centreY);
      mesh.visible = pick;      // the pointer still finds it
      group.add(mesh);
      this.surfaces.push(mesh);
      if (file && !t.smoke && pick) {
        this.texture(`${this.base}assets/${file}`).then((texture) => {
          const own = texture.clone();
          own.needsUpdate = true;
          own.repeat.set(Math.max(1, w / 3), Math.max(1, Math.max(height, d) / 3));
          material.map = own;
          material.color.set(0xffffff);
          material.needsUpdate = true;
        });
      }
    };
    // What the piece is dressed with (decoration only: inside the footprint and under its height).
    const roll = spread(t.id);
    const pieces = new Pieces(roll);
    const bags: THREE.Matrix4[] = [];
    const built = this.kit !== null;     // from the kit, all pieces at once (dressTable)
    for (const part of t.parts as Rect[]) {
      if (trench) continue;   // a pit is cut into the ground
      if (built) {
        // The same boxes for the pointer to land on, not drawn.
        const body = tower ? { core: top, inset: 0.1 } : t.profile === 'wall' ? ruinBody(part, top) : { core: top, inset: 0 };
        solid(part, body.core, body.inset, false);
        continue;
      }
      if (t.smoke) solid(part, top, 0, true);
      else if (tower) { solid(part, top, 0.1, true); towerDress(pieces, roll, part, top, t.ladders); }
      else if (t.profile === 'wall') { const r = ruin(pieces, roll, part, top); solid(part, r.core, r.inset, true); }
      else if (t.profile === 'cover') { solid(part, top, 0, false); sandbags(pieces, roll, part, top, bags); }
      else { solid(part, top, 0, true); rough(pieces, roll, part, t.height); }
      if (tower) {
        // The platform: a deck with a low rim, so a tower reads as somewhere to stand.
        const deck = new THREE.Mesh(new THREE.BoxGeometry(part.width + 0.15, 0.12, part.depth + 0.15), new THREE.MeshLambertMaterial({ color: 0x6b5836 }));
        deck.position.set(part.centreX, top + 0.06, part.centreY);
        group.add(deck);
      }
    }
    // Ladders: two rails and rungs on the side the rules climb at.
    if (!built) for (const l of t.ladders) ladder(pieces, t.area, l.at, top);
    const dressing = pieces.mesh();
    if (dressing) group.add(dressing);
    if (bags.length) {
      const lumps = new THREE.InstancedMesh(new THREE.SphereGeometry(0.5, 7, 5), new THREE.MeshLambertMaterial({ color: 0xffffff }), bags.length);
      const tint = new THREE.Color();
      bags.forEach((m, i) => { lumps.setMatrixAt(i, m); lumps.setColorAt(i, tint.setHex([0x8e7f58, 0x7f7050, 0x93855f, 0x76694a][Math.floor(roll() * 4)]).multiplyScalar(0.88 + roll() * 0.26)); });
      group.add(lumps);
    }
    if (t.objective) {
      const ring = new THREE.Mesh(new THREE.RingGeometry(0.55, 0.7, 24), new THREE.MeshBasicMaterial({ color: this.theme.sky === 'snow' ? 0xb87a08 : 0xe8c44a, side: THREE.DoubleSide }));
      ring.rotation.x = -Math.PI / 2;
      ring.position.set(t.area.centreX, built && !tower && t.profile !== 'wall' ? 0.1 : top + (tower ? 0.2 : 0.05), t.area.centreY);
      group.add(ring);
      const seat = t.controller === 'one' ? ' A' : t.controller === 'two' ? ' B' : '';
      this.label(group, `◆${t.id.replace(/^obj-/, '')}${seat}`, t.area.centreX, top + 0.8, t.area.centreY, 'tag objective');
    }
    if (t.smoke && !built) this.label(group, 'Smoke', t.area.centreX, 1.2, t.area.centreY);
    void scene;
  }

  private fileOf(key: string): string | undefined {
    const e = this.catalog.entries[key];
    return typeof e === 'string' ? e : e?.file;
  }

  private disc(group: THREE.Group, x: number, z: number, radius: number, y: number, colour: number, opacity = 1, text = ''): void {
    const mesh = new THREE.Mesh(new THREE.CylinderGeometry(radius, radius, 0.04, 28),
      new THREE.MeshBasicMaterial({ color: colour, transparent: opacity < 1, opacity, depthWrite: opacity >= 1 }));
    mesh.position.set(x, y + 0.02, z);
    group.add(mesh);
    if (text) this.label(group, text, x, 0.5, z);
  }

  private async model(group: THREE.Group, scene: Scene, m: Model, onTable: boolean): Promise<void> {
    const seat = SEAT[m.seat];
    // On the Dragon's back: on its platform, or whatever part of it is under the base.
    const standing = m.towerId === 'dragon' && this.beast ? this.beast.heightAt(m.x, m.y, m.radius) : m.standing;
    const lying = !onTable || m.status === 'down';
    // The unit sits where the model stands; everything of it is drawn relative to that, so the animator moves it whole.
    const unit = new THREE.Group();
    unit.position.set(m.x, standing, m.y);
    group.add(unit);
    // An oval base turns with its model as it walks.
    const turned = m.oval ? new THREE.Group() : null;
    if (turned) { turned.rotation.y = yawOf(m.oval!); unit.add(turned); }
    if (onTable) {
      const shape = { radius: m.radius, oval: m.oval && ahead(m.oval) }, holder = turned ?? unit;
      // The base: a dark disc with a seat-coloured rim (decoration; the rules' radius).
      const base = new THREE.Mesh(slab(shape, 0.06), new THREE.MeshLambertMaterial({ color: grimdark(seat) }));
      base.position.set(0, 0.03, 0);
      holder.add(base);
      // A bright rim in the seat colour so each side reads at a glance (a Down model's rim turns red).
      const rim = new THREE.Mesh(ringRound(shape, -0.02, 0.1), new THREE.MeshBasicMaterial({ color: m.status === 'down' ? 0xd23a2a : seat, side: THREE.DoubleSide }));
      rim.rotation.x = -Math.PI / 2;
      rim.position.set(0, 0.075, 0);
      holder.add(rim);
      if (m.active) { rim.userData.base = new THREE.Color(seat); this.pulses.push(rim); }
      const marks = `${m.id.toUpperCase()}${m.activated && !m.active ? ' ✓' : ''}${m.status === 'down' ? ' ↓' : ''}`;
      const tag = this.label(unit, marks, 0, lying ? 0.8 : 1.95, 0, `tag unit ${m.seat}${m.active ? ' active' : ''}`);
      addMarkers(tag, m);
      this.picks.push({ id: m.id, x: m.x, y: m.y, radius: m.radius, oval: m.oval, standing, tag });
    }
    const found = (m.type && this.catalog.entries[`unit:${m.type}`]) || this.catalog.entries['unit:default'];
    const entry = typeof found === 'object' ? found : undefined;
    const load = entry ? loadOf(entry.file, entry.height ?? 1.1, m.arms) : null, armed = load && await this.armed(load), file = armed ? load!.file : entry?.file;
    const figure = armed?.roots[0] ?? (entry ? await this.figure(entry.file) : null);
    const tall = ((armed ? load!.height : entry?.height) ?? 1.1) * FIGURE_SCALE;   // drawn a third larger than true scale so they read from the camera (decoration only; bases and rules are unchanged)
    const yaw = this.facing.get(m.id) ?? Math.atan2(scene.width / 2 - m.x, scene.depth / 2 - m.y);
    // A pivot at the feet, turned to face: tipping the figure backwards inside it lays it on its back where it stood.
    const pivot = new THREE.Group();
    pivot.position.set(0, 0.06, 0);
    pivot.rotation.y = yaw;
    unit.add(pivot);
    let copy: THREE.Object3D, standY: number, lyingY: number, lyingZ: number;
    // A body that fell is darkened (as the Godot client draws it), little by little while it falls.
    let dark = 0;
    const shades: ((k: number) => unknown)[] = [], shade = (dead: number) => { dark = dead; for (const s of shades) s(1 - 0.55 * dead); };
    const drawn = (figure: THREE.Group): THREE.Object3D => {
      const copy = cloneSkinned(figure);
      copy.traverse((o) => {
        if (!(o instanceof THREE.Mesh)) return;
        const own = (o.material as THREE.Material).clone();
        if (this.high) own.onBeforeCompile = crisp;
        const accent = o.name.startsWith('Accent') || o.parent?.name.startsWith('Accent');
        if (own instanceof THREE.ShaderMaterial) {
          const colour = own.uniforms.albedo_colour.value as THREE.Vector4;
          if (accent) colour.set(...(grimdark(seat).toArray() as [number, number, number]), 1);
          if (!onTable) { const full = colour.clone(); shades.push((k) => colour.copy(full).multiplyScalar(k).setW(1)); }
        } else {
          const colour = (own as THREE.MeshStandardMaterial).color;
          if (accent) colour.copy(grimdark(seat));
          if (!onTable) { const full = colour.clone(); shades.push((k) => colour.copy(full).multiplyScalar(k)); }
        }
        o.material = own;
      });
      return copy;
    };
    if (!figure) {
      this.stats.plain++;
      copy = new THREE.Mesh(new THREE.CylinderGeometry(m.radius * 0.7, m.radius * 0.7, tall, 12), new THREE.MeshLambertMaterial({ color: seat }));
      standY = tall / 2; lyingY = m.radius * 0.7; lyingZ = 0;
    } else {
      this.stats.figures++;
      copy = drawn(figure);
      // Measured once per figure file, at rest (a skinned figure measured detached would use stale bones).
      const measured = figure.userData.box as { minY: number; sizeY: number; sizeZ: number };
      const box = { min: { y: measured.minY } };
      const size = { y: measured.sizeY, z: measured.sizeZ };
      const k = size.y > 0 ? tall / size.y : 1;
      copy.scale.setScalar(k);
      standY = -box.min.y * k;
      lyingY = Math.min(size.z * k, 0.45) / 2 + 0.02;
      lyingZ = tall * 0.45;
    }
    shade(1);
    pivot.add(copy);
    copy.position.y = lying ? lyingY : standY;
    if (lying) { copy.rotation.x = -Math.PI / 2; copy.position.z = lyingZ; }
    const rig = figure ? Rig.of(copy, file) : null;
    // With its other weapon drawn it is another body, made when it first draws it.
    const bodies = [{ copy, rig }], holds = armed && { load: load!, now: 0, thrown: thrown(load!, load!.throws, armed.armoury, tall), hurled: thrown(load!, load!.hurls, armed.armoury, tall), body: (i: number) => bodies[i] ??= ((): { copy: THREE.Object3D; rig: Rig | null } => {
      const other = drawn(armed.roots[i]); other.scale.copy(copy.scale); other.visible = false; pivot.add(other); shade(dark);
      return { copy: other, rig: Rig.of(other, file) };
    })() };
    this.units.set(m.id, { id: m.id, group: unit, pivot, copy, x: m.x, y: m.y, standing, yaw, lying, standY, lyingY, lyingZ, tall, rig, holds, fallen: !onTable, hurt: m.bloodMarkers, hidden: !!m.hidden, side: m.seat, shade, base: turned });
  }

  /** A figure in each of its holds with the weapons it carries (loadout.ts), made once for each load; null when a file for it does not come. */
  private readonly loads = new Map<string, Promise<{ roots: THREE.Group[]; armoury: Map<string, THREE.Mesh> } | null>>();
  private armed(load: Load): Promise<{ roots: THREE.Group[]; armoury: Map<string, THREE.Mesh> } | null> {
    let made = this.loads.get(load.key);
    if (!made) {
      const chests = [...new Set(modelsOf(load).map(chestOf))];
      made = Promise.all([this.figure(load.file), ...chests.map((file) => this.figure(file))]).then(([root, ...files]) => {
        if (!root || files.some((f) => !f)) return null;
        const armoury = new Map<string, THREE.Mesh>();
        for (const f of files) f!.traverse((o) => { if (o instanceof THREE.Mesh) armoury.set(o.name, o); });
        return { roots: load.holds.map((_, i) => regrip(root, load, i, armoury)), armoury };
      });
      this.loads.set(load.key, made);
    }
    return made;
  }

  private figure(file: string): Promise<THREE.Group | null> {
    let loaded = this.figures.get(file);
    if (!loaded) {
      loaded = this.loader.loadAsync(`${this.base}assets/${file}`).then((gltf) => {
        const root = gltf.scene as THREE.Group;
        // The figures carry a 16-bone skeleton (ragdoll and walk cycle): the meshes stay skinned and use the PSX shader.
        root.traverse((o) => {
          if (!(o instanceof THREE.Mesh)) return;
          const source = o.material as THREE.MeshStandardMaterial;
          if (this.high) {
            const map = source.map;
            if (map) { map.magFilter = THREE.NearestFilter; map.anisotropy = 8; map.needsUpdate = true; }   // the painted texels stay square
            o.material = standard(map, { vertexColors: !!o.geometry.getAttribute('color'), side: source.side });
            o.castShadow = o.receiveShadow = true;
          } else o.material = psxMaterial({ texture: source.map, shaded: !!o.geometry.getAttribute('color') });
          if (!o.name) o.name = o.parent?.name ?? '';
          o.userData.shared = true;
          o.frustumCulled = false;
        });
        root.userData.clips = gltf.animations;
        root.updateMatrixWorld(true);
        root.traverse((o) => { if ((o as THREE.SkinnedMesh).isSkinnedMesh) (o as THREE.SkinnedMesh).skeleton.update(); });
        const box = new THREE.Box3().setFromObject(root);
        const size = box.getSize(new THREE.Vector3());
        root.userData.box = { minY: box.min.y, sizeY: size.y, sizeZ: size.z };
        return root;
      }).catch(() => null);
      this.figures.set(file, loaded);
    }
    return loaded;
  }

  private textureCache = new Map<string, Promise<THREE.Texture>>();
  private texture(url: string): Promise<THREE.Texture> {
    let t = this.textureCache.get(url);
    if (!t) {
      t = this.textures.loadAsync(url).then((texture) => {
        texture.wrapS = texture.wrapT = THREE.RepeatWrapping;
        texture.colorSpace = THREE.SRGBColorSpace;
        texture.magFilter = THREE.NearestFilter;
        return texture;
      });
      this.textureCache.set(url, t);
    }
    return t;
  }
}
