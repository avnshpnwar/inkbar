import { type HubConnection, HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import type { BoardChanges, SceneElements } from '@/core/board';
import { BoardError, type BoardErrorReason } from '@/core/boardError';
import type { Member, Presence, Viewport } from '@/core/people';
import type {
  BoardConnection,
  BoardConnector,
  BoardEvents,
  JoinAnswer,
  JoinRequest,
  MemberPayload,
  SavedPosition,
  SceneFrame,
} from '@/core/ports';

// why the server refuses to let someone join
const refusals: Record<string, BoardErrorReason> = {
  InvalidName: 'invalid',
  NotFound: 'notFound',
  BoardFull: 'full',
  ServerBusy: 'busy',
};

interface JoinResult {
  seq: number;
  savedSeq: number;
  elements?: SceneElements;
  userId: string;
  members: Member[];
  presenter: MemberPayload | null;
}

export class SignalRBoardConnector implements BoardConnector {
  async connect(boardId: string, events: BoardEvents): Promise<BoardConnection> {
    // no automatic reconnect: core decides when, and what to send afterwards
    const hub = new HubConnectionBuilder()
      .withUrl(`/hubs/board?boardId=${encodeURIComponent(boardId)}`)
      // a warning for every event that nothing listens to would fill the console
      .configureLogging(LogLevel.Error)
      .build();
    const connection = new SignalRBoardConnection(hub, events);

    try {
      await hub.start();
    } catch {
      throw new BoardError('unreachable');
    }

    return connection;
  }
}

class SignalRBoardConnection implements BoardConnection {
  readonly #hub: HubConnection;
  #refusal: BoardErrorReason | null = null;
  #isClosing = false;
  // a failed join reports the reason itself
  #isJoining = false;

  constructor(hub: HubConnection, events: BoardEvents) {
    this.#hub = hub;

    hub.on('Elements', (frame: SceneFrame) => events.onFrame(frame));
    hub.on('Saved', (saved: SavedPosition) => events.onSaved(saved));
    hub.on('BoardUpdated', (changes: BoardChanges) => events.onBoardUpdated(changes));
    hub.on('BoardDeleted', () => events.onBoardDeleted());
    hub.on('MemberJoined', (member: Member) => events.onPeople({ type: 'joined', member }));
    hub.on('MemberLeft', ({ userId }: { userId: string }) =>
      events.onPeople({ type: 'left', userId }),
    );
    hub.on('Presence', ({ users }: { users: MemberPayload[] }) =>
      events.onPeople({ type: 'presence', users }),
    );
    hub.on('Followers', ({ userIds }: { userIds: string[] }) =>
      events.onPeople({ type: 'followers', userIds }),
    );
    hub.on('Viewport', (user: MemberPayload) => events.onPeople({ type: 'viewport', user }));
    hub.on('Summoned', (user: MemberPayload) => events.onPeople({ type: 'summoned', user }));
    hub.on('Presenting', ({ presenter }: { presenter: MemberPayload | null }) =>
      events.onPeople({ type: 'presenting', presenter }),
    );
    hub.on('Error', ({ code }: { code: string }) => {
      if (code === 'ElementsRejected') events.onChangesRefused();

      this.#refusal = refusals[code] ?? this.#refusal;
    });
    hub.onclose(() => {
      if (!this.#isClosing && !this.#isJoining) events.onClosed();
    });
  }

  async join(request: JoinRequest): Promise<JoinAnswer> {
    let result: JoinResult | null = null;

    this.#isJoining = true;

    try {
      result = await this.#hub.invoke<JoinResult | null>('Join', request);
    } catch {
      // a refused connection may close before the answer arrives
    }

    if (result === null) throw new BoardError(this.#refusal ?? 'unreachable');

    this.#isJoining = false;

    return { ...result, elements: result.elements ?? null };
  }

  async pushElements(elements: SceneElements): Promise<number> {
    const result = await this.#hub.invoke<{ seq: number } | null>('PushElements', elements);

    if (result === null) throw new BoardError('unreachable');

    return result.seq;
  }

  saveNow(): Promise<void> {
    return this.#hub.invoke('SaveNow');
  }

  updatePresence(presence: Presence) {
    this.#send('UpdatePresence', presence);
  }

  follow(userId: string) {
    this.#send('Follow', { userId });
  }

  unfollow() {
    this.#send('Unfollow');
  }

  updateViewport(viewport: Viewport) {
    this.#send('UpdateViewport', viewport);
  }

  summon(viewport: Viewport) {
    this.#send('Summon', viewport);
  }

  startPresenting(viewport: Viewport) {
    this.#send('StartPresenting', viewport);
  }

  stopPresenting(presenterUserId: string) {
    this.#send('StopPresenting', { userId: presenterUserId });
  }

  close() {
    this.#isClosing = true;
    void this.#hub.stop();
  }

  #send(method: string, ...args: unknown[]) {
    this.#hub.send(method, ...args).catch(() => {
      // the connection is closing, which onClosed reports
    });
  }
}
