import { Observable } from './observable';
import type { KeyValueStore } from './ports';

export const MAX_USER_NAME_LENGTH = 50;

const STORE_KEY = 'whiteboard.name';

// The name others see. Empty until the person has entered one.
export class UserName extends Observable<string> {
  readonly #store: KeyValueStore;

  constructor(store: KeyValueStore) {
    super(store.get(STORE_KEY) ?? '');
    this.#store = store;

    store.onExternalChange(STORE_KEY, () => this.set(store.get(STORE_KEY) ?? ''));
  }

  change(name: string) {
    const trimmed = name.trim().slice(0, MAX_USER_NAME_LENGTH);

    if (trimmed === '') return;

    this.#store.set(STORE_KEY, trimmed);
    this.set(trimmed);
  }
}
