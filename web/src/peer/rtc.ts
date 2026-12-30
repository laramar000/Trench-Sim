import { turnUrl } from './store';
import type { SignalMsg, Signalling } from './signal';

export const NAT_FAIL = 'Could not make a direct connection. Some networks block this. Try the copy-and-paste connection, or another network such as a phone hotspot.';

function iceServers(): RTCIceServer[] {
  const servers: RTCIceServer[] = [
    { urls: 'stun:stun.l.google.com:19302' },
    { urls: 'stun:stun1.l.google.com:19302' },
  ];
  const turn = turnUrl().trim();
  if (turn) servers.push({ urls: turn });
  return servers;
}

export class PeerLink {
  pc: RTCPeerConnection;
  channel: RTCDataChannel | null = null;
  onOpen: (() => void) | null = null;
  onMessage: ((text: string) => void) | null = null;
  onClose: (() => void) | null = null;
  private pending: RTCIceCandidateInit[] = [];
  private opened = false;

  constructor(private readonly signalling: Signalling, private readonly role: 'host' | 'guest') {
    this.pc = new RTCPeerConnection({ iceServers: iceServers() });
    this.pc.onicecandidate = (e) => {
      if (e.candidate) void this.signalling.send({ t: 'ice', candidate: e.candidate.toJSON() });
    };
    this.pc.onconnectionstatechange = () => {
      if (this.pc.connectionState === 'failed' || this.pc.connectionState === 'disconnected') this.onClose?.();
    };
    if (role === 'host') {
      this.pc.ondatachannel = (e) => this.bind(e.channel);
    }
  }

  async start(): Promise<void> {
    if (this.role === 'guest') {
      this.bind(this.pc.createDataChannel('trench', { ordered: true }));
      const offer = await this.pc.createOffer();
      await this.pc.setLocalDescription(offer);
      await this.signalling.send({ t: 'offer', sdp: offer.sdp ?? '' });
    }
  }

  async hear(msg: SignalMsg): Promise<void> {
    if (msg.t === 'offer' && this.role === 'host') {
      await this.pc.setRemoteDescription({ type: 'offer', sdp: msg.sdp });
      await this.flushIce();
      const answer = await this.pc.createAnswer();
      await this.pc.setLocalDescription(answer);
      await this.signalling.send({ t: 'answer', sdp: answer.sdp ?? '' });
    } else if (msg.t === 'answer' && this.role === 'guest') {
      await this.pc.setRemoteDescription({ type: 'answer', sdp: msg.sdp });
      await this.flushIce();
    } else if (msg.t === 'ice') {
      if (this.pc.remoteDescription) await this.pc.addIceCandidate(msg.candidate);
      else this.pending.push(msg.candidate);
    }
  }

  send(text: string): void {
    if (this.channel?.readyState === 'open') this.channel.send(text);
  }

  close(): void {
    try { this.channel?.close(); } catch { /* */ }
    try { this.pc.close(); } catch { /* */ }
    this.signalling.close();
  }

  waitOpen(ms = 20000): Promise<void> {
    if (this.opened) return Promise.resolve();
    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => reject(new Error(NAT_FAIL)), ms);
      const was = this.onOpen;
      this.onOpen = () => { clearTimeout(timer); was?.(); resolve(); };
    });
  }

  private bind(channel: RTCDataChannel): void {
    this.channel = channel;
    channel.onopen = () => { this.opened = true; this.onOpen?.(); };
    channel.onmessage = (e) => this.onMessage?.(String(e.data));
    channel.onclose = () => this.onClose?.();
  }

  private async flushIce(): Promise<void> {
    for (const c of this.pending) await this.pc.addIceCandidate(c);
    this.pending = [];
  }
}
