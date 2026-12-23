// Sounds made in code with Web Audio (no audio files), off unless the player turns them on. Three kinds: short cues from the
// engine's events (Client.Core SoundCues, a turn horn, your move, button clicks), battlefield effects laid on the same
// beats the animation plays (gunshots by weight, blades and clubs, blasts, flame, footsteps, falls), and a quiet war far
// off while a match is on. Presentation only; the small random variation never touches the rules.

/** A beat as the page receives it (animation.ts BeatIn); only what a sound needs. */
export interface SoundBeat { kind: string; start: number; model: string; hit: boolean; size: number; seconds: number }

/** What one battlefield beat sounds like, and when (seconds from the update). */
export interface Planned { at: number; sound: string; seconds: number }

/** The sounds of an update's beats, in order. The weight of a shot or a blow is the engine's hit power (size - 1; 0 unknown). */
export function soundsFor(beats: SoundBeat[], k: number): Planned[] {
  const flames = new Set(beats.filter((b) => b.kind === 'Flame').map((b) => `${b.model}@${b.start}`));
  const blows = new Set(beats.filter((b) => b.kind === 'Strike').map((b) => b.start.toFixed(3)));
  const out: Planned[] = [];
  const weight = (b: SoundBeat) => (b.size >= 1 ? b.size - 1 : 1);
  for (const b of beats) {
    let sound: string | null = null;
    switch (b.kind) {
      case 'MuzzleFlash': if (!flames.has(`${b.model}@${b.start}`)) sound = ['pistol', 'rifle', 'heavy', 'cannon'][Math.min(3, weight(b))]; break;
      case 'Flame': sound = 'flame'; break;
      case 'Lunge': sound = 'swing'; break;
      case 'Strike': sound = !b.hit ? 'parry' : weight(b) >= 2 ? 'club' : 'blade'; break;
      case 'Impact': sound = 'club'; break;
      case 'HitPuff': if (!blows.has(b.start.toFixed(3))) sound = 'flesh'; break;
      case 'DirtPuff': if (!blows.has(b.start.toFixed(3))) sound = 'ricochet'; break;
      case 'Explosion': case 'MineBlast': case 'MartyrBlast': sound = 'blast'; break;
      case 'Lob': sound = 'swing'; break;
      case 'Glide': sound = 'steps'; break;
      case 'Fall': sound = 'fall'; break;
      case 'Casualty': sound = 'death'; break;
      case 'Gas': sound = 'gas'; break;
      case 'Fire': sound = 'fire'; break;
      case 'Shrapnel': sound = 'parry'; break;
      default: break;
    }
    if (!sound) continue;
    const at = b.start * k, seconds = b.seconds * k;
    // Several of the same at once (a volley's blasts) is one louder sound, not a stack.
    if (sound !== 'steps' && out.some((p) => p.sound === sound && Math.abs(p.at - at) < 0.06)) continue;
    out.push({ at, sound, seconds });
  }
  return out;
}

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

  /** A cue: an event's (Activation, Pass, Fail, Scoring), YourMove, Turn (a horn) or Click. */
  play(cue: string): void {
    if (!this.on || !CUES[cue]) return;
    if (cue !== 'Click') this.played.push(cue);
    if (this.context) CUES[cue](this, this.context.currentTime + 0.01, this.master, 0);
  }

  /** The battlefield's sounds for an update, laid after whatever is still sounding (as the animation queues its beats). */
  schedule(anim: { skip: boolean; length: number; beats: SoundBeat[] } | undefined, k: number): void {
    if (!anim) return;
    if (anim.skip) { this.stop(); return; }
    if (!this.on) return;
    const planned = soundsFor(anim.beats, k);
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
        setTimeout(() => { wind.stop(); swell.stop(); out.disconnect(); }, 600);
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

const EFFECTS: Record<string, Voice> = {
  pistol: shot(2600, 3200, 210, 0.11, 0.55),
  rifle: shot(1800, 2600, 160, 0.28, 0.75),
  heavy: shot(1100, 1700, 110, 0.45, 1),
  cannon: shot(700, 1100, 80, 0.8, 1.1),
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
    // Boots in mud, about four a second for as long as the model is on its way.
    for (let i = 0, n = Math.max(1, Math.round(seconds / 0.24)); i < n; i++) {
      s.noise(out, at, { filter: 'lowpass', hz: vary(i % 2 ? 520 : 400), gain: 0.22, at: (i + 0.5) * (seconds / n), attack: 0.012, decay: 0.07 });
    }
  },
  fall: (s, at, out) => {
    s.noise(out, at, { filter: 'lowpass', hz: 340, gain: 0.55, at: 0.25, attack: 0.01, decay: 0.16, reverb: 0.2 });
    s.tone(out, at, { hz: 85, to: 40, gain: 0.5, at: 0.25, decay: 0.16 });
  },
  death: (s, at, out, seconds) => {
    s.tone(out, at, { type: 'sawtooth', hz: vary(170), to: 70, cut: 650, gain: 0.22, attack: 0.04, decay: 0.45, reverb: 0.4 });
    EFFECTS.fall(s, at, out, seconds);
  },
};

const CUES: Record<string, Voice> = {
  Click: (s, at, out) => s.noise(out, at, { filter: 'bandpass', hz: 1900, q: 2, gain: 0.12, decay: 0.02 }),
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
