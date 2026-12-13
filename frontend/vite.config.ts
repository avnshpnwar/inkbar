import { fileURLToPath } from 'node:url';
import react from '@vitejs/plugin-react';
import type { Plugin } from 'vite';
import { defineConfig } from 'vitest/config';

const backend = 'http://localhost:5000';

// Excalidraw names a public CDN as the second source of every font. The browser
// never needs it, but reports each one as blocked by our security policy.
function removeFontCdn(): Plugin {
  const cdn = 'https://esm.sh/';
  let removed = false;

  return {
    name: 'remove-font-cdn',
    apply: 'build',
    transform(code, id) {
      if (!id.includes('@excalidraw/excalidraw') || !code.includes(cdn)) return null;

      removed = true;

      // the address is inside a template string
      return { code: code.replaceAll(cdn, '$' + '{location.origin}/'), map: null };
    },
    buildEnd(error) {
      if (error === undefined && !removed) {
        this.error('Excalidraw no longer contains its font CDN address. Update removeFontCdn.');
      }
    },
  };
}

export default defineConfig({
  plugins: [react(), removeFontCdn()],
  resolve: {
    alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) },
  },
  // Excalidraw's largest chunk is 1.8 MB, and only the board page loads it
  build: { chunkSizeWarningLimit: 2000 },
  // Node cannot load Excalidraw by itself, so the tests let Vite do it
  test: { server: { deps: { inline: [/excalidraw/] } } },
  server: {
    port: 3000,
    // the same origin as in production, so development needs no CORS
    proxy: {
      '/api': backend,
      '/hubs': { target: backend, ws: true },
    },
  },
});
