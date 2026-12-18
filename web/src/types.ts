// The battlefield as the rules engine describes it (Client.Core BoardScene, serialised by Web.Host). Inches, y is table depth.
export interface Rect { x0: number; y0: number; x1: number; y1: number; width: number; depth: number; centreX: number; centreY: number }
export interface Zone { id: string; area: Rect; label: string; seatLetter: string | null; short: string }
export interface Terrain {
  id: string; area: Rect; profile: 'low' | 'cover' | 'wall'; height: number; platform: boolean; objective: boolean; label: string;
  parts: Rect[]; depth: number; smoke: boolean; ladders: { id: string; at: { x: number; y: number }; side: string }[];
  controller: string | null; trench?: boolean; tower?: boolean;
}
export interface Model {
  id: string; name: string; seat: 'one' | 'two'; seatLetter: string; x: number; y: number; radius: number; highGround: boolean;
  standing: number; status: 'standing' | 'down' | 'outOfAction'; active: boolean; yours: boolean; activated: boolean; eligible: boolean;
  bloodMarkers: number; type: string | null; towerId: string | null; look: string; text: string;
}
export interface Point { id: string; x: number; y: number }
export interface Scene {
  width: number; depth: number; zones: Zone[]; terrain: Terrain[]; models: Model[]; fallen: Model[];
  mines: (Point & { radius: number; known: string })[]; craters: (Point & { radius: number; depth: number })[];
  gasClouds: (Point & { reach: number })[]; caches: (Point & { destroyed: boolean })[]; relics: Point[];
  shrines: (Point & { radius: number; seat: string })[]; links: { one: string; two: string }[];
}
