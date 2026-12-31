import type { Host } from '../host';
import { combinedSeed, commitMatches, hashSeed, isFair, randomSeed } from './fair';
import { PeerLink, NAT_FAIL } from './rtc';
import { ManualSignalling, openSignalling, readPaste, type SignalMsg, type Signalling } from './signal';
import { loadPeer, savePeer } from './store';

export { NAT_FAIL };

type HostFns = Host & {
  PeerHostStart(scenario: string, map: string, roster: string, limitDucats: number, limitGlory: number): Promise<string>;
  PeerHostRestore(journal: string, seed: number, rolls: number, code: string, matchId: string, seat: string, token: string): Promise<string>;
  PeerGuestStart(roster: string, code: string): Promise<string>;
  PeerGuestRejoin(code: string, matchId: string, seat: string, token: string): Promise<string>;
  PeerUseSeed(seed: number, rolls: number): void;
  PeerGuestReceive(json: string): string;
  PeerDrainGuest(): string;
  PeerGuestGone(): string;
  PeerTick(): string;
  PeerSnapshot(): string;
  PeerDeliver(json: string): void;
  PeerClosed(): void;
};

let host: HostFns | null = null;
let link: PeerLink | null = null;
let signalling: Signalling | null = null;
let role: 'host' | 'guest' | null = null;
let pumping = 0;
let hostSeed = '';
let guestSeed = '';
let hostHash = '';
let guestHash = '';
let diceReady = false;
let fairWait: (() => void) | null = null;
let lastError = '';
let manualBlob = '';
let manual = false;
export function peerError(): string { return lastError; }
export function peerBlob(): string { return manualBlob; }
export function pasteCode(text: string): string { return readPaste(text).code; }

export function bindHost(h: Host): void { host = h as HostFns; }

export function isPhone(): boolean {
  return window.matchMedia('(pointer: coarse)').matches || /Mobi|Android/i.test(navigator.userAgent);
}

function sendGuestLines(text: string): void {
  for (const line of text.split('\n').filter(Boolean)) {
    if (line === 'close') { link?.close(); continue; }
    link?.send(line);
  }
}

function persistHost(): void {
  if (!host || role !== 'host') return;
  try {
    const snap = JSON.parse(host.PeerSnapshot() || '{}') as { journal?: string; seed?: number; rolls?: number; code?: string };
    if (snap.code && snap.journal) void savePeer({ role: 'host', code: snap.code, journal: snap.journal, seed: snap.seed, rolls: snap.rolls });
  } catch { /* snapshot empty before the match starts */ }
}

async function handshake(asHost: boolean): Promise<void> {
  diceReady = false;
  const done = new Promise<void>((resolve, reject) => {
    const timer = setTimeout(() => reject(new Error('The dice agreement timed out.')), 15000);
    fairWait = () => { clearTimeout(timer); resolve(); };
  });
  if (link?.channel?.readyState === 'open') link.send(JSON.stringify({ peer: 1, t: 'commit', hash: asHost ? hostHash : guestHash }));
  await done;
}

async function onFair(msg: { t: string; hash?: string; seed?: string }, asHost: boolean): Promise<void> {
    if (msg.t === 'commit' && msg.hash) {
    if (asHost) guestHash = msg.hash;
    else hostHash = msg.hash;
    // Reveal only after both commits are in, so neither side sees a seed before committing.
    if (hostHash && guestHash) link!.send(JSON.stringify({ peer: 1, t: 'reveal', seed: asHost ? hostSeed : guestSeed }));
  } else if (msg.t === 'reveal' && msg.seed) {
    if (asHost) {
      guestSeed = msg.seed;
      if (!(await commitMatches(guestHash, guestSeed))) throw new Error('The other player\'s dice seed did not match its hash.');
    } else {
      hostSeed = msg.seed;
      if (!(await commitMatches(hostHash, hostSeed))) throw new Error('The host\'s dice seed did not match its hash.');
    }
    if (hostSeed && guestSeed && host && asHost) {
      const seed = await combinedSeed(hostSeed, guestSeed);
      host.PeerUseSeed(seed, 0);
      diceReady = true;
      fairWait?.();
    } else if (hostSeed && guestSeed && !asHost) {
      diceReady = true;
      fairWait?.();
    }
  }
}

function attachChannel(asHost: boolean): void {
  if (!link || !host) return;
  link.onOpen = () => {
    if (!diceReady && (hostHash || guestHash)) {
      link!.send(JSON.stringify({ peer: 1, t: 'commit', hash: asHost ? hostHash : guestHash }));
    }
  };
  link.onMessage = (text) => {
    const fair = isFair(text);
    if (fair) { void onFair(fair, asHost); return; }
    if (asHost) {
      sendGuestLines(host!.PeerGuestReceive(text));
      persistHost();
    } else {
      host!.PeerDeliver(text);
    }
  };
  link.onClose = () => {
    if (asHost) sendGuestLines(host!.PeerGuestGone());
    else host!.PeerClosed();
  };
}

function startPump(): void {
  stopPump();
  pumping = window.setInterval(() => {
    if (!host || role !== 'host') return;
    sendGuestLines(host.PeerTick());
    sendGuestLines(host.PeerDrainGuest());
    persistHost();
  }, 400);
}

function stopPump(): void {
  if (pumping) { clearInterval(pumping); pumping = 0; }
}

async function makeLink(code: string, asHost: boolean, paste?: ManualSignalling): Promise<void> {
  role = asHost ? 'host' : 'guest';
  manual = !!paste;
  manualBlob = '';
  const pending: SignalMsg[] = [];
  const onMsg = (msg: SignalMsg) => { if (link) void link.hear(msg); else pending.push(msg); };
  signalling = paste ?? await openSignalling(code, asHost ? 'host' : 'guest', () => { void link?.start(); }, onMsg);
  if (paste) {
    paste.onLocal = (text) => { manualBlob = text; };
    if (asHost) await paste.host(code, () => {}, onMsg);
    else await paste.join(code, onMsg);
  }
  const offerer = paste ? asHost : !asHost;
  link = new PeerLink(signalling, asHost ? 'host' : 'guest', { trickle: !paste, offerer });
  attachChannel(asHost);
  for (const msg of pending) void link.hear(msg);
  if (offerer) await link.start();
}

async function waitLinked(asHost: boolean): Promise<void> {
  if (!link) throw new Error('The connection to the other player is not open.');
  await link.waitOpen(asHost || manual ? 10 * 60 * 1000 : 25000);
}

export async function hostMatch(scenario: string, map: string, roster: string, restore?: { journal: string; seed: number; rolls: number; code: string; matchId: string; seat: string; token: string }, paste = false, limitDucats = 700, limitGlory = 0): Promise<string> {
  if (!host) throw new Error('The rules engine is not ready.');
  lastError = '';
  const started = restore
    ? await host.PeerHostRestore(restore.journal, restore.seed, restore.rolls, restore.code, restore.matchId, restore.seat, restore.token)
    : await host.PeerHostStart(scenario, map, roster, roster ? limitDucats : 0, roster ? limitGlory : 0);
  const [ok, code] = started.split('\t');
  if (ok !== 'ok') throw new Error(started);
  persistHost();
  try {
    await navigator.wakeLock?.request('screen');
  } catch { /* optional */ }
  if (!restore) {
    hostSeed = randomSeed();
    hostHash = await hashSeed(hostSeed);
  }
  await makeLink(code, true, paste ? new ManualSignalling() : undefined);
  void waitLinked(true).then(async () => {
    if (!restore) await handshake(true);
    else if (restore.seed) host!.PeerUseSeed(restore.seed, restore.rolls);
    startPump();
  }).catch((e) => { lastError = e instanceof Error ? e.message : String(e); console.warn(e); });
  return code;
}

export async function joinMatch(code: string, roster: string, rejoin?: { matchId: string; seat: string; token: string }, paste?: string): Promise<string> {
  if (!host) throw new Error('The rules engine is not ready.');
  lastError = '';
  if (!rejoin) {
    guestSeed = randomSeed();
    guestHash = await hashSeed(guestSeed);
  }
  const hand = paste ? new ManualSignalling() : undefined;
  const offer = paste ? readPaste(paste) : null;
  if (offer && offer.type !== 'offer') throw new Error('Paste the host\'s text first.');
  const room = offer?.code ?? code;
  await makeLink(room, false, hand);
  if (hand && offer) {
    hand.takeRemote(paste!);
    await waitBlob();
    void finishGuest(room, roster, rejoin);
    return room;
  }
  await waitLinked(false);
  return enterGuest(room, roster, rejoin);
}

async function waitBlob(): Promise<void> {
  const until = Date.now() + 30000;
  while (!manualBlob && Date.now() < until) await new Promise((r) => setTimeout(r, 50));
  if (!manualBlob) throw new Error('Could not make a reply to paste back.');
}

async function finishGuest(code: string, roster: string, rejoin?: { matchId: string; seat: string; token: string }): Promise<void> {
  try {
    await waitLinked(false);
    await enterGuest(code, roster, rejoin);
  } catch (e) {
    lastError = e instanceof Error ? e.message : String(e);
  }
}

async function enterGuest(code: string, roster: string, rejoin?: { matchId: string; seat: string; token: string }): Promise<string> {
  if (!host) throw new Error('The rules engine is not ready.');
  if (!rejoin) await handshake(false);
  const started = rejoin
    ? await host.PeerGuestRejoin(code, rejoin.matchId, rejoin.seat, rejoin.token)
    : await host.PeerGuestStart(roster, code);
  const [ok, got] = started.split('\t');
  if (ok !== 'ok') throw new Error(started);
  const saved = await loadPeer(code);
  void saved;
  return got;
}

export async function restoreHostIfAny(seat: { code: string; matchId: string; seat: string; token: string; server: string }): Promise<string | null> {
  if (!seat.server.startsWith('peer:')) return null;
  const saved = await loadPeer(seat.code);
  if (!saved?.journal) return null;
  return hostMatch('', '', '', { journal: saved.journal, seed: saved.seed ?? 0, rolls: saved.rolls ?? 0, code: seat.code, matchId: seat.matchId, seat: seat.seat, token: seat.token });
}

export function drainHost(): void {
  if (host && role === 'host') {
    sendGuestLines(host.PeerDrainGuest());
    persistHost();
  }
}

export function leavePeer(): void {
  stopPump();
  link?.close();
  signalling?.close();
  link = null;
  signalling = null;
  role = null;
  manual = false;
  manualBlob = '';
}

export function peerRole(): 'host' | 'guest' | null { return role; }

// The guest engine asks the page to open, send and close the data channel.
export function installPeerBridge(): void {
  const g = globalThis as unknown as {
    trenchPeerSend: (json: string) => void;
    trenchPeerClose: () => void;
    trenchPeerOpen: () => Promise<void>;
  };
  g.trenchPeerSend = (json) => { link?.send(json); };
  g.trenchPeerClose = () => { link?.close(); };
  g.trenchPeerOpen = async () => {
    if (link?.channel?.readyState === 'open') return;
    if (!link) throw new Error('The connection to the host is not open.');
    await link.waitOpen();
  };
}

export function pastePeer(text: string): void {
  if (!(signalling instanceof ManualSignalling)) throw new Error('This match is not using copy and paste.');
  const blob = signalling.takeRemote(text);
  if (blob.type !== 'answer') throw new Error('Paste the opponent\'s reply.');
}
