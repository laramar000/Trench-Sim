import type { MapPreview, MenuInfo, PlayView, RosterView, Scene } from './types';

// The .NET WebAssembly host (src/Web.Host): the rules engine, the server's match logic and the client's own logic.
export interface Host {
  Start(): string;
  GameStart(scenario: string, seed: number): Promise<string>;
  GameBot(commands: number): Promise<number>;
  GameScene(): string;
  PlayView(): string;
  PlayAct(action: string): Promise<string>;
  ScenarioCard(): string;
  KeySheet(): string;
  RulesGaps(): string;
  GameSpeed(speed: string): void;
  OnlineStart(url: string, scenario: string, map: string, roster: string, code: string, limitDucats: number, limitGlory: number): Promise<string>;
  OnlineRejoin(url: string, server: string, code: string, matchId: string, seat: string, token: string): Promise<string>;
  OnlineStatus(): string;
  OnlineLeave(): Promise<void>;
  PeerHostStart(scenario: string, map: string, roster: string, limitDucats: number, limitGlory: number): Promise<string>;
  PeerHostRestore(journal: string, seed: number, rolls: number, code: string, matchId: string, seat: string, token: string): Promise<string>;
  PeerGuestStart(roster: string, code: string): Promise<string>;
  PeerGuestRejoin(code: string, matchId: string, seat: string, token: string): Promise<string>;
  PeerGuestOpen(): void;
  PeerGuestGone(): void;
  PeerGuestReceive(json: string): boolean;
  PeerGuestSeated(): boolean;
  PeerWaiting(): boolean;
  PeerUseSeed(seed: number): boolean;
  PeerDrainGuest(): string;
  PeerTick(): void;
  PeerSnapshot(known: string): string;
  PeerDeliver(json: string): void;
  PeerClosed(): void;
  RagdollFall(model: string, joints: number[], ground: number, pushX: number, pushY: number, pushZ: number, height: number, hit: number, down: boolean): string;
  MenuInfo(): string;
  RandomMap(scenario: string): string;
  MapPreview(scenario: string, map: string): string;
  GameStartWith(scenario: string, seed: number, map: string, rosterOne: string, rosterTwo: string, computer: boolean, limitDucats: number, limitGlory: number): Promise<string>;
  GameComputer(): Promise<string>;
  RosterCheck(text: string, name: string, ducats: number, glory: number): string;
  RosterView(): string;
  RosterAct(action: string): string;
  RosterText(): string;
  CampaignNew(id: string, name: string, rosterOne: string, rosterTwo: string, length: number): string;
  CampaignLoad(text: string): string;
  CampaignText(): string;
  CampaignView(): string;
  CampaignAct(action: string): string;
  CampaignPlay(seed: number): Promise<string>;
  CampaignFinish(): boolean;
}

export async function loadHost(base: string, progress: (text: string) => void): Promise<Host> {
  progress('Loading the rules engine…');
  const { dotnet } = await import(/* @vite-ignore */ `${base}wasm/_framework/dotnet.js`);
  const runtime = await dotnet.create();
  const fs = runtime.Module.FS;
  progress('Loading the rules data…');
  const files: string[] = await (await fetch(`${base}content/manifest.json`)).json();
  const made = new Set<string>();
  const mkdirs = (dir: string) => {
    let at = '';
    for (const part of dir.split('/').filter(Boolean)) {
      at += `/${part}`;
      if (!made.has(at)) { try { fs.mkdir(at); } catch { /* exists */ } made.add(at); }
    }
  };
  await Promise.all(files.map(async (name) => {
    const bytes = new Uint8Array(await (await fetch(`${base}content/${name}`)).arrayBuffer());
    mkdirs(`/content/${name.split('/').slice(0, -1).join('/')}`);
    fs.writeFile(`/content/${name}`, bytes);
  }));
  const exports = await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName);
  const host = exports.Host as Host;
  if (host.Start() !== 'ok') throw new Error('The match host did not start.');
  return host;
}

export function readScene(host: Host): Scene {
  const text = host.GameScene();
  if (!text || text.startsWith('ERROR')) throw new Error(text || 'No game started.');
  return JSON.parse(text) as Scene;
}

export function parseView(text: string): PlayView {
  if (!text || text.startsWith('ERROR')) throw new Error(text || 'No game started.');
  return JSON.parse(text) as PlayView;
}

export function menuInfo(host: Host): MenuInfo {
  return JSON.parse(host.MenuInfo()) as MenuInfo;
}

/** The map from above, or null when there is no such map for the scenario. */
export function mapPreview(host: Host, scenario: string, map: string): MapPreview | null {
  const text = host.MapPreview(scenario, map);
  return text ? JSON.parse(text) as MapPreview : null;
}

export function parseRoster(text: string): RosterView {
  if (!text || text.startsWith('ERROR')) throw new Error(text || 'The roster builder did not answer.');
  return JSON.parse(text) as RosterView;
}
