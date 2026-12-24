import type { PlayView } from './types';

// The match screen's panels (plain DOM): what the rules engine's PlayView says, and buttons that send actions back.
type Act = (action: Record<string, unknown>) => void;

const esc = (s: string) => s.replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]!);
// The log shows a move as its length, not as table coordinates ("moves to (21.7", 17.0") (cost 6.9")" becomes "moves 6.9""). Display only.
const plainMove = (text: string): string => text.replace(/(?:\bto|→) \([\d.]+", [\d.]+"\) \(cost ([\d.]+)"?\)/, (_m, cost: string) => `${Number(cost).toFixed(1)}"`)
  .replace(' (Voluntary)', '').replace('(RiskyFailure)', '(failed Risky roll)');
// The engine's words carry rulebook page numbers and "preview; the server decides"; the player needs neither.
export const clean = (s: string): string => s.replace(/\s*\((?:[^()]*\bpp?\. \d[^()]*|preview; the server decides|U\d+[^()]*)\)/g, '')
  .replace(/(\d+\.\d{2,})"/g, (_m, n: string) => `${Number(n).toFixed(1)}"`);
const notSent = (s: string): string => clean(s).replace(/^Not sent: (the preview says the server would refuse\. )?/, '')
  .replace(/ Choose another point;.*$/, '').replace('Confirm again to send it anyway; the server decides.', 'Confirm again to send it anyway.');
// Said already: coordinates, the zone (the status line names it), the distance (drawn at the end of the path), what a Dash is.
const SAID = /^(At \(|Your deployment zone:|Distance [\d.]+" of |A Dash is a Risky)/;
const KIND_COLOUR: Record<string, string> = { Movement: '#8cbfff', Shooting: '#ffb359', Charge: '#ff8c4d', Fight: '#ff7373', Injury: '#ff5980', Status: '#d999ff', Activation: '#80f2f2', Scoring: '#8cff8c', MatchEnd: '#ffe64d' };
const FEEDBACK: Record<string, string> = { Sending: 'SENT', Accepted: 'DONE', RulesRefused: 'REFUSED BY THE RULES', ProtocolRefused: 'NOT TAKEN', Stale: 'OUT OF DATE' };

// Eight directions to choose from fit two short rows on a phone as "Land NE", not three as "Land north-east".
const compass = (label: string): string => label.replace(/\b(?:(north|south)-?)?(north|south|east|west)\b/g, (w) => w.split('-').map((d) => d[0].toUpperCase()).join(''));

export class Ui {
  private readonly shown = new Map<string, string>();
  private bannerSeq = 0;
  private bannerTimer = 0;

  private readonly openSteps = new Set<number>();
  campaign = false; // the match belongs to a campaign: no rematch, back to the campaign
  private detailsOpen = false;
  private lastFeedback = '';
  private feedbackAt = 0;
  private feedbackTimer = 0;
  private last: PlayView | null = null;
  onPoint: (ids: string[]) => void = () => {};
  onLocal: (what: 'hash' | 'events') => void = () => {};
  private redraw(): void { if (this.last) this.update(this.last); }

  constructor(private readonly act: Act) {
    document.addEventListener('click', (e) => {
      const t = e.target as HTMLElement;
      const tg = t.closest('button[data-steps]') as HTMLElement | null;
      if (tg) { const n = Number(tg.dataset.steps); if (this.openSteps.has(n)) this.openSteps.delete(n); else this.openSteps.add(n); this.shown.delete('log'); this.redraw(); return; }
      const row = t.closest('#log .entry') as HTMLElement | null;
      if (row && row.dataset.models) { this.onPoint(row.dataset.models.split(',')); return; }
      const b = (e.target as HTMLElement).closest('button[data-a]') as HTMLButtonElement | null;
      if (!b || b.disabled) return;
      const a = JSON.parse(b.dataset.a!);
      if (a.a === 'details') { this.detailsOpen = !this.detailsOpen; this.shown.delete('end'); this.redraw(); return; }
      if (a.a === 'hash' || a.a === 'events') { this.onLocal(a.a); return; }
      this.act(a);
    });
  }

  private put(id: string, html: string, display = 'block'): void {
    const el = document.getElementById(id)!;
    if (this.shown.get(id) === html) return;
    this.shown.set(id, html);
    el.innerHTML = html;
    el.style.display = html ? display : 'none';
  }

  private static btn(label: string, action: object, enabled = true, tip = '', cls = '', key = ''): string {
    return `<button class="${cls}" data-a='${esc(JSON.stringify(action)).replace(/'/g, '&#39;')}' title="${esc(tip)}"${enabled ? '' : ' disabled'}>${esc(label)}${key ? `<span class="key"> · ${esc(key)}</span>` : ''}</button>`;
  }

  update(v: PlayView): void {
    this.last = v;
    // The top-left block (seat, turn, phase, objectives) and the status line under it; the top-centre block (whose move, VP): the Godot HUD's three places.
    const seat = v.seat ? `<span class="seat ${v.seat === 'A' ? 'one' : 'two'}">Seat ${v.seat}</span>` : '';
    // Only what the table does not already show (the owner: every piece of on-screen text must fight for its existence):
    // the seat badge replaces the seat's words, "Activation" and the activating model go without saying (ring and bar),
    // and an objective is listed only once someone holds it.
    const left = v.hud.left.split(' · ').filter((p) => p !== 'Activation' && !(v.seat && p.startsWith('['))).map((p) => {
      if (!p.startsWith('objectives now:')) return p;
      return [...p.matchAll(/(\S+) ([AB])(?= |$)/g)].map((m) => `${m[1]} ${m[2]}`).join(' ');
    }).filter((p) => p).join(' · ');
    const status = v.hud.status.split(' · ').filter((p) => !p.startsWith('activating ')).join(' · ');
    const asked = v.hints.some((h) => h.decision);
    this.put('strip', `${seat} <span>${esc(left)}</span>` + (status && !asked ? `<div class="statusline">${esc(status)}</div>` : '') +
      (v.pending && !asked ? `<div class="act">${esc(v.pending)}</div>` : '') + (v.roll ? `<div>${esc(v.roll)}</div>` : ''));
    this.put('topcentre', v.hud.centre && !v.result ? esc(v.hud.centre) : '', 'block');

    // The action bar: only the choices that make sense now.
    const items = v.bar.items.map((i) => Ui.btn(i.key ? i.label : compass(i.label), { a: 'bar', i: i.index }, i.enabled, i.tip, i.kind.toLowerCase() + (i.on ? ' on' : ''), i.key ?? '')).join('');
    this.put('bar', items ? `<div class="row">${items}</div>${v.bar.stats ? `<div class="stats">${esc(v.bar.stats)}</div>` : ''}` : '', 'block');

    // The Combat menu: the acting model's attacks, before any target.
    this.put('combat', v.combat.length ? `<div class="title">Choose an attack</div>` + v.combat.map((c) =>
      Ui.btn(c.label, { a: 'combat', i: c.index }, c.enabled, c.enabled ? `${c.targets} enem${c.targets === 1 ? 'y' : 'ies'} the rules accept` : (c.why ?? ''), '', c.key)).join('') : '');

    // Decisions that belong to no model.
    const decisions = v.hints.filter((h) => h.decision);
    this.put('decision', decisions.length ? `<div class="title">${esc((v.pending ?? (v.decisionTitle ?? '').replace(/^YOUR CHOICE:? ?/, '')).replace(/^You must /, '').replace(/^./, (c) => c.toUpperCase()))}</div>` + decisions.map((h) => Ui.btn(h.label, { a: 'hint', i: h.index })).join('') : '');

    // Placing the terrain in turns: the pieces left (the one held is lit), then a click on the table sets it down.
    if (!v.mines) this.put('mines', v.placing ? `<div class="title">Place a piece</div>` + v.placing.pieces.map((p) => Ui.btn(p.name, { a: 'terrain', w: 'hold', p: p.id }, true, '', p.held ? 'confirm' : '')).join('') +
      `<div class="note">${esc(v.placing.note)}</div>` + Ui.btn('Turn · R', { a: 'terrain', w: 'turn' }) + Ui.btn('No more', { a: 'terrain', w: 'stop' }, true, 'You place no more terrain') : '');
    // Mines (Trench Warfare): the defender lays them with clicks, then sends the whole layout.
    if (!v.placing) this.put('mines', v.mines ? `<div class="title">Lay the Mine Markers</div><div>${esc(v.mines.status)}</div><div class="note">${esc(v.mines.note)}</div>` +
      Ui.btn('Fill at random', { a: 'mine', w: 'fill' }) + Ui.btn('Clear', { a: 'mine', w: 'clear' }) + Ui.btn('Undo', { a: 'undo' }) +
      Ui.btn('Send layout', { a: 'confirm' }, v.mines.ready, 'Send the layout; the server decides') : '');

    // What the preview says that the table does not: why not, and the facts that change the roll.
    const info: string[] = [];
    const p = v.mode === 'None' ? null : v.preview;
    const why = p && !p.legal ? clean(p.refusal ?? '') : '';
    if (why) info.push(`<div class="bad">${esc(why)}</div>`);
    else if (p) for (const f of p.facts) if (!SAID.test(f)) info.push(`<div>${esc(clean(f))}</div>`);
    const notice = v.notice && !/^DONE/.test(v.notice) ? notSent(v.notice) : '';
    const more = why && notice.startsWith(why) ? notice.slice(why.length).trim() : notice;
    if (more) info.push(`<div class="bad">${esc(more)}</div>`);
    if (v.autoEnd) info.push(`<div class="note">${esc(v.autoEnd)} <small>(Esc: stay)</small></div>`);
    this.put('info', info.length && v.mode !== 'None' ? `<b>${esc(v.modeWords)}</b>${info.join('')}` : info.join(''));

    // Only what went wrong: a command that worked shows on the table.
    const fb = v.feedback && v.feedbackKind !== 'Accepted' && v.feedbackKind !== 'Sending' && !(notice || why)
      ? `<span class="bad">${FEEDBACK[v.feedbackKind ?? ''] ?? ''}</span> ${esc(clean(v.feedback))}` : '';
    if (fb !== this.lastFeedback) { this.lastFeedback = fb; this.feedbackAt = performance.now(); }
    const fresh = performance.now() - this.feedbackAt < 6000;
    this.put('feedback', fb && fresh ? fb : '', 'block');
    if (fb && fresh) { clearTimeout(this.feedbackTimer); this.feedbackTimer = window.setTimeout(() => this.put('feedback', '', 'block'), 6000 - (performance.now() - this.feedbackAt)); }

    // The combat log as the Godot client paints it: a compact row (actor, a bold verb in its kind's colour, the rest), a ✓ or ✕ after the number,
    // the newest row marked ▶, the turn headers lit, the dice under the row, and an ▸ toggle on the first row of an action. A click points out the row's models.
    const rows = v.log.slice(-200);
    const newest = rows.length ? rows[rows.length - 1].seq : -1;
    const lastTurn = rows.reduce((n, l, i) => (/^--- Turn /.test(l.text) ? i : n), -1);
    this.put('log', rows.map((l, i) => {
      const colour = KIND_COLOUR[l.kind] ?? '#b3b3b3';
      const head = (i === rows.length - 1 ? '<span class="now">▶</span> ' : '') + `<span class="seq${l.seq === newest || i === lastTurn ? ' bold' : ''}">[${l.seq}]</span>` +
        (l.mark ? ` <span class="${l.mark === '✓' ? 'ok' : 'no'}">${l.mark}</span>` : '');
      const body = l.verb ? `${l.actor ? esc(l.actor) + ' ' : ''}<b style="color:${colour}">${esc(l.verb)}</b> ${esc(plainMove(l.rest))}` : `<span style="color:${colour}">${esc(plainMove(l.rest || l.text))}</span>`;
      const dice = l.faces ? `<div class="dice">${l.faces.map((f) => `<i class="die${f < 0 ? ' out' : ''}">${Math.abs(f)}</i>`).join('')}</div>` : l.dice ? `<div class="dice">${esc(l.dice)}</div>` : '';
      const open = l.steps && this.openSteps.has(l.seq);
      const toggle = l.steps ? `<button class="steps" data-steps="${l.seq}">${open ? '▾' : '▸'}</button> ` : '';
      const steps = open ? `<div class="stepsbody">${l.steps!.map((t) => `<div>${esc(plainMove(t))}</div>`).join('')}${l.stepsOutcome ? `<div class="note">${esc(l.stepsOutcome)}</div>` : ''}</div>` : '';
      return `<div class="entry${i === lastTurn ? ' turnhead' : ''}" data-models="${esc((l.models ?? []).join(','))}"><div>${toggle}${head} ${body}</div>${dice}${steps}</div>`;
    }).reverse().join(''), ''); // '' = let the stylesheet decide: the log is a drawer

    // Online: the connection to the server (or the opponent's) dropped.
    const link: string[] = [];
    if (v.linkText && !v.ended) link.push(`<div class="bad" data-id="link-text">${esc(v.linkText)}</div>`);
    if (v.opponentAway && !v.ended) link.push(`<div class="note" data-id="link-away">${esc(v.opponentAway)}</div>`);
    if (v.canRejoin && !v.ended) link.push(Ui.btn('Rejoin now', { a: 'rejoin' }));
    this.put('link', link.join(''));

    // The end of the match: a compact box at the top centre (result large and coloured, score, why), Rematch (hot-seat) and a Details tab, closed at first.
    const r = v.result;
    if (r) {
      const score = r.score ? esc(r.score).replace(/\bA\b/g, '<span class="one">A</span>').replace(/\bB\b/g, '<span class="two">B</span>') : '';
      const det = this.detailsOpen
        ? `<div class="details">${r.details.map((t) => `<div>${esc(t)}</div>`).join('')}${r.hash ? `<div class="hash">Final hash ${esc(r.hash)}</div>${Ui.btn('Copy final hash', { a: 'hash' })}` : ''}` +
          `${r.summary.map((t) => `<div>${esc(t)}</div>`).join('')}${Ui.btn('Event list', { a: 'events' })}</div>` : '';
      this.put('end', `<div class="big tone-${esc(r.tone)}">${esc(r.headline)}</div>${score ? `<div class="score">${score}</div>` : ''}<div>${esc(r.reason)}</div>${r.deeds ? `<div class="note">${esc(r.deeds)}</div>` : ''}` +
        `<div class="endrow">${r.aborted ? '' : Ui.btn(this.campaign ? 'Campaign' : 'Rematch', { a: 'new' })}${Ui.btn(this.detailsOpen ? 'Details ▾' : 'Details ▸', { a: 'details' })}</div>${det}`, 'block');
    } else {
      this.put('end', v.ended ? `<div class="big">${esc(v.outcome ?? 'The match has ended.')}</div>${Ui.btn('Play again', { a: 'new' })}` : '', 'block');
    }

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
