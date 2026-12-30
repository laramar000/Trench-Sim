import { turnUrl } from './store';
import type { SignalMsg, Signalling } from './signal';

export const NAT_FAIL = 'Could not make a direct connection. Some networks block this. Copy-and-paste only introduces the two pages; it does not get through a blocked network. Try another network, such as a phone hotspot.';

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
  private readonly trickle: boolean;
  private readonly offerer: boolean;

  constructor(private readonly signalling: Signalling, role: 'host' | 'guest', opts?: { trickle?: boolean; offerer?: boolean }) {
    this.trickle = opts?.trickle !== false;
    this.offerer = opts?.offerer ?? role === 'guest';
    this.pc = new RTCPeerConnection({ iceServers: iceServers() });
    this.pc.onicecandidate = (e) => {
      if (this.trickle && e.candidate) void this.signalling.send({ t: 'ice', candidate: e.candidate.toJSON() });
    };
    this.pc.onconnectionstatechange = () => {
      if (this.pc.connectionState === 'failed' || this.pc.connectionState === 'disconnected') this.onClose?.();
    };
    if (!this.offerer) this.pc.ondatachannel = (e) => this.bind(e.channel);
  }

  async start(): Promise<void> {
    if (!this.offerer) return;
    this.bind(this.pc.createDataChannel('trench', { ordered: true }));
    const offer = await this.pc.createOffer();
    await this.pc.setLocalDescription(offer);
    await this.signalling.send({ t: 'offer', sdp: await this.localSdp(offer.sdp ?? '') });
  }

  async hear(msg: SignalMsg): Promise<void> {
    if (msg.t === 'offer' && !this.offerer) {
      await this.pc.setRemoteDescription({ type: 'offer', sdp: msg.sdp });
      if (this.trickle) await this.flushIce();
      const answer = await this.pc.createAnswer();
      await this.pc.setLocalDescription(answer);
      await this.signalling.send({ t: 'answer', sdp: await this.localSdp(answer.sdp ?? '') });
    } else if (msg.t === 'answer' && this.offerer) {
      await this.pc.setRemoteDescription({ type: 'answer', sdp: msg.sdp });
      if (this.trickle) await this.flushIce();
    } else if (msg.t === 'ice' && this.trickle) {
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

  private async localSdp(fallback: string): Promise<string> {
    if (this.trickle) return fallback;
    if (this.pc.iceGatheringState !== 'complete') {
      await new Promise<void>((resolve) => {
        const timer = setTimeout(resolve, 8000);
        this.pc.onicegatheringstatechange = () => {
          if (this.pc.iceGatheringState === 'complete') { clearTimeout(timer); resolve(); }
        };
      });
    }
    return this.pc.localDescription?.sdp ?? fallback;
  }
}
