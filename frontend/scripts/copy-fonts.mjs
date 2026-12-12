// Excalidraw loads a missing font from a public CDN, so we serve all of them.
// Assistant is left out: Vite already bundles it from Excalidraw's CSS, and its
// file names have no hash, while nginx caches /assets/ forever.
import { cp, rm } from 'node:fs/promises';
import { basename } from 'node:path';
import { fileURLToPath } from 'node:url';

const source = fileURLToPath(
  new URL('../node_modules/@excalidraw/excalidraw/dist/prod/fonts', import.meta.url),
);
const target = fileURLToPath(new URL('../public/assets/excalidraw/fonts', import.meta.url));

await rm(target, { recursive: true, force: true });

await cp(source, target, {
  recursive: true,
  dereference: true,
  filter: (path) => basename(path) !== 'Assistant',
});
