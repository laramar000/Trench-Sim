import { Board } from './board';
import { Overlay } from './overlay';
import { Ui } from './ui';
import { loadHost, parseView, type Host } from './host';
import type { PlayView } from './types';

declare global {
  interface Window { trenches: { board: Board; host: Host; view: PlayView; act: (a: Record<string, unknown>) => Promise<PlayView> } }
}
const base = import.meta.env.BASE_URL;
const status = document.getElementById('status')!;
const params = new URLSearchParams(location.search);

async function main(): Promise<void> {
  const board = new Board(document.getElementById('view') as HTMLCanvasElement, base);
  const host = await loadHost(base, (text) => { status.textContent = text; });
  status.textContent = 'Setting up the table…';
  await board.load();
  const overlay = new Overlay(board.stage);
  const scenario = params.get('scenario') ?? 'ranged';
  let view!: PlayView;
  let sceneKey = '';
  let fitted = false;

  // Every action goes to the rules engine one at a time; the view that comes back is what is drawn.
  let queue: Promise<unknown> = Promise.resolve();
  const render = async (v: PlayView): Promise<PlayView> => {
    view = v;
    window.trenches.view = v;
    ui.update(v);
    if (v.scene) {
      const key = JSON.stringify(v.scene);
      if (key !== sceneKey) {
        sceneKey = key;
        if (!fitted) { board.fit(v.scene); fitted = true; }
        await board.show(v.scene);
      }
    }
    board.setSelected(v.selected);
    overlay.draw(v);
    return v;
  };
  const act = (a: Record<string, unknown>): Promise<PlayView> => {
    const next = queue.then(async () => {
      if (a.a === 'new') { await start(); return view; }
      return render(parseView(await host.PlayAct(JSON.stringify(a))));
    });
    queue = next.catch(() => undefined);
    return next;
  };
  const ui = new Ui((a) => { void act(a); });
  const start = async () => {
    board.reset();
    sceneKey = '';
    fitted = false;
    const started = await host.GameStart(scenario, Number(params.get('seed') ?? 1));
    if (started !== 'ok') throw new Error(started);
    const bot = Number(params.get('bot') ?? 0);
    if (bot > 0) await host.GameBot(bot);
    await render(parseView(host.PlayView()));
  };
  window.trenches = { board, host, view, act };

  board.onClick = (at, shift) => { void act({ a: 'click', x: at.x, y: at.y, shift }); };
  board.onRightClick = () => { void act({ a: 'right' }); };
  let hoverBusy = false;
  board.onHover = (at) => {
    if (!view?.usesCursor || view.mines || hoverBusy) return;
    hoverBusy = true;
    void act({ a: 'hover', x: at.x, y: at.y }).finally(() => { hoverBusy = false; });
  };
  window.addEventListener('keydown', (e) => {
    if (e.ctrlKey || e.metaKey || e.altKey || status.className !== 'done') return;
    const handled = /^[a-zA-Z0-9]$/.test(e.key) || [' ', 'Enter', 'Escape', 'Backspace', 'Tab', 'ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown'].includes(e.key);
    if (!handled) return;
    e.preventDefault();
    void act({ a: 'key', k: e.key, shift: e.shiftKey });
  });
  setInterval(() => { if (view && !view.ended && view.autoEnd !== undefined) void act({ a: 'tick', t: performance.now() / 1000 }); }, 400);

  await start();
  status.classList.add('done');
}

main().catch((problem) => {
  status.classList.remove('done');
  status.textContent = `Could not start: ${problem instanceof Error ? problem.message : String(problem)}`;
  console.error(problem);
});
