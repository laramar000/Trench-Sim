import * as THREE from 'three';
import type { Scene } from './types';

// Dragon Hunt's Dragon (client/assets/units/dragon.glb, built by tools/art/make_dragon.py): one beast, kept from one
// drawn table to the next so it glides to where it moved, turns to the nearest model still standing (its prey), breathes,
// and settles on its belly when Down. Decoration only: where it stands and what is on it come from the rules.

/** The file's iron platform is 2.9" up; drawn a touch taller it stands 3", the height the rules give the Dragon's back. Held in a little sideways, to its 120 mm base. */
const SIZE = new THREE.Vector3(0.94, 3 / 2.9, 0.94);
const BACK = 3;
const FLIGHT = 1.1;   // seconds a move takes to draw
const ease = (t: number) => t * t * (3 - 2 * t);

type Drawn = NonNullable<Scene['dragon']>;

export class Dragon {
  readonly holder = new THREE.Group();
  private readonly mixer: THREE.AnimationMixer;
  private readonly poses = new Map<string, THREE.AnimationAction>();
  private pose = '';
  private solid: THREE.Object3D[] = [];
  private from = new THREE.Vector3();
  private to = new THREE.Vector3();
  private yaw = 0;
  private goal = 0;
  private started = 0;
  private last = 0;
  private drawn = false;

  constructor(readonly root: THREE.Object3D) {
    root.scale.copy(SIZE);
    this.holder.add(root);
    this.mixer = new THREE.AnimationMixer(root);
    for (const clip of root.userData.clips as THREE.AnimationClip[]) this.poses.set(clip.name, this.mixer.clipAction(clip));
    // What a model can stand on: the body and the iron, not the wings, horns and teeth.
    root.traverse((o) => { if (o instanceof THREE.SkinnedMesh && !/^(Wings|Bone)/.test(o.name)) this.solid.push(o); });
  }

  /** Tells it where it now stands (the board puts its holder on the new table); moving = the page's animations are on. */
  place(d: Drawn, scene: Scene, moving: boolean): void {
    const at = new THREE.Vector3(d.x, 0.04, d.y);
    const prey = scene.models.filter((m) => Math.hypot(m.x - d.x, m.y - d.y) > d.radius)
      .sort((a, b) => Math.hypot(a.x - d.x, a.y - d.y) - Math.hypot(b.x - d.x, b.y - d.y))[0];
    const look = prey ?? { x: scene.width / 2, y: scene.depth / 2 };
    if (!d.down || !this.drawn) this.goal = Math.atan2(look.x - d.x, look.y - d.y);
    if (!this.drawn || !moving) {
      this.from.copy(at);
      this.yaw = this.goal;
      this.holder.position.copy(at);
    } else if (at.distanceTo(this.to) > 0.01) {
      this.from.copy(this.holder.position);
      this.started = performance.now();
    }
    this.to.copy(at);
    const pose = d.down ? 'down' : 'idle', next = this.poses.get(pose);
    if (next && pose !== this.pose) {
      const before = this.poses.get(this.pose);
      next.reset().play();
      if (before && moving) before.crossFadeTo(next, 0.8, false); else before?.stop();
      this.pose = pose;
    }
    if (!this.drawn || !moving) this.mixer.update(0);
    this.holder.rotation.y = this.yaw;
    this.drawn = true;
  }

  /** Every frame it is on the table. */
  frame(moving: boolean): void {
    const now = performance.now(), dt = Math.min(0.1, (now - this.last) / 1000);
    this.last = now;
    if (!this.drawn || !this.holder.parent) return;
    if (!moving) { this.holder.position.copy(this.to); this.yaw = this.goal; } else {
      const t = Math.min(1, (now - this.started) / 1000 / FLIGHT);
      this.holder.position.lerpVectors(this.from, this.to, ease(t));
      this.holder.position.y += Math.sin(t * Math.PI) * Math.min(1.5, this.from.distanceTo(this.to) * 0.25);   // it flies there
      const off = Math.atan2(Math.sin(this.goal - this.yaw), Math.cos(this.goal - this.yaw));
      this.yaw += off * Math.min(1, dt * 4);
      this.mixer.update(dt);
    }
    this.holder.rotation.y = this.yaw;
  }

  /** How high a model's base sits on it at a table point: on its platform, or on the hide or ground under it further out. */
  heightAt(x: number, y: number, radius: number): number {
    const at = this.holder.position.clone(), yaw = this.holder.rotation.y;
    this.holder.position.copy(this.to);
    this.holder.rotation.y = this.goal;
    this.holder.updateWorldMatrix(true, true);
    this.root.traverse((o) => { if (o instanceof THREE.SkinnedMesh) { o.skeleton.update(); o.computeBoundingSphere(); } });
    const ray = new THREE.Raycaster(), down = new THREE.Vector3(0, -1, 0);
    const found = [[0, 0], [1, 0], [-1, 0], [0, 1], [0, -1]].map(([dx, dy]) => {
      ray.set(new THREE.Vector3(x + dx * radius * 0.6, BACK + 0.06, y + dy * radius * 0.6), down);
      return ray.intersectObjects(this.solid, false)[0]?.point.y ?? 0;
    });
    this.holder.position.copy(at);
    this.holder.rotation.y = yaw;
    return Math.min(BACK, Math.max(...found));
  }
}
