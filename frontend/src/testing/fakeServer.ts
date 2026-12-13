import type {
  Board,
  BoardChanges,
  BoardFile,
  BoardScene,
  BoardSearchItem,
  BoardSnapshot,
  SceneElements,
} from '@/core/board';
import { BoardError } from '@/core/boardError';
import type { Member } from '@/core/people';
import type {
  BoardApi,
  BoardConnection,
  BoardConnector,
  BoardEvents,
  JoinAnswer,
  JoinRequest,
} from '@/core/ports';
import { isNewer } from '@/core/sync/elementVersion';
import { FakePeopleConnection } from './fakePeopleConnection';
import type { TestShape } from './shapes';

interface StoredShape {
  shape: TestShape;
  // the update that changed it last
  seq: number;
}

// One board on a server in memory. Several browsers can connect to it, and a test can
// break it in the ways a real server and network break.
export class FakeServer implements BoardApi, BoardConnector {
  board: Board = { id: 'board-1', name: 'Sprint plan', isSearchable: true };
  readonly files = new Map<string, BoardFile>();
  // every message with shapes that arrived
  readonly pushes: SceneElements[] = [];

  isReachable = true;
  isDeleted = false;
  // the connection breaks before the next message from a browser arrives
  losesNextPush = false;
  // the next update does not reach the browsers
  losesNextUpdate = false;
  joinError: BoardError | null = null;
  uploadError: BoardError | null = null;
  searchItems: BoardSearchItem[] = [];
  snapshots: BoardSnapshot[] = [];
  uploadCount = 0;
  connectCount = 0;

  readonly #connections = new Set<FakeConnection>();
  #shapes = new Map<string, StoredShape>();
  #savedShapes = new Map<string, StoredShape>();
  #epoch = 1;
  #seq = 0;
  #savedSeq = 0;
  #userCount = 0;
  #answersAllowed = Promise.resolve();

  getShape(id: string): TestShape | undefined {
    return this.#shapes.get(id)?.shape;
  }

  // writes everything to the database and tells the browsers
  save() {
    this.#savedShapes = new Map(this.#shapes);
    this.#savedSeq = this.#seq;

    for (const { events } of this.#connections) {
      events.onSaved({ epoch: String(this.#epoch), seq: this.#savedSeq });
    }
  }

  // Wi-Fi off, or a server that is gone
  goOffline() {
    this.isReachable = false;
    this.dropConnections();
  }

  dropConnections() {
    for (const connection of [...this.#connections]) {
      connection.close();
      connection.events.onClosed();
    }
  }

  // what was not in the database is lost
  crashAndRestart() {
    this.#shapes = new Map(
      [...this.#savedShapes].map(([id, { shape }]) => [id, { shape, seq: 0 }]),
    );
    this.#epoch++;
    this.#seq = 0;
    this.#savedSeq = 0;
    this.dropConnections();
  }

  refuseChanges() {
    for (const { events } of this.#connections) events.onChangesRefused();
  }

  // Changes still arrive, but the browser gets no answer until the returned function
  // is called.
  holdAnswers(): () => void {
    let release = () => {};

    this.#answersAllowed = new Promise((resolve) => {
      release = resolve;
    });

    return release;
  }

  async connect(_boardId: string, events: BoardEvents): Promise<BoardConnection> {
    this.connectCount++;

    // SignalR does not say that the board is gone
    if (!this.isReachable || this.isDeleted) throw new BoardError('unreachable');

    const connection = new FakeConnection(this, events, `user-${++this.#userCount}`);

    this.#connections.add(connection);

    return connection;
  }

  disconnect(connection: FakeConnection) {
    this.#connections.delete(connection);
  }

  async join(connection: FakeConnection, request: JoinRequest): Promise<JoinAnswer> {
    this.#ensureReachable();

    if (this.joinError !== null) throw this.joinError;

    connection.name = request.name;

    const isSameEpoch = request.epoch === String(this.#epoch);
    const missed = [...this.#shapes.values()].filter(({ seq }) => seq > request.lastSeq);

    return {
      userId: connection.userId,
      members: [...this.#connections].map(({ userId, name }): Member => ({ userId, name })),
      presenter: null,
      seq: this.#seq,
      savedSeq: this.#savedSeq,
      elements: isSameEpoch ? missed.map(({ shape }) => shape) : null,
    };
  }

  async push(elements: SceneElements): Promise<number> {
    this.#ensureReachable();

    if (this.losesNextPush) {
      this.losesNextPush = false;
      this.dropConnections();

      throw new BoardError('unreachable');
    }

    this.pushes.push(elements);

    // a copy, because the editor may change the shapes later
    const changed = elements
      .filter((element) => isNewer(element, this.getShape(element.id)))
      .map((element) => ({ ...element }));

    if (changed.length > 0) this.#publish(changed);

    const seq = this.#seq;

    await this.#answersAllowed;

    return seq;
  }

  async createBoard(name: string, isSearchable: boolean): Promise<Board> {
    this.#ensureReachable();

    return { id: this.board.id, name, isSearchable };
  }

  async getBoard(): Promise<Board> {
    this.#ensureReachable();

    return this.board;
  }

  async updateBoard(_boardId: string, changes: BoardChanges): Promise<Board> {
    this.#ensureReachable();
    this.board = { ...this.board, ...changes };

    for (const { events } of this.#connections) events.onBoardUpdated(this.board);

    return this.board;
  }

  async deleteBoard(): Promise<void> {
    this.#ensureReachable();
    this.isDeleted = true;

    for (const { events } of [...this.#connections]) events.onBoardDeleted();
  }

  async copyBoard(_boardId: string, name: string, isSearchable: boolean): Promise<Board> {
    this.#ensureReachable();

    return { id: 'copied board', name, isSearchable };
  }

  async getSnapshots(): Promise<BoardSnapshot[]> {
    this.#ensureReachable();

    return this.snapshots;
  }

  async restoreSnapshot(_boardId: string, snapshotId: string): Promise<string> {
    this.#ensureReachable();

    if (!this.snapshots.some(({ id }) => id === snapshotId)) throw new BoardError('notFound');

    return 'restored board';
  }

  async getScene(): Promise<BoardScene> {
    this.#ensureReachable();

    return {
      epoch: String(this.#epoch),
      seq: this.#seq,
      elements: [...this.#shapes.values()].map(({ shape }) => shape),
    };
  }

  async uploadFile(_boardId: string, file: BoardFile): Promise<void> {
    this.uploadCount++;
    this.#ensureReachable();

    if (this.uploadError !== null) throw this.uploadError;

    this.files.set(file.id, file);
  }

  async getFile(_boardId: string, fileId: string): Promise<BoardFile> {
    this.#ensureReachable();

    const file = this.files.get(fileId);

    if (file === undefined) throw new BoardError('notFound');

    return file;
  }

  async searchBoards(): Promise<BoardSearchItem[]> {
    this.#ensureReachable();

    return this.searchItems;
  }

  #publish(elements: SceneElements) {
    this.#seq++;

    for (const shape of elements) this.#shapes.set(shape.id, { shape, seq: this.#seq });

    if (this.losesNextUpdate) {
      this.losesNextUpdate = false;

      return;
    }

    for (const { events } of this.#connections) {
      events.onFrame({ epoch: String(this.#epoch), seq: this.#seq, elements });
    }
  }

  #ensureReachable() {
    if (!this.isReachable) throw new BoardError('unreachable');
    if (this.isDeleted) throw new BoardError('notFound');
  }
}

class FakeConnection extends FakePeopleConnection implements BoardConnection {
  readonly events: BoardEvents;
  readonly userId: string;
  name = '';

  readonly #server: FakeServer;

  constructor(server: FakeServer, events: BoardEvents, userId: string) {
    super();
    this.#server = server;
    this.events = events;
    this.userId = userId;
  }

  join(request: JoinRequest): Promise<JoinAnswer> {
    return this.#server.join(this, request);
  }

  pushElements(elements: SceneElements): Promise<number> {
    return this.#server.push(elements);
  }

  async saveNow(): Promise<void> {
    this.#server.save();
  }

  close() {
    this.#server.disconnect(this);
  }
}
