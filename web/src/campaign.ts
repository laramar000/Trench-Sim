import './campaign.css';
import { mapPreview, type Host } from './host';
import { mapSvg } from './mapview';
import { GROUPS } from './roster';
import { nicheSvg } from './skin/halftone';
import { saveCampaign, savedCampaigns, savedRosters } from './store';

// Campaign play (docs/campaign.md): the saved campaigns, a new one, and the screen both players share between matches.
// Every rule and every die is the engine's (Roster.Campaign through Client.Core/CampaignPage); this draws its view.
interface Mark { name: string; rule: string }
interface Choice { id: string; name: string }
interface Piece { index: number; name: string; rules: string; sells: string; found: boolean; store: boolean }
interface Offer { id: string; name: string; cost: string; rules: string; category: string; problem: string | null; mercenary: boolean }
interface Upgrade { id: string; name: string; cost: string; rules: string; bought: boolean; locked: boolean; problem: string | null }
interface Open { name: string; kit: Piece[]; included: string[]; arsenal: Piece[]; shop: Offer[]; upgrades: Upgrade[]; retire: string }
interface Model {
  id: number; title: string; unit: string; cost: string; elite: boolean; xp: number; nextXp: number; scars: number; mostScars: number;
  skills: Mark[]; injuries: Mark[]; kit: string; arms: string[]; fights: boolean; benched: boolean; ransom: number; misses: boolean; mayPromote: boolean;
  tables: Choice[]; offers: Mark[]; offerIds: string[]; open: Open | null;
}
interface Side {
  name: string; list: string; points: number; ducats: number; glory: number; step: '' | 'promote' | 'explore' | 'reroll' | 'found' | 'camp'; news: string[];
  forceDucats: number; threshold: number; forceModels: number; strength: number; problem: string | null; promotionDice: number; surePromotion: boolean;
  explore: Choice[]; exploreDice: number; reinforcements: number; reinforcing: boolean;
  dice: { dice: number[]; used: number[]; rerolls: number; loot: number; place: string } | null;
  place: { name: string; offers: Choice[]; picks: Choice[]; left: number } | null;
  models: Model[]; arsenal: Piece[]; hires: Offer[];
}
interface View {
  id: string; name: string; played: number; length: number; over: boolean; winner: string | null; ready: boolean;
  next: { id: string; name: string; choices: Choice[]; chooser: string; create: string; map: string } | null;
  sides: Side[]; history: { scenario: string; result: string }[]; message: string | null;
}

const esc = (t: unknown): string => String(t ?? '').replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c] as string));
const short = (cost: string): string => cost.replace(/ ducats$/, '');
const plural = (n: number, word: string): string => `${n} ${word}${n === 1 ? '' : 's'}`;
const data = (o: Record<string, unknown>): string => Object.entries(o).map(([k, v]) => `data-${k}="${esc(v)}"`).join(' ');
const button = (label: string, c: string, more: Record<string, unknown> = {}, cls = '', off = false): string =>
  `<button class="${cls}" ${data({ c, ...more })} ${off ? 'disabled' : ''}>${esc(label)}</button>`;

export class CampaignScreen {
  private key = ''; // the open campaign, by the page's own key; '' shows the list
  private view: View | null = null;
  private making = false;
  private note = '';
  private deleting = '';
  private busy = false;
  private generating = false;
  private readonly open = new Set<string>(); // sections left open

  constructor(private readonly host: Host, root: HTMLElement, private readonly draw: () => void, private readonly play: () => Promise<string | null>) {
    root.addEventListener('click', (e) => {
      const el = (e.target as HTMLElement).closest<HTMLElement>('[data-c]');
      if (el && el.tagName === 'BUTTON' && !(el as HTMLButtonElement).disabled) void this.click(el.dataset);
    });
    root.addEventListener('change', (e) => {
      const el = e.target as HTMLInputElement;
      if (el.dataset.c === 'import') void this.read(el.files?.[0]);
      else if (el.dataset.c === 'rename') this.act({ a: 'rename', side: Number(el.dataset.side), model: Number(el.dataset.model), id: el.value }, 300); // a click on a button also leaves the box: let it land first
      else if (el.dataset.c === 'scenario') this.act({ a: 'scenario', id: el.value });
    });
    root.addEventListener('toggle', (e) => {
      const d = e.target as HTMLDetailsElement;
      if (d.dataset.sec) { if (d.open) this.open.add(d.dataset.sec); else this.open.delete(d.dataset.sec); }
    }, true);
  }

  get wide(): boolean { return this.view !== null; }

  // The match on the table was this campaign's and is over: count it once and keep the result.
  finish(): void {
    if (this.key && this.host.CampaignFinish()) this.keep();
  }

  html(): string { return this.view ? this.campaign(this.view) : this.making ? this.fresh() : this.list(); }

  // ---- the list, a new campaign ----

  private list(): string {
    const rows = Object.entries(savedCampaigns()).map(([key, text]) => {
      let about = '';
      let name = key;
      try {
        const s = JSON.parse(text) as { name: string; played: number; length: number };
        name = s.name;
        about = s.played >= s.length ? 'Finished' : `Match ${s.played + 1} of ${s.length}`;
      } catch { about = 'Damaged'; }
      return `<div class="row"><button class="grow" ${data({ c: 'load', id: key })}><b>${esc(name)}</b><br><small>${esc(about)}</small></button>${button('Export', 'export', { id: key })}${button(this.deleting === key ? 'Delete?' : '×', 'delete', { id: key }, this.deleting === key ? 'cancel' : '')}</div>`;
    }).join('');
    return `<div class="top"><button data-do="go-home" class="back">Back</button><h2>Campaign</h2></div>${rows}
      <div class="grid campstart">${button('New campaign', 'new', {}, 'big primary')}
      <label class="importer">Import<input type="file" accept=".json,application/json" ${data({ c: 'import' })}></label></div>${this.noted()}`;
  }

  private fresh(): string {
    const saved = Object.keys(savedRosters()).sort((a, b) => a.localeCompare(b));
    const top = `<div class="top">${button('Back', 'list', {}, 'back')}<h2>New campaign</h2></div>`;
    if (!saved.length) return `${top}<p>Each player needs a saved roster.</p><button data-do="go-roster" class="big primary">Rosters</button>`;
    const pick = (id: string, label: string, at: number) => `<div class="field"><label for="${id}">${label}</label><select id="${id}">${saved.map((n, i) => `<option ${i === Math.min(at, saved.length - 1) ? 'selected' : ''}>${esc(n)}</option>`).join('')}</select></div>`;
    return `${top}${pick('camp-one', 'Player One', 0)}${pick('camp-two', 'Player Two', 1)}
      <div class="field"><label for="camp-length">Matches</label><select id="camp-length">${[3, 5, 8, 12].map((n) => `<option ${n === 5 ? 'selected' : ''}>${n}</option>`).join('')}</select></div>
      ${button('Start', 'create', {}, 'big primary')}${this.noted()}`;
  }

  private noted(): string { return `<p class="bad" data-id="campaign-note">${esc(this.note)}</p>`; }

  // ---- the campaign ----

  private campaign(v: View): string {
    const head = `<header>${button('Back', 'list', {}, 'back')}<b>${esc(v.name)}</b><span>${v.over ? `${v.length} matches` : `Match ${v.played + 1} of ${v.length}`}</span>
      <span class="score" data-id="score"><i class="one">${v.sides[0].points}</i> – <i class="two">${v.sides[1].points}</i></span>${button('Export', 'export', { id: this.key })}</header>`;
    const played = v.history.length ? `<ol class="played">${v.history.map((h) => `<li>${esc(h.scenario)}: ${esc(h.result)}</li>`).join('')}</ol>` : '';
    return `<div class="cp" data-played="${v.played}">${head}${this.next(v)}${this.note || v.message ? `<p class="bad" data-id="campaign-note">${esc(this.note || v.message)}</p>` : ''}
      <main>${v.sides.map((s, i) => this.side(s, i, v.over)).join('')}</main>${played}</div>`;
  }

  private next(v: View): string {
    if (v.over) return `<div class="victor" data-id="winner">${v.winner ? `${esc(v.winner)} wins the campaign` : 'The campaign is a draw'}</div>`;
    const n = v.next!;
    const map = mapPreview(this.host, n.create, n.map);
    const choice = n.choices.length < 2 ? `<b>${esc(n.name)}</b>` : `<select ${data({ c: 'scenario' })} aria-label="Scenario">${n.choices.map((c) => `<option value="${esc(c.id)}" ${c.id === n.id ? 'selected' : ''}>${esc(c.name)}</option>`).join('')}</select>
      <small>${n.chooser ? `${esc(n.chooser)} chooses.` : 'Change it only if you both agree.'}</small>`;
    const wait = this.generating ? '<p class="generating" data-id="generating">Generating…</p>' : '';
    return `<div class="nextmatch">${map ? mapSvg(map, n.map) : ''}${wait}<div>${choice}
      <div>${button(n.map ? 'Roll again' : 'Random battlefield', 'randommap', {}, '', this.generating)}${n.map ? button("Scenario's own map", 'ownmap', {}, '', this.generating) : ''}</div>
      ${button('Fight', 'play', {}, 'primary fight', !v.ready || this.busy || this.generating)}</div></div>`;
  }

  private side(s: Side, i: number, over: boolean): string {
    const news = s.news.length ? `<ul class="news">${s.news.map((n) => `<li>${esc(n)}</li>`).join('')}</ul>` : '';
    const force = over ? '' : `<p class="force ${s.step === 'camp' && s.problem ? 'over' : ''}"><span>Force ${s.forceDucats} / ${s.threshold} ducats · ${s.forceModels} / ${s.strength} models</span>${s.step === 'camp' && s.problem ? `<b>${esc(s.problem)}</b>` : ''}</p>`;
    const arsenal = s.arsenal.length ? this.section(`${i}-arsenal`, 'Arsenal', s.arsenal.map((p) => this.line(p.name, p.sells && s.step === 'camp' ? `Sell ${short(p.sells)}` : p.found ? 'Found' : '', { c: 'act', does: 'sell', side: i, index: p.index }, p.rules, !p.sells || s.step !== 'camp'))) : '';
    const offers = (title: string, id: string, list: Side['hires']) => (list.length ? this.section(`${i}-${id}`, title, list.map((h) => this.line(h.name, short(h.cost), { c: 'act', does: 'hire', side: i, id: h.id }, '', !!h.problem))) : '');
    const hire = offers('Hire', 'hire', s.hires.filter((h) => !h.mercenary)) + offers('Mercenaries', 'mercenaries', s.hires.filter((h) => h.mercenary));
    return `<section data-side="${i}" data-step="${s.step}"><h3 class="${i ? 'two' : 'one'}">${esc(s.name)}</h3>
      <p class="purse"><b>${plural(s.ducats, 'ducat')}</b> · <b>${s.glory} Glory</b>${s.reinforcing ? ' · for recruits only' : ''}</p>
      ${news}${this.step(s, i)}${force}${s.models.map((m) => this.model(m, i, s.step)).join('')}${arsenal}${hire}</section>`;
  }

  // What this player settles before the camp.
  private step(s: Side, i: number): string {
    const box = (title: string, body: string) => `<div class="step"><h4>${esc(title)}</h4>${body}</div>`;
    const act = (label: string, a: string, more: Record<string, unknown> = {}, cls = '') => button(label, 'act', { does: a, side: i, ...more }, cls);
    if (s.step === 'promote') {
      return box(`${s.promotionDice} promotion ${s.promotionDice === 1 ? 'die' : 'dice'}: ${s.surePromotion ? 'the next one succeeds' : 'a 6 makes an ELITE'}`,
        s.models.filter((m) => m.mayPromote).map((m) => act(m.title, 'promote', { model: m.id })).join('') + act('Done', 'promoted'));
    }
    if (s.step === 'explore') {
      return box('Explore, or call for reinforcements', s.explore.map((t) => act(`Explore${s.explore.length > 1 ? `: ${t.name}` : ''}, ${s.exploreDice} dice`, 'explore', { id: t.id }, 'primary')).join('') +
        act('Reinforce', 'reinforce') + `<small>Reinforce: the arsenal and ${plural(s.ducats, 'ducat')} are lost; ${s.reinforcements} ducats for recruits only.</small>`);
    }
    if (s.step === 'reroll' && s.dice) {
      const d = s.dice;
      return box(d.rerolls ? `${plural(d.rerolls, 're-roll')}: tap a die` : 'Exploration', `<div class="dice">${d.dice.map((n, k) => `<button ${data({ c: 'act', does: 'reroll', side: i, index: k })} ${!d.rerolls || d.used.includes(k) ? 'disabled' : ''} aria-label="${n}">${'⚀⚁⚂⚃⚄⚅'[n - 1]}</button>`).join('')}</div>` +
        act(`Keep: ${d.loot} ducats${d.place ? `, ${d.place}` : ''}`, 'keep', {}, 'primary'));
    }
    if (s.step === 'found' && s.place) {
      const p = s.place;
      return box(p.name + (p.left ? `: ${p.left} left` : ''), p.offers.map((o) => act(o.name, 'offer', { index: o.id })).join('') + p.picks.map((o) => act(o.name, 'pick', { id: o.id })).join('') + act(p.picks.length && !p.offers.length ? 'Done' : 'Leave it', 'leave'));
    }
    return '';
  }

  private section(id: string, title: string, lines: string[]): string {
    return lines.length ? `<details class="cat" ${data({ sec: id })} ${this.open.has(id) ? 'open' : ''}><summary>${esc(title)}<small>${lines.length}</small></summary>${lines.join('')}</details>` : '';
  }

  private line(name: string, right: string, what: Record<string, unknown>, tip = '', off = false): string {
    return `<button class="line" ${data(what)} ${tip ? data({ tip }) : ''} ${off ? 'disabled' : ''}><span>${esc(name)}</span><em>${esc(right)}</em></button>`;
  }

  private model(m: Model, i: number, step: Side['step']): string {
    const mark = (cls: string) => (k: Mark) => `<span class="${cls}" tabindex="0" data-tip="${esc(k.rule)}">${esc(k.name)}</span>`;
    const state = m.ransom ? 'Captive' : m.misses ? 'Recovering' : m.benched ? 'Sits out' : '';
    const facts = [m.title !== m.unit && !m.title.startsWith(`${m.unit} `) ? m.unit : '', m.elite ? `${m.xp}${m.nextXp ? ` / ${m.nextXp}` : ''} XP` : '', m.scars ? `${m.scars} / ${m.mostScars} scars` : '', state].filter(Boolean).join(' · ');
    const camp = step === 'camp';
    const learn = m.offers.length
      ? `<div class="learn">${m.offers.map((o, k) => `<button ${data({ c: 'act', does: 'skill', side: i, model: m.id, id: m.offerIds[k] })}><b>${esc(o.name)}</b> ${esc(o.rule)}</button>`).join('')}</div>`
      : m.tables.length ? `<div class="learn"><small>New skill: pick two tables</small>${m.tables.map((t) => button(t.name, 'act', { does: 'table', side: i, model: m.id, id: t.id })).join('')}</div>` : '';
    return `<div class="man ${m.fights ? '' : 'out'} ${m.open ? 'on' : ''}" data-model="${m.id}"><button class="who" ${data({ c: 'act', does: 'open', side: i, model: m.id })} ${camp ? '' : 'disabled'}>
      ${nicheSvg(m.unit, m.arms)}<span><b>${m.elite ? '★ ' : ''}${esc(m.title)}</b><small>${esc(facts)}</small><small>${esc(m.kit)}</small></span><em>${esc(m.cost)}</em></button>
      ${m.skills.length || m.injuries.length ? `<div class="marks">${m.skills.map(mark('skill')).join('')}${m.injuries.map(mark('hurt')).join('')}</div>` : ''}
      ${m.ransom && camp ? button(`Pay ${m.ransom} ducats, or lose it`, 'act', { does: 'ransom', side: i, model: m.id }) : ''}${learn}${m.open ? this.opened(m, m.open, i) : ''}</div>`;
  }

  private opened(m: Model, o: Open, i: number): string {
    const on = { c: 'act', side: i, model: m.id };
    const kit = o.included.map((k) => `<div class="line fixed"><span>${esc(k)}</span></div>`).join('') + o.kit.map((k) => `<div class="line fixed"><span ${k.rules ? data({ tip: k.rules }) : ''}>${esc(k.name)}</span>${k.store ? button('Store', 'act', { ...on, does: 'store', index: k.index }) : ''}${k.sells ? button(`Sell ${short(k.sells)}`, 'act', { ...on, does: 'sell', index: k.index }) : ''}</div>`).join('');
    const known = GROUPS.flatMap(([, c]) => c);
    const shop = GROUPS.map(([title, cats]) => this.section(`shop-${title}`, title, o.shop.filter((k) => cats.includes(k.category.toLowerCase()) || (title === 'Special' && !known.includes(k.category.toLowerCase())))
      .map((k) => this.line(k.name, short(k.cost), { ...on, does: 'buy', id: k.id }, k.rules, !!k.problem)))).join('');
    return `<div class="opened"><div class="field"><input ${data({ c: 'rename', side: i, model: m.id })} value="${esc(o.name)}" placeholder="${esc(m.title)}" maxlength="40" aria-label="Name">
      ${m.ransom || m.misses ? '' : button(m.benched ? 'Fight' : 'Sit out', 'act', { ...on, does: 'bench' })}${o.retire ? button(o.retire, 'act', { ...on, does: 'retire' }, 'cancel') : ''}</div>
      ${kit}${this.section('give', 'From the arsenal', o.arsenal.map((k) => this.line(k.name, 'Give', { ...on, does: 'give', index: k.index }, k.rules)))}${shop}
      ${this.section('upgrades', 'Upgrades', o.upgrades.map((u) => this.line((u.bought ? '✓ ' : '') + u.name, short(u.cost), { ...on, does: 'upgrade', id: u.id }, u.problem ?? u.rules, u.locked || !!u.problem)))}</div>`;
  }

  // ---- actions ----

  private read(file: File | undefined): Promise<void> {
    return file ? file.text().then((text) => this.load(`c${Date.now()}`, text, true)) : Promise.resolve();
  }

  private keep(): void {
    saveCampaign(this.key, this.host.CampaignText());
    this.view = JSON.parse(this.host.CampaignView()) as View;
  }

  // Opens a campaign's text; an imported one is kept under a key of its own.
  private load(key: string, text: string, keep = false): void {
    this.note = this.host.CampaignLoad(text);
    if (!this.note) { this.key = key; this.view = JSON.parse(this.host.CampaignView()) as View; if (keep) this.keep(); }
    this.draw();
  }

  private act(action: Record<string, unknown>, later = 0): void {
    const text = this.host.CampaignAct(JSON.stringify(action));
    if (text.startsWith('ERROR')) { this.note = text; this.draw(); return; }
    this.note = '';
    this.view = JSON.parse(text) as View;
    if (action.a !== 'open') saveCampaign(this.key, this.host.CampaignText());
    if (later) setTimeout(() => { if (document.querySelector('#menu .cp')) this.draw(); }, later); else this.draw();
  }

  private async click(d: DOMStringMap): Promise<void> {
    if (d.c !== 'delete') this.deleting = '';
    switch (d.c) {
      case 'list': this.view = null; this.key = ''; this.making = false; this.note = ''; this.draw(); break;
      case 'new': this.making = true; this.note = ''; this.draw(); break;
      case 'create': {
        const value = (id: string) => (document.getElementById(id) as HTMLSelectElement).value;
        const rosters = savedRosters();
        const key = `c${Date.now()}`;
        this.note = this.host.CampaignNew(key, '', rosters[value('camp-one')] ?? '', rosters[value('camp-two')] ?? '', Number(value('camp-length')));
        if (!this.note) { this.making = false; this.key = key; this.keep(); }
        this.draw();
        break;
      }
      case 'load': this.load(d.id!, savedCampaigns()[d.id!] ?? ''); break;
      case 'delete':
        if (this.deleting === d.id) { saveCampaign(d.id!, null); this.deleting = ''; } else this.deleting = d.id!;
        this.draw();
        break;
      case 'export': {
        const text = savedCampaigns()[d.id!] ?? '';
        const link = document.createElement('a');
        link.href = URL.createObjectURL(new Blob([text], { type: 'application/json' }));
        let name = 'campaign';
        try { name = (JSON.parse(text) as { name: string }).name.replace(/[^\p{L}\p{N} _-]/gu, '_'); } catch { /* the plain name */ }
        link.download = `${name}.campaign.json`;
        link.click();
        setTimeout(() => URL.revokeObjectURL(link.href), 1000);
        break;
      }
      case 'randommap': void this.rollMap(); break;
      case 'ownmap': this.act({ a: 'map', id: '' }); break;
      case 'play': {
        this.busy = true;
        const problem = await this.play();
        this.busy = false;
        // The forces are on the table: the ticket that will count the match is kept with the campaign.
        if (problem) { this.note = problem; this.draw(); } else saveCampaign(this.key, this.host.CampaignText());
        break;
      }
      case 'act': this.act({ a: d.does, side: Number(d.side ?? 0), id: d.id, model: Number(d.model ?? 0), index: Number(d.index ?? -1) }); break;
    }
  }

  private async rollMap(): Promise<void> {
    if (this.generating || !this.view?.next) return;
    this.generating = true;
    this.draw();
    await new Promise((resolve) => setTimeout(resolve, 0));
    this.generating = false;
    this.act({ a: 'map', id: this.host.RandomMap(this.view.next.create) });
  }
}
