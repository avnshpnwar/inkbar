import type { Board, BoardChanges, BoardSnapshot } from './board';
import { toBoardError } from './boardError';
import type { BoardApi } from './ports';
import type { RecentBoards } from './recentBoards';

// What people do with a board from the board's menu. Keeps the recent boards correct.
// Every method fails with a BoardError.
export class BoardManager {
  readonly #api: BoardApi;
  readonly #recentBoards: RecentBoards;

  constructor(api: BoardApi, recentBoards: RecentBoards) {
    this.#api = api;
    this.#recentBoards = recentBoards;
  }

  async rename(boardId: string, name: string) {
    await this.#update(boardId, { name: name.trim() });
  }

  async showInSearch(boardId: string) {
    await this.#update(boardId, { isSearchable: true });
  }

  async hideFromSearch(boardId: string) {
    await this.#update(boardId, { isSearchable: false });
  }

  // Returns the new board.
  async copy(boardId: string, name: string, isSearchable: boolean): Promise<Board> {
    const copy = await this.#forgetIfGone(boardId, () =>
      this.#api.copyBoard(boardId, name, isSearchable),
    );

    // a hidden copy could not be found again without its link
    this.#recentBoards.add(copy);

    return copy;
  }

  // For everyone, at once.
  async delete(boardId: string) {
    await this.#forgetIfGone(boardId, () => this.#api.deleteBoard(boardId));

    this.#recentBoards.remove(boardId);
  }

  // the newest first
  getSnapshots(boardId: string): Promise<BoardSnapshot[]> {
    return this.#forgetIfGone(boardId, () => this.#api.getSnapshots(boardId));
  }

  // Returns the id of the new board. The old one does not change.
  restoreSnapshot(boardId: string, snapshotId: string): Promise<string> {
    return this.#api.restoreSnapshot(boardId, snapshotId);
  }

  async #update(boardId: string, changes: BoardChanges) {
    const board = await this.#forgetIfGone(boardId, () => this.#api.updateBoard(boardId, changes));

    this.#recentBoards.update(board);
  }

  async #forgetIfGone<T>(boardId: string, request: () => Promise<T>): Promise<T> {
    try {
      return await request();
    } catch (error) {
      const boardError = toBoardError(error);

      if (boardError.reason === 'notFound') this.#recentBoards.remove(boardId);

      throw boardError;
    }
  }
}
