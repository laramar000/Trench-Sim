// The match this page hosts, kept in IndexedDB so a reload can go on with it. Only the newest: the page keeps one seat too.
const DB = 'trenches-peer';
const STORE = 'matches';

export interface PeerSave { code: string; journal: string; seed: number; rolls: number }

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

export function forgetPeer(): void { write((s) => s.clear()); }

export async function loadPeer(code: string): Promise<PeerSave | null> {
  await writing;
  return withStore<PeerSave | undefined>('readonly', (s) => s.get(code)).then((s) => s ?? null, () => null);
}

// An optional TURN relay of the player's own, set by hand: "turn:host:port user password". Without both it is not used.
export function turnServer(): RTCIceServer | null {
  try {
    const [urls, username, credential] = (localStorage.getItem('trenches.turn') ?? '').trim().split(/\s+/);
    return /^turns?:/.test(urls) && username && credential ? { urls, username, credential } : null;
  } catch { return null; }
}
