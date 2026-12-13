import { loadSceneOrLibraryFromBlob, MIME_TYPES } from '@excalidraw/excalidraw';
import type { BinaryFiles } from '@excalidraw/excalidraw/types';
import type { Shapes } from './excalidrawShapes';

export interface Drawing {
  shapes: Shapes;
  images: BinaryFiles;
}

// must be called while handling a click or a key, or the browser refuses
export function chooseFile(onChosen: (file: File) => void) {
  const input = document.createElement('input');

  input.type = 'file';
  // "Export image" can put the drawing into a PNG or SVG
  input.accept = '.excalidraw,.json,.png,.svg';
  input.addEventListener('change', () => {
    const file = input.files?.[0];

    if (file !== undefined) onChosen(file);
  });
  input.click();
}

// null when there is no drawing in the file, such as in a photo or a library
export async function readDrawing(file: File): Promise<Drawing | null> {
  try {
    const content = await loadSceneOrLibraryFromBlob(file, null, null);

    if (content.type !== MIME_TYPES.excalidraw) return null;

    return { shapes: content.data.elements, images: content.data.files };
  } catch {
    return null;
  }
}
