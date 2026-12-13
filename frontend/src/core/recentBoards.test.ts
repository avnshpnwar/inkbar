import { beforeEach, expect, it } from 'vitest';
import { FakeClock } from '@/testing/fakeClock';
import { FakeStore } from '@/testing/fakeStore';
import { MAX_RECENT_BOARDS, RecentBoards } from './recentBoards';

const STORE_KEY = 'whiteboard.recentBoards';

let store: FakeStore;
let recentBoards: RecentBoards;

beforeEach(() => {
  store = new FakeStore();
  recentBoards = new RecentBoards(store, new FakeClock());
});

function addBoard(id: string) {
  recentBoards.add({ id, name: `Board ${id}`, isSearchable: true });
}

function getIds(boards: RecentBoards): string[] {
  return boards.getSnapshot().map(({ id }) => id);
}

it('lists the latest board first, and each board once', () => {
  addBoard('a');
  addBoard('b');
  addBoard('a');

  expect(getIds(recentBoards)).toEqual(['a', 'b']);
});

it('remembers the boards for the next visit', () => {
  addBoard('a');

  const nextVisit = new RecentBoards(store, new FakeClock());

  expect(getIds(nextVisit)).toEqual(['a']);
});

it('forgets the oldest board when the list is full', () => {
  addBoard('oldest');

  for (let index = 0; index < MAX_RECENT_BOARDS; index++) addBoard(String(index));

  expect(getIds(recentBoards)).toHaveLength(MAX_RECENT_BOARDS);
  expect(getIds(recentBoards)).not.toContain('oldest');
});

it('shows a board that was opened in another tab', () => {
  const board = { id: 'other', name: 'Other', isSearchable: true, openedAt: 1 };

  store.setInOtherTab(STORE_KEY, JSON.stringify([board]));

  expect(recentBoards.getSnapshot()).toEqual([board]);
});

it.each(['not json', '{}', '[null, 5, {"id": 1}]'])('ignores a damaged list: %s', (text) => {
  store.set(STORE_KEY, text);

  expect(getIds(new RecentBoards(store, new FakeClock()))).toEqual([]);
});
