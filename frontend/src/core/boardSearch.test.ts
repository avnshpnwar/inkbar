import { beforeEach, expect, it, vi } from 'vitest';
import { FakeClock, settle } from '@/testing/fakeClock';
import { FakeServer } from '@/testing/fakeServer';
import type { BoardSearchItem } from './board';
import { BoardError } from './boardError';
import { BoardSearch } from './boardSearch';

const TYPING_PAUSE = 200;

const sprintPlan = { id: 'board-1', name: 'Sprint plan' };
const roadmap = { id: 'board-2', name: 'Roadmap' };

let server: FakeServer;
let clock: FakeClock;
let search: BoardSearch;

beforeEach(() => {
  server = new FakeServer();
  clock = new FakeClock();
  search = new BoardSearch(server, clock);
});

it('finds boards after a short pause in typing', async () => {
  server.searchItems = [sprintPlan];

  search.search('spr');
  expect(search.getSnapshot().status).toBe('searching');

  await clock.advance(TYPING_PAUSE);
  expect(search.getSnapshot()).toEqual({ status: 'done', items: [sprintPlan] });
});

it('asks the server once for a word that is typed quickly', async () => {
  const searchBoards = vi.spyOn(server, 'searchBoards');

  search.search('s');
  search.search('sp');
  search.search('spr ');
  await clock.advance(TYPING_PAUSE);

  expect(searchBoards.mock.calls).toEqual([['spr', expect.any(AbortSignal)]]);
});

it('ignores an answer that arrives after a newer one', async () => {
  let answerSlowly = (_items: BoardSearchItem[]) => {};
  const slowAnswer = new Promise<BoardSearchItem[]>((resolve) => {
    answerSlowly = resolve;
  });

  vi.spyOn(server, 'searchBoards').mockReturnValueOnce(slowAnswer);
  server.searchItems = [roadmap];

  search.search('sprint');
  await clock.advance(TYPING_PAUSE);
  search.search('road');
  await clock.advance(TYPING_PAUSE);
  answerSlowly([sprintPlan]);
  await settle();

  expect(search.getSnapshot().items).toEqual([roadmap]);
});

it('shows nothing when the text is removed', async () => {
  server.searchItems = [sprintPlan];

  search.search('spr');
  search.search('');
  await clock.advance(TYPING_PAUSE);

  expect(search.getSnapshot()).toEqual({ status: 'idle', items: [] });
});

it('finds nothing, without an error, when only symbols are typed', async () => {
  vi.spyOn(server, 'searchBoards').mockRejectedValue(new BoardError('invalid'));

  search.search('+');
  await clock.advance(TYPING_PAUSE);

  expect(search.getSnapshot()).toEqual({ status: 'done', items: [] });
});

it('reports that the server cannot be reached', async () => {
  server.isReachable = false;

  search.search('spr');
  await clock.advance(TYPING_PAUSE);

  expect(search.getSnapshot()).toMatchObject({
    status: 'failed',
    error: { reason: 'unreachable' },
  });
});
