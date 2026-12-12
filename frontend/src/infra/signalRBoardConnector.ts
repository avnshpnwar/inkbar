import { type HubConnection, HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import type { SceneElements } from '@/core/board';
import { BoardError, type BoardErrorReason } from '@/core/boardError';
import type {
  BoardConnection,
  BoardConnector,
  BoardEvents,
  JoinAnswer,
  JoinRequest,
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

  constructor(hub: HubConnection, events: BoardEvents) {
    this.#hub = hub;

    hub.on('Elements', (frame: SceneFrame) => events.onFrame(frame));
    hub.on('Saved', (saved: SavedPosition) => events.onSaved(saved));
    hub.on('Error', ({ code }: { code: string }) => {
      if (code === 'ElementsRejected') events.onChangesRefused();

      this.#refusal = refusals[code] ?? this.#refusal;
    });
    hub.onclose(() => {
      // a refused join reports the reason itself
      if (!this.#isClosing && this.#refusal === null) events.onClosed();
    });
  }

  async join(request: JoinRequest): Promise<JoinAnswer> {
    let result: JoinResult | null = null;

    try {
      result = await this.#hub.invoke<JoinResult | null>('Join', request);
    } catch {
      // a refused connection may close before the answer arrives
    }

    if (result === null) throw new BoardError(this.#refusal ?? 'unreachable');

    return { seq: result.seq, savedSeq: result.savedSeq, elements: result.elements ?? null };
  }

  async pushElements(elements: SceneElements): Promise<number> {
    const result = await this.#hub.invoke<{ seq: number } | null>('PushElements', elements);

    if (result === null) throw new BoardError('unreachable');

    return result.seq;
  }

  saveNow(): Promise<void> {
    return this.#hub.invoke('SaveNow');
  }

  close() {
    this.#isClosing = true;
    void this.#hub.stop();
  }
}
