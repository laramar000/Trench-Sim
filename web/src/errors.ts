import { clean } from './ui';
import type { PlayView } from './types';

// The one place a refused command or an illegal aim is said: small red words at the top centre that fade (as WoW's error text).
// Display only; the words are the rules engine's, cut to the reason.
const SHOWN_MS = 3000;
/** The page's own actions that can be refused: the same words are said again each time one is tried. */
const TRIES = new Set(['click', 'bar', 'key', 'confirm', 'hint', 'combat', 'mine', 'terrain']);
/** Notices that report no error. */
const FINE = /^(DONE|SENT)\b|^Another seat is shown/;

const reason = (s: string): string => clean(s)
  .replace(/^Not sent: (the preview says the server would refuse\. )?/, '')
  .replace(/^(REFUSED BY THE RULES|Refused by the rules|NOT TAKEN|OUT OF DATE|UNKNOWN): /, '')
  .replace(/ Choose another point;.*$/, '').replace(/ Confirm again to send it anyway; the server decides\.$/, '');

export class Errors {
  private readonly el: HTMLElement;
  private notice = '';
  private why = '';
  private timer = 0;

  constructor() {
    this.el = document.createElement('div');
    this.el.id = 'errline';
    this.el.setAttribute('role', 'alert');
    document.body.append(this.el);
  }

  update(v: PlayView, action?: string): void {
    const tried = !!action && TRIES.has(action);
    const failed = v.feedback && v.feedbackKind !== 'Accepted' && v.feedbackKind !== 'Sending' ? v.feedback : '';
    const notice = v.notice && !FINE.test(v.notice) ? reason(v.notice) : reason(failed);
    const p = v.mode === 'None' ? null : v.preview;
    const why = p && !p.legal ? reason(p.refusal ?? '') : reason(v.placing?.ghostRefusal ?? '');
    if (notice && (notice !== this.notice || tried)) this.show(notice);
    else if (why !== this.why) { if (why) this.show(why); else if (this.el.textContent === this.why) this.hide(); }
    this.notice = notice;
    this.why = why;
  }

  reset(): void { this.notice = this.why = ''; this.hide(); }

  private show(text: string): void {
    this.el.textContent = text;
    this.el.classList.add('on');
    clearTimeout(this.timer);
    this.timer = window.setTimeout(() => this.hide(), SHOWN_MS);
  }

  private hide(): void { this.el.classList.remove('on'); }
}
