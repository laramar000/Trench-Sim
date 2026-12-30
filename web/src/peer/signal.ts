// Signalling: introduce two pages so WebRTC can start. Two free no-account backends, then copy-and-paste.
import { eventOk, makeKeys, signEvent, type NostrEvent, type NostrKeys } from './nostr';

export type SignalMsg =
  | { t: 'offer'; sdp: string }
  | { t: 'answer'; sdp: string }
  | { t: 'ice'; candidate: RTCIceCandidateInit }
  | { t: 'hello' };

export type PasteBlob = { v: 1; code: string; type: 'offer' | 'answer'; sdp: string };

export interface Signalling {
  readonly name: string;
  host(code: string, onGuest: () => void, onMsg: (msg: SignalMsg) => void): Promise<void>;
  join(code: string, onMsg: (msg: SignalMsg) => void): Promise<void>;
  send(msg: SignalMsg): Promise<void>;
  close(): void;
}

const ROOM = (code: string) => `trenches-${code.toUpperCase()}`;

// PeerJS public cloud: no account, one well-known host. Used as the first try.
export class PeerJsSignalling implements Signalling {
  readonly name = 'PeerJS';
  private ws: WebSocket | null = null;
  private id = '';
  private dest = '';
  private onMsg: ((msg: SignalMsg) => void) | null = null;
  private onGuest: (() => void) | null = null;
  private opened: Promise<void> = Promise.resolve();

  async host(code: string, onGuest: () => void, onMsg: (msg: SignalMsg) => void): Promise<void> {
    this.onGuest = onGuest;
    this.onMsg = onMsg;
    this.id = ROOM(code) + '-host';
    this.dest = ROOM(code) + '-guest';
    await this.connect(this.id);
  }

  async join(code: string, onMsg: (msg: SignalMsg) => void): Promise<void> {
    this.onMsg = onMsg;
    this.id = ROOM(code) + '-guest';
    this.dest = ROOM(code) + '-host';
    await this.connect(this.id);
  }

  async send(msg: SignalMsg): Promise<void> {
    await this.opened;
    if (!this.ws || this.ws.readyState !== WebSocket.OPEN) throw new Error('The signalling service is not connected.');
    const type = msg.t === 'offer' ? 'OFFER' : msg.t === 'answer' ? 'ANSWER' : msg.t === 'ice' ? 'CANDIDATE' : 'OFFER';
    const payload = msg.t === 'offer' ? { type: 'data', connectionId: 'trench', label: 'trench', reliable: true, serialization: 'json', sdp: { type: 'offer', sdp: msg.sdp } }
      : msg.t === 'answer' ? { type: 'data', connectionId: 'trench', sdp: { type: 'answer', sdp: msg.sdp } }
      : msg.t === 'ice' ? { type: 'data', connectionId: 'trench', candidate: msg.candidate }
      : { hello: true };
    this.ws.send(JSON.stringify({ type, dst: this.dest, payload }));
  }

  close(): void {
    try { this.ws?.close(); } catch { /* gone */ }
    this.ws = null;
  }

  private connect(id: string): Promise<void> {
    this.close();
    const token = Math.random().toString(36).slice(2);
    this.opened = new Promise((resolve, reject) => {
      const ws = new WebSocket(`wss://0.peerjs.com/peerjs?key=peerjs&id=${encodeURIComponent(id)}&token=${token}`);
      this.ws = ws;
      const timer = setTimeout(() => { ws.close(); reject(new Error('PeerJS did not answer.')); }, 8000);
      ws.onmessage = (e) => {
        let data: { type?: string; payload?: SignalMsg; src?: string };
        try { data = JSON.parse(String(e.data)); } catch { return; }
        if (data.type === 'OPEN') { clearTimeout(timer); resolve(); return; }
        if (data.type === 'ERROR') { clearTimeout(timer); reject(new Error('PeerJS refused the connection.')); return; }
        const payload = data.payload as { type?: string; sdp?: string | { sdp?: string }; candidate?: RTCIceCandidateInit | string; hello?: boolean; t?: string } | undefined;
        const sdp = typeof payload?.sdp === 'string' ? payload.sdp : payload?.sdp?.sdp;
        const candidate = typeof payload?.candidate === 'string' ? { candidate: payload.candidate } : payload?.candidate;
        if (data.type === 'OFFER' && sdp) { this.onGuest?.(); this.onMsg?.({ t: 'offer', sdp }); return; }
        if (data.type === 'ANSWER' && sdp) { this.onMsg?.({ t: 'answer', sdp }); return; }
        if (data.type === 'CANDIDATE' && candidate) { this.onMsg?.({ t: 'ice', candidate }); return; }
        if (payload && 't' in payload && payload.t) this.onMsg?.(payload as SignalMsg);
      };
      ws.onerror = () => { clearTimeout(timer); reject(new Error('Could not reach PeerJS.')); };
    });
    const beat = setInterval(() => { if (this.ws?.readyState === WebSocket.OPEN) this.ws.send(JSON.stringify({ type: 'HEARTBEAT' })); }, 5000);
    this.ws!.addEventListener('close', () => clearInterval(beat));
    return this.opened;
  }
}

// Public Nostr relays: no account. A throwaway key signs each event; relays drop unsigned ones.
const RELAYS = ['wss://relay.damus.io', 'wss://nos.lol', 'wss://relay.primal.net'];

export class NostrSignalling implements Signalling {
  readonly name = 'Nostr';
  private sockets: WebSocket[] = [];
  private onMsg: ((msg: SignalMsg) => void) | null = null;
  private onGuest: (() => void) | null = null;
  private code = '';
  private role: 'host' | 'guest' = 'host';
  private seen = new Set<string>();
  private keys: NostrKeys = makeKeys();
  private authed = new Set<WebSocket>();

  async host(code: string, onGuest: () => void, onMsg: (msg: SignalMsg) => void): Promise<void> {
    this.role = 'host';
    this.code = code.toUpperCase();
    this.onGuest = onGuest;
    this.onMsg = onMsg;
    this.keys = makeKeys();
    await this.open();
  }

  async join(code: string, onMsg: (msg: SignalMsg) => void): Promise<void> {
    this.role = 'guest';
    this.code = code.toUpperCase();
    this.onMsg = onMsg;
    this.keys = makeKeys();
    await this.open();
    await this.send({ t: 'hello' });
  }

  async send(msg: SignalMsg): Promise<void> {
    const event = signEvent(this.keys, 25050, [['t', ROOM(this.code)], ['r', this.role]], JSON.stringify(msg));
    const wire = JSON.stringify(['EVENT', event]);
    let sent = 0;
    for (const ws of this.sockets) if (ws.readyState === WebSocket.OPEN) { ws.send(wire); sent++; }
    if (!sent) throw new Error('No Nostr relay is connected.');
  }

  close(): void {
    for (const ws of this.sockets) try { ws.close(); } catch { /* gone */ }
    this.sockets = [];
    this.authed.clear();
  }

  private listen(ws: WebSocket): void {
    ws.send(JSON.stringify(['REQ', 'trenches', { kinds: [25050], '#t': [ROOM(this.code)], since: Math.floor(Date.now() / 1000) - 30 }]));
  }

  private async open(): Promise<void> {
    this.close();
    const opened: WebSocket[] = [];
    await Promise.all(RELAYS.map((url) => new Promise<void>((resolve) => {
      try {
        const ws = new WebSocket(url);
        const timer = setTimeout(() => { try { ws.close(); } catch { /* */ } resolve(); }, 6000);
        ws.onopen = () => {
          clearTimeout(timer);
          this.listen(ws);
          opened.push(ws);
          resolve();
        };
        ws.onerror = () => { clearTimeout(timer); resolve(); };
        ws.onmessage = (e) => this.hear(ws, url, String(e.data));
      } catch { resolve(); }
    })));
    this.sockets = opened;
    if (!opened.length) throw new Error('Could not reach a Nostr relay.');
  }

  private hear(ws: WebSocket, url: string, raw: string): void {
    try {
      const data = JSON.parse(raw) as unknown[];
      if (data[0] === 'AUTH' && typeof data[1] === 'string') {
        const auth = signEvent(this.keys, 22242, [['relay', url], ['challenge', data[1]]], '');
        ws.send(JSON.stringify(['AUTH', auth]));
        this.authed.add(ws);
        this.listen(ws);
        return;
      }
      if (data[0] !== 'EVENT' || !data[2] || typeof data[2] !== 'object') return;
      const ev = data[2] as NostrEvent;
      if (!ev.content || !eventOk(ev) || this.seen.has(ev.id)) return;
      this.seen.add(ev.id);
      const from = ev.tags?.find((t) => t[0] === 'r')?.[1];
      if (from === this.role) return;
      const msg = JSON.parse(ev.content) as SignalMsg;
      if (msg.t === 'hello') this.onGuest?.();
      else this.onMsg?.(msg);
    } catch { /* ignore a bad relay frame */ }
  }
}

// Copy-and-paste: the host shows an offer, the guest pastes it and shows an answer, the host pastes that.
export class ManualSignalling implements Signalling {
  readonly name = 'Copy and paste';
  onLocal: ((text: string) => void) | null = null;
  private onMsg: ((msg: SignalMsg) => void) | null = null;
  private code = '';

  async host(code: string, _onGuest: () => void, onMsg: (msg: SignalMsg) => void): Promise<void> {
    this.code = code.toUpperCase();
    this.onMsg = onMsg;
  }

  async join(code: string, onMsg: (msg: SignalMsg) => void): Promise<void> {
    this.code = code.toUpperCase();
    this.onMsg = onMsg;
  }

  async send(msg: SignalMsg): Promise<void> {
    if (msg.t !== 'offer' && msg.t !== 'answer') return;
    const blob: PasteBlob = { v: 1, code: this.code, type: msg.t, sdp: msg.sdp };
    this.onLocal?.(btoa(unescape(encodeURIComponent(JSON.stringify(blob)))));
  }

  close(): void { /* nothing */ }

  takeRemote(text: string): PasteBlob {
    const blob = readPaste(text);
    this.onMsg?.({ t: blob.type, sdp: blob.sdp });
    return blob;
  }
}

export function readPaste(text: string): PasteBlob {
  try {
    const json = decodeURIComponent(escape(atob(text.trim())));
    const blob = JSON.parse(json) as PasteBlob;
    if (blob?.v !== 1 || (blob.type !== 'offer' && blob.type !== 'answer') || !blob.sdp || !blob.code) throw new Error('bad');
    return blob;
  } catch {
    throw new Error('That text is not a Trenches connection.');
  }
}

export function forcedSignal(): 'nostr' | 'paste' | '' {
  try {
    const q = new URLSearchParams(location.search).get('signal');
    return q === 'nostr' || q === 'paste' ? q : '';
  } catch { return ''; }
}

export async function openSignalling(code: string, role: 'host' | 'guest', onGuest: () => void, onMsg: (msg: SignalMsg) => void): Promise<Signalling> {
  const force = forcedSignal();
  const tries: Signalling[] = force === 'nostr' ? [new NostrSignalling()] : [new PeerJsSignalling(), new NostrSignalling()];
  let last = 'Could not introduce the two pages. Use copy and paste, or try again.';
  for (const s of tries) {
    try {
      if (role === 'host') await s.host(code, onGuest, onMsg);
      else await s.join(code, onMsg);
      return s;
    } catch (e) {
      last = e instanceof Error ? e.message : String(e);
      s.close();
    }
  }
  throw new Error(last.includes('copy and paste') ? last : `${last} Use copy and paste, or try again.`);
}
