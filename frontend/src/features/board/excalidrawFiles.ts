import { CaptureUpdateAction, newElementWith } from '@excalidraw/excalidraw';
import type { FileId } from '@excalidraw/excalidraw/element/types';
import type {
  BinaryFileData,
  DataURL,
  ExcalidrawImperativeAPI,
} from '@excalidraw/excalidraw/types';
import type { BoardFile } from '@/core/board';
import type { SceneFiles } from '@/core/ports';

export class ExcalidrawFiles implements SceneFiles {
  readonly #api: ExcalidrawImperativeAPI;

  constructor(api: ExcalidrawImperativeAPI) {
    this.#api = api;
  }

  getFile(fileId: string): BoardFile | null {
    const file = this.#api.getFiles()[fileId];

    return file === undefined
      ? null
      : { id: file.id, mimeType: file.mimeType, dataUrl: file.dataURL };
  }

  addFile({ id, mimeType, dataUrl }: BoardFile) {
    this.#api.addFiles([
      {
        id: id as FileId,
        // the server accepts only images
        mimeType: mimeType as BinaryFileData['mimeType'],
        dataURL: dataUrl as DataURL,
        created: Date.now(),
      },
    ]);
  }

  deleteImages(fileId: string) {
    const elements = this.#api
      .getSceneElementsIncludingDeleted()
      .map((shape) =>
        shape.type === 'image' && shape.fileId === fileId && !shape.isDeleted
          ? newElementWith(shape, { isDeleted: true })
          : shape,
      );

    this.#api.updateScene({ elements, captureUpdate: CaptureUpdateAction.NEVER });
  }
}
