import type { RollPop } from './anim/types';

// Each rolled action, said over the model that took it: the result in a word and the dice as rolled (dropped ones faint),
// fading by itself. From the server's own events (Web.Host); never takes a click. Display only.
// The dice tumble, hang, then land on the faces the server rolled. A good result flashes; a bad one drops.
const SHOWN_MS = 3600;
const TUMBLE_MS = 90;
const HANG_MS = 50;
const PIPS: Record<number, number[]> = { 1: [4], 2: [2, 6], 3: [2, 4, 6], 4: [0, 2, 6, 8], 5: [0, 2, 4, 6, 8], 6: [0, 2, 3, 5, 6, 8] };

const paint = (d: HTMLElement, face: number, shown = face): void => {
  const on = PIPS[Math.abs(shown)] ?? [];
  d.dataset.face = String(Math.abs(face));
  d.className = `pip${face < 0 ? ' out' : ''}`;
  for (let k = 0; k < d.children.length; k++) d.children[k]!.className = on.includes(k) ? 'on' : '';
};

const die = (face: number): HTMLElement => {
  const d = document.createElement('i');
  for (let k = 0; k < 9; k++) d.append(document.createElement('b'));
  paint(d, face);
  return d;
};

interface Shown { el: HTMLElement; model: string | null; roll: RollPop; dice: HTMLElement[]; timers: number[]; fade: number; landed: boolean }

export class Rolls {
  private readonly layer: HTMLElement;
  private readonly shown: Shown[] = [];
  private pending: { timer: number; roll: RollPop }[] = [];

  /** head: where on the page a model's head is now (null: not on screen). sound: a cue when the dice land. lively: tumble unless the player wants less motion. */
  constructor(private readonly head: (model: string) => { x: number; y: number } | null, private readonly sound: (cue: string) => void = () => {}, private readonly lively: () => boolean = () => true) {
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

  /** What still waits for its animation shows now (the animation was cut short). Dice already tumbling land at once. */
  flush(): void {
    for (const e of this.pending.splice(0)) { clearTimeout(e.timer); this.pop(e.roll); }
    for (const s of this.shown) if (!s.landed) this.land(s);
  }

  reset(): void {
    for (const e of this.pending.splice(0)) clearTimeout(e.timer);
    for (const s of this.shown.splice(0)) { for (const t of s.timers) { clearTimeout(t); clearInterval(t); } clearTimeout(s.fade); s.el.remove(); }
  }

  private pop(roll: RollPop): void {
    const el = document.createElement('div');
    el.className = `roll ${roll.tone}`;
    el.dataset.model = roll.model ?? '';
    const word = document.createElement('span');
    word.textContent = roll.word;
    const dice = roll.faces.map((face) => die(face));
    el.append(word, ...dice);
    this.layer.append(el);
    const entry: Shown = { el, model: roll.model, roll, dice, timers: [], fade: 0, landed: false };
    this.shown.push(entry);
    entry.fade = window.setTimeout(() => { el.remove(); const n = this.shown.indexOf(entry); if (n >= 0) this.shown.splice(n, 1); }, SHOWN_MS);
    if (!this.lively() || roll.faces.length === 0) this.land(entry);
    else this.tumble(entry);
    this.frame();
  }

  private tumble(s: Shown): void {
    s.el.classList.add('tumbling');
    const spin = (): void => {
      if (s.landed) return;
      s.dice.forEach((d, i) => paint(d, s.roll.faces[i]!, (s.roll.faces[i]! < 0 ? -1 : 1) * (1 + Math.floor(Math.random() * 6))));
    };
    spin();
    const tick = window.setInterval(spin, 40);
    s.timers.push(tick);
    s.timers.push(window.setTimeout(() => {
      clearInterval(tick);
      s.el.classList.remove('tumbling');
      s.el.classList.add('hanging');
      s.timers.push(window.setTimeout(() => this.land(s), HANG_MS));
    }, TUMBLE_MS));
  }

  private land(s: Shown): void {
    if (s.landed) return;
    s.landed = true;
    for (const t of s.timers) { clearTimeout(t); clearInterval(t); }
    s.timers = [];
    s.dice.forEach((d, i) => paint(d, s.roll.faces[i]!));
    s.el.classList.remove('tumbling', 'hanging');
    s.el.classList.add('landed');
    if (s.roll.tone === 'good') this.sound('Ring');
    else if (s.roll.tone === 'bad') this.sound('Crack');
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
