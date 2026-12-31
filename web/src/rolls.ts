import type { RollPop } from './anim/types';

// Each rolled action, said over the model that took it: the result in a word and the dice as rolled (dropped ones faint),
// fading by itself. From the server's own events (Web.Host); never takes a click. Display only.
const SHOWN_MS = 3600;
const PIPS: Record<number, number[]> = { 1: [4], 2: [2, 6], 3: [2, 4, 6], 4: [0, 2, 6, 8], 5: [0, 2, 4, 6, 8], 6: [0, 2, 3, 5, 6, 8] };

const die = (face: number): HTMLElement => {
  const d = document.createElement('i'), on = PIPS[Math.abs(face)] ?? [];
  d.className = `pip${face < 0 ? ' out' : ''}`;
  d.dataset.face = String(Math.abs(face));
  for (let k = 0; k < 9; k++) { const p = document.createElement('b'); if (on.includes(k)) p.className = 'on'; d.append(p); }
  return d;
};

interface Shown { el: HTMLElement; model: string | null }

export class Rolls {
  private readonly layer: HTMLElement;
  private readonly shown: Shown[] = [];
  private pending: { timer: number; roll: RollPop }[] = [];

  /** head: where on the page a model's head is now (null: not on screen). */
  constructor(private readonly head: (model: string) => { x: number; y: number } | null) {
    this.layer = document.createElement('div');
    this.layer.id = 'rolls';
    document.body.append(this.layer);
  }

  /** The rolls of an update, each when the animation reaches it (scale: as the animator stretches the plan). */
  schedule(rolls: RollPop[] | undefined, scale: number): void {
    for (const roll of rolls ?? []) {
      const wait = roll.at * scale * 1000;
      if (wait < 30) { this.pop(roll); continue; }
      const entry = { roll, timer: window.setTimeout(() => { this.pending = this.pending.filter((e) => e !== entry); this.pop(roll); }, wait) };
      this.pending.push(entry);
    }
  }

  /** True while a roll still waits for its animation. */
  get waiting(): boolean { return this.pending.length > 0; }

  /** What still waits for its animation shows now (the animation was cut short). */
  flush(): void {
    for (const e of this.pending.splice(0)) { clearTimeout(e.timer); this.pop(e.roll); }
  }

  reset(): void {
    for (const e of this.pending.splice(0)) clearTimeout(e.timer);
    for (const s of this.shown.splice(0)) s.el.remove();
  }

  private pop(roll: RollPop): void {
    const el = document.createElement('div');
    el.className = `roll ${roll.tone}`;
    el.dataset.model = roll.model ?? '';
    const word = document.createElement('span');
    word.textContent = roll.word;
    el.append(word, ...roll.faces.map(die));
    this.layer.append(el);
    const entry = { el, model: roll.model };
    this.shown.push(entry);
    window.setTimeout(() => { el.remove(); const n = this.shown.indexOf(entry); if (n >= 0) this.shown.splice(n, 1); }, SHOWN_MS);
    this.frame();
  }

  /** Every drawn frame: each stands over its model, the newest lowest; a warband's roll (no model) stands at the top. */
  frame(): void {
    // Not over the action bar where it stands beside a model: such a roll goes just above it.
    const bar = document.getElementById('bar'), b = bar && !bar.classList.contains('docked') && this.shown.length ? bar.getBoundingClientRect() : null;
    // On a phone held upright the line under the shields reaches the middle: a warband's roll goes below it.
    const strip = this.shown.some((s) => !s.model) ? document.getElementById('strip')?.getBoundingClientRect() : undefined;
    const middle = strip && strip.right > window.innerWidth / 2 - 90 ? Math.max(120, strip.bottom + 30) : 120;
    const above = new Map<string | null, number>();
    for (let i = this.shown.length - 1; i >= 0; i--) {
      const s = this.shown[i]!;
      const at = s.model ? this.head(s.model) : { x: window.innerWidth / 2, y: middle };
      s.el.style.display = at ? '' : 'none';
      if (!at) continue;
      const n = above.get(s.model) ?? 0;
      above.set(s.model, n + 1);
      const half = s.el.offsetWidth / 2;
      const x = Math.max(half + 4, Math.min(window.innerWidth - half - 4, at.x));
      let y = at.y - n * 22;
      if (b && b.height && x + half > b.left && x - half < b.right && y > b.top && y - s.el.offsetHeight < b.bottom) y = b.top - 2 - n * 22;
      s.el.style.left = `${x}px`;
      s.el.style.top = `${Math.max(24, y)}px`;
    }
  }
}
