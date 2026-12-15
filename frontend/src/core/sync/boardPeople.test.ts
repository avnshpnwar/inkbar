import { beforeEach, describe, expect, it } from 'vitest';
import { FakeClock } from '@/testing/fakeClock';
import { FakePeopleConnection } from '@/testing/fakePeopleConnection';
import { FakeView } from '@/testing/fakeView';
import type { PeopleAnswer } from '../ports';
import { BoardPeople } from './boardPeople';

// long enough to send what changed
const MOMENT = 200;

const ann = { userId: 'ann', name: 'Ann' };
const annAgain = { userId: 'ann again', name: 'Ann' };
const bob = { userId: 'bob', name: 'Bob' };
const cleo = { userId: 'cleo', name: 'Cleo' };

const annsView = { left: 0, top: 0, right: 100, bottom: 100 };
const bobsView = { left: 500, top: 500, right: 900, bottom: 800 };

let clock: FakeClock;
let view: FakeView;
let connection: FakePeopleConnection;
let people: BoardPeople;

// This is Ann's browser. Bob and Cleo are on the board too.
beforeEach(async () => {
  clock = new FakeClock();
  view = new FakeView();
  view.viewport = annsView;
  connection = new FakePeopleConnection();
  people = new BoardPeople(clock);
  people.start(view);
  people.joined(connection, createAnswer());
  await clock.advance(MOMENT);
});

function createAnswer(changes: Partial<PeopleAnswer> = {}): PeopleAnswer {
  return { userId: ann.userId, members: [ann, bob, cleo], presenter: null, ...changes };
}

function getNamesOnScreen(): string[] {
  return view.people.map(({ name }) => name);
}

describe('who is here', () => {
  it('shows everyone and knows who I am', () => {
    const me = view.people.filter(({ isMe }) => isMe);

    expect(getNamesOnScreen()).toEqual(['Ann', 'Bob', 'Cleo']);
    expect(me).toMatchObject([ann]);
  });

  it('counts the others', () => {
    people.joined(connection, createAnswer());
    expect(people.getSnapshot().otherCount).toBe(2);

    people.receive({ type: 'left', userId: bob.userId });
    expect(people.getSnapshot().otherCount).toBe(1);

    people.disconnected();
    expect(people.getSnapshot().otherCount).toBe(0);
  });

  it('shows who comes and goes', () => {
    people.receive({ type: 'left', userId: bob.userId });
    people.receive({ type: 'joined', member: { userId: 'dan', name: 'Dan' } });

    expect(getNamesOnScreen()).toEqual(['Ann', 'Cleo', 'Dan']);
  });

  it('does not show me twice when the connection was lost for a moment', () => {
    people.disconnected();

    // the server has not noticed yet that the old connection is gone
    people.joined(
      new FakePeopleConnection(),
      createAnswer({ userId: annAgain.userId, members: [ann, bob, annAgain] }),
    );

    expect(getNamesOnScreen()).toEqual(['Bob', 'Ann']);
  });

  it('shows nobody while offline', () => {
    people.disconnected();

    expect(view.people).toEqual([]);
    expect(people.getSnapshot().isConnected).toBe(false);
  });
});

describe('what others see of me', () => {
  it('sends my pointer and what I selected', async () => {
    view.selectedIds = ['circle'];
    people.pointerChanged({ x: 10, y: 20, tool: 'laser', isPressed: true });
    await clock.advance(MOMENT);

    expect(connection.presences.at(-1)).toEqual({
      pointer: { x: 10, y: 20, tool: 'laser', isPressed: true },
      selectedIds: ['circle'],
      activity: 'active',
    });
  });

  it('sends nothing when nothing changed', async () => {
    const sentBefore = connection.presences.length;

    people.editorChanged();
    await clock.advance(MOMENT);

    expect(connection.presences).toHaveLength(sentBefore);
  });

  it('shares at most 50 selected shapes, because the server refuses large messages', async () => {
    view.selectedIds = Array.from({ length: 80 }, (_, index) => `shape ${index}`);
    people.editorChanged();
    await clock.advance(MOMENT);

    expect(connection.presences.at(-1)?.selectedIds).toHaveLength(50);
  });

  it('shows me as idle after a minute, and as active when I am back', async () => {
    await clock.advance(61_000);
    expect(connection.presences.at(-1)?.activity).toBe('idle');

    people.pageUsed();
    await clock.advance(MOMENT);
    expect(connection.presences.at(-1)?.activity).toBe('active');
  });

  it('does not show me as idle while I use the page', async () => {
    for (let second = 0; second < 120; second++) {
      people.pageUsed();
      await clock.advance(1_000);
    }

    expect(connection.presences.at(-1)?.activity).toBe('active');
  });

  it('shows me as away while I look at another tab', async () => {
    people.pageHidden();
    await clock.advance(MOMENT);

    expect(connection.presences.at(-1)?.activity).toBe('away');
  });
});

describe('following', () => {
  it('moves my view with the person I follow', () => {
    people.follow(bob.userId);
    people.receive({ type: 'viewport', user: { userId: bob.userId, payload: bobsView } });

    expect(connection.followedUserId).toBe(bob.userId);
    expect(view.viewport).toEqual(bobsView);
  });

  it('ignores the view of someone I do not follow', () => {
    people.follow(cleo.userId);
    people.receive({ type: 'viewport', user: { userId: bob.userId, payload: bobsView } });

    expect(view.viewport).toEqual(annsView);
  });

  it('stops following when that person leaves', () => {
    view.isFollowing = true;
    people.follow(bob.userId);
    people.receive({ type: 'left', userId: bob.userId });

    expect(view.isFollowing).toBe(false);
  });

  it('keeps following when someone else leaves', () => {
    view.isFollowing = true;
    people.follow(bob.userId);
    people.receive({ type: 'left', userId: cleo.userId });

    expect(view.isFollowing).toBe(true);
  });

  it('sends my view only when someone follows me', async () => {
    people.editorChanged();
    await clock.advance(MOMENT);
    expect(connection.viewports).toEqual([]);

    people.receive({ type: 'followers', userIds: [bob.userId] });
    await clock.advance(MOMENT);
    expect(connection.viewports).toEqual([annsView]);
    expect(people.getSnapshot().followers).toEqual([bob]);
  });
});

describe('bringing everyone here', () => {
  it('sends my view to the others', () => {
    people.bringEveryoneHere();

    expect(connection.summons).toEqual([annsView]);
  });

  it('moves my view and says who did it, until dismissed', () => {
    people.receive({ type: 'summoned', user: { userId: bob.userId, payload: bobsView } });

    expect(view.viewport).toEqual(bobsView);
    expect(people.getSnapshot().summonedBy).toEqual(bob);

    people.dismissSummon();
    expect(people.getSnapshot().summonedBy).toBeNull();
  });
});

describe('watching a presentation', () => {
  const bobPresents = { userId: bob.userId, payload: bobsView };

  it('keeps my view on what the presenter shows', async () => {
    people.receive({ type: 'presenting', presenter: bobPresents });
    expect(view.viewport).toEqual(bobsView);

    view.viewport = annsView;
    people.editorChanged();
    await clock.advance(MOMENT);

    expect(view.viewport).toEqual(bobsView);
  });

  it('starts at once when I join during a presentation', () => {
    people.joined(new FakePeopleConnection(), createAnswer({ presenter: bobPresents }));

    expect(people.getSnapshot().presenter).toEqual({ ...bob, isMe: false });
    expect(view.viewport).toEqual(bobsView);
  });

  it('is not interrupted when someone else brings everyone to their view', () => {
    people.receive({ type: 'presenting', presenter: bobPresents });
    people.receive({ type: 'summoned', user: { userId: cleo.userId, payload: annsView } });

    expect(view.viewport).toEqual(bobsView);
  });

  it('lets me move again when the presentation ends', async () => {
    people.receive({ type: 'presenting', presenter: bobPresents });
    people.receive({ type: 'presenting', presenter: null });

    view.viewport = annsView;
    people.editorChanged();
    await clock.advance(MOMENT);

    expect(people.getSnapshot().presenter).toBeNull();
    expect(view.viewport).toEqual(annsView);
  });

  it('ends when the presenter leaves', () => {
    people.receive({ type: 'presenting', presenter: bobPresents });
    people.receive({ type: 'left', userId: bob.userId });

    expect(people.getSnapshot().presenter).toBeNull();
  });
});

describe('presenting', () => {
  const annPresents = { userId: ann.userId, payload: annsView };

  it('sends my view to everyone, also without followers', async () => {
    people.startPresenting();
    expect(connection.startedPresentations).toEqual([annsView]);

    people.receive({ type: 'presenting', presenter: annPresents });
    view.viewport = bobsView;
    people.editorChanged();
    await clock.advance(MOMENT);

    expect(people.getSnapshot().presenter?.isMe).toBe(true);
    expect(connection.viewports.at(-1)).toEqual(bobsView);
  });

  it('continues when my connection was lost for a moment', () => {
    const newConnection = new FakePeopleConnection();

    people.receive({ type: 'presenting', presenter: annPresents });
    people.disconnected();

    // the server still thinks that my old connection presents
    people.joined(
      newConnection,
      createAnswer({
        userId: annAgain.userId,
        members: [ann, bob, annAgain],
        presenter: annPresents,
      }),
    );

    expect(newConnection.stoppedPresenterIds).toEqual([ann.userId]);
    expect(newConnection.startedPresentations).toEqual([annsView]);
  });
});
