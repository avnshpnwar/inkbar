import type { KeyValueStore } from '@/core/ports';

// The browser's storage, with a second tab that can change it.
export class FakeStore implements KeyValueStore {
  readonly #values = new Map<string, string>();
  readonly #listeners = new Map<string, () => void>();

  get(key: string): string | null {
    return this.#values.get(key) ?? null;
  }

  set(key: string, value: string) {
    this.#values.set(key, value);
  }

  onExternalChange(key: string, listener: () => void) {
    this.#listeners.set(key, listener);
  }

  setInOtherTab(key: string, value: string) {
    this.#values.set(key, value);
    this.#listeners.get(key)?.();
  }
}
