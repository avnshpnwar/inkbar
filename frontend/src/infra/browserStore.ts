import type { KeyValueStore } from '@/core/ports';

// localStorage fails when it is full or switched off. Then values live only as
// long as the tab.
export class BrowserStore implements KeyValueStore {
  readonly #unsaved = new Map<string, string>();

  get(key: string): string | null {
    const unsaved = this.#unsaved.get(key);

    if (unsaved !== undefined) return unsaved;

    try {
      return localStorage.getItem(key);
    } catch {
      return null;
    }
  }

  set(key: string, value: string) {
    try {
      localStorage.setItem(key, value);
      this.#unsaved.delete(key);
    } catch {
      this.#unsaved.set(key, value);
    }
  }

  onExternalChange(key: string, listener: () => void) {
    window.addEventListener('storage', (event) => {
      // the key is null when everything was cleared
      if (event.key === key || event.key === null) listener();
    });
  }
}
