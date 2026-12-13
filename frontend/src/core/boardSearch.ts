import type { BoardSearchItem } from './board';
import { type BoardError, toBoardError } from './boardError';
import { Observable } from './observable';
import type { BoardApi, Clock } from './ports';

const TYPING_PAUSE_MS = 200;

export interface BoardSearchState {
  status: 'idle' | 'searching' | 'done' | 'failed';
  items: readonly BoardSearchItem[];
  error?: BoardError;
}

const idle: BoardSearchState = { status: 'idle', items: [] };

// Search as you type: waits for a short pause and ignores answers that are too late.
export class BoardSearch extends Observable<BoardSearchState> {
  readonly #api: BoardApi;
  readonly #clock: Clock;
  #cancelCurrent = () => {};

  constructor(api: BoardApi, clock: Clock) {
    super(idle);
    this.#api = api;
    this.#clock = clock;
  }

  search(text: string) {
    this.#cancelCurrent();

    const query = text.trim();

    if (query === '') {
      this.#cancelCurrent = () => {};
      this.set(idle);

      return;
    }

    // the old results stay until the new ones arrive, so the list does not flicker
    this.set({ status: 'searching', items: this.getSnapshot().items });

    const request = new AbortController();
    const cancelWait = this.#clock.schedule(
      () => void this.#run(query, request.signal),
      TYPING_PAUSE_MS,
    );

    this.#cancelCurrent = () => {
      cancelWait();
      request.abort();
    };
  }

  async #run(query: string, signal: AbortSignal) {
    try {
      const items = await this.#api.searchBoards(query, signal);

      if (!signal.aborted) this.set({ status: 'done', items });
    } catch (error) {
      if (signal.aborted) return;

      const boardError = toBoardError(error);

      // only symbols such as "+" were typed, so nothing can match
      if (boardError.reason === 'invalid') this.set({ status: 'done', items: [] });
      else this.set({ status: 'failed', items: [], error: boardError });
    }
  }
}
