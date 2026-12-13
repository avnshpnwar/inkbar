import type { BoardFile, SceneElement, SceneElements } from '../board';
import { type BoardError, type BoardErrorReason, toBoardError } from '../boardError';
import type { BoardApi, Clock, SceneEditor, SceneFiles } from '../ports';

const RETRY_DELAY_MS = 5_000;
const MAX_UPLOAD_ATTEMPTS = 3;

// what may work a moment later
const temporaryReasons: readonly BoardErrorReason[] = ['unreachable', 'busy'];

export interface BoardFilesEvents {
  // a shape may be sent now that could not be sent before, or it is time to try again
  onChanged(): void;
  // the image was removed from the board
  onRefused(error: BoardError): void;
}

// Brings images to the server before the shapes that use them, and gets the images
// that others added.
export class BoardFiles {
  readonly #boardId: string;
  readonly #api: BoardApi;
  readonly #clock: Clock;
  readonly #events: BoardFilesEvents;

  #editor: SceneEditor | null = null;
  #files: SceneFiles | null = null;

  readonly #onServer = new Set<string>();
  // neither here nor on the server, for example after copying only the shape
  readonly #missing = new Set<string>();
  // on the way, or waiting for another try
  readonly #busy = new Set<string>();
  readonly #uploadAttempts = new Map<string, number>();
  readonly #retries = new Set<() => void>();

  constructor(boardId: string, api: BoardApi, clock: Clock, events: BoardFilesEvents) {
    this.#boardId = boardId;
    this.#api = api;
    this.#clock = clock;
    this.#events = events;
  }

  start(editor: SceneEditor, files: SceneFiles) {
    this.#editor = editor;
    this.#files = files;
  }

  stop() {
    for (const cancel of this.#retries) cancel();

    this.#retries.clear();
    this.#busy.clear();
    this.#editor = null;
    this.#files = null;
  }

  // The image of a deleted shape may never have reached the server.
  receive(elements: SceneElements) {
    for (const { fileId, isDeleted } of elements) {
      if (fileId && !isDeleted) this.#onServer.add(fileId);
    }
  }

  // nobody should get a shape without its image
  isReady({ fileId, isDeleted }: SceneElement): boolean {
    if (!fileId || isDeleted || this.#onServer.has(fileId)) return true;

    return this.#missing.has(fileId) && this.#files?.getFile(fileId) === null;
  }

  // starts what is necessary and does not wait for it
  update() {
    if (this.#editor === null || this.#files === null) return;

    for (const { fileId, isDeleted } of this.#editor.getElements()) {
      if (!fileId || isDeleted || this.#busy.has(fileId)) continue;

      const file = this.#files.getFile(fileId);

      if (file === null) {
        if (!this.#missing.has(fileId)) void this.#download(fileId, this.#files);
      } else if (!this.#onServer.has(fileId)) {
        void this.#upload(file, this.#files);
      }
    }
  }

  async #upload(file: BoardFile, files: SceneFiles) {
    this.#busy.add(file.id);

    try {
      await this.#api.uploadFile(this.#boardId, file);
      this.#onServer.add(file.id);
      this.#uploadAttempts.delete(file.id);
    } catch (error) {
      if (files === this.#files) this.#uploadFailed(file.id, toBoardError(error), files);

      return;
    }

    if (files === this.#files) this.#finish(file.id);
  }

  #uploadFailed(fileId: string, error: BoardError, files: SceneFiles) {
    const attempts = (this.#uploadAttempts.get(fileId) ?? 0) + 1;
    const isTemporary =
      temporaryReasons.includes(error.reason) ||
      (error.reason === 'unknown' && attempts < MAX_UPLOAD_ATTEMPTS);

    if (isTemporary) {
      this.#uploadAttempts.set(fileId, attempts);
      this.#retryLater(fileId);

      return;
    }

    this.#uploadAttempts.delete(fileId);
    files.deleteImages(fileId);
    this.#finish(fileId);
    this.#events.onRefused(error);
  }

  async #download(fileId: string, files: SceneFiles) {
    this.#busy.add(fileId);

    try {
      const file = await this.#api.getFile(this.#boardId, fileId);

      this.#onServer.add(fileId);

      if (files !== this.#files) return;

      files.addFile(file);
    } catch (error) {
      if (files !== this.#files) return;

      if (toBoardError(error).reason !== 'notFound') {
        this.#retryLater(fileId);

        return;
      }

      this.#missing.add(fileId);
    }

    this.#finish(fileId);
  }

  #retryLater(fileId: string) {
    const cancel = this.#clock.schedule(() => {
      this.#retries.delete(cancel);
      this.#finish(fileId);
    }, RETRY_DELAY_MS);

    this.#retries.add(cancel);
  }

  #finish(fileId: string) {
    this.#busy.delete(fileId);
    this.#events.onChanged();
  }
}
