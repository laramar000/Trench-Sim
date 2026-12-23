import type { MapPreview } from './types';

const esc = (t: string): string => t.replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c] as string));

/** The table from above, as one small drawing (Play page, campaign). */
export function mapSvg(view: MapPreview, map: string): string {
  const box = (kind: string) => (r: number[]) => `<rect class="${kind}" x="${r[0]}" y="${view.height - r[3]}" width="${r[2] - r[0]}" height="${r[3] - r[1]}"/>`;
  return `<svg id="mapview" data-map="${esc(map)}" viewBox="0 0 ${view.width} ${view.height}" role="img" aria-label="${esc(view.name)}">` +
    view.zones.map(box('zone')).join('') + view.pieces.map((p) => p.rects.map(box(p.kind)).join('')).join('') +
    view.objectives.map(([x, y]) => `<circle cx="${x}" cy="${view.height - y}" r="0.9"/>`).join('') + '</svg>';
}
