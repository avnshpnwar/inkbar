import type { BoardFile } from '@/core/board';
import type { SceneFiles } from '@/core/ports';
import type { FakeEditor } from './fakeEditor';
import { changeShape } from './shapes';

// The images in a FakeEditor.
export class FakeFiles implements SceneFiles {
  readonly #editor: FakeEditor;
  readonly #files = new Map<string, BoardFile>();

  constructor(editor: FakeEditor) {
    this.#editor = editor;
  }

  getFile(fileId: string): BoardFile | null {
    return this.#files.get(fileId) ?? null;
  }

  addFile(file: BoardFile) {
    this.#files.set(file.id, file);
  }

  deleteImages(fileId: string) {
    const images = this.#editor.getElements().filter((shape) => shape.fileId === fileId);

    this.#editor.draw(...images.map((image) => changeShape(image, { isDeleted: true })));
  }
}
