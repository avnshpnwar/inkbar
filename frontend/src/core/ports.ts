import type {
  Board,
  BoardChanges,
  BoardFile,
  BoardScene,
  BoardSearchItem,
  BoardSnapshot,
  SceneElement,
  SceneElements,
} from './board';
import type { Member, Person, Presence, Viewport } from './people';

// Every method fails with a BoardError.
export interface BoardApi {
  createBoard(name: string, isSearchable: boolean): Promise<Board>;
  getBoard(boardId: string): Promise<Board>;
  updateBoard(boardId: string, changes: BoardChanges): Promise<Board>;
  // for everyone
  deleteBoard(boardId: string): Promise<void>;
  // returns the new board
  copyBoard(boardId: string, name: string, isSearchable: boolean): Promise<Board>;
  // the newest first
  getSnapshots(boardId: string): Promise<BoardSnapshot[]>;
  // returns the id of the new board
  restoreSnapshot(boardId: string, snapshotId: string): Promise<string>;
  getScene(boardId: string): Promise<BoardScene>;
  // sending the same file again does nothing
  uploadFile(boardId: string, file: BoardFile): Promise<void>;
  getFile(boardId: string, fileId: string): Promise<BoardFile>;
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

// what another browser sent, unchecked
export interface MemberPayload {
  userId: string;
  payload: unknown;
}

export type PeopleEvent =
  | { type: 'joined'; member: Member }
  | { type: 'left'; userId: string }
  | { type: 'presence'; users: readonly MemberPayload[] }
  // everyone who follows me now
  | { type: 'followers'; userIds: readonly string[] }
  // the view of the person I follow, or of the presenter
  | { type: 'viewport'; user: MemberPayload }
  | { type: 'summoned'; user: MemberPayload }
  // with the presenter's view, or null when the presentation ended
  | { type: 'presenting'; presenter: MemberPayload | null };

export interface BoardEvents {
  onFrame(frame: SceneFrame): void;
  // every change up to this position is in the database
  onSaved(saved: SavedPosition): void;
  onChangesRefused(): void;
  // someone renamed the board, for example
  onBoardUpdated(changes: BoardChanges): void;
  onBoardDeleted(): void;
  onPeople(event: PeopleEvent): void;
  // not called after close
  onClosed(): void;
}

export interface JoinRequest {
  name: string;
  epoch: string;
  lastSeq: number;
}

export interface PeopleAnswer {
  // who I am on this connection
  userId: string;
  // everyone on the board, me included
  members: readonly Member[];
  presenter: MemberPayload | null;
}

export interface JoinAnswer extends PeopleAnswer {
  seq: number;
  savedSeq: number;
  // what changed since the request's position, or null when the scene must be loaded
  elements: SceneElements | null;
}

export interface BoardConnector {
  // Fails with a BoardError. A connection that is lost does not come back.
  connect(boardId: string, events: BoardEvents): Promise<BoardConnection>;
}

// Nothing here waits for an answer. What is lost with a connection is sent again
// after the next join.
export interface PeopleConnection {
  updatePresence(presence: Presence): void;
  follow(userId: string): void;
  unfollow(): void;
  updateViewport(viewport: Viewport): void;
  // moves everyone's view here, once
  summon(viewport: Viewport): void;
  startPresenting(viewport: Viewport): void;
  stopPresenting(presenterUserId: string): void;
}

export interface BoardConnection extends PeopleConnection {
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
  // a shape that was only just started, without a size, text or image yet
  isUnfinished(element: SceneElement): boolean;
}

// The images the editor has.
export interface SceneFiles {
  getFile(fileId: string): BoardFile | null;
  addFile(file: BoardFile): void;
  // every shape that shows this file, without a way to undo it
  deleteImages(fileId: string): void;
}

// What the editor shows besides the drawing.
export interface BoardView {
  getSelectedIds(): readonly string[];
  getViewport(): Viewport;
  // fitted to this screen
  showViewport(viewport: Viewport): void;
  showPeople(people: readonly Person[]): void;
  stopFollowing(): void;
}

export interface BoardScreen {
  editor: SceneEditor;
  files: SceneFiles;
  view: BoardView;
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
