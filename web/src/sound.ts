// Sounds made in code with Web Audio (no audio files), off unless the player turns them on. Three kinds: short cues from the
// engine's events (Client.Core SoundCues, a turn horn, your move, button clicks), battlefield effects laid on the same
// beats the animation plays (gunshots by weight, blades and clubs, blasts, flame, footsteps, falls), and a quiet war far
// off while a match is on. Presentation only; the small random variation never touches the rules.
import { soundsFor } from './anim/cues';
import type { BeatIn } from './anim/types';
import type { Sky } from './theme';

interface Tone { hz: number; to?: number; type?: OscillatorType; gain: number; at?: number; attack?: number; decay: number; reverb?: number; cut?: number }
interface Noise { filter: BiquadFilterType; hz: number; to?: number; q?: number; gain: number; at?: number; attack?: number; decay: number; reverb?: number; deep?: boolean }

export class Sounds {
  /** What was played or scheduled, in order (for the page checks). */
  readonly played: string[] = [];
  private on = false;
  private match = false;
  private context: AudioContext | null = null;
  private master!: GainNode;
  private verb!: GainNode;
  /** Battlefield sounds go through their own bus, so a skipped animation takes its sounds with it. */
  private battle: GainNode | null = null;
  private white!: AudioBuffer;
  private brown!: AudioBuffer;
  private bed: { stop(): void } | null = null;
  private bedEnd = 0;

  get enabled(): boolean { return this.on; }
  set enabled(on: boolean) {
    this.on = on;
    if (!on) this.stop();
    this.ambience();
  }

  /** The weather over the table: rain is heard, and boots go in mud or snow. */
  private over: Sky = 'clear';
  get sky(): Sky { return this.over; }
  set sky(sky: Sky) {
    if (sky === this.over) return;
    this.over = sky;
    this.bed?.stop(); this.bed = null;
    this.ambience();
  }

  /** The war far off plays only while a match is on the table. */
  set inMatch(on: boolean) {
    this.match = on;
    if (!on) this.stop();
    this.ambience();
  }

  /** Call from a click or key (the browser lets sound start only then). */
  unlock(): void {
    try {
      if (!this.context) {
        const ctx = new (window.AudioContext ?? (window as unknown as { webkitAudioContext: typeof AudioContext }).webkitAudioContext)();
        this.context = ctx;
        this.build(ctx);
      }
      void this.context.resume();
    } catch { this.context = null; }
    this.ambience();
  }

  /** A cue: an event's (Activation, Pass, Fail, Scoring), YourMove, Turn (a horn), Click, or a die landing (Ring, Crack). */
  play(cue: string): void {
    if (!this.on || !CUES[cue]) return;
    if (cue !== 'Click') this.played.push(cue);
    if (this.context) CUES[cue](this, this.context.currentTime + 0.01, this.master, 0);
  }

  /** The battlefield's sounds for an update, laid after whatever is still sounding (as the animation queues its beats). */
  schedule(anim: { skip: boolean; length: number; beats: BeatIn[] } | undefined, k: number, swayed?: (model: string) => boolean, bow?: (model: string) => boolean): void {
    if (!anim) return;
    if (anim.skip) { this.stop(); return; }
    if (!this.on) return;
    const planned = soundsFor(anim.beats, k, swayed, bow);
    for (const p of planned) this.played.push(p.sound);
    const ctx = this.context;
    if (!ctx) return;
    const start = Math.max(ctx.currentTime + 0.01, this.bedEnd);
    this.bedEnd = start + anim.length * k;
    this.battle ??= this.bus(ctx, this.master);
    for (const p of planned) EFFECTS[p.sound](this, start + p.at, this.battle, p.seconds);
  }

  /** Cuts the battlefield sounds still to come (a command sent, a catch-up). */
  stop(): void {
    this.bedEnd = 0;
    const ctx = this.context, old = this.battle;
    if (!ctx || !old) return;
    this.battle = null;
    old.gain.setTargetAtTime(0, ctx.currentTime, 0.03);
    setTimeout(() => old.disconnect(), 300);
  }

  private bus(ctx: AudioContext, to: AudioNode): GainNode {
    const g = ctx.createGain();
    g.connect(to);
    return g;
  }

  private build(ctx: AudioContext): void {
    const limit = ctx.createDynamicsCompressor();
    limit.threshold.value = -14; limit.ratio.value = 8; limit.attack.value = 0.003; limit.release.value = 0.2;
    limit.connect(ctx.destination);
    this.master = this.bus(ctx, limit);
    this.master.gain.value = 0.7;
    const noise = (seconds: number, brown: boolean) => {
      const buffer = ctx.createBuffer(1, Math.ceil(ctx.sampleRate * seconds), ctx.sampleRate), data = buffer.getChannelData(0);
      let last = 0;
      for (let i = 0; i < data.length; i++) {
        const w = Math.random() * 2 - 1;
        data[i] = brown ? (last = (last + 0.02 * w) / 1.02) * 3.5 : w;
      }
      return buffer;
    };
    this.white = noise(2, false);
    this.brown = noise(4, true);
    // Open ground: a short dull echo, made once.
    const room = ctx.createConvolver(), impulse = ctx.createBuffer(2, Math.ceil(ctx.sampleRate * 1.4), ctx.sampleRate);
    for (let c = 0; c < 2; c++) {
      const data = impulse.getChannelData(c);
      for (let i = 0; i < data.length; i++) data[i] = (Math.random() * 2 - 1) * Math.pow(1 - i / data.length, 3.5);
    }
    room.buffer = impulse;
    this.verb = ctx.createGain();
    this.verb.gain.value = 0.35;
    this.verb.connect(room).connect(limit);
  }

  private envelope(out: AudioNode, at: number, gain: number, attack: number, decay: number, reverb: number): GainNode {
    const ctx = this.context!, g = ctx.createGain();
    g.gain.setValueAtTime(0.0001, at);
    g.gain.exponentialRampToValueAtTime(Math.max(gain, 0.0002), at + attack);
    g.gain.exponentialRampToValueAtTime(0.0001, at + attack + decay);
    g.connect(out);
    if (reverb > 0) { const send = ctx.createGain(); send.gain.value = reverb; g.connect(send).connect(this.verb); }
    return g;
  }

  tone(out: AudioNode, at: number, t: Tone): void {
    const ctx = this.context!, start = at + (t.at ?? 0), attack = t.attack ?? 0.004, end = start + attack + t.decay;
    const osc = ctx.createOscillator();
    osc.type = t.type ?? 'sine';
    osc.frequency.setValueAtTime(t.hz, start);
    if (t.to) osc.frequency.exponentialRampToValueAtTime(t.to, end);
    let from: AudioNode = osc;
    if (t.cut) { const f = ctx.createBiquadFilter(); f.type = 'lowpass'; f.frequency.value = t.cut; from = osc.connect(f); }
    from.connect(this.envelope(out, start, t.gain, attack, t.decay, t.reverb ?? 0));
    osc.start(start); osc.stop(end + 0.02);
  }

  noise(out: AudioNode, at: number, n: Noise): void {
    const ctx = this.context!, start = at + (n.at ?? 0), attack = n.attack ?? 0.002, end = start + attack + n.decay;
    const source = ctx.createBufferSource(), filter = ctx.createBiquadFilter();
    source.buffer = n.deep ? this.brown : this.white;
    source.loop = true;
    filter.type = n.filter;
    filter.frequency.setValueAtTime(n.hz, start);
    if (n.to) filter.frequency.exponentialRampToValueAtTime(n.to, end);
    filter.Q.value = n.q ?? 0.7;
    source.connect(filter).connect(this.envelope(out, start, n.gain, attack, n.decay, n.reverb ?? 0));
    source.start(start, Math.random() * 1.5); source.stop(end + 0.02);
  }

  // Wind over the lines, and now and then something a long way off.
  private ambience(): void {
    const ctx = this.context, wanted = this.on && this.match && !!ctx;
    if (!wanted) { this.bed?.stop(); this.bed = null; return; }
    if (this.bed || !ctx) return;
    const out = this.bus(ctx, this.master);
    out.gain.setValueAtTime(0, ctx.currentTime);
    out.gain.linearRampToValueAtTime(1, ctx.currentTime + 2);
    const wind = ctx.createBufferSource(), low = ctx.createBiquadFilter(), level = ctx.createGain(), swell = ctx.createOscillator(), depth = ctx.createGain();
    wind.buffer = this.brown; wind.loop = true;
    low.type = 'lowpass'; low.frequency.value = 420;
    level.gain.value = 0.09;
    swell.frequency.value = 0.07; depth.gain.value = 0.04;
    swell.connect(depth).connect(level.gain);
    wind.connect(low).connect(level).connect(out);
    wind.start(); swell.start();
    // Rain: a soft hiss with a lower patter under it.
    const rain = this.over !== 'rain' ? [] : ([['bandpass', 3200, 0.5, 0.022], ['bandpass', 850, 0.6, 0.035]] as const).map(([type, hz, q, gain], i) => {
      const source = ctx.createBufferSource(), filter = ctx.createBiquadFilter(), loud = ctx.createGain();
      source.buffer = this.white; source.loop = true; source.playbackRate.value = i ? 0.63 : 1;
      filter.type = type; filter.frequency.value = hz; filter.Q.value = q;
      loud.gain.value = gain;
      source.connect(filter).connect(loud).connect(out);
      source.start();
      return source;
    });
    let timer: ReturnType<typeof setTimeout>;
    const far = (): void => {
      timer = setTimeout(() => {
        if (!document.hidden && ctx.state === 'running') {
          const at = ctx.currentTime + 0.05;
          if (Math.random() < 0.6) this.noise(out, at, { filter: 'lowpass', hz: 190, to: 60, gain: 0.25 + Math.random() * 0.2, attack: 0.04, decay: 1.6, reverb: 0.8, deep: true });
          else for (let i = 0, n = 1 + Math.floor(Math.random() * 4); i < n; i++) this.noise(out, at, { filter: 'bandpass', hz: 900, gain: 0.025, at: i * (0.09 + Math.random() * 0.1), decay: 0.12, reverb: 1.2 });
        }
        far();
      }, 4000 + Math.random() * 8000);
    };
    far();
    this.bed = {
      stop: () => {
        clearTimeout(timer);
        out.gain.cancelScheduledValues(ctx.currentTime);
        out.gain.setTargetAtTime(0, ctx.currentTime, 0.1);
        setTimeout(() => { wind.stop(); swell.stop(); for (const r of rain) r.stop(); out.disconnect(); }, 600);
      },
    };
  }
}

type Voice = (s: Sounds, at: number, out: AudioNode, seconds: number) => void;

const vary = (n: number) => n * (0.92 + Math.random() * 0.16);

/** A gunshot: the crack, the body of the report and the thump under it. */
const shot = (crack: number, body: number, thump: number, length: number, loud: number): Voice => (s, at, out) => {
  s.noise(out, at, { filter: 'highpass', hz: vary(crack), gain: 0.5 * loud, decay: 0.03 });
  s.noise(out, at, { filter: 'lowpass', hz: vary(body), to: 250, gain: 0.6 * loud, decay: length, reverb: 0.6 });
  s.tone(out, at, { hz: vary(thump), to: thump * 0.35, gain: 0.6 * loud, decay: length * 0.6 });
};

/** Metal on metal, small: a bolt, a catch. */
const clack = (s: Sounds, at: number, out: AudioNode, hz: number, gain: number): void => {
  s.noise(out, at, { filter: 'bandpass', hz: vary(hz), q: 5, gain, decay: 0.035 });
  s.noise(out, at, { filter: 'bandpass', hz: vary(hz * 0.6), q: 4, gain: gain * 0.6, at: 0.03, decay: 0.03 });
};

/** Breath and murmur, no words: a few dark formants under a slow swell. */
const murmur = (s: Sounds, at: number, out: AudioNode, hz: number, length: number, gain: number): void => {
  s.tone(out, at, { type: 'sawtooth', hz: vary(hz), to: hz * 0.94, cut: 420, gain, attack: length * 0.4, decay: length * 0.7, reverb: 0.6 });
  s.noise(out, at, { filter: 'bandpass', hz: hz * 9, to: hz * 6, q: 6, gain: gain * 0.5, attack: length * 0.4, decay: length * 0.6, reverb: 0.5 });
};

const EFFECTS: Record<string, Voice> = {
  // Spells and prayers: drawn in as it is gathered, let go on the frame it is sent (anim/motions/casting.ts: land 0.82).
  cast: (s, at, out, seconds) => {
    const go = 0.82 * Math.max(0.3, seconds);
    s.noise(out, at, { filter: 'bandpass', hz: 260, to: 900, q: 3, gain: 0.2, attack: go * 0.9, decay: go * 0.15, reverb: 0.4 });
    murmur(s, at, out, 92, go, 0.12);
    s.noise(out, at, { filter: 'lowpass', hz: 900, to: 160, gain: 0.4, at: go, decay: 0.3, reverb: 0.6 });
    s.tone(out, at, { hz: 120, to: 48, gain: 0.4, at: go, decay: 0.28 });
  },
  utter: (s, at, out) => { s.noise(out, at, { filter: 'bandpass', hz: 700, to: 220, q: 1.5, gain: 0.4, attack: 0.01, decay: 0.35, reverb: 0.6 }); s.tone(out, at, { type: 'sawtooth', hz: 130, to: 88, cut: 500, gain: 0.2, attack: 0.02, decay: 0.3, reverb: 0.6 }); },
  prayer: (s, at, out, seconds) => { const n = Math.max(0.7, seconds); murmur(s, at, out, 110, n * 0.5, 0.1); murmur(s, at + n * 0.45, out, 98, n * 0.7, 0.12); },
  whisper: (s, at, out) => { for (let i = 0; i < 4; i++) s.noise(out, at, { filter: 'bandpass', hz: vary(1800 + 500 * (i % 2)), to: 900, q: 4, gain: 0.09, at: i * 0.1, attack: 0.04, decay: 0.12, reverb: 0.8 }); s.tone(out, at, { hz: 74, to: 52, gain: 0.26, attack: 0.08, decay: 0.7, reverb: 0.4 }); },
  bell: (s, at, out) => { for (const [hz, gain] of [[523, 0.07], [1245, 0.03], [2093, 0.012]]) s.tone(out, at, { hz, gain, decay: 1, reverb: 0.6 }); },
  ward: (s, at, out) => { for (const hz of [1480, 2230]) s.tone(out, at, { hz: vary(hz), gain: 0.06, decay: 0.35, reverb: 0.7 }); s.noise(out, at, { filter: 'highpass', hz: 3000, gain: 0.1, decay: 0.05 }); },
  gutter: (s, at, out) => { s.noise(out, at, { filter: 'highpass', hz: 3200, to: 900, gain: 0.18, attack: 0.01, decay: 0.4, reverb: 0.3 }); s.tone(out, at, { hz: 150, to: 60, gain: 0.3, decay: 0.3 }); },
  rain: (s, at, out) => { for (let i = 0; i < 16; i++) s.noise(out, at, { filter: 'lowpass', hz: 900 + Math.random() * 900, gain: 0.12, at: 0.2 + Math.random() * 0.8, decay: 0.03 }); },
  scorch: (s, at, out) => { s.noise(out, at, { filter: 'bandpass', hz: 1500, to: 400, q: 0.8, gain: 0.4, attack: 0.02, decay: 0.5, reverb: 0.4 }); EFFECTS.fire(s, at + 0.1, out, 0); },
  // Work: earth, iron, cloth.
  spade: (s, at, out, seconds) => { for (const q of [0.1, 0.61, 0.95]) { const t = q * Math.max(0.7, seconds) * 1.15; s.noise(out, at, { filter: 'bandpass', hz: vary(1500), to: 500, q: 1.2, gain: 0.26, at: t, decay: 0.08 }); s.noise(out, at, { filter: 'lowpass', hz: 480, gain: 0.3, at: t + 0.12, attack: 0.02, decay: 0.12 }); } },
  setdown: (s, at, out, seconds) => { clack(s, at + 0.5 * seconds, out, 950, 0.2); s.noise(out, at, { filter: 'lowpass', hz: 420, gain: 0.26, at: 0.8 * seconds, attack: 0.03, decay: 0.16 }); },
  click: (s, at, out, seconds) => { clack(s, at + 0.55 * seconds, out, 2600, 0.12); clack(s, at + seconds, out, 1500, 0.2); },
  cloth: (s, at, out) => { for (const t of [0, 0.16]) s.noise(out, at, { filter: 'bandpass', hz: vary(2300), to: 1100, q: 1, gain: 0.07, at: t, attack: 0.03, decay: 0.1 }); },
  drag: (s, at, out, seconds) => s.noise(out, at, { filter: 'lowpass', hz: 620, to: 300, gain: 0.3, attack: 0.08, decay: Math.max(0.4, seconds) }),
  heave: (s, at, out, seconds) => { const t = 0.8 * seconds; s.noise(out, at, { filter: 'lowpass', hz: 500, gain: 0.18, attack: 0.1, decay: t * 0.6 }); s.tone(out, at, { hz: 95, to: 42, gain: 0.6, at: t, decay: 0.18 }); s.noise(out, at, { filter: 'lowpass', hz: 700, gain: 0.55, at: t, decay: 0.14, reverb: 0.2 }); },
  fuse: (s, at, out, seconds) => { clack(s, at + 0.4 * seconds, out, 2200, 0.2); s.noise(out, at, { filter: 'highpass', hz: 3800, gain: 0.14, at: 0.6 * seconds, attack: 0.03, decay: 0.5 }); },
  grip: (s, at, out, seconds) => { s.noise(out, at, { filter: 'lowpass', hz: 600, gain: 0.35, at: 0.6 * seconds, decay: 0.08 }); s.tone(out, at, { type: 'sawtooth', hz: vary(180), to: 130, cut: 520, gain: 0.14, at: 0.75 * seconds, attack: 0.06, decay: 0.45, reverb: 0.4 }); },
  // A shout with no word in it.
  call: (s, at, out, seconds) => { for (const [t, hz] of [[0.3, 190], [0.62, 230]]) s.tone(out, at, { type: 'sawtooth', hz: vary(hz), to: hz * 0.75, cut: 900, gain: 0.16, at: t * Math.max(0.4, seconds), attack: 0.03, decay: 0.2, reverb: 0.6 }); },
  stumble: (s, at, out) => { s.noise(out, at, { filter: 'lowpass', hz: 480, gain: 0.32, at: 0.1, attack: 0.01, decay: 0.12 }); },
  // A bow: the string let go (a low twang that dies fast) and the arrow's hiss away.
  bow: (s, at, out) => {
    s.tone(out, at, { type: 'triangle', hz: vary(196), to: 150, cut: 1400, gain: 0.45, decay: 0.16 });
    s.tone(out, at, { type: 'sawtooth', hz: vary(392), to: 300, cut: 900, gain: 0.1, decay: 0.07 });
    s.noise(out, at, { filter: 'bandpass', hz: vary(1700), to: 4200, q: 2, gain: 0.14, at: 0.02, attack: 0.03, decay: 0.16 });
  },
  pistol: shot(2600, 3200, 210, 0.11, 0.55),
  rifle: shot(1800, 2600, 160, 0.28, 0.75),
  heavy: shot(1100, 1700, 110, 0.45, 1),
  cannon: shot(700, 1100, 80, 0.8, 1.1),
  // Three rounds as fast as the figure lets them off (weapons.ts: gap, at the pace of the flash's length).
  burst: (s, at, out, seconds) => { for (let i = 0; i < 3; i++) EFFECTS.round(s, at + i * seconds * 0.625, out, 0); },
  round: shot(2000, 2400, 170, 0.12, 0.65),
  shotgun: shot(1200, 1500, 95, 0.4, 0.95),
  launcher: (s, at, out) => {
    s.tone(out, at, { hz: vary(150), to: 55, gain: 0.8, decay: 0.16 });
    s.noise(out, at, { filter: 'lowpass', hz: 900, to: 200, gain: 0.5, decay: 0.2, reverb: 0.4 });
    s.noise(out, at, { filter: 'bandpass', hz: 1400, to: 500, q: 1.5, gain: 0.16, at: 0.03, attack: 0.03, decay: 0.3 });
  },
  // Opened, a round pressed in, shut (on the frames of the loading, clips/shoot.ts); the stock settled to aim.
  load: (s, at, out, seconds) => { for (const [when, hz, gain] of [[0.2, 2300, 0.2], [0.72, 1500, 0.22], [0.9, 2800, 0.28]]) clack(s, at + when * seconds, out, hz, gain); },
  ready: (s, at, out, seconds) => clack(s, at + 0.35 * seconds, out, 1700, 0.12),
  swing: (s, at, out) => s.noise(out, at, { filter: 'bandpass', hz: vary(500), to: 2400, q: 2.5, gain: 0.22, attack: 0.05, decay: 0.1 }),
  blade: (s, at, out) => {
    for (const hz of [1870, 2960, 4420]) s.tone(out, at, { hz: vary(hz), gain: 0.09, decay: 0.16, type: 'triangle', reverb: 0.3 });
    s.noise(out, at, { filter: 'highpass', hz: 3500, to: 1200, gain: 0.3, decay: 0.09 });
    s.noise(out, at, { filter: 'lowpass', hz: 700, gain: 0.45, decay: 0.08 });
  },
  club: (s, at, out) => {
    s.tone(out, at, { hz: vary(130), to: 45, gain: 0.8, decay: 0.18 });
    s.noise(out, at, { filter: 'lowpass', hz: vary(480), gain: 0.7, decay: 0.09, reverb: 0.2 });
    s.noise(out, at, { filter: 'bandpass', hz: 1500, q: 3, gain: 0.18, at: 0.012, decay: 0.04 });
  },
  parry: (s, at, out) => { for (const hz of [2350, 3790]) s.tone(out, at, { hz: vary(hz), gain: 0.07, decay: 0.12, reverb: 0.4 }); s.noise(out, at, { filter: 'highpass', hz: 4000, gain: 0.12, decay: 0.03 }); },
  flesh: (s, at, out) => { s.noise(out, at, { filter: 'lowpass', hz: vary(850), to: 200, gain: 0.5, decay: 0.09 }); s.tone(out, at, { hz: 110, to: 60, gain: 0.35, decay: 0.09 }); },
  ricochet: (s, at, out) => {
    s.noise(out, at, { filter: 'bandpass', hz: 700, gain: 0.25, decay: 0.08 });
    if (Math.random() < 0.6) s.tone(out, at, { hz: vary(2600), to: 900, gain: 0.05, at: 0.02, decay: 0.3, reverb: 0.6 });
  },
  blast: (s, at, out) => {
    s.noise(out, at, { filter: 'highpass', hz: 900, gain: 0.5, decay: 0.05 });
    s.noise(out, at, { filter: 'lowpass', hz: vary(2800), to: 90, gain: 1, decay: 1.2, reverb: 0.7 });
    s.tone(out, at, { hz: vary(75), to: 24, gain: 1, decay: 0.8 });
    for (let i = 0; i < 9; i++) s.noise(out, at, { filter: 'bandpass', hz: 600 + Math.random() * 2400, q: 4, gain: 0.08, at: 0.25 + Math.random() * 0.8, decay: 0.04, reverb: 0.3 });
  },
  flame: (s, at, out, seconds) => {
    const length = Math.max(0.35, seconds);
    s.noise(out, at, { filter: 'bandpass', hz: 450, to: 1100, q: 0.9, gain: 0.55, attack: length * 0.35, decay: length * 0.9, reverb: 0.2 });
    s.noise(out, at, { filter: 'lowpass', hz: 220, gain: 0.5, attack: 0.08, decay: length, deep: true });
  },
  fire: (s, at, out) => {
    s.noise(out, at, { filter: 'bandpass', hz: 700, gain: 0.14, attack: 0.2, decay: 0.9 });
    for (let i = 0; i < 14; i++) s.noise(out, at, { filter: 'highpass', hz: 2000 + Math.random() * 3000, gain: 0.12, at: Math.random() * 1.1, decay: 0.012 });
  },
  gas: (s, at, out) => s.noise(out, at, { filter: 'highpass', hz: 4200, to: 2200, gain: 0.16, attack: 0.15, decay: 1 }),
  steps: (s, at, out, seconds) => {
    // Boots in mud (sucked out of it when it is wet, crunching in snow), about four a second for as long as the model is on its way.
    for (let i = 0, n = Math.max(1, Math.round(seconds / 0.24)); i < n; i++) {
      s.noise(out, at, { filter: 'lowpass', hz: vary(i % 2 ? 520 : 400), gain: 0.22, at: (i + 0.5) * (seconds / n), attack: 0.012, decay: 0.07 });
      if (s.sky === 'rain') s.noise(out, at, { filter: 'bandpass', hz: vary(650), to: 1500, q: 3, gain: 0.16, at: (i + 0.62) * (seconds / n), attack: 0.02, decay: 0.07 });
      if (s.sky === 'snow') for (const d of [0, 0.03]) s.noise(out, at, { filter: 'bandpass', hz: vary(2600), q: 1.2, gain: 0.06, at: (i + 0.5) * (seconds / n) + d, decay: 0.035 });
    }
  },
  fall: (s, at, out) => {
    s.noise(out, at, { filter: 'lowpass', hz: 340, gain: 0.55, at: 0.25, attack: 0.01, decay: 0.16, reverb: 0.2 });
    s.tone(out, at, { hz: 85, to: 40, gain: 0.5, at: 0.25, decay: 0.16 });
  },
  death: (s, at, out, seconds) => {
    s.tone(out, at, { type: 'sawtooth', hz: vary(150), to: 42, cut: 520, gain: 0.42, attack: 0.02, decay: 0.7, reverb: 0.5 });
    s.tone(out, at, { hz: vary(70), to: 28, gain: 0.7, decay: 0.35 });
    s.noise(out, at, { filter: 'lowpass', hz: 280, to: 70, gain: 0.55, decay: 0.28, reverb: 0.3 });
    EFFECTS.fall(s, at, out, seconds);
  },
};

const CUES: Record<string, Voice> = {
  Click: (s, at, out) => { s.noise(out, at, { filter: 'bandpass', hz: 2100, q: 3, gain: 0.16, decay: 0.018 }); s.tone(out, at, { hz: 180, to: 90, gain: 0.12, decay: 0.04 }); },
  // The dice land: a bright ring for a good roll, a thud and a crack for a bad one.
  Ring: (s, at, out) => { for (const [hz, gain] of [[988, 0.12], [1480, 0.06], [1976, 0.03]]) s.tone(out, at, { hz, gain, decay: 0.45, reverb: 0.45 }); s.noise(out, at, { filter: 'highpass', hz: 4000, gain: 0.06, decay: 0.03 }); },
  Crack: (s, at, out) => { s.tone(out, at, { hz: 90, to: 40, gain: 0.55, decay: 0.16 }); s.noise(out, at, { filter: 'lowpass', hz: 220, gain: 0.4, decay: 0.1 }); s.noise(out, at, { filter: 'bandpass', hz: 1800, q: 2, gain: 0.14, at: 0.02, decay: 0.05 }); },
  // A knock on wood.
  Activation: (s, at, out) => { s.tone(out, at, { hz: 310, to: 240, gain: 0.25, decay: 0.07 }); s.noise(out, at, { filter: 'bandpass', hz: 1200, q: 3, gain: 0.2, decay: 0.03 }); },
  // A small struck bell for a pass, a muffled drum for a fail.
  Pass: (s, at, out) => { for (const [hz, gain] of [[880, 0.14], [1320, 0.07], [2217, 0.03]]) s.tone(out, at, { hz, gain, decay: 0.3, reverb: 0.3 }); },
  Fail: (s, at, out) => { s.tone(out, at, { hz: 130, to: 70, gain: 0.45, decay: 0.22, reverb: 0.3 }); s.noise(out, at, { filter: 'lowpass', hz: 260, gain: 0.35, decay: 0.12 }); },
  Scoring: (s, at, out) => [392, 494, 587].forEach((hz, i) => horn(s, at + i * 0.11, out, hz, 0.4, 0.09)),
  // Bugle call: two notes up.
  YourMove: (s, at, out) => { horn(s, at, out, 392, 0.14, 0.14); horn(s, at + 0.17, out, 587, 0.45, 0.16); },
  // The turn: a long, low trench horn.
  Turn: (s, at, out) => { horn(s, at, out, 147, 0.5, 0.2); horn(s, at + 0.55, out, 196, 0.9, 0.22); },
};

/** A brass note: two slightly detuned saws, darkened, swelling in. */
function horn(s: Sounds, at: number, out: AudioNode, hz: number, length: number, gain: number): void {
  for (const detune of [0.996, 1.004]) s.tone(out, at, { type: 'sawtooth', hz: hz * detune, cut: hz * 5, gain: gain / 2, attack: length * 0.2, decay: length, reverb: 0.5 });
}
