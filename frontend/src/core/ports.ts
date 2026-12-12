import type { Board, BoardScene, BoardSearchItem, SceneElement, SceneElements } from './board';

// Every method fails with a BoardError.
export interface BoardApi {
  createBoard(name: string, isSearchable: boolean): Promise<Board>;
  getBoard(boardId: string): Promise<Board>;
  getScene(boardId: string): Promise<BoardScene>;
  searchBoards(query: string, signal: AbortSignal): Promise<BoardSearchItem[]>;
}

export interface SavedPosition {
  epoch: string;
  seq: number;
}

export interface SceneFrame {
  epoch: string;
  seq: number;
  elements: SceneElements;
}

export interface BoardEvents {
  onFrame(frame: SceneFrame): void;
  // every change up to this position is in the database
  onSaved(saved: SavedPosition): void;
  onChangesRefused(): void;
  // not called after close
  onClosed(): void;
}

export interface JoinRequest {
  name: string;
  epoch: string;
  lastSeq: number;
}

export interface JoinAnswer {
  seq: number;
  savedSeq: number;
  // what changed since the request's position, or null when the scene must be loaded
  elements: SceneElements | null;
}

export interface BoardConnector {
  // Fails with a BoardError. A connection that is lost does not come back.
  connect(boardId: string, events: BoardEvents): Promise<BoardConnection>;
}

export interface BoardConnection {
  // fails with a BoardError that says why the server refused
  join(request: JoinRequest): Promise<JoinAnswer>;
  // Answers when the server has the changes: they are in the database once the saved
  // position reaches the returned seq.
  pushElements(elements: SceneElements): Promise<number>;
  saveNow(): Promise<void>;
  close(): void;
}

// The drawing on the screen.
export interface SceneEditor {
  // deleted shapes included
  getElements(): SceneElements;
  // keeps the newer version of each shape and does not enter the undo history
  merge(elements: SceneElements): void;
  // a shape that was only just started, without a size or text yet
  isUnfinished(element: SceneElement): boolean;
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
