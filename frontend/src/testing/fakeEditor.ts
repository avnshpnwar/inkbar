import type { SceneElement, SceneElements } from '@/core/board';
import type { SceneEditor } from '@/core/ports';
import { isNewer } from '@/core/sync/elementVersion';

// Behaves like Excalidraw where it matters for syncing.
export class FakeEditor implements SceneEditor {
  // Excalidraw ignores changes from others to the shape that is being edited
  editedId: string | null = null;
  readonly unfinishedIds = new Set<string>();
  // shapes of a type this editor does not know
  readonly unknownIds = new Set<string>();
  onChange = () => {};

  readonly #shapes = new Map<string, SceneElement>();

  constructor(shapes: SceneElements = []) {
    for (const shape of shapes) this.#shapes.set(shape.id, shape);
  }

  getElements(): SceneElements {
    return [...this.#shapes.values()];
  }

  getShape(id: string): SceneElement | undefined {
    return this.#shapes.get(id);
  }

  isUnfinished(element: SceneElement): boolean {
    return this.unfinishedIds.has(element.id);
  }

  merge(elements: SceneElements) {
    const accepted = elements.filter(
      (element) =>
        element.id !== this.editedId &&
        !this.unknownIds.has(element.id) &&
        isNewer(element, this.#shapes.get(element.id)),
    );

    if (accepted.length > 0) this.draw(...accepted);
  }

  // what the person does: add, change or delete shapes
  draw(...shapes: SceneElement[]) {
    for (const shape of shapes) this.#shapes.set(shape.id, shape);

    this.onChange();
  }

  // what opening a file does: the shapes are gone, but nobody deleted them
  clearWithoutDeleting() {
    this.#shapes.clear();
    this.onChange();
  }
}
