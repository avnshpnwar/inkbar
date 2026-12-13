import type { SceneElement, SceneElements } from '../board';
import type { SceneEditor } from '../ports';
import { type ElementVersion, isNewer } from './elementVersion';

// the server's default limits are 512 KB for a shape and 1 MB for a message
const MAX_ELEMENT_BYTES = 512 * 1024;
const MAX_PUSH_BYTES = 768 * 1024;

const textEncoder = new TextEncoder();

interface ServerVersion extends ElementVersion {
  readonly isDeleted: boolean;
}

export interface OutgoingChanges {
  elements: SceneElements;
  // the versions as they were sent, because the editor changes shapes in place
  versions: ReadonlyMap<string, ServerVersion>;
  // false when something has to wait for a later message
  isComplete: boolean;
  hasTooLarge: boolean;
}

// Compares the shapes in the editor with what the server has, in both directions.
export class ElementSync {
  readonly #editor: SceneEditor;
  // false for a shape that has to wait, such as one whose image is still uploaded
  readonly #isReady: (element: SceneElement) => boolean;
  readonly #serverVersions = new Map<string, ServerVersion>();
  // The editor ignores a change to the shape that is being edited right now. It is
  // tried again until the editor takes it or has something newer.
  readonly #postponed = new Map<string, SceneElement>();
  // shapes the editor does not accept, such as ones with an unknown type
  readonly #unusable = new Set<string>();

  constructor(
    editor: SceneEditor,
    savedElements: SceneElements,
    isReady: (element: SceneElement) => boolean,
  ) {
    this.#editor = editor;
    this.#isReady = isReady;
    this.#recordVersions(savedElements);
  }

  receive(elements: SceneElements) {
    this.#recordVersions(elements);

    for (const element of elements) {
      this.#unusable.delete(element.id);

      if (isNewer(element, this.#postponed.get(element.id))) {
        this.#postponed.set(element.id, element);
      }
    }

    this.applyPostponed();
  }

  // For a server that restarted and may have lost changes this browser still has.
  forgetServerVersions() {
    this.#serverVersions.clear();
    this.#postponed.clear();
  }

  // the complete drawing, so what the editor still lacks afterwards is unusable
  receiveScene(elements: SceneElements) {
    this.receive(elements);

    const local = this.#getLocalElements();

    for (const element of elements) {
      if (!local.has(element.id)) this.#unusable.add(element.id);
    }
  }

  applyPostponed() {
    if (this.#postponed.size === 0) return;

    const before = this.#getLocalElements();

    for (const [id, element] of this.#postponed) {
      const current = before.get(id);

      // also drops the echo of my own changes
      if (current !== undefined && !isNewer(element, current)) this.#postponed.delete(id);
    }

    if (this.#postponed.size === 0) return;

    this.#editor.merge([...this.#postponed.values()]);

    const after = this.#getLocalElements();

    for (const [id, element] of this.#postponed) {
      const current = after.get(id);

      if (current === undefined || !isNewer(element, current)) this.#postponed.delete(id);
    }
  }

  // True when the editor lost or replaced shapes by itself, for example by opening a
  // file. Shapes are never deleted for everyone because of that.
  isBehindServer(): boolean {
    const local = this.#getLocalElements();

    for (const [id, serverVersion] of this.#serverVersions) {
      if (this.#postponed.has(id) || this.#unusable.has(id)) continue;

      const current = local.get(id);

      if (current === undefined ? !serverVersion.isDeleted : isNewer(serverVersion, current)) {
        return true;
      }
    }

    return false;
  }

  hasChanges(): boolean {
    return this.#editor.getElements().some((element) => this.#isChanged(element));
  }

  takeChanges(): OutgoingChanges {
    const elements: SceneElement[] = [];
    const versions = new Map<string, ServerVersion>();
    let bytes = 0;
    let isComplete = true;
    let hasTooLarge = false;

    for (const element of this.#editor.getElements()) {
      if (!this.#isChanged(element)) continue;

      if (!this.#isReady(element)) {
        isComplete = false;
        continue;
      }

      const elementBytes = textEncoder.encode(JSON.stringify(element)).length;

      if (elementBytes > MAX_ELEMENT_BYTES) {
        // not tried again until it changes
        this.#serverVersions.set(element.id, toServerVersion(element));
        hasTooLarge = true;
        continue;
      }

      if (bytes + elementBytes > MAX_PUSH_BYTES) {
        isComplete = false;
        break;
      }

      bytes += elementBytes;
      elements.push(element);
      versions.set(element.id, toServerVersion(element));
    }

    return { elements, versions, isComplete, hasTooLarge };
  }

  // called when the server has answered, not when the changes were sent
  confirm(changes: OutgoingChanges) {
    for (const [id, version] of changes.versions) this.#recordVersion(id, version);
  }

  #isChanged(element: SceneElement): boolean {
    const serverVersion = this.#serverVersions.get(element.id);

    if (!isNewer(element, serverVersion)) return false;

    // the editor may drop an unfinished shape again, without a trace
    return serverVersion !== undefined || !this.#editor.isUnfinished(element);
  }

  #recordVersions(elements: SceneElements) {
    for (const element of elements) this.#recordVersion(element.id, toServerVersion(element));
  }

  #recordVersion(id: string, version: ServerVersion) {
    if (isNewer(version, this.#serverVersions.get(id))) this.#serverVersions.set(id, version);
  }

  #getLocalElements(): Map<string, SceneElement> {
    return new Map(this.#editor.getElements().map((element) => [element.id, element]));
  }
}

function toServerVersion(element: SceneElement): ServerVersion {
  return {
    version: element.version,
    versionNonce: element.versionNonce,
    isDeleted: element.isDeleted,
  };
}
