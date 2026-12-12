import type { Board, SceneElements } from './board';
import { type BoardError, toBoardError } from './boardError';
import { Observable } from './observable';
import type { BoardApi } from './ports';
import type { RecentBoards } from './recentBoards';

export type BoardOpeningState =
  | { status: 'loading' }
  | { status: 'open'; board: Board; elements: SceneElements }
  | { status: 'failed'; error: BoardError };

// Loads a board and its saved drawing, once.
export class BoardOpening extends Observable<BoardOpeningState> {
  readonly #boardId: string;
  readonly #api: BoardApi;
  readonly #recentBoards: RecentBoards;
  #isStarted = false;

  constructor(boardId: string, api: BoardApi, recentBoards: RecentBoards) {
    super({ status: 'loading' });
    this.#boardId = boardId;
    this.#api = api;
    this.#recentBoards = recentBoards;
  }

  async start() {
    if (this.#isStarted) return;

    this.#isStarted = true;

    try {
      const [board, elements] = await Promise.all([
        this.#api.getBoard(this.#boardId),
        this.#api.getScene(this.#boardId),
      ]);

      this.#recentBoards.add(board);
      this.set({ status: 'open', board, elements });
    } catch (error) {
      this.set({ status: 'failed', error: toBoardError(error) });
    }
  }
}
