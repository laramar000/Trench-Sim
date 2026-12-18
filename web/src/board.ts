import * as THREE from 'three';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js';
import { psxMaterial } from './psx';
import type { Model, Rect, Scene, Terrain } from './types';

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
  private sceneToken = 0;
  /** How many figures stood in the last drawn scene, how many fell back to a plain shape (for the page's checks). */
  stats = { figures: 0, plain: 0, terrain: 0, models: 0 };

  constructor(readonly canvas: HTMLCanvasElement, private readonly base: string) {
    this.renderer = new THREE.WebGLRenderer({ canvas, antialias: false });
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
    this.stage.background = new THREE.Color(0x14110d);
    this.camera = new THREE.PerspectiveCamera(40, 1, 0.5, 400);
    this.controls = new OrbitControls(this.camera, canvas);
    this.controls.enableDamping = true;
    this.controls.maxPolarAngle = Math.PI * 0.47;
    this.stage.add(new THREE.AmbientLight(0xffffff, 1.6));
    const sun = new THREE.DirectionalLight(0xfff0d8, 2.2);
    sun.position.set(-20, 40, 10);
    this.stage.add(sun);
    this.stage.add(this.content);
    window.addEventListener('resize', () => this.resize());
    this.resize();
    this.renderer.setAnimationLoop(() => { this.controls.update(); this.renderer.render(this.stage, this.camera); });
  }

  async load(): Promise<void> {
    this.catalog = await (await fetch(`${this.base}assets/catalog.json`)).json() as Catalog;
  }

  resize(): void {
    const w = window.innerWidth, h = window.innerHeight;
    this.renderer.setSize(w, h, false);
    this.camera.aspect = w / h;
    this.camera.updateProjectionMatrix();
  }

  /** Fits the camera to the table, looking from the south edge at an angle. */
  fit(scene: Scene): void {
    const cx = scene.width / 2, cz = scene.depth / 2;
    const reach = Math.max(scene.width, scene.depth);
    this.controls.target.set(cx, 0, cz);
    this.camera.position.set(cx, reach * 0.85, cz + reach * 0.75);
    this.controls.update();
  }

  async show(scene: Scene): Promise<void> {
    const token = ++this.sceneToken;
    const group = new THREE.Group();
    this.stats = { figures: 0, plain: 0, terrain: scene.terrain.length, models: scene.models.length };
    await this.ground(group, scene);
    this.zones(group, scene);
    scene.terrain.forEach((t) => this.terrain(group, t));
    for (const c of scene.craters) this.disc(group, c.x, c.y, c.radius, -0.02, 0x2a2118);
    for (const m of scene.mines) this.disc(group, m.x, m.y, m.radius, 0.03, 0x8a2a1c);
    for (const g of scene.gasClouds) this.disc(group, g.x, g.y, g.reach, 0.05, 0x7a9a3a, 0.25);
    await Promise.all([...scene.models, ...scene.fallen].map((m) => this.model(group, scene, m, scene.models.includes(m))));
    if (token !== this.sceneToken) return;
    this.stage.remove(this.content);
    this.content.traverse((o) => { if (o instanceof THREE.Mesh && !(o as THREE.Mesh).userData.shared) { o.geometry.dispose(); } });
    this.content = group;
    this.stage.add(group);
  }

  private async ground(group: THREE.Group, scene: Scene): Promise<void> {
    const geometry = new THREE.PlaneGeometry(scene.width, scene.depth);
    geometry.rotateX(-Math.PI / 2);
    geometry.translate(scene.width / 2, 0, scene.depth / 2);
    const file = this.fileOf('ground');
    const material = new THREE.MeshLambertMaterial({ color: 0x4a3f2e });
    if (file) {
      const texture = await this.texture(`${this.base}assets/${file}`);
      texture.repeat.set(scene.width / 6, scene.depth / 6);
      material.map = texture;
      material.color.set(0xffffff);
    }
    group.add(new THREE.Mesh(geometry, material));
  }

  private zones(group: THREE.Group, scene: Scene): void {
    for (const z of scene.zones) {
      const seat = z.seatLetter === 'A' ? SEAT.one : z.seatLetter === 'B' ? SEAT.two : new THREE.Color(0x888888);
      const plane = new THREE.Mesh(new THREE.PlaneGeometry(z.area.width, z.area.depth),
        new THREE.MeshBasicMaterial({ color: seat, transparent: true, opacity: 0.16, depthWrite: false }));
      plane.rotation.x = -Math.PI / 2;
      plane.position.set(z.area.centreX, 0.015, z.area.centreY);
      group.add(plane);
    }
  }

  private terrain(group: THREE.Group, t: Terrain): void {
    const key = t.ladders.length > 0 ? 'terrain:Tower' : t.profile === 'low' ? 'terrain:Low' : t.profile === 'cover' ? 'terrain:Cover' : 'terrain:Wall';
    const file = this.fileOf(key);
    const trench = t.depth > 0;
    for (const part of t.parts as Rect[]) {
      const height = trench ? 0.05 : Math.max(t.height, 0.05);
      const colour = trench ? 0x1c150f : t.smoke ? 0xb0b0b0 : t.objective ? 0xb89a52 : 0x7d7566;
      const material = new THREE.MeshLambertMaterial({ color: colour, transparent: t.smoke, opacity: t.smoke ? 0.4 : 1 });
      const mesh = new THREE.Mesh(new THREE.BoxGeometry(part.width, height, part.depth), material);
      mesh.position.set(part.centreX, height / 2 + (trench ? 0.02 : 0), part.centreY);
      group.add(mesh);
      if (file && !trench && !t.smoke) {
        this.texture(`${this.base}assets/${file}`).then((texture) => {
          const own = texture.clone();
          own.needsUpdate = true;
          own.repeat.set(Math.max(1, part.width / 3), Math.max(1, Math.max(height, part.depth) / 3));
          material.map = own;
          material.color.set(0xffffff);
          material.needsUpdate = true;
        });
      }
    }
    if (t.objective) {
      const ring = new THREE.Mesh(new THREE.RingGeometry(0.55, 0.7, 24), new THREE.MeshBasicMaterial({ color: 0xe8c44a, side: THREE.DoubleSide }));
      ring.rotation.x = -Math.PI / 2;
      ring.position.set(t.area.centreX, Math.max(t.height, 0.1) + 0.05, t.area.centreY);
      group.add(ring);
    }
  }

  private fileOf(key: string): string | undefined {
    const e = this.catalog.entries[key];
    return typeof e === 'string' ? e : e?.file;
  }

  private disc(group: THREE.Group, x: number, z: number, radius: number, y: number, colour: number, opacity = 1): void {
    const mesh = new THREE.Mesh(new THREE.CylinderGeometry(radius, radius, 0.04, 28),
      new THREE.MeshBasicMaterial({ color: colour, transparent: opacity < 1, opacity, depthWrite: opacity >= 1 }));
    mesh.position.set(x, y + 0.02, z);
    group.add(mesh);
  }

  private async model(group: THREE.Group, scene: Scene, m: Model, onTable: boolean): Promise<void> {
    const seat = SEAT[m.seat];
    const standing = m.standing;
    const lying = !onTable;
    if (!lying) {
      // The base: a dark disc with a seat-coloured rim (decoration; the rules' radius).
      const base = new THREE.Mesh(new THREE.CylinderGeometry(m.radius, m.radius, 0.06, 28), new THREE.MeshLambertMaterial({ color: grimdark(seat) }));
      base.position.set(m.x, standing + 0.03, m.y);
      group.add(base);
    }
    const found = (m.type && this.catalog.entries[`unit:${m.type}`]) || this.catalog.entries['unit:default'];
    const entry = typeof found === 'object' ? found : undefined;
    const figure = entry ? await this.figure(entry.file) : null;
    const tall = entry?.height ?? 1.1;
    if (!figure) {
      this.stats.plain++;
      const mesh = new THREE.Mesh(new THREE.CylinderGeometry(m.radius * 0.7, m.radius * 0.7, tall, 12), new THREE.MeshLambertMaterial({ color: seat }));
      mesh.position.set(m.x, standing + tall / 2, m.y);
      group.add(mesh);
      return;
    }
    this.stats.figures++;
    const copy = figure.clone(true);
    copy.traverse((o) => {
      if (o instanceof THREE.Mesh) {
        const material = o.material as THREE.ShaderMaterial;
        if (o.name.startsWith('Accent') || o.parent?.name.startsWith('Accent')) {
          const own = material.clone();
          (own.uniforms.albedo_colour.value as THREE.Vector4).set(...(grimdark(seat).toArray() as [number, number, number]), 1);
          o.material = own;
        }
      }
    });
    const box = new THREE.Box3().setFromObject(copy);
    const size = box.getSize(new THREE.Vector3());
    const k = size.y > 0 ? tall / size.y : 1;
    copy.scale.setScalar(k);
    copy.position.set(m.x, standing + 0.06 - box.min.y * k, m.y);
    // Faces the middle of the table until a turn says otherwise (the Godot client's FacingNow).
    copy.rotation.y = Math.atan2(scene.width / 2 - m.x, scene.depth / 2 - m.y);
    if (m.status === 'down' || lying) {
      copy.rotation.x = -Math.PI / 2;
      copy.position.y = standing + 0.06 + Math.min(size.z * k, 0.4) / 2 + (lying ? 0 : 0);
    }
    group.add(copy);
  }

  private figure(file: string): Promise<THREE.Group | null> {
    let loaded = this.figures.get(file);
    if (!loaded) {
      loaded = this.loader.loadAsync(`${this.base}assets/${file}`).then((gltf) => {
        const root = gltf.scene as THREE.Group;
        // The figures carry a ragdoll skeleton (animation, later). Drawn at rest here, each skinned mesh becomes a plain
        // mesh in the skeleton's bind pose: its own node transform is ignored for a skin, as glTF says.
        const meshes: THREE.Mesh[] = [];
        root.traverse((o) => { if (o instanceof THREE.Mesh) meshes.push(o); });
        const flat = new THREE.Group();
        for (const o of meshes) {
          const source = o.material as THREE.MeshStandardMaterial;
          const mesh = new THREE.Mesh(o.geometry, psxMaterial({ texture: source.map, shaded: !!o.geometry.getAttribute('color') }));
          mesh.name = o.name || o.parent?.name || '';
          mesh.userData.shared = true;
          if ((o as THREE.SkinnedMesh).isSkinnedMesh) mesh.matrix.identity(); else { o.updateWorldMatrix(true, false); mesh.applyMatrix4(o.matrixWorld); }
          flat.add(mesh);
        }
        return flat;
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
