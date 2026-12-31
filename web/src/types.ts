import type { Oval } from './oval';
// The battlefield as the rules engine describes it (Client.Core BoardScene, serialised by Web.Host). Inches, y is table depth.
export interface Rect { x0: number; y0: number; x1: number; y1: number; width: number; depth: number; centreX: number; centreY: number }
export interface Zone { id: string; area: Rect; label: string; seatLetter: string | null; short: string }
export interface Terrain {
  id: string; area: Rect; profile: 'low' | 'cover' | 'wall'; height: number; platform: boolean; objective: boolean; label: string;
  parts: Rect[]; depth: number; fireStep?: boolean; smoke: boolean; ladders: { id: string; at: { x: number; y: number }; side: string }[];
  controller: string | null; trench?: boolean; tower?: boolean;
  /** Raised ground (U197), a bridge between two pieces of it, and how high the ground under a piece is. */
  raised?: boolean; bridge?: boolean; northSouth?: boolean; flatSides?: string[]; base?: number; sheer?: boolean;
}
export interface Model {
  id: string; name: string; seat: 'one' | 'two'; seatLetter: string; x: number; y: number; radius: number; highGround: boolean;
  standing: number; status: 'standing' | 'down' | 'outOfAction'; active: boolean; yours: boolean; activated: boolean; eligible: boolean;
  bloodMarkers: number; blessingMarkers: number; infectionMarkers: number; type: string | null; arms?: string[] | null; towerId: string | null; look: string; text: string; under?: boolean; hidden?: boolean; oval?: Oval | null;
}
export interface Point { id: string; x: number; y: number }
export interface Scene {
  width: number; depth: number; zones: Zone[]; terrain: Terrain[]; models: Model[]; fallen: Model[];
  mines: (Point & { radius: number; known: string })[]; craters: (Point & { radius: number; depth: number })[];
  gasClouds: (Point & { reach: number })[]; caches: (Point & { destroyed: boolean })[]; relics: Point[]; samples: (Point & { count: number; carried: boolean; crate?: boolean })[];
  dragon: (Point & { radius: number; down: boolean; markers: number; undying: number }) | null;
  shrines: (Point & { radius: number; seat: string; mark: string; height: number })[]; links: { one: string; two: string }[];
}

// The match screen (Client.Core PlayScreen, serialised by Web.Host): everything a screen shows, and nothing decided here.
export interface BarItem { index: number; kind: string; label: string; tip: string; enabled: boolean; key: string | null; on: boolean }
export interface CombatItem { index: number; label: string; key: string; enabled: boolean; why: string | null; targets: number }
export interface Hint { index: number; label: string; decision: boolean; onTable: boolean }
export interface PathPoint { x: number; y: number; inches: number; height: number }
export interface Preview {
  kind: string; model: string; target: string | null; legal: boolean; headline: string; tag: string; refusal: string | null;
  facts: string[]; radius: number; oval?: Oval | null; path: PathPoint[]; chargePath: PathPoint[]; rays: { x0: number; y0: number; x1: number; y1: number; blockedBy: string | null }[];
  left: number | null;
}
export interface LogEntry { seq: number; text: string; dice: string | null; faces: number[] | null; why: string | null; sound: string | null;
  kind: string; actor: string | null; verb: string | null; rest: string; mark: string; outcome: string; models: string[] | null; steps: string[] | null; stepsOutcome: string | null }
export interface Hud { left: string; status: string; centre: string }
export interface ResultBox { headline: string; tone: string; score: string | null; reason: string; deeds: string | null; details: string[]; summary: string[]; hash: string | null; aborted: boolean }
export interface PlayView {
  rev: number; seat: string; connected: boolean; linkText: string | null; canRejoin: boolean; opponentAway: string | null; status: string; turn: string; phase: string; yourMove: boolean; seats: string[];
  activation: string | null; pending: string | null; roll: string | null; outcome: string | null; ended: boolean;
  banner: string | null; bannerSeq: number; scene: Scene | null; selected: string | null; selectedText: string | null;
  bar: { anchor: string | null; stats: string | null; items: BarItem[] };
  combat: CombatItem[]; mode: string; modeWords: string; lines: string[]; usesCursor: boolean; isTarget: boolean; isPath: boolean;
  cursor: { x: number; y: number } | null; reach: number | null; waypoints: { x: number; y: number }[];
  /** A move split into legs: whether clicks fix legs, how many of the waypoints are fixed, and where they end with the inches left. */
  inLegs: boolean; legs: number; legsEnd: { x: number; y: number; height: number; left: number } | null; notice: string | null;
  targets: { model: string; refusal: string | null }[]; preview: Preview | null;
  mines: { status: string; ready: boolean; note: string; area: { x0: number; y0: number; x1: number; y1: number }; shapes: { id: string; x: number; y: number; dud: boolean }[] } | null;
  placing: { note: string; pieces: { id: string; name: string; held: boolean }[]; ghost: { x0: number; y0: number; x1: number; y1: number } | null; ghostRefusal: string | null } | null;
  hints: Hint[]; decisionTitle: string; notYetOffered: string | null; inputLocked: string | null;
  feedback: string | null; feedbackKind: string | null; autoEnd: string | null; log: LogEntry[];
  /** The connection indicator: 0-3 bars, -1 a cross; the state in a word and the details card's lines. */
  hud: Hud; result: ResultBox | null;
  link: { bars: number; word: string; details: string[] };
  /** The unit card: its closed form (the tab) and the lines it opens to. */
  panel: { tab: string; lines: string[]; refusal: string | null; abilities: { name: string; summary: string }[] };
  /** The beats of the new events in this reply (sent once). */
  anim?: import('./anim/types').AnimIn;
}

// The menu's data and the roster builder's view (P4): Client.Core's MenuInfo and RosterPage as JSON.
export interface MenuInfo {
  scenarios: { id: string; label: string; maps: { id: string; name: string }[] }[];
  notice: string;
  defaultMap: string;
  version: string;
  /** Models a side in the whole practice warband. */
  fullSize: number;
}

/** A map seen from above, in inches with y north; every rectangle is [x1, y1, x2, y2]. */
export interface MapPreview {
  name: string; width: number; height: number; zones: number[][];
  pieces: { kind: 'wall' | 'tower' | 'trench' | 'smoke' | 'ruin' | 'cover' | 'rough' | 'low'; rects: number[][] }[];
  objectives: number[][];
}

export interface RosterView {
  name: string; factionId: string; variantId: string; listName: string; total: string; source: string;
  budgetDucats: number; budgetGlory: number; gloryOn: boolean; limitChoices: number[];
  factions: { id: string; name: string }[];
  variants: { id: string; name: string }[];
  rules: string[];
  entries: { id: string; name: string; cost: string; limit: string; mercenary: boolean }[];
  models: { index: number; title: string; cost: string; selected: boolean; unit: string; kit: string[]; arms: string[]; abilities: { name: string; summary: string }[]; mercenary: boolean }[];
  selected: number; selectedTitle: string | null;
  carried: { position: number; name: string; cost: string }[];
  upgrades: { id: string; name: string; cost: string; bought: boolean; rules: string }[];
  ammunition: { index: number; label: string; canChange: boolean }[];
  kit: { id: string; name: string; cost: string; rules: string; category: string }[];
  check: string[]; match: string[]; message: string | null; playable: boolean;
}

// The key sheet and the scenario card (Client.Core KeySheet and ScenarioCard), fetched when they are opened.
export interface KeySheetData { title: string; groups: { group: string; entries: { keys: string[]; what: string }[] }[] }
export interface ScenarioCardData { title: string; lines: string[]; rows: { id: string; text: string }[]; projection: string | null }
export interface RulesGapsData { title: string; gaps: { gap: string; effect: string }[] }
