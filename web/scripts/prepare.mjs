// Fills web/public for the page: the WebAssembly host (dotnet publish output), the rules content and the art.
//   node scripts/prepare.mjs [publish-dir]      (default: build it with `dotnet publish src/Web.Host -c Release`)
import fs from 'node:fs';
import path from 'node:path';
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '../..');
const pub = path.resolve(here, '../public');
let publish = process.argv[2] ? path.resolve(process.argv[2]) : path.resolve(here, '../.wasm-publish');
if (!process.argv[2]) {
  execFileSync('dotnet', ['publish', path.join(root, 'src/Web.Host'), '-c', 'Release', '-o', publish], { stdio: 'inherit' });
}

fs.rmSync(path.join(pub, 'wasm'), { recursive: true, force: true });
fs.cpSync(path.join(publish, 'wwwroot/_framework'), path.join(pub, 'wasm/_framework'), { recursive: true });

// Rules content: copied, plus a manifest so the page can write every file into the WebAssembly file system.
fs.rmSync(path.join(pub, 'content'), { recursive: true, force: true });
fs.cpSync(path.join(root, 'content'), path.join(pub, 'content'), { recursive: true });
const files = [];
(function walk(dir) {
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, e.name);
    if (e.isDirectory()) walk(full); else files.push(path.relative(path.join(pub, 'content'), full).split(path.sep).join('/'));
  }
})(path.join(pub, 'content'));
fs.writeFileSync(path.join(pub, 'content/manifest.json'), JSON.stringify(files));

// The High graphics sky (web/art/README.md).
fs.mkdirSync(path.join(pub, 'sky'), { recursive: true });
fs.copyFileSync(path.resolve(here, '../art/overcast_soil_puresky_1k.hdr'), path.join(pub, 'sky/overcast.hdr'));

// Art: the Godot project's assets with every figure's textures re-encoded as lossless WebP (tools/web/optimise_assets.py,
// P6: 73 MiB -> 27 MiB, not one pixel changed). The result is kept in web/.assets-cache (about 12 minutes to make once;
// delete the folder to make it again). WEB_ASSETS=link serves client/assets as they are instead.
const link = path.join(pub, 'assets');
fs.rmSync(link, { recursive: true, force: true });
const cache = path.resolve(here, '../.assets-cache');
let art = 'optimised';
if (process.env.WEB_ASSETS === 'link') {
  fs.symlinkSync(path.join(root, 'client/assets'), link, 'dir');
  art = 'linked';
} else {
  if (!fs.existsSync(path.join(cache, 'catalog.json'))) {
    execFileSync('python3', ['-I', path.join(root, 'tools/web/optimise_assets.py'), cache], { stdio: 'inherit' });
  }
  // Art added since the cache was made is copied in as it is (deleting the cache re-encodes everything).
  fs.cpSync(path.join(root, 'client/assets'), cache, { recursive: true, force: false });
  fs.symlinkSync(cache, link, 'dir');
}
console.log(`prepared: ${files.length} content files, wasm, ${art} assets`);
