// Host journal and guest event log, kept in IndexedDB so a reload can resume.
const DB = 'trenches-peer';
const STORE = 'matches';

export interface PeerSave {
  role: 'host' | 'guest';
  code: string;
  journal?: string;
  seed?: number;
  rolls?: number;
  log?: string;
}

function openDb(): Promise<IDBDatabase> {
  return new Promise((resolve, reject) => {
    const req = indexedDB.open(DB, 1);
    req.onupgradeneeded = () => { req.result.createObjectStore(STORE); };
    req.onsuccess = () => resolve(req.result);
    req.onerror = () => reject(req.error);
  });
}

export async function savePeer(save: PeerSave): Promise<void> {
  try {
    const db = await openDb();
    await new Promise<void>((resolve, reject) => {
      const tx = db.transaction(STORE, 'readwrite');
      tx.objectStore(STORE).put(save, save.code);
      tx.oncomplete = () => resolve();
      tx.onerror = () => reject(tx.error);
    });
    db.close();
  } catch { /* private window: the match still plays, a reload cannot resume */ }
}

export async function loadPeer(code: string): Promise<PeerSave | null> {
  try {
    const db = await openDb();
    const save = await new Promise<PeerSave | null>((resolve, reject) => {
      const tx = db.transaction(STORE, 'readonly');
      const req = tx.objectStore(STORE).get(code);
      req.onsuccess = () => resolve((req.result as PeerSave) ?? null);
      req.onerror = () => reject(req.error);
    });
    db.close();
    return save;
  } catch { return null; }
}

export async function loadLastHost(): Promise<PeerSave | null> {
  try {
    const db = await openDb();
    const all = await new Promise<PeerSave[]>((resolve, reject) => {
      const tx = db.transaction(STORE, 'readonly');
      const req = tx.objectStore(STORE).getAll();
      req.onsuccess = () => resolve((req.result as PeerSave[]) ?? []);
      req.onerror = () => reject(req.error);
    });
    db.close();
    return all.find((s) => s.role === 'host' && s.journal) ?? null;
  } catch { return null; }
}

export async function forgetPeer(code: string): Promise<void> {
  try {
    const db = await openDb();
    await new Promise<void>((resolve, reject) => {
      const tx = db.transaction(STORE, 'readwrite');
      tx.objectStore(STORE).delete(code);
      tx.oncomplete = () => resolve();
      tx.onerror = () => reject(tx.error);
    });
    db.close();
  } catch { /* nothing kept */ }
}

export function turnUrl(): string {
  try { return localStorage.getItem('trenches.turn') ?? ''; } catch { return ''; }
}

export function setTurnUrl(url: string): void {
  try { if (url) localStorage.setItem('trenches.turn', url); else localStorage.removeItem('trenches.turn'); } catch { /* ignore */ }
}
