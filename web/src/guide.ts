// The first-game guide: one short card, shown over the main menu on the first visit and again from "How to play".
import { guideSeen, setGuideSeen } from './store';

const STEPS = [
  'Place your models in your zone.',
  'Choose your model, <b>Activate</b>, then an action above its head.',
  'Pick a point or a target, then <b>Confirm</b>.',
  'The diamond at the top right shows how to score.',
];

export function openGuide(): void {
  if (document.getElementById('guide')) return;
  setGuideSeen();
  const box = document.createElement('div');
  box.id = 'guide';
  box.innerHTML = `<div class="sheet" role="dialog" aria-labelledby="guidehead"><h3 id="guidehead">How to play</h3><ol>${STEPS.map((s) => `<li>${s}</li>`).join('')}</ol><button data-guide="close">Got it</button></div>`;
  const close = (): void => { box.remove(); window.removeEventListener('keydown', esc); };
  const esc = (e: KeyboardEvent): void => { if (e.key === 'Escape') close(); };
  // The button, or a click on the dark outside the card.
  box.addEventListener('click', (e) => { if (e.target === box || (e.target as HTMLElement).closest('[data-guide]')) close(); });
  window.addEventListener('keydown', esc);
  document.body.appendChild(box);
  box.querySelector('button')!.focus();
}

export function firstVisitGuide(): void {
  if (!guideSeen()) openGuide();
}
