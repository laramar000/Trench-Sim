// Builds the static release: node scripts/release.mjs [publish-dir] [out-dir]
//   A folder of plain files (default web/release) that any static web host can serve as is: index.html, app/, wasm/,
//   content/, assets/, sky/. No server code. The WebAssembly files are left uncompressed so every host can compress them itself
//   (the sizes below are the compressed ones a visitor downloads). `node scripts/serve.mjs release` tries it locally.
import fs from 'node:fs';
import path from 'node:path';
import zlib from 'node:zlib';
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const web = path.resolve(here, '..');
const out = path.resolve(process.argv[3] ?? path.join(web, 'release'));
const run = (cmd, args) => execFileSync(cmd, args, { cwd: web, stdio: 'inherit' });

// A fresh publish every time, so no stale fingerprinted files from an older build are shipped.
if (!process.argv[2]) fs.rmSync(path.join(web, '.wasm-publish'), { recursive: true, force: true });
run('node', ['scripts/prepare.mjs', ...(process.argv[2] ? [process.argv[2]] : [])]);
run('npx', ['tsc', '--noEmit']);
run('npx', ['vite', 'build', '--outDir', out, '--emptyOutDir']);

// Drop the precompressed twins (br, gz): plain hosts compress on their own, and a host that cannot would serve them
// without the encoding header and break the loader.
const fw = path.join(out, 'wasm/_framework');
for (const f of fs.readdirSync(fw)) if (/\.(br|gz)$/.test(f)) fs.rmSync(path.join(fw, f));

let raw = 0, gz = 0, files = 0;
(function walk(d) { for (const e of fs.readdirSync(d, { withFileTypes: true })) { const p = path.join(d, e.name); if (e.isDirectory()) walk(p); else { const b = fs.readFileSync(p); raw += b.length; files++; gz += /\.(webp|png|glb)$/.test(e.name) ? b.length : zlib.gzipSync(b).length; } } })(out);
const mb = (n) => (n / 1048576).toFixed(1);
console.log(`release: ${out}\n  ${files} files, ${mb(raw)} MiB on disk, about ${mb(gz)} MiB to download once gzip is on`);
