import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { BoardEvents } from '@/core/ports';
import { SignalRBoardConnector } from './signalRBoardConnector';

// Stands in for SignalR's own connection.
class FakeHub {
  readonly handlers = new Map<string, (payload: unknown) => void>();
  readonly start = vi.fn(async () => {});
  readonly stop = vi.fn(async () => {});
  readonly send = vi.fn(async (..._message: unknown[]) => {});
  readonly invoke = vi.fn(async (..._message: unknown[]): Promise<unknown> => null);
  close = () => {};

  on(name: string, handler: (payload: unknown) => void) {
    this.handlers.set(name, handler);
  }

  onclose(handler: () => void) {
    this.close = handler;
  }

  // what the server does
  sendEvent(name: string, payload: unknown) {
    this.handlers.get(name)?.(payload);
  }
}

let hub: FakeHub;

vi.mock('@microsoft/signalr', () => ({
  LogLevel: { Error: 4 },
  HubConnectionBuilder: class {
    withUrl() {
      return this;
    }

    configureLogging() {
      return this;
    }

    build() {
      return hub;
    }
  },
}));

const events = {
  onFrame: vi.fn<BoardEvents['onFrame']>(),
  onSaved: vi.fn<BoardEvents['onSaved']>(),
  onChangesRefused: vi.fn<BoardEvents['onChangesRefused']>(),
  onBoardUpdated: vi.fn<BoardEvents['onBoardUpdated']>(),
  onBoardDeleted: vi.fn<BoardEvents['onBoardDeleted']>(),
  onPeople: vi.fn<BoardEvents['onPeople']>(),
  onClosed: vi.fn<BoardEvents['onClosed']>(),
};

const joinRequest = { name: 'Ann', epoch: 'epoch', lastSeq: 3 };
const bob = { userId: 'bob', name: 'Bob' };
const bobsMessage = { userId: 'bob', payload: { anything: true } };

beforeEach(() => {
  vi.clearAllMocks();
  hub = new FakeHub();
});

function connect() {
  return new SignalRBoardConnector().connect('board-1', events);
}

it('reports a server that does not answer', async () => {
  hub.start.mockRejectedValue(new Error('no answer'));

  await expect(connect()).rejects.toMatchObject({ reason: 'unreachable' });
});

describe('joining', () => {
  it('returns what changed since the last position', async () => {
    const answer = {
      seq: 5,
      savedSeq: 4,
      elements: [],
      userId: 'ann',
      members: [],
      presenter: null,
    };
    const connection = await connect();

    hub.invoke.mockResolvedValue(answer);

    expect(await connection.join(joinRequest)).toEqual(answer);
    expect(hub.invoke).toHaveBeenCalledWith('Join', joinRequest);
  });

  it('asks for the whole drawing when the server sends no changes', async () => {
    const connection = await connect();

    hub.invoke.mockResolvedValue({
      seq: 5,
      savedSeq: 4,
      userId: 'ann',
      members: [],
      presenter: null,
    });

    expect((await connection.join(joinRequest)).elements).toBeNull();
  });

  it.each([
    { code: 'InvalidName', reason: 'invalid' },
    { code: 'NotFound', reason: 'notFound' },
    { code: 'BoardFull', reason: 'full' },
    { code: 'ServerBusy', reason: 'busy' },
  ])('reports $code as $reason, and not as a lost connection', async ({ code, reason }) => {
    const connection = await connect();

    hub.invoke.mockImplementation(async () => {
      hub.sendEvent('Error', { code, message: '' });
      hub.close();
      throw new Error('closed');
    });

    await expect(connection.join(joinRequest)).rejects.toMatchObject({ reason });
    expect(events.onClosed).not.toHaveBeenCalled();
  });
});

describe('events from the server', () => {
  it.each([
    { name: 'MemberJoined', payload: bob, event: { type: 'joined', member: bob } },
    { name: 'MemberLeft', payload: { userId: 'bob' }, event: { type: 'left', userId: 'bob' } },
    {
      name: 'Presence',
      payload: { users: [bobsMessage] },
      event: { type: 'presence', users: [bobsMessage] },
    },
    {
      name: 'Followers',
      payload: { userIds: ['bob'] },
      event: { type: 'followers', userIds: ['bob'] },
    },
    { name: 'Viewport', payload: bobsMessage, event: { type: 'viewport', user: bobsMessage } },
    { name: 'Summoned', payload: bobsMessage, event: { type: 'summoned', user: bobsMessage } },
    {
      name: 'Presenting',
      payload: { presenter: null },
      event: { type: 'presenting', presenter: null },
    },
  ])('passes on $name', async ({ name, payload, event }) => {
    await connect();
    hub.sendEvent(name, payload);

    expect(events.onPeople).toHaveBeenCalledWith(event);
  });

  it('passes on changed shapes and what is saved', async () => {
    const frame = { epoch: 'epoch', seq: 4, elements: [] };
    const saved = { epoch: 'epoch', seq: 4 };

    await connect();
    hub.sendEvent('Elements', frame);
    hub.sendEvent('Saved', saved);

    expect(events.onFrame).toHaveBeenCalledWith(frame);
    expect(events.onSaved).toHaveBeenCalledWith(saved);
  });

  it('passes on a new name', async () => {
    const changes = { name: 'Roadmap', isSearchable: true };

    await connect();
    hub.sendEvent('BoardUpdated', changes);

    expect(events.onBoardUpdated).toHaveBeenCalledWith(changes);
  });

  it('passes on that the board was deleted', async () => {
    await connect();
    hub.sendEvent('BoardDeleted', undefined);

    expect(events.onBoardDeleted).toHaveBeenCalledOnce();
  });

  it('reports a refused change', async () => {
    await connect();
    hub.sendEvent('Error', { code: 'ElementsRejected', message: '' });

    expect(events.onChangesRefused).toHaveBeenCalledOnce();
  });
});

describe('sending', () => {
  it('returns the position of the sent shapes', async () => {
    const connection = await connect();

    hub.invoke.mockResolvedValue({ seq: 8 });

    expect(await connection.pushElements([])).toBe(8);
  });

  it('does not count shapes as sent when the server did not accept them', async () => {
    const connection = await connect();

    hub.invoke.mockResolvedValue(null);

    await expect(connection.pushElements([])).rejects.toMatchObject({ reason: 'unreachable' });
  });
});

describe('closing', () => {
  it('reports a connection that was lost', async () => {
    await connect();
    hub.close();

    expect(events.onClosed).toHaveBeenCalledOnce();
  });

  it('reports that the server closed it after the join', async () => {
    const connection = await connect();

    hub.invoke.mockResolvedValue({ seq: 1, savedSeq: 1, userId: 'ann', members: [] });
    await connection.join(joinRequest);
    hub.sendEvent('Error', { code: 'NotFound', message: '' });
    hub.close();

    expect(events.onClosed).toHaveBeenCalledOnce();
  });

  it('says nothing when I close it myself', async () => {
    const connection = await connect();

    connection.close();
    hub.close();

    expect(hub.stop).toHaveBeenCalledOnce();
    expect(events.onClosed).not.toHaveBeenCalled();
  });
});
