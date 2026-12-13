import { beforeEach, describe, expect, it, vi } from 'vitest';
import { FakeClock, settle } from '@/testing/fakeClock';
import { FakeServer } from '@/testing/fakeServer';
import { openBoard } from '@/testing/openBoard';
import { changeShape, createShape } from '@/testing/shapes';
import { BoardError } from '../boardError';

// long enough to send a change and to get the answer
const MOMENT = 200;
// the first try to reconnect comes within 5 seconds, later ones within 30
const FIRST_RECONNECT = 5_000;
const LATER_RECONNECT = 30_000;

let server: FakeServer;
let clock: FakeClock;

beforeEach(() => {
  // the time until a reconnect is random
  vi.spyOn(Math, 'random').mockReturnValue(0.5);
  server = new FakeServer();
  clock = new FakeClock();
});

describe('drawing together', () => {
  it('shows what one person draws to the other', async () => {
    const ann = await openBoard(server, clock, 'Ann');
    const bob = await openBoard(server, clock, 'Bob');

    ann.editor.draw(createShape('circle'));
    await clock.advance(MOMENT);

    expect(bob.editor.getShape('circle')).toEqual(createShape('circle'));
  });

  it('deletes a shape for everyone when someone deletes it', async () => {
    const circle = createShape('circle');
    const ann = await openBoard(server, clock, 'Ann');
    const bob = await openBoard(server, clock, 'Bob');

    ann.editor.draw(circle);
    await clock.advance(MOMENT);
    bob.editor.draw(changeShape(circle, { isDeleted: true }));
    await clock.advance(MOMENT);

    expect(ann.editor.getShape('circle')?.isDeleted).toBe(true);
  });

  it('ends with the same shape for everyone when two people change it at once', async () => {
    const circle = createShape('circle');
    const ann = await openBoard(server, clock, 'Ann');
    const bob = await openBoard(server, clock, 'Bob');

    ann.editor.draw(circle);
    await clock.advance(MOMENT);

    // the same version, so the lower nonce wins
    ann.editor.draw(changeShape(circle, { versionNonce: 7, text: 'from Ann' }));
    bob.editor.draw(changeShape(circle, { versionNonce: 3, text: 'from Bob' }));
    await clock.advance(MOMENT);

    expect(ann.editor.getShape('circle')).toMatchObject({ text: 'from Bob' });
    expect(bob.editor.getShape('circle')).toMatchObject({ text: 'from Bob' });
    expect(server.getShape('circle')).toMatchObject({ text: 'from Bob' });
  });

  it('sends many quick changes as one message', async () => {
    const ann = await openBoard(server, clock);
    let circle = createShape('circle');

    for (let move = 0; move < 20; move++) {
      circle = changeShape(circle);
      ann.editor.draw(circle);
    }

    await clock.advance(MOMENT);

    expect(server.pushes).toEqual([[circle]]);
  });

  it('waits for an answer before it sends the next message', async () => {
    const ann = await openBoard(server, clock);
    const releaseAnswers = server.holdAnswers();

    ann.editor.draw(createShape('first'));
    await clock.advance(MOMENT);
    ann.editor.draw(createShape('second'));
    await clock.advance(MOMENT);

    expect(server.pushes).toHaveLength(1);

    releaseAnswers();
    await clock.advance(MOMENT);

    expect(server.getShape('second')).toBeDefined();
  });

  it('does not send back what it received', async () => {
    const ann = await openBoard(server, clock, 'Ann');

    await openBoard(server, clock, 'Bob');
    ann.editor.draw(createShape('circle'));
    await clock.advance(MOMENT);

    expect(server.pushes).toHaveLength(1);
  });

  it('gets what it missed when an update is lost on the way', async () => {
    const ann = await openBoard(server, clock, 'Ann');
    const bob = await openBoard(server, clock, 'Bob');

    server.losesNextUpdate = true;
    ann.editor.draw(createShape('lost'));
    await clock.advance(MOMENT);

    expect(bob.editor.getShape('lost')).toBeUndefined();

    ann.editor.draw(createShape('next'));
    await clock.advance(MOMENT);

    expect(bob.editor.getShape('lost')).toBeDefined();
    expect(bob.editor.getShape('next')).toBeDefined();
  });

  it('brings shapes back that disappeared without being deleted', async () => {
    const ann = await openBoard(server, clock);

    ann.editor.draw(createShape('circle'));
    await clock.advance(MOMENT);
    ann.editor.clearWithoutDeleting();
    await clock.advance(MOMENT);

    expect(ann.editor.getShape('circle')).toEqual(createShape('circle'));
    expect(server.getShape('circle')?.isDeleted).toBe(false);
  });
});

describe('the name and the search setting', () => {
  it('change for everyone on the board', async () => {
    const ann = await openBoard(server, clock);

    await server.updateBoard(server.board.id, { name: 'Roadmap', isSearchable: false });

    expect(ann.board.getSnapshot().board).toMatchObject({ name: 'Roadmap', isSearchable: false });
  });

  it('are correct again after reconnecting', async () => {
    const ann = await openBoard(server, clock);

    ann.board.networkLost();
    await server.updateBoard(server.board.id, { name: 'Roadmap', isSearchable: false });
    await clock.advance(FIRST_RECONNECT + MOMENT);

    expect(ann.board.getSnapshot().board).toMatchObject({ name: 'Roadmap', isSearchable: false });
  });
});

describe('a deleted board', () => {
  it('closes for everyone on it', async () => {
    const ann = await openBoard(server, clock);
    const bob = await openBoard(server, clock, 'Bob');

    bob.editor.draw(createShape('circle'));
    await server.deleteBoard();
    await clock.advance(LATER_RECONNECT);

    expect(ann.board.getSnapshot().error?.reason).toBe('deleted');
    expect(bob.board.getSnapshot().error?.reason).toBe('deleted');
    // nobody tries to come back or to send more
    expect(server.connectCount).toBe(2);
    expect(server.pushes).toEqual([]);
  });

  it('is noticed by someone who was offline when it was deleted', async () => {
    const ann = await openBoard(server, clock);

    ann.board.networkLost();
    await server.deleteBoard();
    await clock.advance(FIRST_RECONNECT + MOMENT);

    expect(ann.board.getSnapshot().error?.reason).toBe('deleted');
  });

  it('disappears from the recent boards', async () => {
    const ann = await openBoard(server, clock);

    ann.recentBoards.add(server.board);
    await server.deleteBoard();

    expect(ann.recentBoards.getSnapshot()).toEqual([]);
  });
});

describe('a lost connection', () => {
  it('sends what was drawn offline after reconnecting', async () => {
    const ann = await openBoard(server, clock);

    server.goOffline();
    ann.editor.draw(createShape('circle'));
    await clock.advance(MOMENT);

    expect(server.getShape('circle')).toBeUndefined();

    server.isReachable = true;
    await clock.advance(LATER_RECONNECT);

    expect(server.getShape('circle')).toBeDefined();
  });

  it('gets what others drew in the meantime', async () => {
    const ann = await openBoard(server, clock, 'Ann');
    const bob = await openBoard(server, clock, 'Bob');

    ann.board.networkLost();
    bob.editor.draw(createShape('circle'));
    await clock.advance(FIRST_RECONNECT + MOMENT);

    expect(ann.editor.getShape('circle')).toBeDefined();
  });

  it('sends a change again when it was lost on the way', async () => {
    const ann = await openBoard(server, clock);

    server.losesNextPush = true;
    ann.editor.draw(createShape('circle'));
    await clock.advance(MOMENT);

    expect(server.getShape('circle')).toBeUndefined();
    expect(ann.board.hasUnsavedWork()).toBe(true);

    await clock.advance(FIRST_RECONNECT + MOMENT);

    expect(server.getShape('circle')).toBeDefined();
  });

  it('sends a change again when the server crashed before it answered', async () => {
    const ann = await openBoard(server, clock);

    server.holdAnswers();
    ann.editor.draw(createShape('circle'));
    await clock.advance(MOMENT);
    server.crashAndRestart();

    expect(server.getShape('circle')).toBeUndefined();

    await clock.advance(FIRST_RECONNECT + MOMENT);

    expect(server.getShape('circle')).toBeDefined();
  });

  it('gives the server back what it lost in a crash', async () => {
    const ann = await openBoard(server, clock);

    ann.editor.draw(createShape('saved'));
    await clock.advance(MOMENT);
    server.save();
    ann.editor.draw(createShape('not saved'));
    await clock.advance(MOMENT);
    server.crashAndRestart();
    await clock.advance(FIRST_RECONNECT + MOMENT);

    expect(server.getShape('saved')).toBeDefined();
    expect(server.getShape('not saved')).toBeDefined();
    expect(ann.board.hasUnsavedWork()).toBe(true);
  });

  it('never stops trying while the server is gone', async () => {
    const ann = await openBoard(server, clock);

    server.goOffline();
    await clock.advance(60 * 60_000);
    server.isReachable = true;
    await clock.advance(LATER_RECONNECT);

    expect(ann.board.getSnapshot().saveStatus).toBe('saved');
  });

  it('reconnects sooner when the browser says that the network is back', async () => {
    const ann = await openBoard(server, clock);

    server.goOffline();
    await clock.advance(60 * 60_000);
    server.isReachable = true;
    ann.board.networkReturned();
    await clock.advance(FIRST_RECONNECT);

    expect(ann.board.getSnapshot().saveStatus).toBe('saved');
  });
});

describe('what is saved', () => {
  it('counts a change as unsaved at once, before it is sent', async () => {
    const ann = await openBoard(server, clock);

    ann.editor.draw(createShape('circle'));

    expect(ann.board.hasUnsavedWork()).toBe(true);
  });

  it('counts a change as saved when it is in the database, not when it arrived', async () => {
    const ann = await openBoard(server, clock);

    ann.editor.draw(createShape('circle'));
    await clock.advance(MOMENT);

    expect(server.getShape('circle')).toBeDefined();
    expect(ann.board.getSnapshot()).toMatchObject({ saveStatus: 'saving', hasUnsavedWork: true });

    server.save();

    expect(ann.board.getSnapshot()).toMatchObject({ saveStatus: 'saved', hasUnsavedWork: false });
  });

  it('does not warn me about what others drew', async () => {
    const ann = await openBoard(server, clock, 'Ann');
    const bob = await openBoard(server, clock, 'Bob');

    ann.editor.draw(createShape('circle'));
    await clock.advance(MOMENT);

    expect(bob.board.getSnapshot()).toMatchObject({ saveStatus: 'saving', hasUnsavedWork: false });
  });

  it('shows that the browser is offline', async () => {
    const ann = await openBoard(server, clock);

    server.goOffline();

    expect(ann.board.getSnapshot().saveStatus).toBe('offline');
  });

  it('saves at once when asked, also a change that was not sent yet', async () => {
    const ann = await openBoard(server, clock);

    ann.editor.draw(createShape('circle'));
    ann.board.saveNow();
    await settle();

    expect(server.getShape('circle')).toBeDefined();
    expect(ann.board.getSnapshot()).toMatchObject({ saveStatus: 'saved', hasUnsavedWork: false });
  });
});

describe('what the server refuses', () => {
  it('reports a full board and does not try again', async () => {
    server.joinError = new BoardError('full');

    const ann = await openBoard(server, clock);

    await clock.advance(LATER_RECONNECT);

    expect(ann.board.getSnapshot().error?.reason).toBe('full');
    expect(server.connectCount).toBe(1);
  });

  it('keeps trying when the board became full while I was disconnected', async () => {
    const ann = await openBoard(server, clock);

    server.joinError = new BoardError('full');
    server.dropConnections();
    await clock.advance(FIRST_RECONNECT);
    server.joinError = null;
    await clock.advance(LATER_RECONNECT);

    expect(ann.board.getSnapshot()).toMatchObject({ saveStatus: 'saved', error: null });
  });

  it('tells the person that a change was refused, until dismissed', async () => {
    const ann = await openBoard(server, clock);

    server.refuseChanges();
    expect(ann.board.getSnapshot().hasRefusedChanges).toBe(true);

    ann.board.dismissRefusedChanges();
    expect(ann.board.getSnapshot().hasRefusedChanges).toBe(false);
  });

  it('does not send a shape that is too large, but still sends the others', async () => {
    const ann = await openBoard(server, clock);

    ann.editor.draw(createShape('huge', { text: 'x'.repeat(600 * 1024) }), createShape('circle'));
    await clock.advance(MOMENT);

    expect(server.getShape('huge')).toBeUndefined();
    expect(server.getShape('circle')).toBeDefined();
    expect(ann.board.getSnapshot().hasRefusedChanges).toBe(true);
  });
});

describe('leaving the board', () => {
  it('sends nothing and does not reconnect afterwards', async () => {
    const ann = await openBoard(server, clock);

    ann.board.stop();
    ann.editor.draw(createShape('circle'));
    await clock.advance(LATER_RECONNECT);

    expect(server.pushes).toEqual([]);
    expect(server.connectCount).toBe(1);
  });
});
