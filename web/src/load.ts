// Startup download progress: bytes of the rules engine, rules data and table art as they arrive.
const tracked = (url: string) => /\/(wasm|content|assets|sky)\//.test(url);

async function sizeOf(url: string): Promise<number> {
  try {
    const reply = await fetch(url, { method: 'HEAD' });
    const n = Number(reply.headers.get('content-length') || 0);
    return reply.ok && n > 0 ? n : 0;
  } catch { return 0; }
}

/** Bytes the first screen will download, so the bar has a full length from the start. */
export async function expectedLoad(base: string, sky: boolean): Promise<number> {
  const boot = await (await fetch(`${base}wasm/_framework/dotnet.js`)).text();
  const wasm = [...boot.matchAll(/"name":\s*"([^"]+\.wasm)"/g)].map((m) => `${base}wasm/_framework/${m[1]}`);
  const files: string[] = await (await fetch(`${base}content/manifest.json`)).json();
  const urls = [
    `${base}wasm/_framework/dotnet.js`,
    ...wasm,
    `${base}content/manifest.json`,
    ...files.map((name) => `${base}content/${name}`),
    `${base}assets/catalog.json`,
    `${base}assets/terrain/kit.glb`,
    ...(sky ? [`${base}sky/overcast.hdr`] : []),
  ];
  const sizes = await Promise.all(urls.map(sizeOf));
  return sizes.reduce((sum, n) => sum + n, 0);
}

export function watchDownloads(expected: number, report: (got: number, total: number) => void): () => void {
  const orig = window.fetch.bind(window);
  let got = 0;
  let total = Math.max(expected, 1);
  window.fetch = async (input: RequestInfo | URL, init?: RequestInit) => {
    const method = (init?.method ?? (typeof input === 'object' && 'method' in input ? input.method : 'GET')).toUpperCase();
    const res = await orig(input, init);
    if (method !== 'GET') return res;
    const url = typeof input === 'string' ? input : input instanceof URL ? input.href : input.url;
    if (!tracked(url) || !res.ok || !res.body) return res;
    const declared = Number(res.headers.get('content-length') || 0);
    if (declared > 0 && expected <= 0) total += declared;
    const reader = res.body.getReader();
    let mine = 0;
    const stream = new ReadableStream<Uint8Array>({
      async pull(controller) {
        const { done, value } = await reader.read();
        if (done) {
          if (declared <= 0 && expected <= 0) total += mine;
          report(got, Math.max(total, 1));
          controller.close();
          return;
        }
        mine += value.byteLength;
        got += value.byteLength;
        report(got, Math.max(total, 1));
        controller.enqueue(value);
      },
    });
    return new Response(stream, { status: res.status, statusText: res.statusText, headers: res.headers });
  };
  return () => { window.fetch = orig; };
}

export function showLoad(text: string, done: number, total: number): void {
  const box = document.getElementById('status')!;
  const label = document.getElementById('status-text');
  const bar = document.getElementById('status-bar');
  const pct = document.getElementById('status-pct');
  const meter = box.querySelector('[role=progressbar]');
  const n = total > 0 ? Math.max(0, Math.min(100, Math.round((100 * done) / total))) : 0;
  if (label) label.textContent = text;
  else box.textContent = text;
  if (bar) bar.style.width = `${n}%`;
  if (pct) pct.textContent = `${n}%`;
  meter?.setAttribute('aria-valuenow', String(n));
}
