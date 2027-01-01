import { beyond } from './oval';
import { Board } from './board';
import { Menu, type StartRequest } from './menu';
import { Overlay } from './overlay';
import { Errors } from './errors';
import { Rolls } from './rolls';
import { Ui } from './ui';
import { Chrome } from './chrome';
import { Sounds } from './sound';
import { loadHost, menuInfo, parseView, type Host } from './host';
import { expectedLoad, showLoad, watchDownloads } from './load';
import type { PlayView } from './types';
import { describeTerrain } from './terrain';
import { animationSpeed, forgetSeat, highGraphics, savedSeat, setAnimationSpeed, storeSeat, type SavedSeat } from './store';
import { clearPeerFollow, drainHost, hostMatch, installPeer, joinByPaste, joinMatch, leaveHosting, leavePeer, neverBegan, peerError, peerFollow, peerTakeOverReady, rehostMatch, rejoinMatch, takeOverHosting, wasHosting } from './peer/session';

declare global {
  interface Window { trenches: { board: Board; host: Host; view: PlayView; sounds: Sounds; act: (a: Record<string, unknown>) => Promise<PlayView> } }
}
// Absolute, so the dynamic import of the WebAssembly loader (relative to this script, not the page) finds it too.
// The engine saves an online seat here before the server drops the old token, and forgets it when the match is over.
(globalThis as unknown as { trenchSeat: (op: string, json: string) => string }).trenchSeat = (op, json) => {
  try {
    const data = JSON.parse(json) as Record<string, string>;
    if (op === 'save') return storeSeat(data as unknown as SavedSeat);
    if (op === 'forget') forgetSeat(data.matchId, data.seat);
  } catch { return 'no'; }
  return 'ok';
};
const base = new URL(import.meta.env.BASE_URL, document.baseURI).href;
// Milliseconds between the computer's moves, after the last one has played.
const COMPUTER_PACE: Record<string, number> = { full: 700, fast: 300, off: 500 };
const status = document.getElementById('status')!;
const params = new URLSearchParams(location.search);

// Developer's tools (auto-play, the developer screen, the server's address, the rules in this build) show only with ?dev or ?auto=1.
if (params.has('dev') || params.get('auto') === '1') document.body.classList.add('dev');

async function main(): Promise<void> {
  let stage = 'Loading the rules engine…';
  let got = 0, total = 0, shown = 0;
  const paint = (seen = total) => {
    const n = seen > 0 ? Math.min(99, Math.round((100 * got) / seen)) : 0;
    shown = Math.max(shown, n);
    showLoad(stage, shown, 100);
  };
  showLoad(stage, 0, 100);
  total = await expectedLoad(base, highGraphics());
  const stopWatch = watchDownloads(total, (n, seen) => { got = n; paint(seen); });
  const board = new Board(document.getElementById('view') as HTMLCanvasElement, base);
  const host = await loadHost(base, (text) => { stage = text; paint(); });
  installPeer(host);
  stage = 'Setting up the table…';
  paint();
  const boardReady = board.load();
  const overlay = new Overlay(board.stage);
  const errors = new Errors();
  const sounds = new Sounds();
  const rolls = new Rolls((id) => board.headOf(id), (cue) => sounds.play(cue), () => !matchMedia('(prefers-reduced-motion: reduce)').matches);
  // A body's fall comes from Client.Core's own solver, in the engine.
  board.animator.simulate = (model, joints, ground, push, height, hit, down) => {
    const text = host.RagdollFall(model, joints, ground, push[0], push[1], push[2], height, hit, down);
    if (!text || text.startsWith('ERROR')) { if (text) console.warn(text); return null; }
    return JSON.parse(text) as number[];
  };
  let view!: PlayView;
  let chrome: Chrome | undefined;
  // ?weather=rain (clear, snow, fog) shows one kind, for the checks.
  board.forced = (['clear', 'rain', 'snow', 'fog'] as const).find((s) => s === params.get('weather')) ?? null;
  board.onSky = (sky) => { sounds.sky = sky; document.body.classList.toggle('snowing', sky === 'snow'); };
  let heardSeq = -1, wasMyMove = false, heardTurn = '';
  const baseTitle = document.title;
  let sceneKey = '';
  let fitted = false;
  let playing = false;
  // After a roll that ends the match, keep the result box off until those dice have been seen.
  const SEE_DICE_MS = 2000;
  const HOLD_CAP_MS = 45000;
  let holdEnd = false, seeingDice = false, holdTimer = 0, holdCap = 0;
  const clearHold = (): void => {
    holdEnd = false; seeingDice = false;
    clearTimeout(holdTimer); clearTimeout(holdCap); holdTimer = 0; holdCap = 0;
  };
  const revealEnd = (): void => {
    if (!holdEnd) return;
    clearHold();
    if (playing && view) { ui.holdEnd = false; ui.takeOver = peerTakeOverReady(); ui.update(view); }
  };
  const watchDiceThenShow = (fromFlush = false): void => {
    if (!holdEnd) return;
    if (fromFlush) seeingDice = false;
    if (!fromFlush && seeingDice && !rolls.waiting) return;
    clearTimeout(holdTimer);
    if (rolls.waiting) { seeingDice = false; holdTimer = window.setTimeout(() => watchDiceThenShow(), 40); return; }
    seeingDice = true;
    holdTimer = window.setTimeout(revealEnd, SEE_DICE_MS);
  };

  // Every action goes to the rules engine one at a time; the view that comes back is what is drawn.
  let queue: Promise<unknown> = Promise.resolve();
  const render = async (v: PlayView, action?: string): Promise<PlayView> => {
    view = v;
    window.trenches.view = v;
    // A campaign match that has just ended is counted at once, so closing the page loses nothing.
    ui.campaign = !!last.campaign && !online;
    if (v.ended && ui.campaign) menu.campaignEnded();
    if (!v.ended) clearHold();
    else if ((v.anim?.rolls?.length ?? 0) > 0) {
      holdEnd = true; seeingDice = false;
      clearTimeout(holdTimer); clearTimeout(holdCap);
      holdCap = window.setTimeout(revealEnd, HOLD_CAP_MS);
    }
    ui.holdEnd = holdEnd;
    ui.takeOver = peerTakeOverReady();
    ui.update(v);
    errors.update(v, action);
    chrome?.update(v);
    // Sounds for the events that are new (not the ones a first view or a catch-up brings), and "your move" when the page is not in front.
    const newest = v.log.length ? v.log[v.log.length - 1].seq : -1;
    if (heardSeq >= 0 && newest - heardSeq <= 20) for (const l of v.log) if (l.seq > heardSeq && l.sound) sounds.play(l.sound);
    heardSeq = newest;
    // The horn for a new turn (not the one a first view brings).
    const turn = /Turn \d+/.exec(v.turn)?.[0] ?? '';
    if (turn && heardTurn && turn !== heardTurn) sounds.play('Turn');
    heardTurn = turn || heardTurn;
    const mine = v.yourMove && !v.ended && !!v.seat && online;
    const away = document.hidden || !document.hasFocus();
    if (mine && !wasMyMove && away) sounds.play('YourMove');
    document.title = mine && away ? `● YOUR MOVE · ${baseTitle}` : baseTitle;
    wasMyMove = mine;
    // The new events' beats, before the redraw: the redraw poses models from them at once.
    board.animator.schedule(v.anim);
    sounds.schedule(v.anim, board.animator.timeScale, (id) => board.animator.sways(id), (id) => board.animator.shootsBow(id));
    if (v.scene) {
      const key = JSON.stringify(v.scene);
      if (key !== sceneKey) {
        sceneKey = key;
        if (!fitted) { board.resetView(v.scene); fitted = true; }
        await board.show(v.scene);
      }
    }
    // After the redraw, so a roll stands over the model as it is now.
    rolls.schedule(v.anim?.rolls, board.animator.timeScale);
    if (holdEnd) watchDiceThenShow();
    // A model that has just acted, or has just become the active model, is brought under the camera.
    const active = v.scene?.models.find((m) => m.active)?.id ?? null;
    if (looked && !board.aiming) {
      const actor = v.anim && !v.anim.skip ? v.anim.beats.find((b) => b.model)?.model : undefined;
      if (actor) board.watch(actor);
      else if (active && active !== lastActive) board.watch(active);
    }
    looked = true;
    lastActive = active;
    board.setSelected(v.selected);
    overlay.draw(v);
    aimSync(v);
    return v;
  };
  // ---- aim view: the camera over the shooter's shoulder, looking at the target the rules have chosen (N and P change it) ----
  const aimbtn = document.getElementById('aimbtn') as HTMLButtonElement, aimhud = document.getElementById('aimhud')!;
  let aimShooter: string | null = null;
  const aimSync = (v: PlayView): void => {
    const legal = v.targets.filter((t) => !t.refusal);
    document.body.classList.toggle('canaim', (v.isTarget && !!v.selected && legal.length > 0 && !v.ended) || board.aiming);
    if (!board.aiming) return;
    if (!v.isTarget || v.selected !== aimShooter || v.ended) { board.leaveAim(); aimShooter = null; return; }
    const t = v.preview?.target ?? null;
    if (t && t !== board.aimTarget) board.aimAt(aimShooter!, t);
    const n = legal.findIndex((x) => x.model === board.aimTarget);
    aimhud.textContent = `Aim view · ${aimShooter!.toUpperCase()} at ${(board.aimTarget ?? '').toUpperCase()}${legal.length > 1 && n >= 0 ? ` (${n + 1} of ${legal.length})` : ''} · ${v.preview?.legal === false ? 'refused' : 'Space fires'} · Esc leaves`;
  };
  const enterAim = async (): Promise<void> => {
    const v = view;
    if (!v?.scene || !v.isTarget || !v.selected || board.aiming) return;
    const legal = v.targets.filter((t) => !t.refusal);
    const pick = v.preview?.target ?? legal[0]?.model;
    if (!pick) return;
    aimShooter = v.selected;
    if (!v.preview?.target) { const m = v.scene.models.find((x) => x.id === pick); if (m) await act({ a: 'click', x: m.x, y: m.y, shift: false }); }
    const now = view;
    const t = now.preview?.target ?? pick;
    if (!board.aimAt(aimShooter, t)) aimShooter = null; else aimSync(now);
  };
  aimbtn.addEventListener('click', () => { if (board.aiming) { board.leaveAim(); aimShooter = null; } else void enterAim(); });
  let looked = false, lastActive: string | null = null;
  let last: StartRequest = { scenario: params.get('scenario') ?? 'ranged', map: params.get('map') ?? '', rosterOne: '', rosterTwo: '', computer: params.has('computer') };
  let versus = false; // the computer has the other seat
  let waiting = 0; // actions asked for and not yet drawn
  const act = (a: Record<string, unknown>): Promise<PlayView> => {
    waiting++;
    const next = queue.then(async () => {
      if (a.a === 'new') { if (last.campaign && !online) leave(); else if (!online) await begin(last); return view; }
      // Any command, key or click finishes what is playing at once; hover and the auto-end tick do not.
      if (a.a !== 'hover' && a.a !== 'tick' && a.a !== 'poll') { board.animator.finish(); sounds.stop(); rolls.flush(); if (holdEnd) watchDiceThenShow(true); }
      const viewNow = parseView(await host.PlayAct(JSON.stringify(a)));
      drainHost();
      return render(viewNow, a.a as string);
    }).finally(() => { waiting--; });
    queue = next.catch(() => undefined);
    return next;
  };
  const ui = new Ui((a) => { void act(a); });
  ui.onPoint = (ids) => board.pointOut(ids);
  ui.onLocal = (what) => {
    if (what === 'events') { document.getElementById('logbtn')!.click(); return; }
    if (what === 'mainmenu') { leave('home'); return; }
    if (what === 'takeover') {
      void takeOverHosting().then(() => enterMatch(savedSeat()?.code ?? '')).catch((e) => { failureHint(e); });
      return;
    }
    const h = view?.result?.hash; if (h) void navigator.clipboard?.writeText(h).catch(() => {});
  };
  const failureHint = (e: unknown): void => { console.warn(e); };

  // Starts a hot-seat match; the problem in words, or null once the table is drawn.
  const begin = async (request: StartRequest): Promise<string | null> => {
    last = request;
    await boardReady;
    if (request.online) return beginOnline(request.online, request);
    online = false;
    const seed = Number(params.get('seed') ?? Math.floor(Math.random() * 1e6));
    versus = !request.campaign && !!request.computer;
    const started = request.campaign ? await host.CampaignPlay(seed) : await host.GameStartWith(request.scenario, seed, request.map, request.rosterOne, request.rosterTwo, versus, request.limitDucats ?? 0, request.limitGlory ?? 0);
    if (started !== 'ok') return started;
    board.reset(`seed ${seed}`);
    rolls.reset(); errors.reset(); clearHold();
    applySpeed();
    heardSeq = -1; wasMyMove = false; heardTurn = ''; looked = false; lastActive = null;
    document.body.classList.remove('online');
    sceneKey = '';
    fitted = false;
    const bot = Number(params.get('bot') ?? 0);
    if (bot > 0) await host.GameBot(bot);
    menu.hide();
    chrome?.setOpen(null);
    playing = true;
    sounds.inMatch = true;
    document.body.classList.add('playing');
    await render(parseView(host.PlayView()));
    return null;
  };
  // Full plays the engine's Full plan about 30% slower than the old default; Fast is that old default; Off is unchanged.
  const applySpeed = (): void => {
    const choice = speedChoice.value;
    host.GameSpeed(choice === 'off' ? 'off' : 'full');
    board.animator.timeScale = choice === 'full' ? 2.6 : choice === 'fast' ? 2 : 1;
    board.animator.idle = choice !== 'off' && !matchMedia('(prefers-reduced-motion: reduce)').matches;
  };
  // ---- online (P8): one seat on a hosted server ----
  let online = false;
  let waitToken = 0;
  const enterMatch = async (code: string): Promise<void> => {
    board.reset(`code ${code}`);
    rolls.reset(); errors.reset(); clearHold();
    applySpeed();
    heardSeq = -1; wasMyMove = false; heardTurn = ''; looked = false; lastActive = null;
    document.body.classList.add('online');
    sceneKey = '';
    fitted = false;
    menu.hide();
    chrome?.setOpen(null);
    online = true;
    playing = true;
    sounds.inMatch = true;
    document.body.classList.add('playing');
    await render(parseView(host.PlayView()));
  };
  // Hosting waits for the opponent (the code is shown); joining usually starts at once. Null once the table is drawn
  // or when the wait was cancelled; otherwise the problem in words.
  const beginOnline = async (o: { url: string; roster: string; code: string; rejoin?: boolean; hosted?: boolean; paste?: string; limitDucats?: number; limitGlory?: number }, request: StartRequest): Promise<string | null> => {
    const seat = o.rejoin ? savedSeat() : null;
    if (o.rejoin && !seat) return 'There is no saved match.';
    // A saved seat goes back to where it was; a new match is on a player's page unless the developer set a server.
    const peer = seat ? seat.server.startsWith('peer:') : !o.hosted;
    // The problem in words, with nothing left behind: trying again starts clean.
    const giveUp = async (why: string): Promise<string> => { leavePeer(); await host.OnlineLeave(); return why; };
    let started: string;
    try {
      if (!peer) started = seat
        ? await host.OnlineRejoin(seat.server, seat.server, seat.code, seat.matchId, seat.seat, seat.token)
        : await host.OnlineStart(o.url, request.scenario, request.map, o.roster, o.code, o.limitDucats ?? 0, o.limitGlory ?? 0);
      else started = `ok\t${await (seat ? (seat.server.startsWith('peer://host') ? rehostMatch(seat) : rejoinMatch(seat))
        : o.code ? joinMatch(o.code, o.roster) : o.paste ? joinByPaste(o.paste, o.roster)
        : hostMatch(request.scenario, request.map, o.roster, o.paste === '', o.limitDucats ?? 0, o.limitGlory ?? 0))}`;
    } catch (e) {
      const why = e instanceof Error ? e.message : String(e);
      if (seat && neverBegan(why)) forgetSeat(seat.matchId, seat.seat);
      return giveUp(why);
    }
    const [ok, code] = started.split('\t');
    if (ok !== 'ok') return started;
    const token = ++waitToken;
    menu.showWaiting(code);
    for (;;) {
      menu.refreshPaste();
      if (peerError()) return giveUp(peerError());
      const status = JSON.parse(host.OnlineStatus() || '{}') as { started?: boolean; connection?: string; text?: string };
      if (token !== waitToken) return null;
      if (status.started) break;
      if (status.connection && !['Connected', 'NotConnected'].includes(status.connection)) return giveUp(status.text ?? 'The connection was lost.');
      await new Promise((r) => setTimeout(r, 600));
    }
    await enterMatch(code);
    return null;
  };
  const leaveOnline = (): void => { waitToken++; online = false; leaveHosting(); void host.OnlineLeave(); };

  const menu = new Menu(host, (request) => { const next = queue.then(() => begin(request)); queue = next.catch(() => undefined); return next; });
  menu.cancelOnline = leaveOnline;
  const leave = (to?: 'home'): void => {
    const back = to ?? (last.campaign && !online ? 'campaign' : 'home');
    if (online) leaveOnline();
    playing = false;
    sounds.inMatch = false;
    document.body.classList.remove('playing');
    rolls.reset(); errors.reset(); clearHold();
    menu.show(back);
  };
  // The corner icons, connection icon, unit card, Menu, key sheet and scenario card.
  chrome = new Chrome({
    host, board, sounds, view: () => view, online: () => online, versus: () => versus,
    act: (a) => { void act(a); },
    leave: () => leave(),
  });
  window.trenches = { board, host, view, act, sounds };
  const speedChoice = document.getElementById('anim') as HTMLSelectElement;
  speedChoice.value = animationSpeed();
  speedChoice.addEventListener('change', () => {
    setAnimationSpeed(speedChoice.value);
    applySpeed();
    board.animator.finish();
    rolls.flush();
    sounds.stop();
    if (holdEnd) watchDiceThenShow(true);
  });
  // A soft click for every button (when sound is on).
  document.addEventListener('click', (e) => { if ((e.target as HTMLElement).closest?.('button')) sounds.play('Click'); });

  // The action bar stands above the head of the model it belongs to (and the attack menu above the bar), kept on the page.
  // While a move or a target is being chosen it goes to the bottom edge, faint, so it never covers the ground aimed at.
  const barEl = document.getElementById('bar')!, combatEl = document.getElementById('combat')!;
  const clearAnchor = (): void => {
    for (const el of [barEl, combatEl]) { if (el.classList.contains('anchored')) { el.classList.remove('anchored'); el.style.left = el.style.top = el.style.bottom = ''; } }
  };
  board.onFrame = () => {
    rolls.frame();
    const docked = !!view && view.mode !== 'None' && view.mode !== 'Combat';
    barEl.classList.toggle('docked', docked);
    if (docked) { clearAnchor(); return; }
    const anchor = playing && view?.scene && view.bar.anchor ? view.scene.models.find((m) => m.id === view.bar.anchor) : undefined;
    if (!anchor || barEl.style.display === 'none') { clearAnchor(); return; }
    const head = board.project(anchor.x, anchor.standing + 2.1, anchor.y), feet = board.project(anchor.x, anchor.standing, anchor.y);
    if (!head || !feet) { clearAnchor(); return; }
    // An open drawer (log, Menu) at the side leaves the table the rest of the window.
    const side = document.querySelector<HTMLElement>('body.logopen #log, body.menuopen #menupanel')?.getBoundingClientRect().left ?? 0;
    const width = side > 320 ? side : window.innerWidth;
    const place = (el: HTMLElement, wantTop: number, left: number): void => {
      el.classList.add('anchored');
      el.style.bottom = 'auto';
      el.style.left = `${Math.max(8, Math.min(width - el.offsetWidth - 8, left))}px`;
      el.style.top = `${Math.max(8, Math.min(window.innerHeight - el.offsetHeight - 8, wantTop))}px`;
    };
    const w = barEl.offsetWidth, h = barEl.offsetHeight;
    let top = head.y - h - 18;
    if (top < 76) top = feet.y + 18; // no room above: just under the model's feet
    const left = head.x - w / 2;
    place(barEl, top, left);
    if (combatEl.style.display !== 'none' && combatEl.innerHTML) {
      const ch = combatEl.offsetHeight;
      const above = top - ch - 6;
      place(combatEl, above >= 8 ? above : top + h + 6, left);
    } else if (combatEl.classList.contains('anchored')) { combatEl.classList.remove('anchored'); combatEl.style.left = combatEl.style.top = combatEl.style.bottom = ''; }
  };

  // What a terrain piece is and does, beside the pointer.
  const tip = document.getElementById('tip')!;
  board.onTerrain = (piece, x, y) => {
    if (!piece || !playing) { tip.style.display = 'none'; return; }
    const info = describeTerrain(piece);
    tip.replaceChildren();
    const b = document.createElement('b'); b.textContent = info.title; tip.append(b);
    for (const line of info.lines) { const d = document.createElement('div'); d.textContent = line; tip.append(d); }
    tip.style.display = 'block';
    tip.style.left = `${Math.min(x + 16, window.innerWidth - tip.offsetWidth - 8)}px`;
    tip.style.top = `${Math.min(y + 16, window.innerHeight - tip.offsetHeight - 8)}px`;
  };

  // Auto-play (a developer's mode): the bots play both seats at the chosen animation speed, and a new match starts when one
  // ends, so a game keeps running while you do something else.
  const autoBox = document.getElementById('autobox') as HTMLInputElement;
  let autoRunning = false;
  let wakeLock: { release(): Promise<void> } | null = null;
  const pause = (ms: number) => new Promise<void>((r) => setTimeout(r, ms));
  const autoLoop = async (): Promise<void> => {
    if (autoRunning) return;
    autoRunning = true;
    try { wakeLock = await (navigator as unknown as { wakeLock?: { request(t: string): Promise<{ release(): Promise<void> }> } }).wakeLock?.request('screen') ?? null; } catch { wakeLock = null; }
    while (autoBox.checked) {
      if (!playing || online || !view) { await pause(500); continue; }
      if (view.ended) {
        const end = document.getElementById('end');
        if (end && getComputedStyle(end).display === 'none') { await pause(120); continue; }
        await pause(4000); if (autoBox.checked && view.ended) await act({ a: 'new' }); continue;
      }
      if (board.animator.busy) { await pause(120); continue; }
      const step = queue.then(async () => {
        if (!autoBox.checked || online || view.ended) return;
        const sent = await host.GameBot(1);
        await render(parseView(host.PlayView()));
        if (sent === 0) await pause(1000); // the bot has nothing to send (a decision it cannot make): wait, do not spin
      });
      queue = step.catch(() => undefined);
      await step.catch((problem) => console.warn(problem));
      await pause(450);
    }
    autoRunning = false;
    void wakeLock?.release().catch(() => undefined);
    wakeLock = null;
  };
  autoBox.addEventListener('change', () => { if (autoBox.checked) void autoLoop(); });
  if (params.get('auto') === '1') { autoBox.checked = true; void autoLoop(); }

  // While a spot on the ground may be wanted, a click on a name tag goes through to it.
  board.tagsClick = () => !!view && !view.placing && !view.mines && !(view.pending && view.yourMove) && (view.mode === 'None' || view.isTarget);
  board.onClick = (at, shift) => { if (playing) void act({ a: 'click', x: at.x, y: at.y, shift }); };
  board.onDoubleClick = (at) => { if (playing) chrome?.doubleClick(at); };
  board.onRightClick = () => { if (playing) void act({ a: 'right' }); };
  let hoverBusy = false, aimHover: ReturnType<typeof setTimeout> | null = null;
  board.onHover = (at) => {
    // In the aim view, resting the pointer on another legal target (about a quarter second) aims at it.
    if (aimHover) { clearTimeout(aimHover); aimHover = null; }
    if (playing && board.aiming && view?.scene) {
      const v = view, m = v.targets.filter((t) => !t.refusal && t.model !== board.aimTarget).map((t) => v.scene!.models.find((x) => x.id === t.model)).find((x) => x && beyond(x, at.x - x.x, at.y - x.y) <= 0.35);
      if (m) { aimHover = setTimeout(() => { aimHover = null; if (board.aiming) void act({ a: 'click', x: m.x, y: m.y, shift: false }); }, 260); return; }
    }
    if (!playing || (!view?.usesCursor && !view?.placing) || view.mines || hoverBusy) return;
    hoverBusy = true;
    void act({ a: 'hover', x: at.x, y: at.y }).finally(() => { hoverBusy = false; });
  };
  window.addEventListener('keydown', (e) => {
    if (!playing || e.ctrlKey || e.metaKey || e.altKey || status.className !== 'done') return;
    if (e.target instanceof HTMLInputElement || e.target instanceof HTMLSelectElement || e.target instanceof HTMLTextAreaElement) return;
    const handled = /^[a-zA-Z0-9?+=_`-]$/.test(e.key) || ['F1', 'F2', 'Home', ' ', 'Enter', 'Escape', 'Backspace', 'Tab', 'ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown'].includes(e.key);
    if (!handled) return;
    // The aim view: the backquote key opens and closes it; inside it the arrows change target (the rules' N and P) and Esc leaves it.
    if (e.key === '`') { e.preventDefault(); if (board.aiming) { board.leaveAim(); aimShooter = null; } else void enterAim(); return; }
    if (board.aiming) {
      if (e.key === 'Escape') { e.preventDefault(); board.leaveAim(); aimShooter = null; return; }
      if (e.key === 'ArrowLeft' || e.key === 'ArrowRight') { e.preventDefault(); void act({ a: 'key', k: e.key === 'ArrowRight' ? 'n' : 'p', shift: false }); return; }
    }
    // Esc closes the key sheet or scenario card, and (with nothing being chosen) the log drawer, then the Menu; the game sees it otherwise.
    if (e.key === 'Escape' && chrome?.escape(view?.mode === 'None' && !view?.autoEnd)) { e.preventDefault(); return; }
    // Page keys: ?, G, U, F, Shift+F, Home, Q, E, T, + and -, F2.
    if (chrome?.key(e)) { e.preventDefault(); return; }
    e.preventDefault();
    void act({ a: 'key', k: e.key, shift: e.shiftKey });
  });
  // Asked for by the page itself, so only while nothing else is waiting: these must never pile up in front of a click.
  const quiet = (): boolean => playing && !!view && !view.ended && waiting === 0 && !board.animator.busy;
  // Online, the opponent's moves arrive on their own: ask for the view now and then.
  setInterval(() => { if (online && quiet()) void act({ a: 'poll' }); }, 700);
  // The first tick of a finished activation brings the autoEnd note, so it cannot wait for one: any activation of yours is ticked.
  setInterval(() => { if (quiet() && (view.autoEnd || (view.yourMove && view.activation))) void act({ a: 'tick', t: performance.now() / 1000 }); }, 400);

  // The computer's moves, one at a time and each played out before the next.
  let thinking = false;
  setInterval(() => {
    if (!playing || !versus || online || thinking || !view || view.ended || view.yourMove || autoBox.checked || board.animator.busy) return;
    thinking = true;
    const step = queue.then(async () => {
      if (!playing || !versus || online) return;
      const answer = await host.GameComputer();
      if (answer !== 'wait' && answer !== 'sent') console.error(answer);
      await render(parseView(host.PlayView()));
    });
    queue = step.catch((problem) => console.warn(problem));
    void queue.then(() => pause(COMPUTER_PACE[speedChoice.value] ?? 600)).then(() => { thinking = false; });
  }, 100);

  // A link with ?scenario= goes straight to a match (the page checks use it); otherwise the menu opens.
  if (params.has('scenario')) {
    await boardReady;
    const problem = await begin(last);
    // An unknown name is not a match: show the first screen instead of leaving the page on the loading cover.
    if (problem && !menuInfo(host).scenarios.some((s) => s.id === last.scenario)) menu.show('home');
    else if (problem) throw new Error(problem);
  } else {
    await boardReady;
    menu.show('home');
    // A second tab beside the one that hosts is refused, and stays in the menu.
    if (wasHosting(savedSeat()) || peerFollow()) { clearPeerFollow(); await menu.resume(); }
  }
  stopWatch();
  showLoad('Ready', 100, 100);
  status.classList.add('done');
}

main().catch((problem) => {
  status.classList.remove('done');
  showLoad(`Could not start: ${problem instanceof Error ? problem.message : String(problem)}`, 0, 100);
  console.error(problem);
});
