// Signalling: introduce two pages so WebRTC can start. Two free no-account backends, then copy-and-paste.

export type SignalMsg =
  | { t: 'offer'; sdp: string }
  | { t: 'answer'; sdp: string }
  | { t: 'ice'; candidate: RTCIceCandidateInit }
  | { t: 'hello' };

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

// Public Nostr relays: no account. Ephemeral keys, events tagged with the join code.
const RELAYS = ['wss://relay.damus.io', 'wss://nos.lol', 'wss://relay.primal.net'];

export class NostrSignalling implements Signalling {
  readonly name = 'Nostr';
  private sockets: WebSocket[] = [];
  private onMsg: ((msg: SignalMsg) => void) | null = null;
  private onGuest: (() => void) | null = null;
  private code = '';
  private role: 'host' | 'guest' = 'host';
  private seen = new Set<string>();

  async host(code: string, onGuest: () => void, onMsg: (msg: SignalMsg) => void): Promise<void> {
    this.role = 'host';
    this.code = code.toUpperCase();
    this.onGuest = onGuest;
    this.onMsg = onMsg;
    await this.open();
  }

  async join(code: string, onMsg: (msg: SignalMsg) => void): Promise<void> {
    this.role = 'guest';
    this.code = code.toUpperCase();
    this.onMsg = onMsg;
    await this.open();
    await this.send({ t: 'hello' });
  }

  async send(msg: SignalMsg): Promise<void> {
    const event = {
      id: crypto.randomUUID(),
      kind: 25050,
      created_at: Math.floor(Date.now() / 1000),
      tags: [['t', ROOM(this.code)], ['r', this.role]],
      content: JSON.stringify(msg),
      pubkey: 'trenches',
      sig: 'unsigned-ephemeral',
    };
    const wire = JSON.stringify(['EVENT', event]);
    let sent = 0;
    for (const ws of this.sockets) if (ws.readyState === WebSocket.OPEN) { ws.send(wire); sent++; }
    if (!sent) throw new Error('No Nostr relay is connected.');
  }

  close(): void {
    for (const ws of this.sockets) try { ws.close(); } catch { /* gone */ }
    this.sockets = [];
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
          ws.send(JSON.stringify(['REQ', 'trenches', { kinds: [25050], '#t': [ROOM(this.code)], since: Math.floor(Date.now() / 1000) - 30 }]));
          opened.push(ws);
          resolve();
        };
        ws.onerror = () => { clearTimeout(timer); resolve(); };
        ws.onmessage = (e) => this.hear(String(e.data));
      } catch { resolve(); }
    })));
    this.sockets = opened;
    if (!opened.length) throw new Error('Could not reach a Nostr relay.');
  }

  private hear(raw: string): void {
    try {
      const data = JSON.parse(raw) as unknown[];
      if (data[0] !== 'EVENT' || !data[2] || typeof data[2] !== 'object') return;
      const ev = data[2] as { id?: string; content?: string; tags?: string[][] };
      if (!ev.content || (ev.id && this.seen.has(ev.id))) return;
      if (ev.id) this.seen.add(ev.id);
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
  waitRemote: (() => Promise<string>) | null = null;
  private onMsg: ((msg: SignalMsg) => void) | null = null;

  async host(_code: string, _onGuest: () => void, onMsg: (msg: SignalMsg) => void): Promise<void> {
    this.onMsg = onMsg;
  }

  async join(_code: string, onMsg: (msg: SignalMsg) => void): Promise<void> {
    this.onMsg = onMsg;
  }

  async send(msg: SignalMsg): Promise<void> {
    this.onLocal?.(btoa(unescape(encodeURIComponent(JSON.stringify(msg)))));
  }

  close(): void { /* nothing */ }

  takeRemote(text: string): void {
    const json = decodeURIComponent(escape(atob(text.trim())));
    this.onMsg?.(JSON.parse(json) as SignalMsg);
  }
}

export async function openSignalling(code: string, role: 'host' | 'guest', onGuest: () => void, onMsg: (msg: SignalMsg) => void): Promise<Signalling> {
  const tries: Signalling[] = [new PeerJsSignalling(), new NostrSignalling()];
  let last = 'No signalling service answered.';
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
  throw new Error(last);
}
