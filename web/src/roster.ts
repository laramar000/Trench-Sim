import { portrait } from './portraits';
import type { RosterView } from './types';

// The roster builder screen. Normal: hiring, the warband as figure cards in the middle three fifths, the chosen
// fighter's kit. Compact: one column of rows, the chosen fighter's kit opening under it. The rules stay in the engine.
const esc = (t: unknown): string => String(t ?? '').replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c] as string));
const short = (cost: string): string => cost.replace(/ ducats$/, '');

export interface RosterScreenState { view: RosterView; saved: string[]; note: string; compact: boolean; hiring: boolean; open: Set<string> }

// The kit sections, in the order they are listed. A category not named here goes under Special.
export const GROUPS: [string, string[]][] = [['Ranged weapons', ['ranged']], ['Melee weapons', ['melee']], ['Grenades', ['grenade']], ['Armour and shields', ['armour', 'shield']], ['Equipment', ['equipment']], ['Special', ['special']]];

export function rosterHtml({ view: r, saved, note, compact, hiring, open }: RosterScreenState): string {
  const options = (list: { id: string; name: string }[], on: string) => list.map((o) => `<option value="${esc(o.id)}" ${o.id === on ? 'selected' : ''}>${esc(o.name)}</option>`).join('');
  const money = /(\d+) of (\d+) ducats/.exec(r.total);
  const spent = money ? Math.min(100, (100 * Number(money[1])) / Math.max(1, Number(money[2]))) : 0;
  const problems = [...r.check, ...r.match];
  const header = `<header><button data-do="go-home" class="back" title="Back">←</button>
    <input data-field="name" value="${esc(r.name)}" maxlength="60" aria-label="Warband name">
    <select data-field="faction" aria-label="Faction">${options(r.factions, r.factionId)}</select>
    <select data-field="variant" aria-label="List">${options(r.variants, r.variantId)}</select>
    <div class="budget ${r.check.length ? 'over' : ''}"><span data-id="total">${esc(r.total.replace(/ · legal$/, ''))}</span><i><b style="width:${spent}%"></b></i></div>
    <button data-do="save" class="primary">Save</button></header>`;

  const recruit = r.entries.map((e) => `<button class="line" data-do="add" data-id="${esc(e.id)}"><span>${esc(e.name)}<small>${esc(e.limit)}</small></span><em>${esc(short(e.cost))}</em></button>`).join('');

  const item = (label: string, cost: string, attrs: string, on: boolean) => `<button class="line ${on ? 'on' : ''}" ${attrs}><span>${esc(label)}</span><em>${esc(short(cost))}</em></button>`;
  // A collapsing section; the page remembers which are open while it redraws.
  const group = (title: string, lines: string[]) => (lines.length ? `<details class="cat" data-cat="${esc(title)}" ${open.has(title) ? 'open' : ''}><summary>${esc(title)}<small>${lines.length}</small></summary><div class="items">${lines.join('')}</div></details>` : '');
  const known = GROUPS.flatMap(([, c]) => c);
  const carriedLines = r.selected < 0 ? [] : [
    ...r.carried.map((c) => (c.position < 0 ? `<div class="line on fixed"><span>${esc(c.name)}</span><em>${esc(short(c.cost))}</em></div>` : item(c.name, c.cost, `data-do="unkit" data-index="${c.position}" title="Remove"`, true))),
    ...r.ammunition.map((a) => (a.canChange ? `<button class="line" data-do="ammo" data-index="${a.index}" title="Change the gun"><span>${esc(a.label)}</span><em>⇄</em></button>` : `<div class="line fixed"><span>${esc(a.label)}</span></div>`)),
  ];
  const kit = r.selected < 0 ? '' : (carriedLines.length ? `<div class="items">${carriedLines.join('')}</div>` : '') +
    GROUPS.map(([title, cats]) => group(title, r.kit.filter((k) => cats.includes(k.category.toLowerCase()) || (title === 'Special' && !known.includes(k.category.toLowerCase()))).map((k) => item(k.name, k.cost, `data-do="kit" data-id="${esc(k.id)}" data-tip="${esc(k.rules)}"`, false)))).join('') +
    group('Upgrades', r.upgrades.map((u) => `<label class="line ${u.bought ? 'on' : ''}" ${u.rules ? `data-tip="${esc(u.rules)}"` : ''}><span class="${u.rules ? 'term' : ''}"><input type="checkbox" data-do="upgrade" data-id="${esc(u.id)}" ${u.bought ? 'checked' : ''}> ${esc(u.name)}</span><em>${esc(short(u.cost))}</em></label>`));

  // An ability: bold and underlined; hovering it (or tapping it) says what it does.
  const abilities = (m: RosterView['models'][number]) => (m.abilities.length ? `<div class="abilities">${m.abilities.map((a) => `<span tabindex="0" data-tip="${esc(a.summary)}">${esc(a.name)}</span>`).join('')}</div>` : '');
  const carried = (m: RosterView['models'][number]) => esc(m.kit.join(' · '));
  const remove = (i: number) => `<button class="x" data-do="remove" data-index="${i}" title="Remove">×</button>`;
  const notes = `<div class="checks ${r.check.length ? 'bad' : ''}" data-id="check">${problems.map((l) => `<p>${esc(l)}</p>`).join('')}</div>
    <p class="note" data-id="roster-note">${esc(note || r.message || '')}</p>`;
  const files = saved.length ? `<h4>Saved</h4>${saved.map((n) => `<div class="saved"><button class="line" data-do="load" data-name="${esc(n)}"><span>${esc(n)}</span></button><button class="x" data-do="delete" data-name="${esc(n)}" title="Delete">×</button></div>`).join('')}` : '';
  const rules = r.rules.length ? `<details><summary>List rules</summary>${r.rules.map((l) => `<p>${esc(l)}</p>`).join('')}</details>` : '';

  if (compact) {
    const rows = r.models.map((m) => `<div class="fighter ${m.selected ? 'open' : ''}"><div class="saved"><button class="who" data-do="select" data-index="${m.index}"><b>${esc(m.unit)}</b><span>${carried(m)}</span><em>${esc(short(m.cost))}</em></button>${remove(m.index)}</div>${m.selected ? `${abilities(m)}<div class="chips">${kit}</div>` : ''}</div>`).join('');
    return `<div class="rb compact">${header}<main><section class="hero">${rows}
      <button data-do="hire" class="primary hire">${hiring ? '− Close' : '+ Add a fighter'}</button>${hiring ? `<div class="chips">${recruit}</div>` : ''}
      ${notes}${rules}${files}</section></main></div>`;
  }
  const cards = r.models.map((m) => `<div class="card ${m.selected ? 'on' : ''}"><button data-do="select" data-index="${m.index}"><img data-unit="${esc(m.unit)}" data-arms="${esc(m.arms.join(' '))}" alt=""><b>${esc(m.unit)}</b><small>${carried(m)}</small><em>${esc(short(m.cost))}</em></button>${abilities(m)}${remove(m.index)}</div>`).join('');
  return `<div class="rb">${header}<main>
    <section><h4>Recruit</h4>${recruit}${rules}${files}</section>
    <section class="hero">${notes}<div class="cards">${cards}</div></section>
    <section>${r.selected < 0 ? '' : `<h4>${esc(r.models[r.selected]?.unit)}</h4>${kit}`}</section>
  </main></div>`;
}

// Pictures arrive after the page is drawn; each is made once.
export function fillPortraits(root: HTMLElement): void {
  root.querySelectorAll<HTMLImageElement>('img[data-unit]').forEach((img) => {
    void portrait(img.dataset.unit!, (img.dataset.arms ?? '').split(' ').filter(Boolean)).then((url) => { if (url) img.src = url; });
  });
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
