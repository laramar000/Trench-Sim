// QoL I3, as in the Godot client: short sounds made in code (a few sine notes with a soft start and end), off unless the player turns
// them on in the Menu. The cues come from the engine's events (Client.Core SoundCues); nothing is random.
const NOTES: Record<string, [number, number][]> = {
  YourMove: [[523, 90], [784, 140]],
  Activation: [[660, 60]],
  Pass: [[880, 90]],
  Fail: [[220, 140]],
  Scoring: [[523, 80], [659, 80], [784, 160]],
};

export class Sounds {
  enabled = false;
  /** What was played, in order (for the page checks). */
  readonly played: string[] = [];
  private context: AudioContext | null = null;

  /** Call from a click or key (the browser lets sound start only then). */
  unlock(): void {
    try {
      this.context ??= new (window.AudioContext ?? (window as unknown as { webkitAudioContext: typeof AudioContext }).webkitAudioContext)();
      void this.context.resume();
    } catch { this.context = null; }
  }

  play(cue: string): void {
    if (!this.enabled || !NOTES[cue]) return;
    this.played.push(cue);
    const ctx = this.context;
    if (!ctx) return;
    let at = ctx.currentTime + 0.01;
    for (const [hz, ms] of NOTES[cue]) {
      const osc = ctx.createOscillator(), gain = ctx.createGain(), len = ms / 1000;
      osc.frequency.value = hz;
      gain.gain.setValueAtTime(0, at);
      gain.gain.linearRampToValueAtTime(0.18, at + 0.01);
      gain.gain.setValueAtTime(0.18, at + Math.max(0.01, len - 0.01));
      gain.gain.linearRampToValueAtTime(0, at + len);
      osc.connect(gain).connect(ctx.destination);
      osc.start(at); osc.stop(at + len);
      at += len;
    }
  }
}
