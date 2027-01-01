import { turnServer } from './store';

export const NAT_FAIL = 'Found the other player, but a network blocks the direct connection. Try another network, such as a phone hotspot.';

const GATHER_MS = 5000;
const AWAY_MS = 6000;

// One data channel to the other page. One side makes the offer, the other the answer; each text holds every address
// found, so one of each is all that has to be carried between them.
export class PeerLink {
  onOpen: (() => void) | null = null;
  onMessage: ((text: string) => void) | null = null;
  // Once: the link failed or was closed by the other side.
  onClose: (() => void) | null = null;
  private readonly pc: RTCPeerConnection;
  private channel: RTCDataChannel | null = null;
  private ended = false;
  private away = 0;

  // patient: the other side may take minutes to answer (copy and paste), so failing to reach it yet is not the end.
  constructor(patient = false) {
    const iceServers: RTCIceServer[] = [{ urls: ['stun:stun.l.google.com:19302', 'stun:stun1.l.google.com:19302'] }];
    const turn = turnServer();
    if (turn) iceServers.push(turn);
    try { this.pc = new RTCPeerConnection({ iceServers }); }
    catch { this.pc = new RTCPeerConnection({ iceServers: iceServers.slice(0, 1) }); } // a TURN address the browser cannot read
    this.pc.onconnectionstatechange = () => {
      clearTimeout(this.away);
      if (patient && !this.channel) return;
      if (this.pc.connectionState === 'failed') this.end();
      // It may come back by itself in a moment.
      else if (this.pc.connectionState === 'disconnected') this.away = window.setTimeout(() => this.end(), AWAY_MS);
    };
    this.pc.ondatachannel = (e) => { if (this.channel) e.channel.close(); else this.bind(e.channel); };
  }

  get isOpen(): boolean { return !this.ended && this.channel?.readyState === 'open'; }

  async offer(): Promise<string> {
    this.bind(this.pc.createDataChannel('trench', { ordered: true }));
    await this.pc.setLocalDescription(await this.pc.createOffer());
    return this.gathered();
  }

  async answer(offer: string): Promise<string> {
    await this.pc.setRemoteDescription({ type: 'offer', sdp: offer });
    await this.pc.setLocalDescription(await this.pc.createAnswer());
    return this.gathered();
  }

  async accept(answer: string): Promise<void> {
    await this.pc.setRemoteDescription({ type: 'answer', sdp: answer });
  }

  send(text: string): void {
    if (this.isOpen) this.channel!.send(text);
  }

  // This side's own close: no onClose. What was sent just before still goes out.
  close(): void {
    this.onClose = null;
    this.end();
  }

  // The page is going away: the other side hears it at once instead of after a silence.
  hangUp(): void { this.pc.close(); }

  private end(): void {
    if (this.ended) return;
    this.ended = true;
    clearTimeout(this.away);
    this.onOpen = this.onMessage = null;
    try { this.channel?.close(); } catch { /* gone */ }
    setTimeout(() => this.pc.close(), 1000);
    this.onClose?.();
  }

  private bind(channel: RTCDataChannel): void {
    this.channel = channel;
    channel.onopen = () => this.onOpen?.();
    channel.onmessage = (e) => { if (typeof e.data === 'string') this.onMessage?.(e.data); else this.end(); };
    channel.onclose = () => this.end();
  }

  private async gathered(): Promise<string> {
    if (this.pc.iceGatheringState !== 'complete') {
      await new Promise<void>((resolve) => {
        const timer = setTimeout(resolve, GATHER_MS);
        this.pc.onicegatheringstatechange = () => { if (this.pc.iceGatheringState === 'complete') { clearTimeout(timer); resolve(); } };
      });
    }
    return this.pc.localDescription!.sdp;
  }
}
