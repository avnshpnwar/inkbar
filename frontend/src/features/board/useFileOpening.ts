import { type DragEvent, useEffect, useEffectEvent, useRef, useState } from 'react';
import { chooseFile, type Drawing, readDrawing } from './drawingFile';
import type { ExcalidrawEditor } from './excalidrawEditor';
import { focusEditor } from './focusEditor';

// Opening a file replaces the drawing for everyone, and Excalidraw does not always ask.
// So all ways to open one come through here: the menu, Ctrl+O and dropping a file.
export function useFileOpening(
  editor: ExcalidrawEditor | null,
  isAllowed: boolean,
  onUnreadable: () => void,
) {
  // waits for the answer of the person
  const [drawing, setDrawing] = useState<Drawing | null>(null);
  const passedOnDrop = useRef<Event>(null);

  const replaceWith = (newDrawing: Drawing) => {
    editor?.replaceDrawing(newDrawing);
    setDrawing(null);
    focusEditor();
  };

  const offer = (newDrawing: Drawing) => {
    if (editor?.isEmpty()) replaceWith(newDrawing);
    else setDrawing(newDrawing);
  };

  const openFile = () =>
    chooseFile(async (file) => {
      const newDrawing = await readDrawing(file);

      if (newDrawing === null) onUnreadable();
      else offer(newDrawing);
    });

  const handleDrop = async (event: DragEvent) => {
    const { target, clientX, clientY } = event;
    const file = event.dataTransfer.files[0];

    if (file === undefined || event.nativeEvent === passedOnDrop.current) return;

    event.preventDefault();
    event.stopPropagation();

    const newDrawing = await readDrawing(file);

    if (newDrawing !== null) {
      offer(newDrawing);

      return;
    }

    // Excalidraw adds images and libraries itself
    const dataTransfer = new DataTransfer();

    dataTransfer.items.add(file);
    passedOnDrop.current = new window.DragEvent('drop', {
      bubbles: true,
      cancelable: true,
      clientX,
      clientY,
      dataTransfer,
    });
    target.dispatchEvent(passedOnDrop.current);
  };

  const handleCtrlO = useEffectEvent((event: KeyboardEvent) => {
    const isCtrlO = (event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'o';

    if (!isCtrlO || !isAllowed) return;

    // the browser would leave the board and show the file
    event.preventDefault();

    const isDialogOpen = document.querySelector('[role="dialog"]') !== null;

    if (!isDialogOpen) openFile();
  });

  useEffect(() => {
    const listener = (event: KeyboardEvent) => handleCtrlO(event);

    window.addEventListener('keydown', listener);

    return () => window.removeEventListener('keydown', listener);
  }, []);

  const cancel = () => {
    setDrawing(null);
    focusEditor();
  };

  return { drawing: isAllowed ? drawing : null, openFile, handleDrop, replaceWith, cancel };
}
