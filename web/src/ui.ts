import type { PlayView } from './types';

// The match screen's panels (plain DOM): what the rules engine's PlayView says, and buttons that send actions back.
type Act = (action: Record<string, unknown>) => void;

const esc = (s: string) => s.replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]!);
// The log shows a move as its length, not as table coordinates ("moves to (21.7", 17.0") (cost 6.9")" becomes "moves 6.9""). Display only.
const plainMove = (text: string): string => text.replace(/(?:\bto|→) \([\d.]+", [\d.]+"\) \(cost ([\d.]+)"?\)/, (_m, cost: string) => `${Number(cost).toFixed(1)}"`)
  .replace(' (Voluntary)', '').replace('(RiskyFailure)', '(failed Risky roll)').replace(/\bobj-(\w+)/g, '◆$1').replace(/^--- (.*) ---$/, '$1');
// The engine's words carry rulebook page numbers and "preview; the server decides"; the player needs neither.
export const clean = (s: string): string => s.replace(/\s*\((?:[^()]*\bpp?\. \d[^()]*|preview; the server decides|U\d+[^()]*)\)/g, '')
  .replace(/(\d+\.\d{2,})"/g, (_m, n: string) => `${Number(n).toFixed(1)}"`);
// Said already: coordinates, the zone (the status line names it), the distance (drawn at the end of the path), what a Dash is.
const SAID = /^(At \(|Your deployment zone:|Distance [\d.]+" of |A Dash is a Risky)/;
// Inks for the paper the log is on.
const KIND_COLOUR: Record<string, string> = { Movement: '#234373', Shooting: '#6b3304', Charge: '#7c2a08', Fight: '#8a1f12', Injury: '#7a0f35', Status: '#542a70', Activation: '#174b4f', Scoring: '#24501a', MatchEnd: '#17110d' };

// Eight directions to choose from fit two short rows on a phone as "Land NE", not three as "Land north-east".
const compass = (label: string): string => label.replace(/\b(?:(north|south)-?)?(north|south|east|west)\b/g, (w) => w.split('-').map((d) => d[0].toUpperCase()).join(''));

export class Ui {
  private readonly shown = new Map<string, string>();
  private bannerSeq = 0;
  private bannerTimer = 0;

  private readonly openSteps = new Set<number>();
  campaign = false; // the match belongs to a campaign: no rematch, back to the campaign
  holdEnd = false; // the last dice are still being shown; the result box waits
  private detailsOpen = false;
  private last: PlayView | null = null;
  onPoint: (ids: string[]) => void = () => {};
  onLocal: (what: 'hash' | 'events' | 'mainmenu' | 'takeover') => void = () => {};
  takeOver = false;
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
      if (a.a === 'hash' || a.a === 'events' || a.a === 'mainmenu' || a.a === 'takeover') { this.onLocal(a.a); return; }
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
    // The top-left block (seat, turn, phase, objectives) and the status line under it; the top-centre block (whose move, VP).
    const seat = v.seat ? `<span class="ink seat ${v.seat === 'A' ? 'one' : 'two'}">Seat ${v.seat}</span>` : '';
    // Only what the table does not already show (the owner: every piece of on-screen text must fight for its existence):
    // the seat badge replaces the seat's words, "Activation" and the activating model go without saying (ring and bar),
    // and an objective is listed only once someone holds it.
    const left = v.hud.left.split(' · ').filter((p) => p !== 'Activation' && p !== 'ended' && !(v.seat && p.startsWith('SEAT ')));
    const held = left.filter((p) => p.startsWith('objectives now:')).flatMap((p) => [...p.matchAll(/(\S+) ([AB])(?= |$)/g)])
      .map((m) => `<span class="ink ${m[2] === 'A' ? 'one' : 'two'}" title="Seat ${m[2]} holds it">${esc(m[1])}</span>`).join('');
    const blocks = left.filter((p) => !p.startsWith('objectives now:')).map((p) => {
      const turn = /^(Turn \d+)(?: (.+))?$/.exec(p);
      return turn ? `<span class="ink bone">${esc(turn[1])}</span>${turn[2] && !v.ended ? `<span class="ink">${esc(turn[2])}</span>` : ''}` : `<span class="ink">${esc(p)}</span>`;
    }).join('');
    const status = v.hud.status.split(' · ').filter((p) => !p.startsWith('activating ')).join(' · ');
    const asked = v.hints.some((h) => h.decision);
    this.put('strip', `<div class="blocks">${blocks}${seat}</div>${held ? `<div class="held">${held}</div>` : ''}` + (status && !asked ? `<div class="statusline">${esc(status)}</div>` : '') +
      (v.pending && !asked ? `<div class="act">${esc(v.pending)}</div>` : '') + (v.roll ? `<div>${esc(v.roll)}</div>` : ''));
    // Whose move it is, between the two shields with the Victory Points.
    const [move, points] = v.hud.centre.split(' · VP ');
    const vp = /^A (\S+) – B (\S+)$/.exec(points ?? '');
    const crest = (n: string | undefined, cls: string, letter: string) => (n === undefined ? '' : `<span class="crest ${cls}" title="Seat ${letter}: ${n} Victory Points">${esc(n)}<small>VP</small></span>`);
    this.put('topcentre', v.hud.centre && !(v.result && !this.holdEnd) ? `${crest(vp?.[1], 'one', 'A')}<span class="ink bone move">${esc(move.charAt(0) + move.slice(1).toLowerCase())}</span>${crest(vp?.[2], 'two', 'B')}` : '', 'flex');

    // The action bar: only the choices that make sense now.
    // Kept small so it is not in the way: the keys are in the buttons' tips and on the key sheet.
    // "Not activated yet" goes without saying: nothing on the table has changed.
    const items = v.bar.items.filter((i) => i.label !== 'Not activated yet').map((i) => Ui.btn(i.key ? i.label : compass(i.label), { a: 'bar', i: i.index }, i.enabled, i.key ? `${clean(i.tip)} (key ${i.key})` : clean(i.tip), i.kind.toLowerCase() + (i.on ? ' on' : ''))).join('');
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

    // What the preview says that changes the roll. Why something is refused is said at the top (errors.ts).
    const info: string[] = [];
    const p = v.mode === 'None' ? null : v.preview;
    if (p && p.legal) for (const f of p.facts) if (!SAID.test(f)) info.push(`<div>${esc(clean(f))}</div>`);
    if (v.autoEnd) info.push(`<div class="note">${esc(v.autoEnd)} <small>(Esc: stay)</small></div>`);
    this.put('info', info.length && v.mode !== 'None' ? `<b>${esc(v.modeWords)}</b>${info.join('')}` : info.join(''));

    // The combat log as the Godot client paints it: a compact row (actor, a bold verb in its kind's colour, the rest), a ✓ or ✕ after the number,
    // the newest row marked ▶, the turn headers lit, the dice under the row, and an ▸ toggle on the first row of an action. A click points out the row's models.
    const rows = v.log.slice(-200);
    const newest = rows.length ? rows[rows.length - 1].seq : -1;
    const lastTurn = rows.reduce((n, l, i) => (/^--- Turn /.test(l.text) ? i : n), -1);
    this.put('log', rows.map((l, i) => {
      const colour = KIND_COLOUR[l.kind] ?? '#4a3f30';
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
    if (this.takeOver && v.linkText && !v.ended) link.push(Ui.btn('Take over', { a: 'takeover' }));
    if (v.linkText && !v.ended) link.push(Ui.btn('Main menu', { a: 'mainmenu' }));
    this.put('link', link.join(''));

    // The end of the match: a compact box at the top centre (result large and coloured, score, why), Rematch (hot-seat) and a Details tab, closed at first.
    const r = this.holdEnd ? null : v.result;
    if (r) {
      const score = r.score ? esc(r.score).replace(/\bA\b/g, '<span class="one">A</span>').replace(/\bB\b/g, '<span class="two">B</span>') : '';
      const det = this.detailsOpen
        ? `<div class="details">${r.details.filter((t) => !r.hash || !t.includes(r.hash)).map((t) => `<div>${esc(t)}</div>`).join('')}${r.hash ? `<div class="hash">Final hash ${esc(r.hash)}</div>${Ui.btn('Copy final hash', { a: 'hash' })}` : ''}` +
          `${r.summary.map((t) => `<div>${esc(t)}</div>`).join('')}${Ui.btn('Event list', { a: 'events' })}</div>` : '';
      this.put('end', `<div class="big tone-${esc(r.tone)}">${esc(r.headline)}</div>${score ? `<div class="score">VP ${score}</div>` : ''}<div>${esc(r.reason)}</div>${r.deeds ? `<div class="note">${esc(r.deeds)}</div>` : ''}` +
        `<div class="endrow">${r.aborted ? '' : Ui.btn(this.campaign ? 'Campaign' : 'Rematch', { a: 'new' })}${Ui.btn(this.detailsOpen ? 'Details ▾' : 'Details ▸', { a: 'details' })}${Ui.btn('Main menu', { a: 'mainmenu' })}</div>${det}`, 'block');
    } else {
      this.put('end', !this.holdEnd && v.ended ? `<div class="big">${esc(v.outcome ?? 'The match has ended.')}</div>${Ui.btn('Play again', { a: 'new' })}${Ui.btn('Main menu', { a: 'mainmenu' })}` : '', 'block');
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
