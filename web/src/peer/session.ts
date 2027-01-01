// A match one player's page hosts for another (docs/web.md, "Player-hosted online play"). The engine runs the match and
// checks what the guest sends; this file makes the connection, agrees the dice and keeps the host's copy of the match.
import type { Host } from '../host';
import { asFair, asKeep, FairAgreement } from './fair';
import { NAT_FAIL, PeerLink } from './rtc';
import { Meeting, readCode, readPaste, writePaste, type SignalMsg } from './signal';
import { savedSeat, storeSeat } from '../store';
import { forgetPeer, isHosting, loadPeer, peerKept, savePeer, savePeerNow, setHosting, takeHosting } from './store';

export interface Rejoin { code: string; matchId: string; seat: string; token: string }

const NOBODY = 'Nobody answered to that code. Check it, and that the other player is still waiting.';
const TURNED_AWAY = 'The other player\'s page closed the connection. Its match may have two players already.';
const NEVER_BEGAN = 'That match never began. Host a new one.';
const OTHER_TAB = 'You are hosting a match in another tab.';

let engine: Host;
let role: 'host' | 'guest' | null = null;
let code = '';
let life = 0; // one hosting or joining, from its start until leavePeer
let failure = '';
let toPaste = '';
let awake: WakeLockSentinel | null = null;
let letGo: (() => void) | null = null; // of hosting, which one tab does at a time
let gen = 0; // hosting generation: a takeover is one higher, and the lower host yields
let claimed = 0;
let awaySince = 0; // when the guest lost the host; 0 while they are together
let kept: { journal: string; seed: number; rolls: number; matchId: string; gen: number } | null = null;
let freshKeep = false;
const TAKEOVER_MS = Math.max(3, Number(new URLSearchParams(location.search).get('takeover') ?? 45)) * 1000;
const FOLLOW = 'trenches.follow';

export const peerError = (): string => failure;
export const peerRole = (): 'host' | 'guest' | null => role;
// Copy and paste: the text to send to the other player, "" when there is none.
export const peerPaste = (): string => toPaste;
// The guest may take over once the host has been gone long enough and a copy of the match is kept.
export const peerTakeOverReady = (): boolean => role === 'guest' && !!kept && awaySince > 0 && Date.now() - awaySince >= TAKEOVER_MS;
export const peerFollow = (): boolean => { try { return sessionStorage.getItem(FOLLOW) === '1'; } catch { return false; } };
export function clearPeerFollow(): void { try { sessionStorage.removeItem(FOLLOW); } catch { /* nothing kept */ } }

const words = (e: unknown): string => e instanceof Error ? e.message : String(e);

function begin(as: 'host' | 'guest', matchCode: string): void {
  leavePeer();
  role = as;
  code = matchCode;
}

export function leavePeer(): void {
  life++;
  role = null;
  failure = toPaste = mark = '';
  gen = 0;
  claimed = 0;
  awaySince = 0;
  kept = null;
  freshKeep = false;
  clearInterval(pump);
  meeting?.close();
  meeting = null;
  seen.clear();
  const g = guest, h = hostLink;
  guest = hostLink = null;
  if (g) { clearTimeout(g.timer); g.link.close(); }
  h?.close();
  void awake?.release().catch(() => undefined);
  awake = null;
  letGo?.();
  letGo = null;
}

// The player has left the match of their own will: the page does not go back to it by itself. They still can.
export function leaveHosting(): void { if (role === 'host') setHosting(null); leavePeer(); }

// ---- the host ----

interface Guest { link: PeerLink; id: string; answer: string; replies: ((msg: SignalMsg) => void)[]; fair: FairAgreement | null; inbox: Promise<void>; timer: number; opened: boolean }

// Far more than a player's page sends (a command and its answer at a time). A guest that sends faster is flooding.
const BURST = 200, PER_SECOND = 50;
const SEAT_MS = 30000; // to agree the dice and take a seat, or to take one back

let guest: Guest | null = null;
let meeting: Meeting | null = null;
let byPaste = false;
let pump = 0;
let mark = '';
const seen = new Set<string>(); // offers already answered: one that comes again later is an echo

async function startHost(start: () => Promise<string>, hostingGen = 0): Promise<string> {
  leavePeer();
  let release: (() => void) | null = null;
  for (let i = 0; i < 12 && !release; i++) { release = await takeHosting(); if (!release) await new Promise((r) => setTimeout(r, 250)); }
  if (!release) throw new Error(OTHER_TAB);
  try {
    const answer = await start(), [ok, matchCode] = answer.split('\t');
    if (ok !== 'ok') throw new Error(answer);
    begin('host', matchCode);
    gen = hostingGen;
    letGo = release;
    keep();
    void claim();
    let beat = Date.now();
    pump = window.setInterval(() => {
      // A page in front whose clock has jumped was asleep with the computer.
      if (!document.hidden && Date.now() - beat > ASLEEP_MS) woke();
      beat = Date.now();
      engine.PeerTick();
      drainHost();
      if (Date.now() - claimed > 2000) { claimed = Date.now(); void claim(); }
    }, 400);
    stayAwake();
    return matchCode;
  } catch (e) { release(); throw e; }
}

const ASLEEP_MS = 15000;

// The browser takes the lock back whenever the page is hidden, so it is asked for again each time the page is shown.
function stayAwake(): void {
  const now = life;
  if (role !== 'host' || document.hidden || (awake && !awake.released)) return;
  void navigator.wakeLock?.request('screen').then((lock) => { if (life === now) awake = lock; else void lock.release(); }).catch(() => undefined);
}

// Back from a sleep or on a new network: the guest looks for this page at the services, so be there again at once.
function woke(): void { if (role === 'host' && !guest?.link.isOpen) meeting?.redial(); }

export async function hostMatch(scenario: string, map: string, roster: string, paste: boolean, limitDucats = 0, limitGlory = 0): Promise<string> {
  const matchCode = await startHost(() => engine.PeerHostStart(scenario, map, roster, roster ? limitDucats : 0, roster ? limitGlory : 0));
  byPaste = paste;
  if (paste) await offerPaste(); else await listen();
  return matchCode;
}

// Goes on with the match this page hosted before it was closed.
export async function rehostMatch(seat: Rejoin): Promise<string> {
  const saved = await loadPeer(seat.code);
  if (!saved) throw new Error(NEVER_BEGAN);
  // A second tab of this browser must fail before any probe that could look like a join. A closed host may keep the
  // lock for a moment, so a takeover waits briefly; a second tab still hears the refusal.
  let held: (() => void) | null = null;
  for (let i = 0; i < 12 && !held; i++) { held = await takeHosting(); if (!held) await new Promise((r) => setTimeout(r, 250)); }
  if (!held) throw new Error(OTHER_TAB);
  held();
  // The first host, coming back, looks for a page that already took over. A later host (gen > 0) restores and claims.
  if ((saved.gen ?? 0) === 0 && await someoneHosts(seat.code)) {
    storeSeat({ ...seat, server: 'peer://guest' });
    setHosting(null);
    return rejoinMatch({ ...seat, server: 'peer://guest' } as Rejoin);
  }
  const matchCode = await startHost(() => engine.PeerHostRestore(saved.journal, saved.seed, saved.rolls, seat.code, seat.matchId, seat.seat, saved.token ?? seat.token), saved.gen ?? 0);
  byPaste = false;
  void keepListening();
  void claim();
  return matchCode;
}

// True when this page was closed or reloaded while it hosted the match of this seat.
export const wasHosting = (seat: { server: string; matchId: string } | null): boolean => !!seat && seat.server.startsWith('peer://host') && isHosting(seat.matchId);

export const neverBegan = (problem: string): boolean => problem === NEVER_BEGAN;

async function listen(): Promise<void> {
  const now = life;
  const m = await Meeting.open(code, 'host', (msg, reply) => {
    if (life !== now) return;
    if (msg.t === 'claim') { if (msg.gen > gen) void yieldHosting(); return; }
    void onOffer(msg, reply);
  });
  if (life === now && !meeting) { meeting = m; void claim(); } else m.close();
}

async function claim(): Promise<void> {
  if (role !== 'host' || !meeting) return;
  await meeting.send({ t: 'claim', gen }).catch(() => undefined);
}

// Looks for a page already hosting this code. Used when a former host comes back, so it does not start a second match.
async function someoneHosts(matchCode: string): Promise<boolean> {
  const id = crypto.randomUUID();
  const link = new PeerLink();
  let found = false;
  let m: Meeting | null = null;
  try {
    m = await Meeting.open(matchCode, 'guest', (msg) => {
      if (msg.t === 'claim') found = true;
      if (msg.t !== 'answer' || msg.id !== id) return;
      found = true;
      void link.accept(msg.sdp).catch(() => undefined);
    });
    const sdp = await link.offer();
    const until = Date.now() + 4000;
    while (!found && Date.now() < until) {
      await m.send({ t: 'offer', id, sdp });
      await new Promise((r) => setTimeout(r, 400));
    }
    return found || link.isOpen;
  } catch { return false; }
  finally { link.close(); m?.close(); }
}

async function yieldHosting(): Promise<void> {
  const seat = savedSeat();
  if (!seat || role !== 'host') return;
  storeSeat({ ...seat, server: 'peer://guest' });
  setHosting(null);
  try { sessionStorage.setItem(FOLLOW, '1'); } catch { /* the menu still offers Rejoin */ }
  leavePeer();
  location.reload();
}

// In a match that has begun, a guest that dropped finds the way back here.
async function keepListening(): Promise<void> {
  const now = life;
  while (life === now && !meeting) await listen().catch(() => undefined);
}

async function onOffer(msg: SignalMsg, reply: (msg: SignalMsg) => void): Promise<void> {
  if (msg.t !== 'offer') return;
  if (guest?.id === msg.id) {
    if (guest.answer) reply({ t: 'answer', id: msg.id, sdp: guest.answer }); else guest.replies.push(reply);
    return;
  }
  // One guest at a time: a connection that stands is never replaced from outside.
  if (guest?.link.isOpen || seen.has(msg.id)) return;
  seen.add(msg.id);
  const g = newGuest(msg.id);
  g.replies.push(reply);
  try {
    g.answer = await g.link.answer(msg.sdp);
    if (guest === g) for (const r of g.replies) r({ t: 'answer', id: g.id, sdp: g.answer });
  } catch { drop(g); }
}

function newGuest(id: string): Guest {
  if (guest) drop(guest);
  const g: Guest = { link: new PeerLink(), id, answer: '', replies: [], fair: null, inbox: Promise.resolve(), timer: 0, opened: false };
  guest = g;
  // A browser may hand over a message before it says the channel is open: it waits for that, and for this side's own seed.
  let ready!: (go: void | Promise<void>) => void;
  g.inbox = new Promise<void>((r) => { ready = r; });
  g.link.onOpen = () => {
    g.opened = true;
    engine.PeerGuestOpen();
    // The dice are agreed with the guest that comes to join, never again in a match that has begun.
    ready(engine.PeerWaiting() ? FairAgreement.begin(true, (text) => g.link.send(text)).then((fair) => { g.fair = fair; }) : sendKeep(g));
    g.timer = window.setTimeout(() => { if (!engine.PeerGuestSeated()) drop(g); }, SEAT_MS);
  };
  // In order, one at a time: checking a seed takes a moment and the join is right behind it.
  let allowed = BURST, counted = performance.now();
  g.link.onMessage = (text) => {
    const now = performance.now();
    allowed = Math.min(BURST, allowed + (now - counted) / 1000 * PER_SECOND) - 1;
    counted = now;
    if (allowed < 0) { drop(g); return; } // before anything is read or queued
    g.inbox = g.inbox.then(() => guest === g ? fromGuest(g, text) : undefined).catch(() => drop(g));
  };
  g.link.onClose = () => drop(g);
  return g;
}

async function fromGuest(g: Guest, text: string): Promise<void> {
  const fair = asFair(text);
  if (fair) {
    const seed = g.fair ? await g.fair.take(fair) : undefined;
    if (guest !== g) return;
    if (seed === undefined || (seed !== null && !engine.PeerUseSeed(seed))) drop(g);
    return;
  }
  if (!engine.PeerGuestReceive(text)) { drop(g); return; }
  drainHost();
}

// The guest is gone, or is sent away: the match waits for another connection.
function drop(g: Guest): void {
  if (guest !== g) return;
  guest = null;
  clearTimeout(g.timer);
  g.link.close();
  engine.PeerGuestGone();
  if (!byPaste) return;
  if (!engine.PeerWaiting()) void keepListening();
  else if (g.opened) void offerPaste().catch((e) => { failure = words(e); });
  else failure = NAT_FAIL;
}

// Copy and paste: a new text for the other player, answered by one reply.
async function offerPaste(): Promise<void> {
  const g = newGuest('');
  toPaste = '';
  const sdp = await g.link.offer();
  if (guest === g) toPaste = writePaste(code, 'offer', sdp);
}

export async function takeReply(text: string): Promise<void> {
  const reply = readPaste(text, 'answer');
  if (!guest || readCode(reply.code) !== code) throw new Error('That reply is for another match.');
  await guest.link.accept(reply.sdp).catch(() => { throw new Error('That reply is not for the text shown here.'); });
}

// Keeps the match as it now stands and sends what the engine has for the guest, in that order: a host that dies between
// the two must never come back to a match that is behind what the guest has seen.
let sending: Promise<void> = Promise.resolve();
export function drainHost(): void {
  if (role !== 'host') return;
  keep();
  const text = engine.PeerDrainGuest(), g = guest;
  if (!g || (!text && !freshKeep)) return;
  sending = sending.then(peerKept).then(() => {
    try {
      if (freshKeep) { sendKeep(g); freshKeep = false; }
      if (!text) return;
      for (const line of text.split('\n')) {
        if (guest !== g) return;
        if (line === 'close') drop(g); else if (line) g.link.send(line);
      }
    } catch { drop(g); }
  }).catch(() => undefined);
}

// The guest takes the match over from its kept copy. The page reloads as the host; the old host, if it returns, joins as the guest.
export async function takeOverHosting(): Promise<void> {
  const seat = savedSeat();
  const saved = seat ? await loadPeer(seat.code) : kept;
  if (!seat || !saved?.journal) throw new Error('This page has no copy of the match to host.');
  try {
    await reach(false);
    return; // the host answered: stay the guest
  } catch { /* still gone: take the match */ }
  const next = (saved.gen ?? kept?.gen ?? 0) + 1;
  await savePeerNow({ code: seat.code, journal: saved.journal, seed: saved.seed, rolls: saved.rolls, token: seat.token, gen: next, matchId: seat.matchId });
  const hostSeat = { ...seat, server: 'peer://host' };
  storeSeat(hostSeat);
  setHosting(seat.matchId);
  await engine.OnlineLeave();
  leavePeer();
  // Host at once, without a reload: the old host must find this page already listening.
  await rehostMatch(hostSeat);
}

function keep(): void {
  const text = engine.PeerSnapshot(mark);
  if (!text) return;
  if (text === 'over') { if (mark) { forgetPeer(); setHosting(null); } mark = ''; return; }
  const snap = JSON.parse(text) as { mark: string; journal: string; seed: number; rolls: number };
  mark = snap.mark;
  const seat = savedSeat();
  savePeer({ code, journal: snap.journal, seed: snap.seed, rolls: snap.rolls, token: seat?.code === code ? seat.token : undefined, gen, matchId: seat?.matchId });
  kept = { journal: snap.journal, seed: snap.seed, rolls: snap.rolls, matchId: seat?.matchId ?? kept?.matchId ?? '', gen };
  freshKeep = true;
  if (seat?.code === code) setHosting(seat.matchId);
}

function sendKeep(g: Guest | null): void {
  if (!g || !kept?.journal || !kept.matchId) return;
  try { g.link.send(JSON.stringify({ peer: 1, t: 'keep', journal: kept.journal, seed: kept.seed, rolls: kept.rolls, matchId: kept.matchId, gen: kept.gen })); }
  catch { drop(g); }
}

// ---- the guest ----

let hostLink: PeerLink | null = null;
let reaching: Promise<void> | null = null;

const FIND_MS = 15000, CONNECT_MS = 15000, AGREE_MS = 15000;

export async function joinMatch(typed: string, roster: string): Promise<string> {
  const matchCode = readCode(typed);
  if (!matchCode) throw new Error('A match code has 12 letters and digits.');
  begin('guest', matchCode);
  await reach(true);
  return started(await engine.PeerGuestStart(roster, matchCode));
}

export async function rejoinMatch(seat: Rejoin): Promise<string> {
  begin('guest', seat.code);
  await reach(false);
  return started(await engine.PeerGuestRejoin(seat.code, seat.matchId, seat.seat, seat.token));
}

// Answers at once with the text to send back (peerPaste); the match is joined when the host has pasted it.
export async function joinByPaste(text: string, roster: string): Promise<string> {
  const offer = readPaste(text, 'offer');
  begin('guest', readCode(offer.code)!);
  const now = life;
  const link = new PeerLink(true);
  const ready = wire(link, true, 10 * 60 * 1000, () => NAT_FAIL);
  void ready.then(async () => { started(await engine.PeerGuestStart(roster, code)); }).catch((e) => { if (life === now) failure = words(e); });
  toPaste = writePaste(code, 'answer', await link.answer(offer.sdp).catch(() => { throw new Error('That text cannot be used. Ask the host for a new one.'); }));
  return code;
}

function started(answer: string): string {
  const [ok, matchCode] = answer.split('\t');
  if (ok !== 'ok') throw new Error(answer);
  return matchCode;
}

// Finds the host by the code and opens a new connection to it.
async function reach(agree: boolean): Promise<void> {
  const now = life;
  const id = crypto.randomUUID();
  const link = new PeerLink();
  let found = false;
  let timer = 0;
  let m: Meeting | null = null;
  try {
    m = await Meeting.open(code, 'guest', (msg) => {
      if (msg.t !== 'answer' || msg.id !== id || found) return;
      found = true;
      void link.accept(msg.sdp).catch(() => undefined);
    });
    const sdp = await link.offer();
    if (life !== now) throw new Error(TURNED_AWAY);
    const ready = wire(link, agree, FIND_MS, () => found ? '' : NOBODY);
    // Again and again until it is heard: the host may be on a service that is only now coming up.
    const say = (): void => { if (!found) void m?.send({ t: 'offer', id, sdp }); };
    say();
    timer = window.setInterval(say, 2000);
    await ready;
  } catch (e) {
    if (hostLink === link) hostLink = null;
    link.close();
    throw e;
  } finally {
    clearInterval(timer);
    m?.close();
  }
}

// Resolves once the link is open and, for a new match, the dice are agreed. late says why it is given up after ms, or ""
// to allow the connection itself some more time.
function wire(link: PeerLink, agree: boolean, ms: number, late: () => string): Promise<void> {
  hostLink?.close();
  hostLink = link;
  return new Promise((resolve, reject) => {
    let fair: FairAgreement | null = null;
    // As the host's: a message that comes before the channel is said to be open waits for it.
    let ready!: (go: void | Promise<void>) => void;
    let inbox: Promise<unknown> = new Promise<void>((r) => { ready = r; });
    let opened = false;
    const fail = (why: string): void => {
      clearTimeout(timer);
      reject(new Error(why));
      link.close();
      if (hostLink === link) { hostLink = null; engine.PeerClosed(); }
    };
    let timer = window.setTimeout(() => {
      const why = late();
      if (why) fail(why); else timer = window.setTimeout(() => fail(NAT_FAIL), CONNECT_MS);
    }, ms);
    link.onOpen = () => {
      opened = true;
      clearTimeout(timer);
      if (!agree) { ready(); resolve(); return; }
      timer = window.setTimeout(() => fail(TURNED_AWAY), AGREE_MS);
      ready(FairAgreement.begin(false, (text) => link.send(text)).then((f) => { fair = f; }));
    };
    link.onMessage = (text) => {
      inbox = inbox.then(async () => {
        if (hostLink !== link) return;
        const m = asFair(text);
        if (!m) { engine.PeerDeliver(text); awaySince = 0; return; }
        const copy = asKeep(m);
        if (copy) {
          kept = { journal: copy.journal, seed: copy.seed, rolls: copy.rolls, matchId: copy.matchId, gen: copy.gen };
          savePeer({ code, journal: copy.journal, seed: copy.seed, rolls: copy.rolls, token: savedSeat()?.token, gen: copy.gen, matchId: copy.matchId });
          awaySince = 0;
          return;
        }
        if (fair?.done) return;
        if (!fair) throw new Error('The dice could not be agreed.');
        if (await fair.take(m) !== null) { clearTimeout(timer); resolve(); }
      }).catch((e) => fail(words(e)));
    };
    link.onClose = () => {
      if (opened && role === 'guest' && awaySince === 0) awaySince = Date.now();
      fail(opened ? TURNED_AWAY : NAT_FAIL);
    };
  });
}

// ---- the page's side of the guest engine's socket (ChannelSocket) ----

export function installPeer(host: Host): void {
  engine = host;
  window.addEventListener('online', woke);
  document.addEventListener('visibilitychange', () => { if (!document.hidden) { stayAwake(); woke(); } });
  window.addEventListener('pagehide', (e) => { if (!e.persisted) { guest?.link.hangUp(); hostLink?.hangUp(); } });
  Object.assign(globalThis, {
    trenchPeerSend: (json: string) => { hostLink?.send(json); },
    trenchPeerClose: () => { const link = hostLink; hostLink = null; if (role === 'guest' && awaySince === 0) awaySince = Date.now(); link?.close(); },
    // Joining has made the connection already; after a drop the engine asks for a new one.
    trenchPeerOpen: async () => {
      if (hostLink?.isOpen) { awaySince = 0; return; }
      if (role !== 'guest') throw new Error(TURNED_AWAY);
      if (awaySince === 0) awaySince = Date.now();
      await (reaching ??= reach(false).finally(() => { reaching = null; }));
      awaySince = 0;
    },
  });
}
