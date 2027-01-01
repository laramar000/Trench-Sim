// The match this page hosts, kept in IndexedDB so a reload can go on with it. Only the newest: the page keeps one seat too.
const DB = 'trenches-peer';
const STORE = 'matches';

// token opens the host's own seat in this very journal: the seat kept in localStorage can be a step ahead of it.
// gen is the hosting generation: 0 for the first host, one more each time the other player takes over.
export interface PeerSave { code: string; journal: string; seed: number; rolls: number; token?: string; gen?: number; matchId?: string }

async function withStore<T>(mode: IDBTransactionMode, work: (store: IDBObjectStore) => IDBRequest<T>): Promise<T> {
  const db = await new Promise<IDBDatabase>((resolve, reject) => {
    const req = indexedDB.open(DB, 1);
    req.onupgradeneeded = () => { req.result.createObjectStore(STORE); };
    req.onsuccess = () => resolve(req.result);
    req.onerror = () => reject(req.error);
  });
  try {
    return await new Promise<T>((resolve, reject) => {
      const tx = db.transaction(STORE, mode);
      const req = work(tx.objectStore(STORE));
      tx.oncomplete = () => resolve(req.result);
      tx.onerror = tx.onabort = () => reject(tx.error);
    });
  } finally { db.close(); }
}

// One write at a time, in order. A private window may refuse: the match still plays, a reload cannot go on with it.
let writing: Promise<unknown> = Promise.resolve();
function write<T>(work: (store: IDBObjectStore) => IDBRequest<T>): void { writing = writing.then(() => withStore('readwrite', work)).catch(() => undefined); }

export function savePeer(save: PeerSave): void { write((s) => { s.clear(); return s.put(save, save.code); }); }

// The same write, waited for: a takeover or a yield reloads the page and must not lose the copy.
export async function savePeerNow(save: PeerSave): Promise<void> { savePeer(save); await peerKept(); }

// Once all that was given to savePeer is kept. A browser whose storage hangs is waited for once, not at every move.
const HANG_MS = 3000;
let hangs = false;
export async function peerKept(): Promise<void> {
  if (hangs) return;
  let timer = 0;
  await Promise.race([writing, new Promise<void>((r) => { timer = window.setTimeout(() => { hangs = true; r(); }, HANG_MS); })]);
  clearTimeout(timer);
}

export function forgetPeer(): void { write((s) => s.clear()); }

export async function loadPeer(code: string): Promise<PeerSave | null> {
  await writing;
  return withStore<PeerSave | undefined>('readonly', (s) => s.get(code)).then((s) => s ?? null, () => null);
}

// The match this page is hosting right now, until the player leaves it: a page opened with one goes straight back to it.
const LIVE = 'trenches.hosting';
export function setHosting(matchId: string | null): void { try { if (matchId) localStorage.setItem(LIVE, matchId); else localStorage.removeItem(LIVE); } catch { /* not kept: no going straight back */ } }
export function isHosting(matchId: string): boolean { try { return localStorage.getItem(LIVE) === matchId; } catch { return false; } }

// One tab hosts at a time: two would play the same match apart, and each would write over what the other keeps. Null when
// another tab has it, otherwise the way to let go of it (a closed page lets go by itself).
export function takeHosting(): Promise<(() => void) | null> {
  const locks = navigator.locks as LockManager | undefined;
  if (!locks) return Promise.resolve(() => undefined);
  return new Promise((resolve) => {
    void locks.request('trenches-hosting', { ifAvailable: true }, (lock) => {
      if (!lock) { resolve(null); return undefined; }
      return new Promise<void>((done) => resolve(done));
    }).catch(() => resolve(() => undefined));
  });
}

// An optional TURN relay of the player's own, set by hand: "turn:host:port user password". Without both it is not used.
export function turnServer(): RTCIceServer | null {
  try {
    const [urls, username, credential] = (localStorage.getItem('trenches.turn') ?? '').trim().split(/\s+/);
    return /^turns?:/.test(urls) && username && credential ? { urls, username, credential } : null;
  } catch { return null; }
}
