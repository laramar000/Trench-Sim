import type * as THREE from 'three';
import { RAD } from './maths';

const SECONDS = 0.4;
/** From this far off (inches) a jolt is half as strong. */
const HALF = 25;

/** The camera's jolts: put on just before the picture is drawn and taken off again after it, so the player's own view, the
 *  mouse and everything measured from the camera never move. */
export class Shake {
  private jolts: { t0: number; by: number; at: THREE.Vector3 }[] = [];

  add(t: number, by: number, at: THREE.Vector3): void { this.jolts.push({ t0: t, by, at }); }
  clear(): void { this.jolts = []; }

  /** Jolts the camera for this picture; call what it returns when the picture is drawn. */
  apply(camera: THREE.Camera, t: number): () => void {
    this.jolts = this.jolts.filter((j) => t - j.t0 < SECONDS);
    if (this.jolts.length === 0) return () => {};
    let by = 0;
    for (const j of this.jolts) by = Math.max(by, j.by * Math.pow(1 - Math.max(0, t - j.t0) / SECONDS, 2) * HALF / (HALF + camera.position.distanceTo(j.at)));
    const was = camera.quaternion.clone();
    camera.rotateX(by * RAD * Math.sin(t * 71)); camera.rotateY(by * RAD * 0.7 * Math.sin(t * 53 + 1));
    return () => { camera.quaternion.copy(was); };
  }
}
