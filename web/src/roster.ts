import { nicheSvg } from './skin/halftone';
import type { RosterView } from './types';

// The roster builder screen: hiring, the warband as figure cards in the middle three fifths, the chosen fighter's kit.
// The rules stay in the engine.
const esc = (t: unknown): string => String(t ?? '').replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c] as string));
const short = (cost: string): string => cost.replace(/ ducats$/, '');
// Rulebook page numbers say nothing the player can use.
const noPage = (s: string): string => s.replace(/\s*\((?:(?:core rulebook|core rules|Warbands) )?pp?\. [\d, -]+\)|, (?:(?:core rulebook|Warbands) )?pp?\. [\d, -]+(?=\))/g, '');

export interface RosterScreenState { view: RosterView; saved: string[]; note: string; open: Set<string>; wipe: string }

// The kit sections, in the order they are listed. A category not named here goes under Special.
export const GROUPS: [string, string[]][] = [['Ranged weapons', ['ranged']], ['Melee weapons', ['melee']], ['Grenades', ['grenade']], ['Armour and shields', ['armour', 'shield']], ['Equipment', ['equipment']], ['Special', ['special']]];

export function rosterHtml({ view: r, saved, note, open, wipe }: RosterScreenState): string {
  const options = (list: { id: string; name: string }[], on: string) => list.map((o) => `<option value="${esc(o.id)}" ${o.id === on ? 'selected' : ''}>${esc(o.name)}</option>`).join('');
  const money = /(\d+) of (\d+) ducats/.exec(r.total);
  const spent = money ? Math.min(100, (100 * Number(money[1])) / Math.max(1, Number(money[2]))) : 0;
  const problems = [...r.check, ...r.match];
  const sizes = (r.limitChoices ?? [r.budgetDucats]).map((n) => `<option value="${n}" ${n === r.budgetDucats ? 'selected' : ''}>${n} ducats</option>`).join('');
  const header = `<header><button data-do="go-home" class="back">Back</button>
    <input data-field="name" value="${esc(r.name)}" maxlength="60" aria-label="Warband name">
    <select data-field="faction" aria-label="Faction">${options(r.factions, r.factionId)}</select>
    <select data-field="variant" aria-label="List">${options(r.variants, r.variantId)}</select>
    <select data-field="budget" aria-label="Point limit">${sizes}</select>
    <label class="glory"><input type="checkbox" data-field="glory" ${r.gloryOn ? 'checked' : ''}> Glory</label>
    <div class="budget ${r.check.length ? 'over' : ''}"><span data-id="total">${esc(r.total.replace(/ · legal$/, ''))}</span><i><b style="width:${spent}%"></b></i></div>
    <button data-do="save" class="primary">Save</button>
    <button data-do="export">Export</button>
    <button data-do="import">Import</button>
    <input data-import="roster" type="file" accept=".json,application/json" hidden>
    <button data-do="clear" class="danger">Clear roster</button>
    ${wipe ? `<div role="alert"><button data-do="wipe" class="confirm">${wipe}</button> <button data-do="wipe-no">Keep it</button></div>` : ''}</header>`;

  // Mercenaries are hired with Glory and are not the list's own units, so they stand apart, after them.
  const hired = (mercenary: boolean) => r.entries.filter((e) => e.mercenary === mercenary).map((e) => `<button class="line" data-do="add" data-id="${esc(e.id)}"><span>${esc(e.name)}<small>${esc(e.limit)}</small></span><em>${esc(short(e.cost))}</em></button>`).join('');
  const apart = (body: string, open: string, close: string) => (body ? `<div data-id="mercenaries"><h4 class="merc">Mercenaries</h4>${open}${body}${close}</div>` : '');

  const item = (label: string, cost: string, attrs: string, on: boolean) => `<button class="line ${on ? 'on' : ''}" ${attrs}><span>${esc(label)}</span><em>${esc(short(cost))}</em></button>`;
  // A collapsing section; the page remembers which are open while it redraws.
  const group = (title: string, lines: string[]) => (lines.length ? `<details class="cat" data-cat="${esc(title)}" ${open.has(title) ? 'open' : ''}><summary>${esc(title)}<small>${lines.length}</small></summary><div class="items">${lines.join('')}</div></details>` : '');
  const known = GROUPS.flatMap(([, c]) => c);
  const carriedLines = r.selected < 0 ? [] : [
    ...r.carried.map((c) => (c.position < 0 ? `<div class="line on fixed"><span>${esc(c.name)}</span><em>${esc(short(c.cost))}</em></div>` : item(c.name, c.cost, `data-do="unkit" data-index="${c.position}" title="Remove"`, true))),
    ...r.ammunition.map((a) => (a.canChange ? `<button class="line" data-do="ammo" data-index="${a.index}" title="Change the gun"><span>${esc(a.label)}</span><em>⇄</em></button>` : `<div class="line fixed"><span>${esc(a.label)}</span></div>`)),
  ];
  const kit = r.selected < 0 ? '' : (carriedLines.length ? `<div class="items">${carriedLines.join('')}</div>` : '') +
    GROUPS.map(([title, cats]) => group(title, r.kit.filter((k) => cats.includes(k.category.toLowerCase()) || (title === 'Special' && !known.includes(k.category.toLowerCase()))).map((k) => item(k.name, k.cost, `data-do="kit" data-id="${esc(k.id)}" data-tip="${esc(noPage(k.rules))}"`, false)))).join('') +
    group('Upgrades', r.upgrades.map((u) => `<label class="line ${u.bought ? 'on' : ''}" ${u.rules ? `data-tip="${esc(noPage(u.rules))}"` : ''}><span class="${u.rules ? 'term' : ''}"><input type="checkbox" data-do="upgrade" data-id="${esc(u.id)}" ${u.bought ? 'checked' : ''}> ${esc(u.name)}</span><em>${esc(short(u.cost))}</em></label>`));

  // An ability: bold and underlined; hovering it (or tapping it) says what it does.
  const abilities = (m: RosterView['models'][number]) => (m.abilities.length ? `<div class="abilities">${m.abilities.map((a) => `<span tabindex="0" data-tip="${esc(a.summary)}">${esc(a.name)}</span>`).join('')}</div>` : '');
  const carried = (m: RosterView['models'][number]) => esc(m.kit.join(' · '));
  const remove = (i: number) => `<button class="x" data-do="remove" data-index="${i}" title="Remove">×</button>`;
  const notes = `<div class="checks ${r.check.length ? 'bad' : ''}" data-id="check">${problems.map((l) => `<p>${esc(noPage(l))}</p>`).join('')}</div>
    <p class="note" data-id="roster-note">${esc(noPage(note || r.message || ''))}</p>`;
  const files = saved.length ? `<h4>Saved</h4>${saved.map((n) => `<div class="saved"><button class="line" data-do="load" data-name="${esc(n)}"><span>${esc(n)}</span></button><button class="x" data-do="delete" data-name="${esc(n)}" title="Delete">×</button></div>`).join('')}` : '';
  const rules = r.rules.length ? `<details><summary>List rules</summary>${r.rules.map((l) => `<p>${esc(l)}</p>`).join('')}</details>` : '';

  const cards = (mercenary: boolean) => r.models.filter((m) => m.mercenary === mercenary).map((m) => `<div class="card ${m.selected ? 'on' : ''}"><button data-do="select" data-index="${m.index}">${nicheSvg(m.unit, m.arms)}<b>${esc(m.unit)}</b><small>${carried(m)}</small><em>${esc(short(m.cost))}</em></button>${abilities(m)}${remove(m.index)}</div>`).join('');
  return `<div class="rb">${header}<main>
    <section><h4>Recruit</h4>${hired(false)}${apart(hired(true), '', '')}${rules}${files}</section>
    <section class="hero-col">${notes}<div class="cards">${cards(false)}</div>${apart(cards(true), '<div class="cards">', '</div>')}</section>
    <section>${r.selected < 0 ? '' : `<h4>${esc(r.models[r.selected]?.unit)}</h4>${kit}`}</section>
  </main></div>`;
}

// One floating box for every [data-tip] on the page: shown while the pointer or the keyboard focus is on it.
export function watchTips(root: HTMLElement): void {
  let box = document.getElementById('rtip') as HTMLDivElement;
  if (!box) {
    box = document.createElement('div');
    box.id = 'rtip';
    box.hidden = true;
    document.body.appendChild(box);
  }
  const show = (e: Event) => {
    const el = (e.target as HTMLElement).closest<HTMLElement>('[data-tip]');
    if (!el || !el.dataset.tip) { box.hidden = true; return; }
    box.textContent = el.dataset.tip;
    box.hidden = false;
    const at = el.getBoundingClientRect();
    box.style.left = `${Math.max(8, Math.min(at.left, window.innerWidth - box.offsetWidth - 8))}px`;
    box.style.top = `${at.bottom + box.offsetHeight + 8 > window.innerHeight ? at.top - box.offsetHeight - 6 : at.bottom + 6}px`;
  };
  const hide = () => { box.hidden = true; };
  root.addEventListener('pointerover', show);
  root.addEventListener('focusin', show);
  root.addEventListener('pointerleave', hide);
  root.addEventListener('focusout', hide);
  root.addEventListener('click', (e) => { if (!(e.target as HTMLElement).closest('[data-tip]')) hide(); });
  root.addEventListener('scroll', hide);
}
