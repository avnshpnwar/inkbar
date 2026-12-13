import { CaptureUpdateAction, isInvisiblySmallElement } from '@excalidraw/excalidraw';
import type { OrderedExcalidrawElement } from '@excalidraw/excalidraw/element/types';
import type { ExcalidrawImperativeAPI } from '@excalidraw/excalidraw/types';
import type { SceneElement, SceneElements } from '@/core/board';
import type { SceneEditor } from '@/core/ports';
import type { Drawing } from './drawingFile';
import { replaceShapes, ShapeMerger } from './excalidrawShapes';

export class ExcalidrawEditor implements SceneEditor {
  readonly #api: ExcalidrawImperativeAPI;
  readonly #merger: ShapeMerger;

  constructor(api: ExcalidrawImperativeAPI, openedElements: SceneElements) {
    this.#api = api;
    this.#merger = new ShapeMerger(openedElements);
  }

  getElements(): SceneElements {
    return this.#api.getSceneElementsIncludingDeleted();
  }

  merge(elements: SceneElements) {
    const merged = this.#merger.merge(
      this.#api.getSceneElementsIncludingDeleted(),
      elements,
      this.#api.getAppState(),
    );

    if (merged === null) return;

    this.#api.updateScene({ elements: merged, captureUpdate: CaptureUpdateAction.NEVER });
  }

  isEmpty(): boolean {
    return this.#api.getSceneElements().length === 0;
  }

  // for everyone, and it can be undone
  replaceDrawing({ shapes, images }: Drawing) {
    this.#api.addFiles(Object.values(images));
    this.#api.updateScene({
      elements: replaceShapes(this.#api.getSceneElementsIncludingDeleted(), shapes),
      appState: { selectedElementIds: {} },
      captureUpdate: CaptureUpdateAction.IMMEDIATELY,
    });
    this.#api.setViewport({ target: this.#api.getSceneElements(), fit: 'scale-down' });
  }

  isUnfinished(element: SceneElement): boolean {
    const shape = element as OrderedExcalidrawElement;

    return (
      isInvisiblySmallElement(shape) ||
      (shape.type === 'text' && shape.text === '') ||
      (shape.type === 'image' && shape.fileId === null)
    );
  }
}
