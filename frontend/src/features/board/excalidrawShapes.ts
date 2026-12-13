import {
  bumpVersion,
  newElementWith,
  reconcileElements,
  restoreElements,
} from '@excalidraw/excalidraw';
import type { RemoteExcalidrawElement } from '@excalidraw/excalidraw/data/reconcile';
import type { OrderedExcalidrawElement } from '@excalidraw/excalidraw/element/types';
import type { AppState } from '@excalidraw/excalidraw/types';
import type { SceneElements } from '@/core/board';

export type Shapes = readonly OrderedExcalidrawElement[];

type ShapeVersion = Pick<OrderedExcalidrawElement, 'version' | 'versionNonce' | 'updated'>;
type ReceivedShape = ShapeVersion & Pick<OrderedExcalidrawElement, 'index'>;

// Repairs what came from the server, such as fields an older Excalidraw did not have.
export function restoreShapes(elements: SceneElements): Shapes {
  const shapes = (elements as Shapes).toSorted(compareOrder);
  const sources = new Map(shapes.map((shape) => [shape.id, shape]));
  const restored = restoreElements(shapes, null);

  for (const shape of restored) {
    const source = sources.get(shape.id);

    if (source !== undefined) setVersion(shape, source);
  }

  return restored;
}

// The old shapes are deleted and not just left out, or they would come back from the
// server. A file saved from this board has shapes with the same ids, and those must be
// newer than the ones here.
export function replaceShapes(oldShapes: Shapes, newShapes: Shapes): Shapes {
  const oldById = new Map(oldShapes.map((shape) => [shape.id, shape]));
  const newIds = new Set(newShapes.map((shape) => shape.id));

  const deleted = oldShapes
    .filter((shape) => !newIds.has(shape.id))
    .map((shape) => (shape.isDeleted ? shape : newElementWith(shape, { isDeleted: true })));

  const added = newShapes.map((shape) => {
    const old = oldById.get(shape.id);

    return old === undefined
      ? shape
      : bumpVersion({ ...shape }, Math.max(shape.version, old.version));
  });

  return [...deleted, ...added];
}

// Two people who add a shape at the same moment get the same place in the order.
// Excalidraw then moves one of them, which counts as an edit. If every browser sent
// that edit, it could replace what the other person is still drawing. So only the
// browser where the shape was last changed sends it. The others move the shape for
// themselves, and start from the received place again in the next merge, because the
// order must not depend on when something arrived.
export class ShapeMerger {
  readonly #received = new Map<string, ReceivedShape>();

  constructor(openedElements: SceneElements) {
    this.#recordReceived(openedElements as Shapes);
  }

  // The shapes after the merge, or null when nothing changes.
  merge(localShapes: Shapes, elements: SceneElements, appState: AppState): Shapes | null {
    const remoteShapes = prepareRemoteShapes(localShapes, elements as Shapes);

    this.#recordReceived(elements as Shapes);

    const receivedShapes = [...localShapes, ...remoteShapes].flatMap((shape) => {
      const received = this.#received.get(shape.id);

      return received !== undefined && isSameVersion(shape, received) ? [{ shape, received }] : [];
    });

    for (const { shape, received } of receivedShapes) {
      if (received.index) Object.assign(shape, { index: received.index });
    }

    const merged: Shapes = reconcileElements(
      localShapes,
      remoteShapes as RemoteExcalidrawElement[],
      appState,
    );

    for (const { shape, received } of receivedShapes) setVersion(shape, received);

    const isSame =
      merged.length === localShapes.length &&
      merged.every((shape, index) => shape === localShapes[index]);

    return isSame ? null : merged;
  }

  #recordReceived(shapes: Shapes) {
    for (const { id, version, versionNonce, updated, index } of shapes) {
      this.#received.set(id, { version, versionNonce, updated, index });
    }
  }
}

function prepareRemoteShapes(localShapes: Shapes, elements: Shapes): OrderedExcalidrawElement[] {
  const localIds = new Set(localShapes.map((shape) => shape.id));
  const restored = new Map(restoreShapes(elements).map((shape) => [shape.id, shape]));

  return elements.flatMap((element) => {
    const shape = restored.get(element.id);

    if (shape !== undefined) return [shape];

    // the repair drops shapes without a size, but the one here must still follow
    return localIds.has(element.id) ? [{ ...element }] : [];
  });
}

function isSameVersion(shape: OrderedExcalidrawElement, received: ReceivedShape): boolean {
  return shape.version === received.version && shape.versionNonce === received.versionNonce;
}

function setVersion(
  shape: OrderedExcalidrawElement,
  { version, versionNonce, updated }: ShapeVersion,
) {
  Object.assign(shape, { version, versionNonce, updated });
}

function compareOrder(a: OrderedExcalidrawElement, b: OrderedExcalidrawElement): number {
  if (a.index !== b.index) return a.index < b.index ? -1 : 1;

  return a.id < b.id ? -1 : 1;
}
