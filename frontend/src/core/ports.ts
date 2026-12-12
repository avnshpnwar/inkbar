import type { Board, BoardSearchItem, SceneElements } from './board';

// Every method fails with a BoardError.
export interface BoardApi {
  createBoard(name: string, isSearchable: boolean): Promise<Board>;
  getBoard(boardId: string): Promise<Board>;
  getScene(boardId: string): Promise<SceneElements>;
  searchBoards(query: string, signal: AbortSignal): Promise<BoardSearchItem[]>;
}

// Small values kept on this computer.
export interface KeyValueStore {
  get(key: string): string | null;
  set(key: string, value: string): void;
  // called when another tab changes the value
  onExternalChange(key: string, listener: () => void): void;
}

export interface Clock {
  now(): number;
  // returns a function that cancels the call
  schedule(callback: () => void, delayMs: number): () => void;
}
