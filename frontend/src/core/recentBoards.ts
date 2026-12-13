import type { Board } from './board';
import { Observable } from './observable';
import type { Clock, KeyValueStore } from './ports';

export const MAX_RECENT_BOARDS = 20;

const STORE_KEY = 'whiteboard.recentBoards';

export interface RecentBoard extends Board {
  openedAt: number;
}

// Boards opened on this computer, the latest first.
export class RecentBoards extends Observable<readonly RecentBoard[]> {
  readonly #store: KeyValueStore;
  readonly #clock: Clock;

  constructor(store: KeyValueStore, clock: Clock) {
    super(parse(store.get(STORE_KEY)));
    this.#store = store;
    this.#clock = clock;

    store.onExternalChange(STORE_KEY, () => this.set(parse(store.get(STORE_KEY))));
  }

  add({ id, name, isSearchable }: Board) {
    const opened = { id, name, isSearchable, openedAt: this.#clock.now() };

    this.#save([opened, ...this.#loadWithout(id)].slice(0, MAX_RECENT_BOARDS));
  }

  // The board keeps its place in the list. One that is not in it is not added.
  update({ id, name, isSearchable }: Board) {
    const boards = parse(this.#store.get(STORE_KEY));

    this.#save(boards.map((board) => (board.id === id ? { ...board, name, isSearchable } : board)));
  }

  remove(boardId: string) {
    this.#save(this.#loadWithout(boardId));
  }

  // read again, because another tab may have added a board
  #loadWithout(boardId: string): RecentBoard[] {
    return parse(this.#store.get(STORE_KEY)).filter((board) => board.id !== boardId);
  }

  #save(boards: RecentBoard[]) {
    this.#store.set(STORE_KEY, JSON.stringify(boards));
    this.set(boards);
  }
}

// people and browser extensions can change the stored text
function parse(text: string | null): RecentBoard[] {
  if (text === null) return [];

  try {
    const value: unknown = JSON.parse(text);

    return Array.isArray(value) ? value.filter(isRecentBoard) : [];
  } catch {
    return [];
  }
}

function isRecentBoard(value: unknown): value is RecentBoard {
  if (typeof value !== 'object' || value === null) return false;

  const board = value as Partial<Record<keyof RecentBoard, unknown>>;

  return (
    typeof board.id === 'string' &&
    typeof board.name === 'string' &&
    typeof board.isSearchable === 'boolean' &&
    typeof board.openedAt === 'number'
  );
}
