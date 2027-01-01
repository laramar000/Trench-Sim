// Introducing two pages so WebRTC can start: a page offers, the other answers. Both use every public service there is at
// once (PeerJS's cloud and Nostr relays, no account), so they meet if they can reach one in common. The services see a
// room name made from the match code and sealed text, never the code or the players' addresses. Or by copy and paste.
import { makeSigner } from './nostr';

export type SignalMsg = { t: 'offer' | 'answer'; id: string; sdp: string } | { t: 'claim'; gen: number };
export type Role = 'host' | 'guest';

export const NO_SERVICE = 'Could not reach a service that introduces the two pages. Check the network, or use copy and paste.';

const CODE_LENGTH = 12; // PeerPageServer.CodeLength
const READY_MS = 10000;
const MAX_TEXT = 64 * 1024;

// The code as typed or pasted, without spaces and dashes. Null when it cannot be one.
export function readCode(text: string): string | null {
  const code = text.toUpperCase().replace(/[\s-]/g, '');
  return new RegExp(`^[A-HJ-NP-Z2-9]{${CODE_LENGTH}}$`).test(code) ? code : null;
}

// ---- sealing: the room name and the key both come from the code, slowly, so the code cannot be guessed from them ----

export interface Room { tag: string; seal(from: Role, msg: SignalMsg): Promise<string>; open(from: Role, text: string): Promise<SignalMsg | null> }

const utf8 = (t: string): Uint8Array => new TextEncoder().encode(t);
const toBase64 = (b: Uint8Array): string => btoa(String.fromCharCode(...b));
const fromBase64 = (t: string): Uint8Array => Uint8Array.from(atob(t), (c) => c.charCodeAt(0));

export async function roomOf(code: string): Promise<Room> {
  const secret = await crypto.subtle.importKey('raw', utf8(code), 'PBKDF2', false, ['deriveBits']);
  const bits = await crypto.subtle.deriveBits({ name: 'PBKDF2', hash: 'SHA-256', salt: utf8('trenches-room-1'), iterations: 600_000 }, secret, 256);
  const master = await crypto.subtle.importKey('raw', bits, 'HKDF', false, ['deriveBits', 'deriveKey']);
  const part = (info: string) => ({ name: 'HKDF', hash: 'SHA-256', salt: new Uint8Array(), info: utf8(info) });
  const tag = [...new Uint8Array(await crypto.subtle.deriveBits(part('tag'), master, 128))].map((b) => b.toString(16).padStart(2, '0')).join('');
  const key = await crypto.subtle.deriveKey(part('key'), master, { name: 'AES-GCM', length: 256 }, false, ['encrypt', 'decrypt']);
  return {
    tag,
    async seal(from, msg) {
      const iv = crypto.getRandomValues(new Uint8Array(12));
      const box = new Uint8Array(await crypto.subtle.encrypt({ name: 'AES-GCM', iv, additionalData: utf8(from) }, key, utf8(JSON.stringify(msg))));
      return toBase64(new Uint8Array([...iv, ...box]));
    },
    async open(from, text) {
      try {
        const box = fromBase64(text);
        const plain = await crypto.subtle.decrypt({ name: 'AES-GCM', iv: box.subarray(0, 12), additionalData: utf8(from) }, key, box.subarray(12));
        const m = JSON.parse(new TextDecoder().decode(plain)) as SignalMsg;
        if (m.t === 'claim' && typeof m.gen === 'number' && Number.isInteger(m.gen) && m.gen >= 0 && m.gen < 1000) return m;
        return (m.t === 'offer' || m.t === 'answer') && typeof m.id === 'string' && typeof m.sdp === 'string' ? m : null;
      } catch { return null; }
    },
  };
}

// ---- the services: each carries text between the pages of one room, and comes back by itself when it drops ----

type Heard = (text: string, reply: (text: string) => void) => void;

abstract class Service {
  private closed = false;
  private tries = 0;
  private timer = 0;
  protected ws: WebSocket | null = null;
  protected ready = false;

  constructor(protected readonly url: string, protected readonly onReady: () => void) {}

  abstract send(text: string): void;
  protected abstract opened(ws: WebSocket): void;
  protected abstract hear(ws: WebSocket, data: unknown): void;

  connect(): void {
    if (this.closed) return;
    const ws = this.ws = new WebSocket(this.url);
    ws.onopen = () => this.opened(ws);
    ws.onmessage = (e) => {
      if (this.closed || typeof e.data !== 'string' || e.data.length > MAX_TEXT) return;
      let data: unknown;
      try { data = JSON.parse(e.data); } catch { return; }
      this.hear(ws, data);
    };
    ws.onclose = () => {
      this.ready = false;
      if (!this.closed) this.timer = window.setTimeout(() => this.connect(), Math.min(15000, 1500 * 2 ** this.tries++));
    };
  }

  // Dials again at once: after a sleep or a change of network a socket can look open and carry nothing.
  redial(): void {
    if (this.closed) return;
    clearTimeout(this.timer);
    this.tries = 0;
    const old = this.ws;
    if (old) { old.onopen = old.onmessage = old.onclose = null; old.close(); }
    this.ready = false;
    this.connect();
  }

  close(): void {
    this.closed = true;
    clearTimeout(this.timer);
    this.ws?.close();
  }

  protected isReady(): void {
    this.ready = true;
    this.tries = 0;
    this.onReady();
  }

  protected say(data: unknown): void { if (this.ws?.readyState === WebSocket.OPEN) this.ws.send(JSON.stringify(data)); }
}

const random = (): string => [...crypto.getRandomValues(new Uint8Array(12))].map((b) => b.toString(36)).join('');

// PeerJS's public cloud passes text between two names. The host's is the room's, a guest's is new each time: a name stays
// taken for a while after a page that used it is gone.
class PeerJs extends Service {
  private beat = 0;
  private readonly host: string;

  constructor(tag: string, role: Role, private readonly onText: Heard, onReady: () => void) {
    const host = `trenches-${tag}-host`;
    const id = role === 'host' ? host : `trenches-${tag}-${random()}`;
    super(`wss://0.peerjs.com/peerjs?key=peerjs&id=${id}&token=${random()}`, onReady);
    this.host = host;
  }

  send(text: string): void { this.to(this.host, text); }

  override close(): void { clearInterval(this.beat); super.close(); }

  protected opened(): void {
    clearInterval(this.beat);
    this.beat = window.setInterval(() => this.say({ type: 'HEARTBEAT' }), 5000);
  }

  protected hear(_ws: WebSocket, data: unknown): void {
    const m = data as { type?: string; src?: string; payload?: { box?: unknown } } | null;
    if (m?.type === 'OPEN') this.isReady();
    else if (m?.type === 'OFFER' && typeof m.payload?.box === 'string' && typeof m.src === 'string') {
      const { src } = m;
      this.onText(m.payload.box, (text) => this.to(src, text));
    }
  }

  private to(dst: string, text: string): void { if (this.ready) this.say({ type: 'OFFER', dst, payload: { box: text } }); }
}

const RELAYS = ['wss://relay.damus.io', 'wss://nos.lol', 'wss://relay.primal.net'];
const KIND = 25050; // ephemeral: relays pass it on and do not keep it

class NostrRelay extends Service {
  constructor(url: string, private readonly tag: string, private readonly sign: ReturnType<typeof makeSigner>, private readonly onText: Heard, onReady: () => void) {
    super(url, onReady);
  }

  send(text: string): void { if (this.ready) this.say(['EVENT', this.sign(KIND, [['t', this.tag]], text)]); }

  protected opened(): void {
    this.say(['REQ', 'room', { kinds: [KIND], '#t': [this.tag] }]);
    this.isReady();
  }

  protected hear(_ws: WebSocket, data: unknown): void {
    if (!Array.isArray(data)) return;
    if (data[0] === 'AUTH' && typeof data[1] === 'string') {
      this.say(['AUTH', this.sign(22242, [['relay', this.url], ['challenge', data[1]]], '')]);
      this.opened();
    } else if (data[0] === 'EVENT' && typeof data[2]?.content === 'string') this.onText(data[2].content, (text) => this.send(text));
  }
}

// ---- a meeting: one page's side of the room, on every service ----

export class Meeting {
  private constructor(private readonly room: Room, private readonly role: Role, private readonly services: Service[]) {}

  // Waits until one service answers; the others may join later. onMsg gets the other side's messages, some of them more
  // than once, with the way back.
  static async open(code: string, role: Role, onMsg: (msg: SignalMsg, reply: (msg: SignalMsg) => void) => void): Promise<Meeting> {
    const room = await roomOf(code);
    let ready!: () => void;
    const first = new Promise<void>((resolve) => { ready = resolve; });
    const heard: Heard = (text, reply) => {
      // A claim may come from either side (a guest that took over hosts with a higher generation).
      void Promise.all([room.open('guest', text), room.open('host', text)]).then(([fromGuest, fromHost]) => {
        const msg = fromGuest ?? fromHost;
        if (msg) onMsg(msg, (back) => { void room.seal(role, back).then(reply); });
      });
    };
    const only = new URLSearchParams(location.search).get('signal'); // for the checks: peerjs or nostr alone
    const sign = makeSigner();
    const services: Service[] = [
      ...(only === 'nostr' ? [] : [new PeerJs(room.tag, role, heard, ready)]),
      ...(only === 'peerjs' ? [] : RELAYS.map((url) => new NostrRelay(url, room.tag, sign, heard, ready))),
    ];
    const meeting = new Meeting(room, role, services);
    for (const s of services) s.connect();
    let timer = 0;
    const late = new Promise<never>((_, reject) => { timer = window.setTimeout(() => reject(new Error(NO_SERVICE)), READY_MS); });
    try { await Promise.race([first, late]); } catch (e) { meeting.close(); throw e; } finally { clearTimeout(timer); }
    return meeting;
  }

  async send(msg: SignalMsg): Promise<void> {
    const text = await this.room.seal(this.role, msg);
    for (const s of this.services) s.send(text);
  }

  redial(): void { for (const s of this.services) s.redial(); }

  close(): void { for (const s of this.services) s.close(); }
}

// ---- copy and paste: the host shows an offer, the guest pastes it and shows an answer, the host pastes that ----

export type Paste = { v: 2; code: string; type: 'offer' | 'answer'; sdp: string };

export const writePaste = (code: string, type: Paste['type'], sdp: string): string => btoa(JSON.stringify({ v: 2, code, type, sdp } satisfies Paste));

export function readPaste(text: string, type: Paste['type']): Paste {
  let p: Partial<Paste> | null = null;
  try { p = JSON.parse(atob(text.replace(/\s/g, ''))) as Partial<Paste> | null; } catch { /* below */ }
  if (p?.v !== 2 || typeof p.sdp !== 'string' || typeof p.code !== 'string' || !readCode(p.code)) throw new Error('That is not the whole text from the other player.');
  if (p.type !== type) throw new Error(type === 'offer' ? 'Paste the text from the host.' : 'Paste the reply from the other player.');
  return p as Paste;
}
