import { ringRound, type Oval } from './oval';
import * as THREE from 'three';
import { CSS2DObject } from 'three/examples/jsm/renderers/CSS2DRenderer.js';
import type { PlayView } from './types';

// What the rules' previews say, drawn over the table: the path and where it ends, the cursor, the targets the rules accept
// (ringed green) or refuse (red), sight lines, the reach, and the mines being laid. Display only; the server decides.
const GOOD = 0x59ff73, BAD = 0xff594d, WARM = 0xffa633, WHITE = 0xffffff;

export class Overlay {
  private group = new THREE.Group();
  constructor(private readonly stage: THREE.Scene) { stage.add(this.group); }

  draw(view: PlayView): void {
    this.stage.remove(this.group);
    this.group.traverse((o) => {
      if (o instanceof THREE.Mesh || o instanceof THREE.Line) { o.geometry.dispose(); }
      if (o instanceof CSS2DObject) o.element.remove();
    });
    const g = (this.group = new THREE.Group());
    this.stage.add(g);
    const scene = view.scene;
    if (!scene) return;
    const at = (id: string) => scene.models.find((m) => m.id === id);
    const ring = (x: number, z: number, r: number, y: number, colour: number, width = 0.1) => {
      const m = new THREE.Mesh(new THREE.RingGeometry(Math.max(r - width, 0.01), r, 40), new THREE.MeshBasicMaterial({ color: colour, side: THREE.DoubleSide, transparent: true, opacity: 0.9, depthTest: false }));
      m.rotation.x = -Math.PI / 2; m.position.set(x, y + 0.12, z); m.renderOrder = 5; g.add(m);
    };
    // Round a base's own outline, `out` beyond its edge.
    const round = (x: number, z: number, b: { radius: number; oval?: Oval | null }, out: number, y: number, colour: number, width = 0.1) => {
      if (!b.oval) return ring(x, z, b.radius + out, y, colour, width);
      const m = new THREE.Mesh(ringRound(b, out - width, out), new THREE.MeshBasicMaterial({ color: colour, side: THREE.DoubleSide, transparent: true, opacity: 0.9, depthTest: false }));
      m.rotation.x = -Math.PI / 2; m.position.set(x, y + 0.12, z); m.renderOrder = 5; g.add(m);
    };
    const line = (pts: THREE.Vector3[], colour: number, dashed = false) => {
      const geo = new THREE.BufferGeometry().setFromPoints(pts);
      const mat = dashed ? new THREE.LineDashedMaterial({ color: colour, dashSize: 0.4, gapSize: 0.25, depthTest: false }) : new THREE.LineBasicMaterial({ color: colour, depthTest: false });
      const l = new THREE.Line(geo, mat); if (dashed) l.computeLineDistances(); l.renderOrder = 5; g.add(l);
    };
    const tag = (text: string, x: number, y: number, z: number, cls = 'tag preview') => {
      const div = document.createElement('div'); div.className = cls; div.textContent = text;
      const t = new CSS2DObject(div); t.position.set(x, y, z); g.add(t);
    };

    // Mines being laid: the area, and each marker (a dud shows only to the one who laid it).
    if (view.mines) {
      const a = view.mines.area;
      line([new THREE.Vector3(a.x0, 0.15, a.y0), new THREE.Vector3(a.x1, 0.15, a.y0), new THREE.Vector3(a.x1, 0.15, a.y1), new THREE.Vector3(a.x0, 0.15, a.y1), new THREE.Vector3(a.x0, 0.15, a.y0)], WARM, true);
      for (const m of view.mines.shapes) {
        ring(m.x, m.y, 0.5, 0, m.dud ? 0x9a9a9a : 0xff4a2a, 0.5);
        tag(`${m.id.split('-').pop()}${m.dud ? ' dud' : ''}`, m.x, 0.7, m.y);
      }
    }
    if (view.placing?.ghost) {
      const a = view.placing.ghost, c = view.placing.ghostRefusal ? BAD : GOOD;
      line([[a.x0, a.y0], [a.x1, a.y0], [a.x1, a.y1], [a.x0, a.y1], [a.x0, a.y0]].map(([x, y]) => new THREE.Vector3(x!, 0.15, y!)), c);
    }
    if (view.mode === 'None') return;

    const colour = view.preview && !view.preview.legal ? BAD : GOOD;
    const actor = view.preview ? at(view.preview.model) : view.bar.anchor ? at(view.bar.anchor) : undefined;
    if (view.usesCursor && view.cursor) {
      const c = view.cursor;
      line([new THREE.Vector3(c.x - 0.4, 0.2, c.y), new THREE.Vector3(c.x + 0.4, 0.2, c.y)], WHITE);
      line([new THREE.Vector3(c.x, 0.2, c.y - 0.4), new THREE.Vector3(c.x, 0.2, c.y + 0.4)], WHITE);
    }
    // How far it can still go: from where it stands, or from the last corner fixed.
    const corner = view.legsEnd;
    if (corner && actor) { if (corner.left > 0.05) round(corner.x, corner.y, actor, corner.left, corner.height, 0x8aa0ff, 0.05); }
    else if (view.reach && actor) round(actor.x, actor.y, actor, view.reach, actor.standing, 0x8aa0ff, 0.05);
    // Targets: green where the rules accept it, red where they refuse (a click on a red one says why).
    for (const t of view.targets) {
      const m = at(t.model);
      if (m) round(m.x, m.y, m, 0.18, m.standing, t.refusal ? BAD : GOOD, t.refusal ? 0.05 : 0.09);
    }
    const p = view.preview;
    if (!p) return;
    const pts = p.path.map((q) => new THREE.Vector3(q.x, q.height + 0.15, q.y));
    // While a move is split, the legs fixed are solid and the one the pointer offers is dashed: it is not sent until fixed.
    let fixed = pts.length - 1;
    if (view.inLegs) { fixed = 0; if (corner) for (let i = 1; i < p.path.length; i++) if (Math.hypot(p.path[i].x - corner.x, p.path[i].y - corner.y) < 0.01) fixed = i; }
    if (fixed > 0) line(pts.slice(0, fixed + 1), view.inLegs ? GOOD : colour);
    if (fixed < pts.length - 1) line(pts.slice(fixed), colour, true);
    if (p.chargePath.length > 1) line(p.chargePath.map((q) => new THREE.Vector3(q.x, q.height + 0.15, q.y)), WARM, true);
    for (const w of view.waypoints.slice(0, view.legs)) ring(w.x, w.y, 0.2, p.path.find((q) => Math.hypot(q.x - w.x, q.y - w.y) < 0.01)?.height ?? 0, WHITE, 0.2);
    if (pts.length > 0 && p.radius > 0) {
      const end = p.path[p.path.length - 1];
      round(end.x, end.y, p, 0, end.height, colour);
      const used = p.path.length > 1 ? `${end.inches.toFixed(1)}"${p.left != null ? ` · ${p.left.toFixed(1)}" left` : ''}` : '';
      if (used) tag(used, end.x, end.height + 0.9, end.y);
    }
    if (p.target) { const t = at(p.target); if (t) round(t.x, t.y, t, 0.3, t.standing, colour, 0.14); }
    // One quiet line for the line of sight (the nine sight rays were three loud green lines); none in the aim view, where the cross-hair says it.
    if (p.rays.length > 0 && !document.body.classList.contains('aiming')) {
      const clear = p.rays.some((r) => !r.blockedBy), n = p.rays.length;
      const mx = (k: 'x0' | 'x1' | 'y0' | 'y1') => p.rays.reduce((a, r) => a + r[k], 0) / n;
      line([new THREE.Vector3(mx('x0'), 0.9, mx('y0')), new THREE.Vector3(mx('x1'), 0.9, mx('y1'))], clear ? GOOD : BAD, !clear);
    }
  }
}
