import type { Model } from './types';

// A model's markers beside its name over the table, each with its count, only where it has any. Display only.
export function addMarkers(tag: HTMLElement, m: Model): void {
  for (const [kind, count, name] of [['blood', m.bloodMarkers, 'Blood'], ['blessing', m.blessingMarkers, 'Blessing'], ['infection', m.infectionMarkers, 'Infection']] as const) {
    if (!count) continue;
    const mark = document.createElement('span');
    mark.className = `mk ${kind}`;
    mark.textContent = String(count);
    mark.setAttribute('aria-label', `${count} ${name} Marker${count === 1 ? '' : 's'}`);
    tag.append(mark);
  }
}
