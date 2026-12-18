import { Board } from './board';
import { loadHost, readScene } from './host';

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
  const scene = readScene(host);
  board.fit(scene);
  await board.show(scene);
  hud.innerHTML = `<b>Trenches</b><br>${scenario}: ${scene.width}" x ${scene.depth}", ${scene.terrain.length} terrain pieces, ${scene.models.length} models`;
  status.classList.add('done');
  (window as unknown as { trenches: unknown }).trenches = { board, host, scene };
}

main().catch((problem) => {
  status.classList.remove('done');
  status.textContent = `Could not start: ${problem instanceof Error ? problem.message : String(problem)}`;
  console.error(problem);
});
