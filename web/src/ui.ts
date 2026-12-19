import type { PlayView } from './types';

// The match screen's panels (plain DOM): what the rules engine's PlayView says, and buttons that send actions back.
type Act = (action: Record<string, unknown>) => void;

const esc = (s: string) => s.replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]!);
// The log shows a move as its length, not as table coordinates ("moves to (21.7", 17.0") (cost 6.9")" becomes "moves 6.9""). Display only.
const plainMove = (text: string): string => text.replace(/\b(moves|dashes|climbs|retreats) to \([\d.]+", [\d.]+"\) \(cost ([\d.]+)"?\)/, (_m, verb: string, cost: string) => `${verb} ${Number(cost).toFixed(1)}"`);
const FEEDBACK: Record<string, string> = { Sending: 'SENT', Accepted: 'DONE', RulesRefused: 'REFUSED BY THE RULES', ProtocolRefused: 'NOT TAKEN', Stale: 'OUT OF DATE' };

export class Ui {
  private readonly shown = new Map<string, string>();
  private bannerSeq = 0;
  private bannerTimer = 0;

  constructor(private readonly act: Act) {
    document.addEventListener('click', (e) => {
      const b = (e.target as HTMLElement).closest('button[data-a]') as HTMLButtonElement | null;
      if (!b || b.disabled) return;
      this.act(JSON.parse(b.dataset.a!));
    });
  }

  private put(id: string, html: string, display = 'block'): void {
    const el = document.getElementById(id)!;
    if (this.shown.get(id) === html) return;
    this.shown.set(id, html);
    el.innerHTML = html;
    el.style.display = html ? display : 'none';
  }

  private static btn(label: string, action: object, enabled = true, tip = '', cls = ''): string {
    return `<button class="${cls}" data-a='${esc(JSON.stringify(action)).replace(/'/g, '&#39;')}' title="${esc(tip)}"${enabled ? '' : ' disabled'}>${esc(label)}</button>`;
  }

  update(v: PlayView): void {
    const seat = v.seat ? `<span class="seat ${v.seat === 'A' ? 'one' : 'two'}">Seat ${v.seat}</span>` : '';
    this.put('strip', `<b>Trenches</b> ${seat} <span>${esc(v.turn)}</span> <span>${esc(v.status)}</span>` +
      `<div class="seats">${v.seats.map((s) => `<div>${esc(s)}</div>`).join('')}</div>` +
      (v.activation ? `<div class="act">${esc(v.activation)}</div>` : '') + (v.pending ? `<div class="act">${esc(v.pending)}</div>` : '') + (v.roll ? `<div>${esc(v.roll)}</div>` : ''));

    // The action bar: only the choices that make sense now.
    const items = v.bar.items.map((i) => Ui.btn(i.key ? `${i.label} · ${i.key}` : i.label, { a: 'bar', i: i.index }, i.enabled, i.tip, i.kind.toLowerCase())).join('');
    this.put('bar', items ? `<div class="row">${items}</div>${v.bar.stats ? `<div class="stats">${esc(v.bar.stats)}</div>` : ''}` : '', 'block');

    // The Combat menu: the acting model's attacks, before any target.
    this.put('combat', v.combat.length ? `<div class="title">Choose an attack</div>` + v.combat.map((c) =>
      Ui.btn(`${c.label} · ${c.key}`, { a: 'combat', i: c.index }, c.enabled, c.enabled ? `${c.targets} enem${c.targets === 1 ? 'y' : 'ies'} the rules accept` : (c.why ?? ''))).join('') : '');

    // Decisions that belong to no model.
    const decisions = v.hints.filter((h) => h.decision);
    this.put('decision', decisions.length ? `<div class="title">${esc(v.decisionTitle)}</div>` + decisions.map((h) => Ui.btn(h.label, { a: 'hint', i: h.index })).join('') : '');

    // Mines (Trench Warfare): the defender lays them with clicks, then sends the whole layout.
    this.put('mines', v.mines ? `<div class="title">Lay the Mine Markers</div><div>${esc(v.mines.status)}</div><div class="note">${esc(v.mines.note)}</div>` +
      Ui.btn('Fill at random', { a: 'mine', w: 'fill' }) + Ui.btn('Clear', { a: 'mine', w: 'clear' }) + Ui.btn('Undo', { a: 'undo' }) +
      Ui.btn('Send layout', { a: 'confirm' }, v.mines.ready, 'Send the layout; the server decides') : '');

    // What the preview says, and why a click was or was not sent.
    const info: string[] = [];
    if (v.mode !== 'None') info.push(`<b>${esc(v.modeWords)}</b>`);
    if (v.preview) info.push(`<div class="${v.preview.legal ? 'good' : 'bad'}">${esc(v.preview.tag)}</div>`);
    for (const l of v.lines.slice(v.mode === 'None' ? 0 : 1)) info.push(`<div>${esc(l)}</div>`);
    if (v.notice) info.push(`<div class="bad">${esc(v.notice)}</div>`);
    if (v.autoEnd) info.push(`<div class="note">${esc(v.autoEnd)} <small>(Esc keeps it going)</small></div>`);
    this.put('info', info.join(''));

    const fb = v.feedback && !/^Done: bot\.?$/.test(v.feedback) ? `<span class="${v.feedbackKind === 'Accepted' ? 'good' : v.feedbackKind === 'Sending' ? '' : 'bad'}">${FEEDBACK[v.feedbackKind ?? ''] ?? ''}</span> ${esc(v.feedback)}` : '';
    this.put('feedback', fb);

    // Other choices the rules offer now (the ones that are not decisions), as a quiet list.
    const others = v.hints.filter((h) => !h.decision);
    this.put('choices', others.length ? `<div class="title">Also possible</div>` + others.map((h) => Ui.btn(h.label, { a: 'hint', i: h.index })).join('') : '');

    this.put('card', v.selectedText ? esc(v.selectedText) : '');
    this.put('log', v.log.slice().reverse().map((l) => `<div class="entry"><div>${esc(plainMove(l.text))}</div>${l.faces ? `<div class="dice">${l.faces.map((f) =>
      `<i class="die${f < 0 ? ' out' : ''}">${Math.abs(f)}</i>`).join('')}</div>` : l.dice ? `<div class="dice">${esc(l.dice)}</div>` : ''}</div>`).join(''), ''); // '' = let the stylesheet decide: the log is a drawer

    // Online: the connection to the server (or the opponent's) dropped.
    const link: string[] = [];
    if (v.linkText && !v.ended) link.push(`<div class="bad" data-id="link-text">${esc(v.linkText)}</div>`);
    if (v.opponentAway && !v.ended) link.push(`<div class="note" data-id="link-away">${esc(v.opponentAway)}</div>`);
    if (v.canRejoin && !v.ended) link.push(Ui.btn('Rejoin now', { a: 'rejoin' }));
    this.put('link', link.join(''));

    this.put('end', v.ended ? `<div class="box"><div class="big">${esc(v.outcome ?? 'The match has ended.')}</div>${Ui.btn('Play again', { a: 'new' })}</div>` : '', 'grid');

    if (v.bannerSeq !== this.bannerSeq) {
      this.bannerSeq = v.bannerSeq;
      if (v.banner) {
        const el = document.getElementById('banner')!;
        el.textContent = v.banner; el.style.display = 'block';
        clearTimeout(this.bannerTimer);
        this.bannerTimer = window.setTimeout(() => { el.style.display = 'none'; }, 1500);
      }
    }
  }
}
