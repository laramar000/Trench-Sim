import { defineConfig } from 'vite';

// The page is static. wasm/ (the .NET publish output), content/ (rules data) and assets/ (figures, textures) are filled
// by `npm run prepare-assets` and served from public/. A relative base lets the folder sit at any address (a site root,
// a sub-folder, GitHub Pages); the page's own script goes in app/ so it does not mix with the art in assets/.
export default defineConfig({
  base: './',
  server: { port: 5173, host: true },
  build: { target: 'es2022', assetsDir: 'app' },
});
