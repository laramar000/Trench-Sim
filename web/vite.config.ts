import { defineConfig } from 'vite';

// The page is static. wasm/ (the .NET publish output), content/ (rules data) and assets/ (figures, textures) are filled
// by `npm run prepare-assets` and served from public/.
export default defineConfig({
  server: { port: 5173, host: true },
  build: { target: 'es2022' },
});
