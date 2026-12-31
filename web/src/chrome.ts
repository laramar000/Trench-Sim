import type { Board } from './board';
import type { Host } from './host';
import { clean } from './ui';
import type { KeySheetData, PlayView, RulesGapsData, ScenarioCardData } from './types';
import { watchTips } from './roster';
import { fillPosters, nicheSvg } from './skin/halftone';
import { highContrast, interfaceScale, setHighContrast, setHighGraphics, setInterfaceScale, setSoundOn, setTextScale, setWeatherOn, soundOn, textScale, weatherOn } from './store';
import type { Sounds } from './sound';

// The match screen's furniture: the three corner icons (scenario, log, menu), the connection icon and its card, the unit card,
// the Menu drawer, the key sheet and the scenario card.
// Only one of the Menu, the log, the key sheet and the scenario card is open at a time. What they say comes from Client.Core.
type Open = 'menu' | 'log' | 'keys' | 'scenario' | 'rules' | null;

const esc = (s: string) => s.replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]!);
const el = (id: string) => document.getElementById(id)!;

// The scenario card without our working notes: no "provisional readings", page numbers, names of map pieces, or what is not
// built yet; the deeds are listed once, with whether they are done.
const card = (lines: string[]): string => {
  let skip = false;
  const deeds = lines.some((l) => l.startsWith('GLORIOUS DEEDS'));
  return lines.filter((l) => { if (!l.startsWith('  ')) skip = l === 'PROVISIONAL READINGS'; return !skip && !/^ *(Not built|The table[ ,])/.test(l); })
    .map((l) => clean(l.replace(/ · [\d.]+ pp?\. [\d-]+$/, '').replace(/ \(rules 1\.1\)/, '').replace(/ not yet completed$/, '').replace(/ \((?:[a-z]+-[\w-]+(?:, )?)+\)/g, ''))
      .replace(/; click one to centre on it/, '').replace(deeds ? /(Glorious Deeds: .*once per game): .*$/ : /$^/, '$1.')).join('\n');
};
// A row of the card names its piece as the table does (◆2) or by its place in the list.
const row = (text: string, index: number): string => text.replace(/ obj-[\w-]+:/, ':').replace(/^trench-[\w-]+:/, `Trench ${index + 1}:`);
const dev = (): boolean => document.body.classList.contains('dev');

export interface ChromeDeps {
  host: Host;
  board: Board;
  act: (a: Record<string, unknown>) => void;
  view: () => PlayView | undefined;
  online: () => boolean;
  versus: () => boolean;
  leave: () => void;
  sounds: Sounds;
}

export class Chrome {
  private open: Open = null;
  private unitOpen = false;
  private signalOpen = false;
  private keysBuilt = false;
  private readonly shown = new Map<string, string>();
  private scenarioText = '';

  constructor(private readonly d: ChromeDeps) {
    const toggle = (what: Exclude<Open, null>) => () => this.setOpen(this.open === what ? null : what);
    el('logbtn').addEventListener('click', toggle('log'));
    el('menubtn').addEventListener('click', toggle('menu'));
    // Settings (Menu): text size and high contrast, kept between visits.
    const size = el('textsize') as HTMLSelectElement, contrast = el('contrastbox') as HTMLInputElement;
    const scale = el('uiscale') as HTMLSelectElement, sound = el('soundbox') as HTMLInputElement;
    const applyLook = (): void => { document.documentElement.style.setProperty('--us', String(scale.value)); this.d.sounds.enabled = sound.checked; document.documentElement.style.setProperty('--ts', String(size.value)); document.body.classList.toggle('contrast', contrast.checked); this.d.board.setHighContrast(contrast.checked); };
    const graphics = el('graphics') as HTMLSelectElement;
    graphics.value = this.d.board.high ? 'high' : 'classic';
    const weather = el('weatherbox') as HTMLInputElement;
    weather.checked = weatherOn();
    weather.addEventListener('change', () => { setWeatherOn(weather.checked); void this.d.board.setWeather(weather.checked); });
    graphics.addEventListener('change', () => { setHighGraphics(graphics.value === 'high'); void this.d.board.setGraphics(graphics.value === 'high'); });
    el('measure').addEventListener('click', () => {
      const out = el('measured');
      if (!this.d.board.stats.terrain) { out.textContent = 'Start a match first.'; return; }
      out.textContent = 'Measuring…';
      setTimeout(() => void this.d.board.measure().then((rows) => {
        out.textContent = rows.map((m) => `${m.high ? 'High' : 'Classic'}: ${m.ms.toFixed(1)} ms a frame (${Math.round(1000 / m.ms)} fps at most)`).join(' · ');
      }), 50);
    });
    size.value = String(textScale()); scale.value = String(interfaceScale()); contrast.checked = highContrast(); sound.checked = soundOn(); applyLook();
    scale.addEventListener('change', () => { setInterfaceScale(Number(scale.value)); applyLook(); });
    sound.addEventListener('change', () => { if (sound.checked) this.d.sounds.unlock(); setSoundOn(sound.checked); applyLook(); if (sound.checked) this.d.sounds.play('Pass'); });
    // Browsers start sound only after a click or key; the first one unlocks it when sound is on.
    document.addEventListener('pointerdown', () => { if (sound.checked) this.d.sounds.unlock(); }, { once: false });
    size.addEventListener('change', () => { setTextScale(Number(size.value)); applyLook(); });
    contrast.addEventListener('change', () => { setHighContrast(contrast.checked); applyLook(); });
    el('ic-scenario').addEventListener('click', toggle('scenario'));
    watchTips(el('unitable'));
    for (const id of ['unittab', 'unitface']) el(id).addEventListener('click', () => this.setUnit(!this.unitOpen));
    el('signal').addEventListener('click', () => this.setSignal(!this.signalOpen));
    document.addEventListener('click', (e) => {
      const t = e.target as HTMLElement;
      const close = t.closest('[data-close]') as HTMLElement | null;
      if (close) { this.setOpen(null); return; }
      if (t.closest('.dialog') && !t.closest('.sheet')) { this.setOpen(null); return; } // a click on the dark outside closes it
      const go = (t.closest('[data-go]') as HTMLElement | null)?.dataset.go;
      if (go === 'keys' || go === 'rules') this.setOpen(go);
      else if (go === 'fit') { this.setOpen(null); this.fit(); }
      else if (go === 'leave') {
        // Twice while the match is on: the first press turns the button into the question.
        if (!this.leaving && !this.d.view()?.ended) this.askLeave(true);
        else if (e.detail < 2) { this.setOpen(null); this.d.leave(); } // (not the second half of a double-click)
      }
      else if (go === 'switch') this.d.act({ a: 'switch' });
      else if (go === 'copy') void this.copyCode();
      const row = (t.closest('[data-row]') as HTMLElement | null)?.dataset.row;
      if (row) this.centreOnTerrain(row);
    });
  }

  get current(): Open { return this.open; }

  private leaving = false;
  private askLeave(on: boolean): void {
    if (this.leaving === on) return;
    this.leaving = on;
    const v = this.d.view();
    if (v) this.menu(v);
  }

  setOpen(what: Open): void {
    this.open = what;
    this.askLeave(false);
    const b = document.body.classList;
    b.toggle('logopen', what === 'log');
    b.toggle('menuopen', what === 'menu');
    b.toggle('keysopen', what === 'keys');
    b.toggle('scenarioopen', what === 'scenario');
    b.toggle('rulesopen', what === 'rules');
    el('logbtn').classList.toggle('on', what === 'log');
    el('menubtn').classList.toggle('on', what === 'menu');
    el('ic-scenario').classList.toggle('on', what === 'scenario');
    if (what === 'keys') this.buildKeys();
    if (what === 'rules') this.buildRules();
    if (what === 'scenario') this.refreshScenario();
  }

  /** Esc with nothing being chosen: the key sheet or the scenario card, then the log drawer or the Menu. Returns whether it was used. */
  escape(idle: boolean): boolean {
    if (this.open === 'keys' || this.open === 'scenario' || this.open === 'rules') { this.setOpen(null); return true; }
    if (!idle) return false;
    if (this.open) { this.setOpen(null); return true; }
    if (this.signalOpen) { this.setSignal(false); return true; }
    return false;
  }

  /** Keys that belong to the page, not the game. Returns whether the key was taken. */
  key(e: KeyboardEvent): boolean {
    const v = this.d.view();
    if (e.key === 'F2') { this.d.act({ a: 'switch' }); return true; }
    if (e.key === 'F1' && dev()) { this.setOpen(this.open === 'rules' ? null : 'rules'); return true; }
    if (e.key === '?') { this.setOpen(this.open === 'keys' ? null : 'keys'); return true; }
    if (e.key === 'g' || e.key === 'G') { this.setOpen(this.open === 'scenario' ? null : 'scenario'); return true; }
    if (this.open === 'keys' || this.open === 'scenario' || this.open === 'rules') return true; // a dialog is open: nothing reaches the game
    if (e.key === 'u' || e.key === 'U') { this.setUnit(!this.unitOpen); return true; }
    if (!v?.scene) return false;
    // Arrows pan the view, unless a Move, Dash or Retreat uses them to move its cursor.
    if (e.key.startsWith('Arrow') && !v.usesCursor) {
      const step = e.shiftKey ? 6 : 2;
      this.d.board.pan(e.key === 'ArrowRight' ? step : e.key === 'ArrowLeft' ? -step : 0, e.key === 'ArrowUp' ? step : e.key === 'ArrowDown' ? -step : 0);
      return true;
    }
    switch (e.key) {
      case 'f': this.d.board.fit(v.scene); return true;
      case 'F': this.d.board.resetView(v.scene); return true;
      case 'Home': this.centreOnSelected(); return true;
      case 'q': case 'Q': this.d.board.turn(-1); return true;
      case 'e': case 'E': this.d.board.turn(1); return true;
      case 't': case 'T': this.d.board.toggleTop(); return true;
      case '+': case '=': this.d.board.zoom(0.85); return true;
      case '-': case '_': this.d.board.zoom(1 / 0.85); return true;
    }
    return false;
  }

  /** A double-click with nothing being chosen: on a model or an objective, centre on it keeping the zoom, and again to zoom in;
   * anywhere else, the whole table. */
  doubleClick(at: { x: number; y: number; model: string | null }): void {
    const v = this.d.view();
    if (!v?.scene || v.mode !== 'None') return;
    const m = at.model ? v.scene.models.find((x) => x.id === at.model) : undefined;
    if (m) { this.d.board.focus(`model:${m.id}`, m.x, m.y); return; }
    const o = v.scene.terrain.find((t) => t.objective && at.x >= t.area.x0 && at.x <= t.area.x1 && at.y >= t.area.y0 && at.y <= t.area.y1);
    if (o) this.d.board.focus(`objective:${o.id}`, o.area.centreX, o.area.centreY); else this.fit();
  }

  private fit(): void { const s = this.d.view()?.scene; if (s) this.d.board.resetView(s); }

  private centreOnSelected(): void {
    const v = this.d.view();
    if (!v?.scene) return;
    const m = v.selected ? v.scene.models.find((x) => x.id === v.selected) : undefined;
    if (m) this.d.board.centreAt(m.x, m.y); else this.d.board.centre(v.scene);
  }

  private centreOnTerrain(id: string): void {
    const t = this.d.view()?.scene?.terrain.find((x) => x.id === id);
    if (!t) return;
    this.setOpen(null);
    this.d.board.centreAt(t.area.centreX, t.area.centreY);
  }

  private setUnit(open: boolean): void {
    this.unitOpen = open;
    const v = this.d.view();
    if (v) this.update(v);
  }

  private setSignal(open: boolean): void {
    this.signalOpen = open;
    el('signalcard').style.display = open ? 'block' : 'none';
  }

  private put(id: string, html: string): void {
    if (this.shown.get(id) === html) return;
    this.shown.set(id, html);
    el(id).innerHTML = html;
  }

  private async copyCode(): Promise<void> {
    try {
      const code = (JSON.parse(this.d.host.OnlineStatus() || '{}') as { code?: string }).code;
      if (code) await navigator.clipboard.writeText(code);
    } catch { /* the browser refused: the code is on the waiting screen too */ }
  }

  update(v: PlayView): void {
    // The connection icon: three bars, fewer when slow, a cross when the match has no connection.
    const bars = v.link.bars;
    const svg = bars < 0
      ? '<svg viewBox="0 0 24 24"><path class="cross" d="M5 5L19 19M19 5L5 19"/></svg>'
      : `<svg viewBox="0 0 24 24">${[[3, 15, 6], [10, 10, 11], [17, 4, 17]].map(([x, y, h], i) => `<rect class="bar${i < bars ? '' : ' off'}" x="${x}" y="${y}" width="4" height="${h}" rx="1"/>`).join('')}</svg>`;
    this.put('signal', svg);
    el('signal').classList.toggle('warn', bars >= 0 && bars < 3);
    const details = v.link.details.join('\n');
    el('signal').title = `${details}\nClick for these details on a card.`;
    this.put('signalcard', v.link.details.map((l, i) => `<div${i === 0 ? ' class="word"' : ''}>${esc(l)}</div>`).join(''));

    // The unit card: who it is, its three numbers and its abilities; a click or U opens the rest under them.
    this.unit(v);

    this.menu(v);
    if (this.open === 'scenario') this.refreshScenario();
  }

  private menu(v: PlayView): void {
    // The Menu: the match, and any choice the rules offer now that the table itself does not (none is known; the decisions have
    // their own card in the middle, everything else is on the action bar or a click on a unit).
    const hints = v.hints.filter((h) => !h.onTable).map((h) => `<button data-a='${esc(JSON.stringify({ a: 'hint', i: h.index })).replace(/'/g, '&#39;')}'>${esc(h.label)}</button>`).join('');
    const code = this.d.online() ? '<button data-go="copy">Copy code</button>' : '';
    const seat = !this.d.online() && !this.d.versus() && v.seat ? '<button data-go="switch">Switch seat</button>' : '';
    this.put('menubody', `<h4>Match</h4>${hints}${code}${seat}<button data-go="fit" class="touch">Fit the table</button><button data-go="keys" class="keyed">Keys</button>${dev() ? '<button data-go="rules">Rules in this build</button>' : ''}<button id="tomenu" data-go="leave"${this.leaving ? ' class="confirm">Leave now?' : '>Leave the match'}</button>`);
  }

  private unit(v: PlayView): void {
    const m = v.selected ? v.scene?.models.find((x) => x.id === v.selected) : undefined;
    const [id, name, ...state] = v.panel.tab.split(' · ');
    const profile = v.panel.lines.find((l) => /^Move [\d.]+"/.test(l)) ?? '';
    const facts = profile.split(' · ');
    const inches = (key: string) => { const n = new RegExp(`(?:^| )${key} ([\\d.]+)"`).exec(facts.find((f) => f.startsWith(key)) ?? ''); return n ? `${Number(n[1])}″` : '–'; };
    const armour = /Armour (-?\d+)/.exec(profile)?.[1] ?? '0';
    // What the card's top already says is not said again: the name, the seat (the tag's colour), Standing and the three
    // numbers.
    const rest = v.panel.lines.slice(1).flatMap((l) => {
      if (l === profile) return [facts.filter((f) => !/^(Move [\d.]+"$|Range |No ranged|Armour )/.test(f)).join(' · ')];
      if (/^Seat [AB]( \(yours\))? · /.test(l)) return [l.split(' · ').slice(1).filter((p) => p !== 'Standing').join(' · ')];
      return l === '● Activating now' || l.startsWith('◌ Chosen') || /^(Actions|DONE): /.test(l) ? [] : [l]; // the ring and the action bar say these
    }).filter((l) => l);
    this.put('unitface', m?.type ? nicheSvg(m.type, m.arms ?? []) : '');
    if (m?.type) fillPosters(el('unitface'));
    this.put('unittab', m ? `<span class="name"><i class="ink ${m.seat}">${esc(id)}</i>${esc(name ?? '')}</span>${state[0] && state[0] !== 'Standing' ? `<span class="state">${esc(state[0])}</span>` : ''}
      <span class="stats"><span><b>${inches('Move')}</b>Move</span><span><b>${inches('Range')}</b>Range</span><span><b>${armour}</b>Armour</span></span>` : '');
    this.put('unitable', v.panel.abilities.length ? `<div class="abilities">${v.panel.abilities.map((a) => `<span tabindex="0" data-tip="${esc(a.summary)}">${esc(a.name)}</span>`).join('')}</div>` : '');
    this.put('card', rest.map((l) => `<div>${esc(clean(l))}</div>`).join(''));
    el('unittab').setAttribute('aria-expanded', String(this.unitOpen));
    el('unitcard').classList.toggle('open', this.unitOpen);
    el('unitcard').classList.toggle('plain', !m?.type);
    el('unitcard').style.display = m ? '' : 'none';
    el('card').style.display = this.unitOpen && rest.length ? 'block' : 'none';
  }

  private rulesBuilt = false;
  private buildRules(): void {
    if (this.rulesBuilt) return;
    const data = JSON.parse(this.d.host.RulesGaps()) as RulesGapsData;
    el('rulesbody').innerHTML = `<h3>${esc(data.title)}</h3>${data.gaps.map((g) => `<div class="gap"><b>${esc(g.gap)}</b> ${esc(g.effect)}</div>`).join('')}`;
    this.rulesBuilt = true;
  }

  private buildKeys(): void {
    if (this.keysBuilt) return;
    const data = JSON.parse(this.d.host.KeySheet()) as KeySheetData;
    el('keysbody').innerHTML = `<h3>${esc(data.title)}</h3><div class="cols">${data.groups.map((g) =>
      `<div class="group"><h4>${esc(g.group)}</h4>${g.entries.filter((e) => dev() || !e.keys.includes('F1')).map((e) => `<div class="entry"><span class="keys">${e.keys.map((k) => `<kbd>${esc(k)}</kbd>`).join('')}</span><span>${esc(e.what)}</span></div>`).join('')}</div>`).join('')}</div>`;
    this.keysBuilt = true;
  }

  private refreshScenario(): void {
    const text = this.d.host.ScenarioCard();
    if (!text || text.startsWith('ERROR') || text === this.scenarioText) return;
    this.scenarioText = text;
    const c = JSON.parse(text) as ScenarioCardData;
    const [name, ...lines] = card(c.lines).split('\n').filter((l) => l.trim());
    el('scenariobody').innerHTML = `<h3>${esc(name ?? c.title)}</h3><div class="lines">${lines.map((l) => (l.startsWith(' ') ? `<p>${esc(l.trim())}</p>` : `<h4>${esc(l)}</h4>`)).join('')}</div>` +
      `<div class="rows">${c.rows.map((r, i) => `<button data-row="${esc(r.id)}">${esc(row(r.text, i))}</button>`).join('')}</div>` +
      (c.projection ? `<div class="preview">${esc(c.projection.replace(/^PREVIEW: i/, 'I'))}</div>` : '');
  }
}
