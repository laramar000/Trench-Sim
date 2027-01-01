import { CampaignScreen } from './campaign';
import { mapSvg } from './mapview';
import { rosterHtml, watchTips } from './roster';
import { fillPosters } from './skin/halftone';
import hero from './skin/img/hero.webp';
import heroPhone from './skin/img/hero-phone.webp';
import titleLong from './skin/img/title-long.webp';
import titleLongPhone from './skin/img/title-long-phone.webp';
import titleWide from './skin/img/title-wide.webp';
import titleWidePhone from './skin/img/title-wide-phone.webp';
import { mapPreview, menuInfo, parseRoster, type Host } from './host';
import { clearRosterDraft, deleteRoster, forgetSeat, onlineChoices, rosterDraft, savedSeat, playChoices, saveOnlineChoices, savePlayChoices, saveRosterDraft, savedRosters, saveRoster, type Against } from './store';
import { peerPaste, peerRole, takeReply } from './peer/session';
import { forgetPeer } from './peer/store';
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
// The host's copy-and-paste text is far longer than any match code, spaces and dashes and all.
const pastedText = (value: string): boolean => value.replace(/[\s-]/g, '').length > 32;
const reachable = (url: string): string => (!url || /\/\/(localhost|127\.)/.test(url)) && !/^(localhost|127\.)/.test(location.hostname) ? HOSTED : url;
// ?dev with a server address plays on that server; everyone else's matches are hosted by a player's page.
const hostedServer = (): boolean => dev() && /^wss?:\/\//.test(onlineChoices().url.trim());

// The screens before a match (P4): main menu, Play (against whom, scenario, map, a roster or the practice warband for each
// seat; online, hosting and joining too), Campaign, Rosters and Settings. Plain DOM. The rules about lists, kit and prices stay in the engine (RosterPage).
export interface StartRequest {
  scenario: string; map: string; rosterOne: string; rosterTwo: string;
  computer?: boolean; // the computer plays Seat Two
  limitDucats?: number; limitGlory?: number;
  // Online: one seat of a match with another page. An empty code hosts a match; a code joins it.
  // The open campaign's next match: the engine knows its scenario, map and forces.
  campaign?: boolean;
  online?: { url: string; roster: string; code: string; rejoin?: boolean; hosted?: boolean; paste?: string; limitDucats?: number; limitGlory?: number }; // paste: "" hosts by copy and paste, the host's text joins
}

const SIZES = [700, 800, 900, 1000];
const gloryFor = (ducats: number, on: boolean): number => !on ? 0 : ducats <= 800 ? 6 : ducats === 900 ? 8 : 10;
const limitWords = (ducats: number, glory: boolean): string => glory ? `${ducats} ducats and ${gloryFor(ducats, true)} Glory` : `${ducats} ducats, no Glory`;
const sizePick = (field: string, ducats: number, glory: boolean): string =>
  `<div class="field"><label>Point limit</label><select data-field="${field}">${SIZES.map((n) => `<option value="${n}" ${n === ducats ? 'selected' : ''}>${n} ducats</option>`).join('')}</select></div>` +
  `<label class="glory"><input type="checkbox" data-field="${field === 'ducats' ? 'glory' : 'oglory'}" ${glory ? 'checked' : ''}> Glory (${gloryFor(ducats, true)})</label>`;

// Developer's tools show only with ?dev or ?auto=1 (main.ts marks the page).
const dev = (): boolean => document.body.classList.contains('dev');
const esc = (t: unknown): string => String(t ?? '').replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c] as string));

type Screen = 'home' | 'play' | 'roster' | 'settings' | 'developer' | 'campaign';

export class Menu {
  private readonly root = document.getElementById('menu') as HTMLElement;
  private info: MenuInfo;
  private screen: Screen = 'home';
  private onlineNote = '';
  private waiting: string | null = null;
  private copyNote = '';
  private pasteMode = false;
  private pasteDraft = '';
  private shownBlob = '';
  private roster: RosterView | null = null;
  private playNote = '';
  private rosterNote = '';
  private readonly openKit = new Set<string>(); // kit sections left open
  // What each saved roster said when the Play page checked it: "" playable, or why not.
  private readonly verdicts = new Map<string, string>();

  // The last map drawn from above, so a redraw does not ask for it again.
  private seen: { scenario: string; map: string; view: MapPreview | null } | null = null;
  private generating = false;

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
    const draft = rosterDraft();
    if (draft) this.host.RosterAct(JSON.stringify({ a: 'load', text: draft }));
    window.addEventListener('beforeunload', (e) => {
      if (!this.rosterUnsaved()) return;
      e.preventDefault();
      e.returnValue = 'Your roster will be deleted.';
    });
  }

  private keepDraft(): void { saveRosterDraft(this.host.RosterText()); }

  // A roster with models, or a name other than the builder's first name, that is not the saved copy of that name.
  private rosterUnsaved(): boolean {
    const view = parseRoster(this.host.RosterView());
    const name = view.name.trim();
    if (view.models.length === 0 && (name === '' || name === 'New warband')) return false;
    return !name || savedRosters()[name] !== this.host.RosterText();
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
    this.wipe = null;
    this.playNote = '';
    this.onlineNote = '';
    this.waiting = null;
    this.pasteMode = false;
    this.shownBlob = '';
    if (screen === 'roster') this.roster = parseRoster(this.host.RosterView());
    if (screen === 'play') { const c = playChoices(); for (const n of [c.one, c.two, onlineChoices().roster]) if (n) this.checkRoster(n); }
    this.draw();
    this.root.scrollTop = 0;
  }

  private draw(): void {
    const body = { home: () => this.home(), play: () => this.play(), roster: () => this.rosterScreen(), settings: () => this.settings(), developer: () => this.developer(), campaign: () => this.campaign.html() }[this.screen]();
    // The Settings controls live in the match Menu; the main menu's Settings page borrows them (and gives them back before it redraws).
    const sets = document.getElementById('menusettings');
    if (sets) document.getElementById('menupanel')!.appendChild(sets);
    document.getElementById('rtip')!.hidden = true;
    this.root.innerHTML = `<div class="page ${this.screen === 'roster' || (this.screen === 'campaign' && this.campaign.wide) ? 'wide' : ''}" data-screen="${this.screen}">${body}</div>`;
    const slot = document.getElementById('homesettings');
    if (slot && sets) slot.appendChild(sets);
    if (this.screen === 'roster' || this.screen === 'campaign') fillPosters(this.root);
  }

  private static b(label: string, id: string, extra = '', cls = '', enabled = true): string {
    return `<button data-do="${esc(id)}" ${extra} class="${cls}" ${enabled ? '' : 'disabled'}>${esc(label)}</button>`;
  }

  // ---- home ----

  // A screen's own top line: back, and its name.
  static top(title: string, back = '<button data-do="go-home" class="back">Back</button>'): string { return `<div class="top">${back}<h2>${esc(title)}</h2></div>`; }

  private home(): string {
    const small = '(max-height: 500px), (max-width: 700px)';
    return `<picture><source media="${small}" srcset="${heroPhone}"><img class="hero" src="${hero}" alt=""></picture>
      <h1><picture><source media="(max-aspect-ratio: 17/10) and (max-width: 700px)" srcset="${titleWidePhone}"><source media="(max-aspect-ratio: 17/10)" srcset="${titleWide}"><source media="${small}" srcset="${titleLongPhone}"><img src="${titleLong}" alt="Trenches"></picture></h1>
      <div class="strand"></div>
      <nav class="menuitems">${Menu.b('Play', 'go-play', '', 'first')}${Menu.b('Campaign', 'go-campaign')}${Menu.b('Rosters', 'go-roster')}${Menu.b('Settings', 'go-settings')}</nav>
      ${dev() ? Menu.b('Developer', 'go-developer', '', 'dev') : ''}`;
  }

  // The developer screen (only with ?dev): every scenario with the practice warbands, the server address, the saved seat.
  private developer(): string {
    const mine = onlineChoices();
    const seat = savedSeat();
    return `${Menu.top('Developer')}
      <p class="small">Every scenario, played hot-seat with the practice warbands on its own map.</p>
      <div class="devlist">${this.info.scenarios.map((sc) => Menu.b(`Start ${named(sc.label)}`, 'dev-start', `data-id="${esc(sc.id)}"`)).join('')}</div>
      <h3>Server</h3><p class="small" data-id="dev-server">${esc(mine.url || 'No server address saved.')}</p>
      <h3>Saved seat</h3><p class="small" data-id="dev-seat">${seat ? `Seat ${esc(seat.seat === 'One' ? 'A' : 'B')} in match ${esc(seat.code)} on ${esc(seat.server)}.` : 'None.'}</p>${seat ? Menu.b('Forget it', 'forget-saved') : ''}
      <p class="small ${this.playNote ? 'bad' : ''}" data-id="dev-note">${esc(this.playNote)}</p><p class="small">${esc(this.info.version)}</p>`;
  }

  private settings(): string {
    return `${Menu.top('Settings')}<div id="homesettings"></div>
      <p class="notice">${esc(this.info.notice)} <a href="licences.txt" target="_blank" rel="noopener">Licences</a></p>`;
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
    if (!this.generating && (this.seen?.scenario !== scenario.id || this.seen.map !== choices.map)) this.seen = { scenario: scenario.id, map: choices.map, view: mapPreview(this.host, scenario.id, choices.map) };
    if (!this.generating && choices.map && !this.seen?.view) {
      choices.map = '';
      savePlayChoices(choices);
      this.seen = { scenario: scenario.id, map: '', view: mapPreview(this.host, scenario.id, '') };
    }
    const random = choices.map !== '' && !own;
    const view = this.seen?.view ?? null;
    const table = view ? mapSvg(view, this.seen!.map) : '';
    const wait = this.generating ? '<p class="generating" data-id="generating">Generating…</p>' : '';
    return `<div class="field"><label>Map</label><select data-field="map" ${waiting || this.generating ? 'disabled' : ''}><option value="">${esc(this.info.defaultMap)}</option>` +
      scenario.maps.map((m) => `<option value="${esc(m.id)}" ${choices.map === m.id ? 'selected' : ''}>${esc(m.name)}</option>`).join('') +
      (random ? `<option value="${esc(choices.map)}" selected>${esc(view?.name ?? choices.map)}</option>` : '') + `</select></div>
      <div class="map">${table}${wait}${Menu.b(random ? 'Roll again' : 'Random battlefield', 'random-map', '', '', !waiting && !this.generating)}</div>`;
  }

  private async rollMap(): Promise<void> {
    if (this.generating) return;
    this.generating = true;
    this.draw();
    await new Promise((resolve) => setTimeout(resolve, 0));
    const choices = playChoices();
    choices.map = this.host.RandomMap(this.scenario().id);
    savePlayChoices(choices);
    this.generating = false;
    this.draw();
  }

  private play(): string {
    const choices = playChoices();
    const online = choices.against === 'online';
    const waiting = this.waiting !== null;
    const against = ([['computer', 'Computer'], ['screen', 'Same screen'], ['online', 'Online']] as [Against, string][])
      .map(([id, label]) => `<button data-do="against" data-id="${id}" class="${choices.against === id ? 'on' : ''}" aria-pressed="${choices.against === id}" ${waiting ? 'disabled' : ''}>${label}</button>`).join('');
    return `${Menu.top('Play')}<div class="seg" role="group" aria-label="Opponent">${against}</div>${online ? this.online() : this.offline()}`;
  }

  // The practice warband or a saved roster, and why the one chosen cannot be played.
  private warband(label: string, field: string, chosen: string, off = false): string {
    const saved = Object.keys(savedRosters()).sort((a, b) => a.localeCompare(b));
    const why = chosen ? this.verdicts.get(chosen) ?? '' : '';
    return `<div class="field"><label>${label}</label><select data-field="${field}" ${off ? 'disabled' : ''}><option value="">Practice warband</option>` +
      saved.map((n) => `<option value="${esc(n)}" ${chosen === n ? 'selected' : ''}>${esc(n)}</option>`).join('') + `</select></div>${why ? `<div class="bad small">${esc(why)}</div>` : ''}`;
  }

  private offline(): string {
    const choices = playChoices();
    const scenario = this.scenario();
    const computer = choices.against === 'computer';
    const mixed = (choices.one === '') !== (choices.two === '');
    const blocked = mixed || [choices.one, choices.two].some((n) => n && (this.verdicts.get(n) ?? '') !== '');
    const note = mixed ? 'Choose a saved roster for both seats, or the practice warband for both.' : this.playNote;
    const rostered = !!(choices.one && choices.two);
    return `<div class="setup"><div>${this.scenarioFields(scenario.id, !rostered, false)}
      ${this.warband(computer ? 'You play' : 'Seat A plays', 'one', choices.one)}
      ${this.warband(computer ? 'Computer plays' : 'Seat B plays', 'two', choices.two)}
      ${rostered ? sizePick('ducats', choices.ducats, choices.glory) : ''}</div>
      <div>${this.mapField(scenario, false)}</div></div>
      ${Menu.b('Start', computer ? 'start-computer' : 'start', '', 'big primary', !blocked)}
      <p class="bad" data-id="play-note">${esc(note)}</p>`;
  }

  // ---- online (P8): host a match, join one by its code, or go back to the last one ----

  private online(): string {
    const mine = onlineChoices();
    const waiting = this.waiting !== null;
    const seat = waiting ? null : savedSeat();
    const note = `<p class="bad" data-id="online-note">${esc(this.onlineNote)}</p>`;
    // The server's address is a developer's setting; a player only ever meets the hosted one.
    const address = dev() ? `<div class="field"><label>Server address</label><input data-field="url" value="${esc(reachable(mine.url))}" placeholder="wss://example.org/match" spellcheck="false" ${waiting ? 'disabled' : ''}></div>` : '';
    if (waiting) {
      const cancel = Menu.b('Cancel', 'online-cancel'), copied = `<p class="small" data-id="copy-note">${esc(this.copyNote)}</p>`;
      const limit = mine.roster ? `<p class="small" data-id="online-limit">${esc(limitWords(mine.ducats, mine.glory))}</p>` : '';
      if (!this.pasteMode) return `<div class="waiting"><h3 data-id="online-waiting">Your code: <b>${esc(this.waiting)}</b></h3>${limit}<p>Waiting for your opponent.</p>
        <div class="grid">${Menu.b('Copy code', 'copy-code', '', 'primary')}${Menu.b('Copy invite message', 'copy-invite')}${cancel}</div>${copied}</div>${note}`;
      return `<div class="waiting"><p>Send this to your opponent${peerRole() === 'host' ? ' and paste the reply' : ' and wait'}.</p>
        ${limit}<textarea data-field="blob" readonly data-id="paste-blob">${esc(this.shownBlob)}</textarea>
        <div class="grid">${Menu.b('Copy', 'copy-blob', '', 'primary')}${cancel}</div>${copied}
        ${peerRole() === 'host' ? `<div class="field join"><label>Reply</label><input data-field="paste" value="${esc(this.pasteDraft)}" spellcheck="false">${Menu.b('Connect', 'paste-reply', '', 'primary')}</div>` : ''}</div>${note}`;
    }
    const scenario = this.scenario();
    const phone = window.matchMedia('(pointer: coarse)').matches ? `<p class="small" data-id="phone-host">Keep this phone's screen on while you host.</p>` : '';
    return `${seat ? `<div class="saved"><span data-id="online-saved">Your last match: seat ${esc(seat.seat === 'One' ? 'A' : 'B')}, code ${esc(seat.code)}.</span>${Menu.b('Rejoin that match', 'rejoin-saved', '', 'primary')}${Menu.b('Forget it', 'forget-saved')}</div>` : ''}
      ${address}${this.warband('You play', 'oroster', mine.roster)}
      <div class="field join"><label>Code</label><input data-field="code" value="${esc(this.pasteDraft || mine.code)}" autocapitalize="characters" spellcheck="false" placeholder="or host's text">${Menu.b('Join', 'join', '', 'primary')}</div>
      ${note}
      <h3>Host</h3>
      ${phone}
      <div class="setup"><div>${this.scenarioFields(scenario.id, !mine.roster, false)}${mine.roster ? sizePick('oducats', mine.ducats, mine.glory) : ''}${Menu.b('Host a match', 'host', '', 'big primary')}${Menu.b('Host by paste', 'host-paste')}</div><div>${this.mapField(scenario, false)}</div></div>`;
  }

  // A match code, or the host's whole text (copy and paste), which is not kept or upper-cased.
  private typeCode(value: string, mine: { code: string }): void {
    this.pasteDraft = pastedText(value) ? value : '';
    mine.code = this.pasteDraft ? '' : value.toUpperCase();
  }

  private async goOnline(host: boolean, paste = false): Promise<void> {
    const mine = onlineChoices();
    const choices = playChoices();
    if (mine.roster) {
      this.checkRoster(mine.roster);
      if (host) {
        const text = savedRosters()[mine.roster] ?? '';
        const [kind, detail] = this.host.RosterCheck(text, mine.roster, mine.ducats, gloryFor(mine.ducats, mine.glory)).split('\t');
        if (kind !== 'ok') this.verdicts.set(mine.roster, detail);
      }
      if (this.verdicts.get(mine.roster)) { this.draw(); return; }
    }
    if (!host && !paste && !mine.code.trim()) { this.onlineNote = 'Type the match code first.'; this.draw(); return; }
    const text = this.pasteDraft.trim();
    this.pasteMode = paste;
    this.pasteDraft = '';
    this.onlineNote = host ? 'One moment…' : 'Joining…';
    this.draw();
    const problem = await this.start({
      scenario: this.scenario().id, map: choices.map, rosterOne: '', rosterTwo: '',
      online: { url: reachable(mine.url.trim()), roster: mine.roster ? savedRosters()[mine.roster] ?? '' : '', code: host || paste ? '' : mine.code.trim(), hosted: hostedServer(), paste: !paste ? undefined : host ? '' : text, limitDucats: mine.roster ? mine.ducats : 0, limitGlory: mine.roster ? gloryFor(mine.ducats, mine.glory) : 0 },
    });
    if (problem) { this.onlineNote = problem; this.waiting = null; this.pasteMode = false; this.draw(); }
  }

  // The page was closed or reloaded in the middle of a match it hosts: straight back to it.
  async resume(): Promise<void> {
    const c = playChoices(); c.against = 'online'; savePlayChoices(c);
    this.show('play');
    await this.rejoinSaved();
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

  // Hosting: the code (or a whole invite message, or the text of copy and paste) to give out while the opponent has not come.
  private async copy(what: 'code' | 'invite' | 'blob'): Promise<void> {
    const code = this.waiting ?? '', url = onlineChoices().url;
    const page = new URL('.', document.baseURI).href;
    const mine = onlineChoices();
    const size = mine.roster ? ` This match is ${limitWords(mine.ducats, mine.glory)}.` : '';
    const text = what === 'blob' ? this.shownBlob : what === 'code' ? code
      : hostedServer() ? `Join my Trenches match: open ${page}?dev, choose Play, then Online, enter the server address ${url} and the code ${code}, and press Join.${size}`
      : `Join my Trenches match: open ${page}, choose Play, then Online, enter the code ${code} and press Join.${size}`;
    let ok = false;
    try { await navigator.clipboard.writeText(text); ok = true; } catch {
      const box = document.createElement('textarea');
      box.value = text; box.style.position = 'fixed'; box.style.opacity = '0'; document.body.appendChild(box); box.select();
      try { ok = document.execCommand('copy'); } catch { ok = false; }
      box.remove();
    }
    this.copyNote = !ok ? 'Could not copy: select it and copy it yourself.' : what === 'blob' ? 'Copied.' : what === 'code' ? `Copied the code ${code}.` : 'Copied the invite message.';
    this.draw();
  }

  private async reply(): Promise<void> {
    this.onlineNote = '';
    this.copyNote = 'Connecting…';
    try { await takeReply(this.pasteDraft); this.pasteDraft = ''; }
    catch (e) { this.copyNote = ''; this.onlineNote = e instanceof Error ? e.message : String(e); }
    this.draw();
  }

  showWaiting(code: string): void {
    this.waiting = code;
    this.copyNote = '';
    this.onlineNote = '';
    this.shownBlob = peerPaste();
    this.draw();
  }

  refreshPaste(): void {
    const blob = peerPaste();
    if (!this.waiting || blob === this.shownBlob) return;
    this.shownBlob = blob;
    this.copyNote = '';
    this.draw();
  }

  private checkRoster(name: string): void {
    const text = savedRosters()[name];
    if (text === undefined) { this.verdicts.set(name, 'This roster is no longer saved.'); return; }
    const play = playChoices();
    const online = this.screen === 'play' && play.against === 'online';
    const mine = onlineChoices();
    const ducats = online ? mine.ducats : play.ducats;
    const glory = gloryFor(ducats, online ? mine.glory : play.glory);
    const [kind, detail] = this.host.RosterCheck(text, name, ducats, glory).split('\t');
    this.verdicts.set(name, kind === 'ok' ? '' : detail);
  }

  // ---- roster builder ----

  // A change of faction or list that would clear the warband, waiting for the player's word.
  private wipe: Record<string, unknown> | null = null;

  private act(action: Record<string, unknown>): void {
    this.wipe = null;
    this.roster = parseRoster(this.host.RosterAct(JSON.stringify(action)));
    this.keepDraft();
    this.draw();
  }

  private rosterScreen(): string {
    const saved = Object.keys(savedRosters()).sort((a, b) => a.localeCompare(b));
    return rosterHtml({ view: this.roster!, saved, note: this.rosterNote, open: this.openKit, wipe: this.wipe ? (this.wipe.a === 'load' ? 'Replace the warband' : 'Clear the warband') : '' });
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
      case 'against': { const c = playChoices(); c.against = id as Against; savePlayChoices(c); this.playNote = this.onlineNote = ''; this.draw(); break; }
      case 'host': void this.goOnline(true); break;
      case 'host-paste': void this.goOnline(true, true); break;
      case 'join': void this.goOnline(false, pastedText(this.pasteDraft)); break;
      case 'copy-blob': void this.copy('blob'); break;
      case 'paste-reply': void this.reply(); break;
      case 'rejoin-saved': void this.rejoinSaved(); break;
      case 'forget-saved': forgetSeat(); forgetPeer(); this.draw(); break;
      case 'copy-code': case 'copy-invite': void this.copy(what === 'copy-code' ? 'code' : 'invite'); break;
      case 'online-cancel': this.cancelOnline?.(); this.waiting = null; this.pasteMode = false; this.onlineNote = ''; this.draw(); break;
      case 'go-roster': this.rosterNote = ''; this.go('roster'); break;
      case 'go-campaign': this.go('campaign'); break;
      case 'go-settings': this.go('settings'); break;
      case 'go-developer': this.go('developer'); break;
      case 'dev-start': void this.startScenario(id); break;
      case 'random-map': void this.rollMap(); break;
      case 'start': case 'start-computer': void this.begin(what === 'start-computer'); break;
      case 'add': case 'kit': this.rosterNote = ''; this.act({ a: what, id }); break;
      case 'select': case 'remove': case 'unkit': case 'ammo': this.rosterNote = ''; this.act({ a: what, index }); break;
      case 'wipe': if (this.wipe) this.act(this.wipe); break;
      case 'wipe-no': this.wipe = null; this.draw(); break;
      case 'save': {
        const r = this.roster!;
        const name = r.name.trim();
        if (!name) { this.rosterNote = 'Give the warband a name first.'; this.draw(); break; }
        saveRoster(name, this.host.RosterText());
        this.keepDraft();
        this.verdicts.delete(name);
        this.rosterNote = `Saved as ${name}.`;
        this.draw();
        break;
      }
      case 'clear': this.rosterNote = ''; this.act({ a: 'clear' }); clearRosterDraft(); this.keepDraft(); break;
      case 'export': this.exportRoster(); break;
      case 'import': (this.root.querySelector('[data-import=roster]') as HTMLInputElement | null)?.click(); break;
      case 'load': {
        const name = el.dataset.name!;
        this.load(savedRosters()[name]);
        break;
      }
      case 'delete': deleteRoster(el.dataset.name!); this.verdicts.delete(el.dataset.name!); this.rosterNote = `Deleted ${el.dataset.name}.`; this.draw(); break;
    }
  }

  private change(e: Event): void {
    const el = e.target as HTMLInputElement | HTMLSelectElement;
    if (el instanceof HTMLInputElement && el.dataset.do === 'upgrade') { this.rosterNote = ''; this.act({ a: 'upgrade', id: el.dataset.id }); return; }
    if (el instanceof HTMLInputElement && el.dataset.import === 'roster' && el.files?.[0]) { void this.importRoster(el.files[0]); el.value = ''; return; }
    const field = el.dataset.field;
    if (!field) return;
    if (this.screen === 'roster') {
      if (field === 'faction' || field === 'variant') {
        this.rosterNote = '';
        const change = { a: field, id: el.value };
        // The units of one list are not another's, so the warband goes: asked first, unless it is empty or saved as it stands.
        if (this.roster!.models.length > 0 && savedRosters()[this.roster!.name.trim()] !== this.host.RosterText()) { this.wipe = change; this.draw(); } else this.act(change);
      }
      if (field === 'budget' || field === 'glory') {
        const view = this.roster!;
        const ducats = field === 'budget' ? Number(el.value) : view.budgetDucats;
        const glory = field === 'glory' ? (el as HTMLInputElement).checked : view.gloryOn;
        this.rosterNote = '';
        this.act({ a: 'limit', ducats, glory });
      }
      return;
    }
    if (field === 'paste' || field === 'blob') return;
    if (field === 'url' || field === 'oroster' || field === 'code' || field === 'oducats' || field === 'oglory') {
      const mine = onlineChoices();
      if (field === 'url') mine.url = el.value;
      else if (field === 'code') this.typeCode(el.value, mine);
      else if (field === 'oducats') mine.ducats = Number(el.value);
      else if (field === 'oglory') mine.glory = (el as HTMLInputElement).checked;
      else { mine.roster = el.value; if (el.value) this.checkRoster(el.value); }
      saveOnlineChoices(mine);
      if (field === 'oroster' || field === 'oducats' || field === 'oglory') { if (mine.roster) this.checkRoster(mine.roster); this.draw(); }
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
      if (field === 'game' && random) {
        savePlayChoices(choices);
        void this.rollMap();
        return;
      }
      if (field === 'game') choices.map = '';
    }
    else if (field === 'map') choices.map = el.value;
    else if (field === 'one' || field === 'two') { choices[field] = el.value; if (el.value) this.checkRoster(el.value); }
    else if (field === 'ducats') choices.ducats = Number(el.value);
    else if (field === 'glory') choices.glory = (el as HTMLInputElement).checked;
    savePlayChoices(choices);
    if (field === 'ducats' || field === 'glory') { for (const n of [choices.one, choices.two]) if (n) this.checkRoster(n); }
    this.draw();
  }

  // Typing a name is sent to the engine without drawing the page again, so the cursor stays where it is.
  private input(e: Event): void {
    const el = e.target as HTMLInputElement;
    if (this.screen === 'play' && (el.dataset.field === 'url' || el.dataset.field === 'code')) {
      const mine = onlineChoices();
      if (el.dataset.field === 'url') mine.url = el.value; else this.typeCode(el.value, mine);
      saveOnlineChoices(mine);
      return;
    }
    if (this.screen === 'play' && el.dataset.field === 'paste') { this.pasteDraft = el.value; return; }
    if (this.screen === 'roster' && el.dataset.field === 'name') {
      this.roster = parseRoster(this.host.RosterAct(JSON.stringify({ a: 'name', text: el.value })));
      this.keepDraft();
    }
  }

  private exportRoster(): void {
    const name = (this.roster?.name ?? '').trim() || 'warband';
    const link = document.createElement('a');
    link.href = URL.createObjectURL(new Blob([this.host.RosterText()], { type: 'application/json' }));
    link.download = `${name.replace(/[^\p{L}\p{N} _-]/gu, '_')}.roster.json`;
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 1000);
  }

  private async importRoster(file: File): Promise<void> {
    this.load(await file.text());
  }

  // A saved or imported warband takes the place of the open one: asked first when that one has unsaved work.
  private load(text: string): void {
    this.wipe = null;
    this.rosterNote = '';
    const change = { a: 'load', text };
    if (this.roster!.models.length > 0 && this.rosterUnsaved() && text !== this.host.RosterText()) {
      this.wipe = change;
      this.draw();
      this.root.querySelector('[role=alert]')?.scrollIntoView({ block: 'nearest' });
    } else this.act(change);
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
    const rostered = !!(choices.one && choices.two);
    const problem = await this.start({ scenario: this.scenario().id, map: choices.map, rosterOne: text(choices.one), rosterTwo: text(choices.two), computer, limitDucats: rostered ? choices.ducats : 0, limitGlory: rostered ? gloryFor(choices.ducats, choices.glory) : 0 });
    if (problem) { this.playNote = problem; this.draw(); }
  }
}
