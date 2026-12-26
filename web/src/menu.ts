import { openGuide } from './guide';
import { CampaignScreen } from './campaign';
import { mapSvg } from './mapview';
import { fillPortraits, rosterHtml, watchTips } from './roster';
import { mapPreview, menuInfo, parseRoster, type Host } from './host';
import { compactRoster, deleteRoster, forgetSeat, onlineChoices, savedSeat, playChoices, saveOnlineChoices, savePlayChoices, savedRosters, saveRoster, setCompactRoster } from './store';
import type { MapPreview, MenuInfo, RosterView } from './types';

// The engine's scenario names are built for test lists ("melee with towers (shooting and close combat)"); say what a player picks.
const named = (label: string): string => {
  const m = /^(ranged|melee)(?:, ([^(]+?))?( with towers)? \((?:normal roster|shooting and close combat)\)$/.exec(label);
  return m ? `${m[2] ?? "Claim No Man's Land"}${m[3] ? ', towers' : ''} · ${m[1] === 'melee' ? 'guns and blades' : 'guns only'}` : label;
};
// The picker offers the guns-and-blades setups only ("melee", "melee-2v2-towers"; guns only stays for old links and
// records): a size ('' is the whole practice warband) and a game make the scenario id.
const SIZED = /^melee(?:-(\d)v\1)?(?=-|$)/;
const sizeOf = (id: string): string => SIZED.exec(id)?.[1] ?? '';
const gameOf = (id: string): string => id.replace(SIZED, 'melee');
const sizedId = (game: string, size: string): string => (size ? game.replace(/^melee/, `melee-${size}v${size}`) : game);
const gameName = (label: string): string => named(label).replace(/ · guns and blades$/, '');
// The published page cannot reach a server on the player's own computer: offer the hosted one instead.
const HOSTED = 'wss://trenches-match.fly.dev/match';
const reachable = (url: string): string => (!url || /\/\/(localhost|127\.)/.test(url)) && !/^(localhost|127\.)/.test(location.hostname) ? HOSTED : url;

// The screens before a match (P4): main menu, Play (scenario, map, a roster or the practice warband for each seat),
// Build Your Own Roster and Credits. Plain DOM. The rules about lists, kit and prices stay in the engine (RosterPage).
export interface StartRequest {
  scenario: string; map: string; rosterOne: string; rosterTwo: string;
  computer?: boolean; // the computer plays Seat Two
  // Online (P8): one seat on a hosted server. An empty code hosts a match; a code joins it.
  // The open campaign's next match: the engine knows its scenario, map and forces.
  campaign?: boolean;
  online?: { url: string; roster: string; code: string; rejoin?: boolean };
}

const esc = (t: unknown): string => String(t ?? '').replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c] as string));

type Screen = 'home' | 'play' | 'online' | 'connect' | 'roster' | 'credits' | 'settings' | 'developer' | 'campaign';

export class Menu {
  private readonly root = document.getElementById('menu') as HTMLElement;
  private info: MenuInfo;
  private screen: Screen = 'home';
  private onlineNote = '';
  private waiting: string | null = null;
  private copyNote = '';
  private roster: RosterView | null = null;
  private playNote = '';
  private rosterNote = '';
  private readonly openKit = new Set<string>(); // kit sections left open
  private hiring = false; // the compact builder's recruit list is open
  // What each saved roster said when the Play page checked it: "" playable, or why not.
  private readonly verdicts = new Map<string, string>();

  // The last map drawn from above, so a redraw does not ask for it again.
  private seen: { scenario: string; map: string; view: MapPreview | null } | null = null;

  // Set by the page: leaves the online match being waited for.
  cancelOnline: (() => void) | null = null;

  private readonly campaign: CampaignScreen;

  constructor(private readonly host: Host, private readonly start: (request: StartRequest) => Promise<string | null>) {
    this.info = menuInfo(host);
    this.campaign = new CampaignScreen(host, this.root, () => this.draw(), () => start({ scenario: '', map: '', rosterOne: '', rosterTwo: '', campaign: true }));
    watchTips(this.root);
    this.root.addEventListener('toggle', (e) => {
      const d = e.target as HTMLDetailsElement;
      if (d.dataset.cat) { if (d.open) this.openKit.add(d.dataset.cat); else this.openKit.delete(d.dataset.cat); }
    }, true);
    this.root.addEventListener('click', (e) => this.click(e));
    this.root.addEventListener('change', (e) => this.change(e));
    this.root.addEventListener('input', (e) => this.input(e));
  }

  show(screen: Screen = 'home'): void {
    document.body.classList.add('menu');
    this.root.style.display = 'block';
    this.go(screen);
  }

  // The campaign's match has ended: count it and keep it, whatever the player does next.
  campaignEnded(): void { this.campaign.finish(); }

  hide(): void {
    document.body.classList.remove('menu');
    this.root.style.display = 'none';
  }

  private go(screen: Screen): void {
    this.screen = screen;
    this.playNote = '';
    this.onlineNote = '';
    this.waiting = null;
    if (screen === 'online' || screen === 'connect') { const c = onlineChoices(); if (c.roster) this.checkRoster(c.roster); }
    if (screen === 'roster') this.roster = parseRoster(this.host.RosterView());
    if (screen === 'play') { const c = playChoices(); for (const n of [c.one, c.two]) if (n) this.checkRoster(n); }
    this.draw();
    this.root.scrollTop = 0;
  }

  private draw(): void {
    const body = { home: () => this.home(), play: () => this.play(), online: () => this.online(), connect: () => this.connect(), roster: () => this.rosterScreen(), credits: () => this.credits(), settings: () => this.settings(), developer: () => this.developer(), campaign: () => this.campaign.html() }[this.screen]();
    // The Settings controls live in the match Menu; the main menu's Settings page borrows them (and gives them back before it redraws).
    const sets = document.getElementById('menusettings');
    if (sets) document.getElementById('menupanel')!.appendChild(sets);
    document.getElementById('rtip')!.hidden = true;
    this.root.innerHTML = `<div class="page ${(this.screen === 'roster' && !compactRoster()) || (this.screen === 'campaign' && this.campaign.wide) ? 'wide' : ''}" data-screen="${this.screen}">${body}</div>`;
    const slot = document.getElementById('homesettings');
    if (slot && sets) slot.appendChild(sets);
    if (this.screen === 'roster' || this.screen === 'campaign') fillPortraits(this.root);
  }

  private static b(label: string, id: string, extra = '', cls = '', enabled = true): string {
    return `<button data-do="${esc(id)}" ${extra} class="${cls}" ${enabled ? '' : 'disabled'}>${esc(label)}</button>`;
  }

  // ---- home and credits ----

  private home(): string {
    return `<h1>Trenches</h1><div class="menuitems">${Menu.b('Play', 'go-play', '', 'big')}${Menu.b('Campaign', 'go-campaign', '', 'big')}${Menu.b('Build Your Own Roster', 'go-roster', '', 'big')}${Menu.b('How to play', 'go-guide', '', 'big')}${Menu.b('Settings', 'go-settings', '', 'big')}${Menu.b('Credits', 'go-credits', '', 'big')}</div>
      <p class="small"><button data-do="go-developer" class="dev" title="Developer screen: every scenario and test roster, server settings and saved seats.">·</button></p>`;
  }

  // The developer screen (the Godot client's "·" button): every scenario with the practice warbands, the server address, the saved seat.
  private developer(): string {
    const mine = onlineChoices();
    const seat = savedSeat();
    return `<div class="top">${Menu.b('Back', 'go-home')}</div><h2>Developer</h2>
      <p class="small">Every scenario, played hot-seat with the practice warbands on its own map.</p>
      <div class="menuitems">${this.info.scenarios.map((sc) => Menu.b(`Start ${named(sc.label)}`, 'dev-start', `data-id="${esc(sc.id)}"`)).join('')}</div>
      <h3>Server</h3><p class="small" data-id="dev-server">${esc(mine.url || 'No server address saved.')}</p>
      <h3>Saved seat</h3><p class="small" data-id="dev-seat">${seat ? `Seat ${esc(seat.seat === 'One' ? 'A' : 'B')} in match ${esc(seat.code)} on ${esc(seat.server)}.` : 'None.'}</p>${seat ? Menu.b('Forget it', 'forget-saved') : ''}
      <p class="small ${this.playNote ? 'bad' : ''}" data-id="dev-note">${esc(this.playNote)}</p>`;
  }

  private settings(): string {
    return `<div class="top">${Menu.b('Back', 'go-home')}</div><h2>Settings</h2><div id="homesettings"></div>
      <label class="check"><input type="checkbox" data-field="compact" ${compactRoster() ? 'checked' : ''}> Compact roster builder</label>`;
  }

  private credits(): string {
    return `<div class="top">${Menu.b('Back', 'go-home')}</div><h2>Credits</h2>` +
      this.info.credits.map((c) => `<p><b>${esc(c.heading)}:</b> ${esc(c.text)}</p>`).join('') + `<p class="small">${esc(this.info.version)}</p>`;
  }

  // ---- play ----

  private scenario(): MenuInfo['scenarios'][number] {
    const { scenario } = playChoices();
    const offered = this.info.scenarios.filter((s) => SIZED.test(s.id));
    return offered.find((s) => s.id === scenario) ?? offered.find((s) => s.id === 'melee') ?? this.info.scenarios[0];
  }

  // The size and the game. A match with saved rosters takes its models from them, so it has no size to pick.
  private scenarioFields(id: string, sized: boolean, waiting: boolean): string {
    const [size, game] = [sizeOf(id), gameOf(id)];
    const games = this.info.scenarios.filter((s) => SIZED.test(s.id) && gameOf(s.id) === s.id);
    const sizes = this.info.scenarios.filter((s) => SIZED.test(s.id) && gameOf(s.id) === game).map((s) => sizeOf(s.id))
      .sort((a, b) => Number(a || this.info.fullSize) - Number(b || this.info.fullSize));
    const field = (label: string, name: string, options: string) =>
      `<div class="field"><label>${label}</label><select data-field="${name}" ${waiting ? 'disabled' : ''}>${options}</select></div>`;
    const option = (value: string, text: string, on: boolean) => `<option value="${esc(value)}" ${on ? 'selected' : ''}>${esc(text)}</option>`;
    return (sized ? field('Size', 'size', sizes.map((n) => option(n, `${n || this.info.fullSize} v ${n || this.info.fullSize}`, n === size)).join('')) : '') +
      field('Game', 'game', games.map((s) => option(s.id, gameName(s.label), s.id === game)).join(''));
  }

  // The map a match would be on: the picker, the random battlefield button and the table from above. A map kept from an
  // earlier visit that is no longer offered gives way to the scenario's own.
  private mapField(scenario: MenuInfo['scenarios'][number], waiting: boolean): string {
    const choices = playChoices();
    const own = scenario.maps.some((m) => m.id === choices.map);
    if (this.seen?.scenario !== scenario.id || this.seen.map !== choices.map) this.seen = { scenario: scenario.id, map: choices.map, view: mapPreview(this.host, scenario.id, choices.map) };
    if (choices.map && !this.seen.view) {
      choices.map = '';
      savePlayChoices(choices);
      this.seen = { scenario: scenario.id, map: '', view: mapPreview(this.host, scenario.id, '') };
    }
    const random = choices.map !== '' && !own;
    const view = this.seen.view;
    const table = view ? mapSvg(view, choices.map) : '';
    return `<div class="field"><label>Map</label><select data-field="map" ${waiting ? 'disabled' : ''}><option value="">${esc(this.info.defaultMap)}</option>` +
      scenario.maps.map((m) => `<option value="${esc(m.id)}" ${choices.map === m.id ? 'selected' : ''}>${esc(m.name)}</option>`).join('') +
      (random ? `<option value="${esc(choices.map)}" selected>${esc(view!.name)}</option>` : '') + `</select></div>
      <div class="field map"><label></label>${table}${Menu.b(random ? 'Roll again' : 'Random battlefield', 'random-map', '', 'big', !waiting)}</div>`;
  }

  private rollMap(): void {
    const choices = playChoices();
    choices.map = this.host.RandomMap(this.scenario().id);
    savePlayChoices(choices);
  }

  private play(): string {
    const choices = playChoices();
    const scenario = this.scenario();
    const saved = Object.keys(savedRosters()).sort((a, b) => a.localeCompare(b));
    const rosterSelect = (seat: 'one' | 'two') => `<select data-field="${seat}"><option value="">Practice warband</option>` +
      saved.map((n) => `<option value="${esc(n)}" ${choices[seat] === n ? 'selected' : ''}>${esc(n)}</option>`).join('') + `</select>`;
    const verdict = (n: string) => (n && this.verdicts.has(n) && this.verdicts.get(n) !== '' ? `<div class="bad small">${esc(this.verdicts.get(n))}</div>` : '');
    const mixed = (choices.one === '') !== (choices.two === '');
    const blocked = mixed || [choices.one, choices.two].some((n) => n && (this.verdicts.get(n) ?? '') !== '');
    const note = mixed ? 'Choose a saved roster for both seats, or the practice warband for both.' : this.playNote;
    return `<div class="top">${Menu.b('Back', 'go-home')}</div><h2>Play</h2>
      ${this.scenarioFields(scenario.id, !(choices.one && choices.two), false)}
      ${this.mapField(scenario, false)}
      <div class="field"><label>Seat One plays</label>${rosterSelect('one')}</div>${verdict(choices.one)}
      <div class="field"><label>Seat Two plays</label>${rosterSelect('two')}</div>${verdict(choices.two)}
      ${Menu.b('Play against the computer', 'start-computer', '', 'big primary', !blocked)}
      ${Menu.b('Start hot-seat', 'start', '', 'big', !blocked)}
      ${Menu.b('Online', 'go-online', '', 'big')}
      <p class="${note ? 'bad' : ''}" data-id="play-note">${esc(note)}</p>`;
  }

  // ---- online (P8) ----

  private online(): string {
    const bits = this.onlineBits();
    const { waiting, mine, scenario, saved, verdict } = bits;
    return `<div class="top">${Menu.b('Back', 'go-play')}</div><h2>Online</h2>
      <div class="field"><label>Server address</label><input data-field="url" value="${esc(reachable(mine.url))}" placeholder="wss://example.org/match" spellcheck="false" ${waiting ? 'disabled' : ''}></div>
      <div class="field"><label>You play</label><select data-field="oroster" ${waiting ? 'disabled' : ''}><option value="">Practice warband</option>${saved.map((n) => `<option value="${esc(n)}" ${mine.roster === n ? 'selected' : ''}>${esc(n)}</option>`).join('')}</select></div>${verdict}
      ${this.scenarioFields(scenario.id, !mine.roster, waiting)}
      ${this.mapField(scenario, waiting)}
      ${Menu.b('Host a match', 'host', '', 'big primary', !waiting)}
      ${waiting ? `<h3 data-id="online-waiting">Your code: ${esc(this.waiting)}</h3><p>Waiting for your opponent.</p>${Menu.b('Copy code', 'copy-code', '', 'primary')} ${Menu.b('Copy invite message', 'copy-invite')} ${Menu.b('Cancel', 'online-cancel')}<p class="small" data-id="copy-note">${esc(this.copyNote)}</p>` : ''}
      ${Menu.b('Connect', 'go-connect', '', 'big', !waiting)}
      <p class="${this.onlineNote ? 'bad' : ''}" data-id="online-note">${esc(this.onlineNote)}</p>`;
  }

  private connect(): string {
    const { waiting, mine, saved, verdict } = this.onlineBits();
    void saved; void verdict;
    return `<div class="top">${Menu.b('Back', 'go-online')}</div><h2>Connect</h2>
      <div class="field"><label>Server address</label><input data-field="url" value="${esc(reachable(mine.url))}" placeholder="wss://example.org/match" spellcheck="false" ${waiting ? 'disabled' : ''}></div>
      <div class="field"><label>You play</label><select data-field="oroster" ${waiting ? 'disabled' : ''}><option value="">Practice warband</option>${saved.map((n) => `<option value="${esc(n)}" ${mine.roster === n ? 'selected' : ''}>${esc(n)}</option>`).join('')}</select></div>${verdict}
      ${(() => { const seat = waiting ? null : savedSeat(); return seat ? `<h3>Your last match</h3><p data-id="online-saved">Seat ${esc(seat.seat === 'One' ? 'A' : 'B')} in match ${esc(seat.code)} on ${esc(seat.server)}.</p>${Menu.b('Rejoin that match', 'rejoin-saved', '', 'big primary')} ${Menu.b('Forget it', 'forget-saved')}` : ''; })()}
      <div class="field"><label>Code</label><input data-field="code" value="${esc(mine.code)}" maxlength="12" autocapitalize="characters" spellcheck="false" ${waiting ? 'disabled' : ''}></div>
      ${Menu.b('Join', 'join', '', 'big primary', !waiting)}
      <p class="${this.onlineNote ? 'bad' : ''}" data-id="online-note">${esc(this.onlineNote)}</p>`;
  }

  private onlineBits() {
    const mine = onlineChoices();
    const scenario = this.scenario();
    const saved = Object.keys(savedRosters()).sort((a, b) => a.localeCompare(b));
    const verdict = mine.roster && this.verdicts.get(mine.roster) ? `<div class="bad small">${esc(this.verdicts.get(mine.roster))}</div>` : '';
    const waiting = this.waiting !== null;
    return { mine, scenario, saved, verdict, waiting };
  }

  private async goOnline(host: boolean): Promise<void> {
    const mine = onlineChoices();
    const choices = playChoices();
    if (mine.roster) { this.checkRoster(mine.roster); if (this.verdicts.get(mine.roster)) { this.draw(); return; } }
    if (!host && !mine.code.trim()) { this.onlineNote = 'Type the match code first.'; this.draw(); return; }
    this.onlineNote = host ? 'Contacting the server…' : 'Joining…';
    this.draw();
    const problem = await this.start({
      scenario: this.scenario().id, map: choices.map, rosterOne: '', rosterTwo: '',
      online: { url: reachable(mine.url.trim()), roster: mine.roster ? savedRosters()[mine.roster] ?? '' : '', code: host ? '' : mine.code.trim() },
    });
    if (problem) { this.onlineNote = problem; this.waiting = null; this.draw(); }
  }

  private async rejoinSaved(): Promise<void> {
    const seat = savedSeat();
    if (!seat) { this.onlineNote = 'There is no saved match.'; this.draw(); return; }
    this.onlineNote = 'Rejoining…';
    this.draw();
    const choices = playChoices();
    const problem = await this.start({
      scenario: choices.scenario, map: '', rosterOne: '', rosterTwo: '',
      online: { url: seat.server, roster: '', code: seat.code, rejoin: true },
    });
    if (problem) {
      this.onlineNote = problem;
      this.waiting = null;
      // A match the server no longer has cannot be rejoined: drop the saved seat so the choice goes away.
      if (/no longer on the server/.test(problem)) forgetSeat(seat.matchId, seat.seat);
      this.draw();
    }
  }

  // Hosting: the code to give out while the opponent has not come yet.
  // Puts the code (or a whole invite message) on the clipboard, and says so on the page.
  private async copy(codeOnly: boolean, url: string): Promise<void> {
    const code = this.waiting ?? '';
    const page = new URL('.', document.baseURI).href;
    const text = codeOnly ? code : `Join my Trenches match: open ${page}, choose Play, then Online, enter the server address ${url} and the code ${code}, and press Join.`;
    let ok = false;
    try { await navigator.clipboard.writeText(text); ok = true; } catch {
      const box = document.createElement('textarea');
      box.value = text; box.style.position = 'fixed'; box.style.opacity = '0'; document.body.appendChild(box); box.select();
      try { ok = document.execCommand('copy'); } catch { ok = false; }
      box.remove();
    }
    this.copyNote = ok ? (codeOnly ? `Copied the code ${code}.` : 'Copied the invite message.') : `Could not copy; the code is ${code}.`;
    this.draw();
  }

  showWaiting(code: string): void {
    this.waiting = code;
    this.copyNote = '';
    this.onlineNote = '';
    this.draw();
  }

  private checkRoster(name: string): void {
    const text = savedRosters()[name];
    if (text === undefined) { this.verdicts.set(name, 'This roster is no longer saved.'); return; }
    const [kind, detail] = this.host.RosterCheck(text, name).split('\t');
    this.verdicts.set(name, kind === 'ok' ? '' : detail);
  }

  // ---- roster builder ----

  private act(action: Record<string, unknown>): void {
    this.roster = parseRoster(this.host.RosterAct(JSON.stringify(action)));
    this.draw();
  }

  private rosterScreen(): string {
    const saved = Object.keys(savedRosters()).sort((a, b) => a.localeCompare(b));
    return rosterHtml({ view: this.roster!, saved, note: this.rosterNote, compact: compactRoster(), hiring: this.hiring, open: this.openKit });
  }

  // ---- events ----

  private click(e: Event): void {
    const el = (e.target as HTMLElement).closest('[data-do]') as HTMLElement | null;
    if (!el || (el as HTMLButtonElement).disabled) return;
    const what = el.dataset.do!;
    const id = el.dataset.id ?? '';
    const index = Number(el.dataset.index ?? -1);
    if (el instanceof HTMLInputElement) return; // checkboxes act on change
    switch (what) {
      case 'go-home': this.go('home'); break;
      case 'go-play': this.go('play'); break;
      case 'go-online': this.go('online'); break;
      case 'go-connect': this.go('connect'); break;
      case 'host': void this.goOnline(true); break;
      case 'join': void this.goOnline(false); break;
      case 'rejoin-saved': void this.rejoinSaved(); break;
      case 'forget-saved': forgetSeat(); this.draw(); break;
      case 'copy-code': case 'copy-invite': void this.copy(what === 'copy-code', reachable(onlineChoices().url)); break;
      case 'online-cancel': this.cancelOnline?.(); this.waiting = null; this.onlineNote = ''; this.draw(); break;
      case 'go-roster': this.rosterNote = ''; this.go('roster'); break;
      case 'go-campaign': this.go('campaign'); break;
      case 'go-credits': this.go('credits'); break;
      case 'go-guide': openGuide(); break;
      case 'go-settings': this.go('settings'); break;
      case 'go-developer': this.go('developer'); break;
      case 'dev-start': void this.startScenario(id); break;
      case 'random-map': this.rollMap(); this.draw(); break;
      case 'start': case 'start-computer': void this.begin(what === 'start-computer'); break;
      case 'hire': this.hiring = !this.hiring; this.draw(); break;
      case 'add': case 'kit': this.rosterNote = ''; this.act({ a: what, id }); break;
      case 'select': case 'remove': case 'unkit': case 'ammo': this.rosterNote = ''; this.act({ a: what, index }); break;
      case 'save': {
        const r = this.roster!;
        const name = r.name.trim();
        if (!name) { this.rosterNote = 'Give the warband a name first.'; this.draw(); break; }
        saveRoster(name, this.host.RosterText());
        this.verdicts.delete(name);
        this.rosterNote = `Saved as ${name}.`;
        this.draw();
        break;
      }
      case 'load': {
        const name = el.dataset.name!;
        const text = savedRosters()[name];
        this.roster = parseRoster(this.host.RosterAct(JSON.stringify({ a: 'load', text })));
        this.rosterNote = this.roster.message ?? '';
        this.draw();
        break;
      }
      case 'delete': deleteRoster(el.dataset.name!); this.verdicts.delete(el.dataset.name!); this.rosterNote = `Deleted ${el.dataset.name}.`; this.draw(); break;
    }
  }

  private change(e: Event): void {
    const el = e.target as HTMLInputElement | HTMLSelectElement;
    if (el instanceof HTMLInputElement && el.dataset.do === 'upgrade') { this.rosterNote = ''; this.act({ a: 'upgrade', id: el.dataset.id }); return; }
    const field = el.dataset.field;
    if (!field) return;
    if (field === 'compact') { setCompactRoster((el as HTMLInputElement).checked); return; }
    if (this.screen === 'roster') {
      if (field === 'faction' || field === 'variant') { this.rosterNote = ''; this.act({ a: field, id: el.value }); }
      return;
    }
    if (field === 'url' || field === 'oroster' || field === 'code') {
      const mine = onlineChoices();
      if (field === 'url') mine.url = el.value; else if (field === 'code') mine.code = el.value.toUpperCase(); else { mine.roster = el.value; if (el.value) this.checkRoster(el.value); }
      saveOnlineChoices(mine);
      if (field === 'oroster') this.draw();
      return;
    }
    const choices = playChoices();
    // Another scenario needs another map: a new random one when a random one was chosen.
    if (field === 'size' || field === 'game') {
      const was = this.scenario();
      const random = choices.map !== '' && !was.maps.some((m) => m.id === choices.map);
      const wanted = field === 'size' ? sizedId(gameOf(was.id), el.value) : sizedId(el.value, sizeOf(was.id));
      choices.scenario = this.info.scenarios.some((s) => s.id === wanted) ? wanted : el.value;
      // A new size is the same table; another game needs another map.
      if (field === 'game') choices.map = random ? this.host.RandomMap(choices.scenario) : '';
    }
    else if (field === 'map') choices.map = el.value;
    else if (field === 'one' || field === 'two') { choices[field] = el.value; if (el.value) this.checkRoster(el.value); }
    savePlayChoices(choices);
    this.draw();
  }

  // Typing a name is sent to the engine without drawing the page again, so the cursor stays where it is.
  private input(e: Event): void {
    const el = e.target as HTMLInputElement;
    if ((this.screen === 'online' || this.screen === 'connect') && (el.dataset.field === 'url' || el.dataset.field === 'code')) {
      const mine = onlineChoices();
      if (el.dataset.field === 'url') mine.url = el.value; else mine.code = el.value.toUpperCase();
      saveOnlineChoices(mine);
      return;
    }
    if (this.screen === 'roster' && el.dataset.field === 'name') {
      this.roster = parseRoster(this.host.RosterAct(JSON.stringify({ a: 'name', text: el.value })));
    }
  }

  private async startScenario(scenario: string): Promise<void> {
    this.playNote = 'Starting the match…';
    this.draw();
    const problem = await this.start({ scenario, map: '', rosterOne: '', rosterTwo: '' });
    if (problem) { this.playNote = problem; this.draw(); }
  }

  private async begin(computer: boolean): Promise<void> {
    const choices = playChoices();
    const text = (name: string) => (name ? savedRosters()[name] ?? '' : '');
    for (const name of [choices.one, choices.two]) {
      if (name) { this.checkRoster(name); if (this.verdicts.get(name)) { this.draw(); return; } }
    }
    this.playNote = 'Starting the match…';
    this.draw();
    const problem = await this.start({ scenario: this.scenario().id, map: choices.map, rosterOne: text(choices.one), rosterTwo: text(choices.two), computer });
    if (problem) { this.playNote = problem; this.draw(); }
  }
}
