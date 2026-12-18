import { Board } from './board';
import { loadHost, readScene, type Host } from './host';
import type { Scene } from './types';

declare global {
  interface Window { trenches: { board: Board; host: Host; scene: Scene; draw: () => Promise<void> } }
}
const base = import.meta.env.BASE_URL;
const status = document.getElementById('status')!;
const hud = document.getElementById('hud')!;
const params = new URLSearchParams(location.search);

async function main(): Promise<void> {
  const board = new Board(document.getElementById('view') as HTMLCanvasElement, base);
  const host = await loadHost(base, (text) => { status.textContent = text; });
  status.textContent = 'Setting up the table…';
  await board.load();
  const scenario = params.get('scenario') ?? 'ranged';
  const started = await host.GameStart(scenario, Number(params.get('seed') ?? 1));
  if (started !== 'ok') throw new Error(started);
  await host.GameBot(Number(params.get('bot') ?? 60));
  board.reset();
  let scene = readScene(host);
  board.fit(scene);
  const card = document.getElementById('card')!;
  const draw = async () => {
    scene = readScene(host);
    await board.show(scene);
    hud.innerHTML = `<b>Trenches</b><br>${scenario}: ${scene.width}" x ${scene.depth}", ${scene.terrain.length} terrain pieces, ${scene.models.length} models on the table`;
    window.trenches.scene = scene;
    showCard();
  };
  const showCard = () => {
    const m = scene.models.find((q) => q.id === board.selected);
    card.style.display = m ? 'block' : 'none';
    if (m) card.textContent = m.text;
  };
  board.onSelect = showCard;
  document.getElementById('bot')!.addEventListener('click', async () => { await host.GameBot(10); await draw(); });
  window.trenches = { board, host, scene, draw };
  await draw();
  status.classList.add('done');
}

main().catch((problem) => {
  status.classList.remove('done');
  status.textContent = `Could not start: ${problem instanceof Error ? problem.message : String(problem)}`;
  console.error(problem);
});
