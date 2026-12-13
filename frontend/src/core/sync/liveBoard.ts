import type { Board, BoardScene, SceneElements } from '../board';
import { BoardError, toBoardError } from '../boardError';
import { Observable } from '../observable';
import type {
  BoardApi,
  BoardConnection,
  BoardConnector,
  BoardEvents,
  BoardScreen,
  Clock,
  SavedPosition,
  SceneFrame,
} from '../ports';
import type { RecentBoards } from '../recentBoards';
import type { UserName } from '../userName';
import { BoardFiles } from './boardFiles';
import { BoardPeople } from './boardPeople';
import { ElementSync, type OutgoingChanges } from './elementSync';
import { getReconnectDelay } from './reconnectDelay';

const PUSH_INTERVAL_MS = 50;

export type SaveStatus = 'saved' | 'saving' | 'offline';

export interface LiveBoardState {
  // the name and the search setting, which anyone can change at any time
  board: Board;
  // the whole board, including what others drew
  saveStatus: SaveStatus;
  // what was drawn in this browser and is not in the database yet
  hasUnsavedWork: boolean;
  // the server refused a change, because a shape or the board is too large
  hasRefusedChanges: boolean;
  // why the last image was refused, until dismissed
  imageError: BoardError | null;
  // the board could not be joined at all, or it was deleted
  error: BoardError | null;
}

export interface LiveBoardServices {
  boardApi: BoardApi;
  boardConnector: BoardConnector;
  recentBoards: RecentBoards;
  userName: UserName;
  clock: Clock;
}

// Keeps the editor and the server the same, and knows what is saved
// (docs/frontend.md section 7). How it goes:
//
// 1. start    connects to the server.
// 2. #join    gets what changed since this browser was last connected.
// 3. #update  sends what is new here. It runs after every change in the editor.
// 4. When the connection is lost, it waits a moment and begins again at 1.
export class LiveBoard extends Observable<LiveBoardState> {
  readonly people: BoardPeople;

  readonly #boardId: string;
  readonly #services: LiveBoardServices;
  readonly #openedScene: BoardScene;
  readonly #files: BoardFiles;

  #sync: ElementSync | null = null;
  #connection: BoardConnection | null = null;
  #cancelReconnect: (() => void) | null = null;
  #cancelUpdate: (() => void) | null = null;

  // changes with every connection and with stop, so late answers are recognised
  #attempt = 0;
  #failedAttempts = 0;
  #hasJoinedBefore = false;
  #isOffline = false;
  #isJoined = false;
  #isPushing = false;
  #isLoadingScene = false;
  #isSaveWanted = false;

  // events that arrived before the answer to a join
  #waitingEvents: (() => void)[] = [];

  #epoch: string;
  #lastSeq: number;
  #savedSeq = 0;
  // where the server put the newest change of this browser
  #ownSeq = 0;

  constructor(board: Board, openedScene: BoardScene, services: LiveBoardServices) {
    super({
      board,
      saveStatus: 'saved',
      hasUnsavedWork: false,
      hasRefusedChanges: false,
      imageError: null,
      error: null,
    });
    this.#boardId = board.id;
    this.#services = services;
    this.#openedScene = openedScene;
    this.people = new BoardPeople(services.clock);
    this.#files = new BoardFiles(board.id, services.boardApi, services.clock, {
      onChanged: () => this.editorChanged(),
      onRefused: (imageError) => this.#setState({ imageError }),
    });
    this.#epoch = openedScene.epoch;
    this.#lastSeq = openedScene.seq;
  }

  // the editor must already show the opened scene
  start({ editor, files, view }: BoardScreen) {
    const { elements } = this.#openedScene;

    this.people.start(view);
    this.#files.start(editor, files);
    this.#files.receive(elements);
    this.#sync = new ElementSync(editor, elements, (element) => this.#files.isReady(element));
    this.#epoch = this.#openedScene.epoch;
    this.#lastSeq = this.#openedScene.seq;
    void this.#connect();
  }

  stop() {
    this.#dropConnection();
    this.#cancelReconnect?.();
    this.#cancelUpdate?.();
    this.#cancelReconnect = null;
    this.#cancelUpdate = null;
    this.#sync = null;
    this.people.stop();
    this.#files.stop();
  }

  // cheap, because the editor calls this very often
  editorChanged() {
    if (this.#sync === null) return;

    this.people.editorChanged();
    this.#cancelUpdate ??= this.#services.clock.schedule(() => {
      this.#cancelUpdate = null;
      void this.#update();
    }, PUSH_INTERVAL_MS);
  }

  // also right after a change, before the next update
  hasUnsavedWork(): boolean {
    return (this.#sync?.hasChanges() ?? false) || this.#ownSeq > this.#savedSeq;
  }

  saveNow() {
    this.#isSaveWanted = true;

    if (this.#isOffline) {
      this.#reconnectIn(0);
    } else {
      void this.#update();
    }
  }

  networkLost() {
    if (this.#sync !== null && !this.#isOffline) this.#connectionLost();
  }

  networkReturned() {
    if (!this.#isOffline) return;

    this.#failedAttempts = 0;
    this.#reconnectIn(getReconnectDelay(0, Math.random()));
  }

  // by someone here or in another browser
  boardDeleted() {
    this.stop();
    this.#services.recentBoards.remove(this.#boardId);
    this.#setState({ error: new BoardError('deleted') });
  }

  dismissImageError() {
    this.#setState({ imageError: null });
  }

  dismissRefusedChanges() {
    this.#setState({ hasRefusedChanges: false });
  }

  async #connect() {
    this.#dropConnection();

    const attempt = this.#attempt;

    try {
      const connection = await this.#services.boardConnector.connect(
        this.#boardId,
        this.#createEvents(attempt),
      );

      if (attempt !== this.#attempt) {
        connection.close();

        return;
      }

      this.#connection = connection;
      await this.#join(connection);
    } catch (error) {
      if (attempt === this.#attempt) this.#connectionFailed(toBoardError(error));
    }
  }

  // What the server tells us. A connection that was replaced may still report
  // something, which is ignored.
  #createEvents(attempt: number): BoardEvents {
    const isCurrent = () => attempt === this.#attempt;

    return {
      onFrame: (frame) => {
        if (isCurrent()) this.#whenJoined(() => this.#receiveFrame(frame));
      },
      onSaved: (saved) => {
        if (isCurrent()) this.#whenJoined(() => this.#receiveSaved(saved));
      },
      onPeople: (event) => {
        if (isCurrent()) this.#whenJoined(() => this.people.receive(event));
      },
      onChangesRefused: () => {
        if (isCurrent()) this.#setState({ hasRefusedChanges: true });
      },
      onBoardUpdated: (changes) => {
        if (isCurrent()) this.#setState({ board: { ...this.getSnapshot().board, ...changes } });
      },
      onBoardDeleted: () => {
        if (isCurrent()) this.boardDeleted();
      },
      onClosed: () => {
        if (isCurrent()) this.#connectionLost();
      },
    };
  }

  // Also called on an open connection that missed a frame.
  async #join(connection: BoardConnection) {
    this.#isJoined = false;

    const answer = await connection.join({
      name: this.#services.userName.getSnapshot(),
      epoch: this.#epoch,
      lastSeq: this.#lastSeq,
    });
    const scene = answer.elements === null ? await this.#loadScene() : null;

    if (connection !== this.#connection || this.#sync === null) return;

    if (scene === null) {
      this.#receiveElements(this.#sync, answer.elements ?? []);
      this.#lastSeq = answer.seq;
    } else {
      this.#sync.forgetServerVersions();
      this.#receiveScene(this.#sync, scene);
      this.#epoch = scene.epoch;
      this.#lastSeq = scene.seq;
      // what the server lost is sent again and gets a new position
      this.#ownSeq = 0;
    }

    if (this.#hasJoinedBefore) void this.#refreshBoard(connection);

    this.#savedSeq = answer.savedSeq;
    this.#isJoined = true;
    this.#hasJoinedBefore = true;
    this.#isOffline = false;
    this.#failedAttempts = 0;
    this.people.joined(connection, answer);

    const waitingEvents = this.#waitingEvents;
    this.#waitingEvents = [];

    // one of them may show a gap, which joins again
    for (const handle of waitingEvents) this.#whenJoined(handle);

    void this.#update();
  }

  // It may have been renamed or hidden while this browser was offline.
  async #refreshBoard(connection: BoardConnection) {
    try {
      const board = await this.#services.boardApi.getBoard(this.#boardId);

      if (connection === this.#connection) this.#setState({ board });
    } catch {
      // the drawing matters more, so the old name stays until the next change
    }
  }

  #loadScene(): Promise<BoardScene> {
    return this.#services.boardApi.getScene(this.#boardId);
  }

  #receiveElements(sync: ElementSync, elements: SceneElements) {
    this.#files.receive(elements);
    sync.receive(elements);
  }

  #receiveScene(sync: ElementSync, { elements }: BoardScene) {
    this.#files.receive(elements);
    sync.receiveScene(elements);
  }

  #whenJoined(handle: () => void) {
    if (this.#isJoined) handle();
    else this.#waitingEvents.push(handle);
  }

  #receiveFrame(frame: SceneFrame) {
    const isMissingFrame = frame.epoch !== this.#epoch || frame.seq > this.#lastSeq + 1;

    if (this.#sync !== null) this.#receiveElements(this.#sync, frame.elements);

    if (isMissingFrame) {
      this.#joinAgain();

      return;
    }

    this.#lastSeq = Math.max(this.#lastSeq, frame.seq);
    this.#updateStatus();
  }

  #receiveSaved(saved: SavedPosition) {
    if (saved.epoch !== this.#epoch) return;

    this.#savedSeq = Math.max(this.#savedSeq, saved.seq);
    this.#updateStatus();
  }

  #joinAgain() {
    const connection = this.#connection;

    if (connection === null) return;

    this.#join(connection).catch(() => {
      if (connection === this.#connection) this.#connectionLost();
    });
  }

  async #update() {
    const sync = this.#sync;
    const connection = this.#connection;

    if (sync === null) return;

    sync.applyPostponed();
    this.#updateStatus();

    if (connection === null || !this.#isJoined) return;

    this.#files.update();

    if (this.#isPushing) return;

    if (sync.isBehindServer()) void this.#catchUp(sync);

    const changes = sync.takeChanges();

    if (changes.hasTooLarge) this.#setState({ hasRefusedChanges: true });

    try {
      await this.#sendChanges(changes, sync, connection);
    } catch {
      if (connection === this.#connection) this.#connectionLost();
    }
  }

  // One message at a time. The next update sends what changed in the meantime.
  async #sendChanges(changes: OutgoingChanges, sync: ElementSync, connection: BoardConnection) {
    const isSaveWanted = this.#isSaveWanted;

    if (changes.elements.length > 0) {
      this.#isPushing = true;

      const seq = await connection.pushElements(changes.elements);

      if (connection !== this.#connection) return;

      this.#isPushing = false;
      this.#ownSeq = Math.max(this.#ownSeq, seq);
      sync.confirm(changes);
      this.editorChanged();
    }

    if (isSaveWanted && changes.isComplete) {
      this.#isSaveWanted = false;
      await connection.saveNow();
    }

    this.#updateStatus();
  }

  async #catchUp(sync: ElementSync) {
    if (this.#isLoadingScene) return;

    this.#isLoadingScene = true;

    try {
      const scene = await this.#loadScene();

      if (sync === this.#sync && scene.epoch === this.#epoch) {
        this.#receiveScene(sync, scene);
        this.editorChanged();
      }
    } catch {
      // the next change in the editor tries again
    } finally {
      this.#isLoadingScene = false;
    }
  }

  #connectionFailed(error: BoardError) {
    const isRefused = error.reason !== 'unreachable' && error.reason !== 'unknown';

    if (isRefused && !this.#hasJoinedBefore) {
      this.stop();
      this.#setState({ error });

      return;
    }

    this.#connectionLost();
    void this.#checkIfDeleted();
  }

  // A failed connection does not say whether the server or only the board is gone.
  async #checkIfDeleted() {
    const attempt = this.#attempt;

    try {
      await this.#services.boardApi.getBoard(this.#boardId);
    } catch (error) {
      const isDeleted = toBoardError(error).reason === 'notFound';

      if (isDeleted && attempt === this.#attempt) this.boardDeleted();
    }
  }

  #connectionLost() {
    this.#dropConnection();
    this.#isOffline = true;
    this.#reconnectIn(getReconnectDelay(this.#failedAttempts, Math.random()));
    this.#failedAttempts++;
    this.#updateStatus();
  }

  #reconnectIn(delayMs: number) {
    this.#cancelReconnect?.();
    this.#cancelReconnect = this.#services.clock.schedule(() => {
      this.#cancelReconnect = null;
      void this.#connect();
    }, delayMs);
  }

  #dropConnection() {
    const connection = this.#connection;

    this.#attempt++;
    this.#connection = null;
    this.#isJoined = false;
    this.#isPushing = false;
    this.#waitingEvents = [];
    this.people.disconnected();
    connection?.close();
  }

  #updateStatus() {
    const hasUnsavedWork = this.hasUnsavedWork();

    this.#setState({ saveStatus: this.#getSaveStatus(hasUnsavedWork), hasUnsavedWork });
  }

  #getSaveStatus(hasUnsavedWork: boolean): SaveStatus {
    if (this.#isOffline) return 'offline';

    // the first join tells what is saved
    const hasUnsavedFrames = this.#hasJoinedBefore && this.#lastSeq > this.#savedSeq;

    return hasUnsavedWork || hasUnsavedFrames ? 'saving' : 'saved';
  }

  #setState(change: Partial<LiveBoardState>) {
    const current = this.getSnapshot();
    const next = { ...current, ...change };

    // components should not render again for every shape that arrives
    if (
      next.board !== current.board ||
      next.saveStatus !== current.saveStatus ||
      next.hasUnsavedWork !== current.hasUnsavedWork ||
      next.hasRefusedChanges !== current.hasRefusedChanges ||
      next.imageError !== current.imageError ||
      next.error !== current.error
    ) {
      this.set(next);
    }
  }
}
