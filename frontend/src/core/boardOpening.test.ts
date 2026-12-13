import { beforeEach, expect, it } from 'vitest';
import { FakeClock } from '@/testing/fakeClock';
import { FakeServer } from '@/testing/fakeServer';
import { FakeStore } from '@/testing/fakeStore';
import { BoardOpening } from './boardOpening';
import { RecentBoards } from './recentBoards';

let server: FakeServer;
let recentBoards: RecentBoards;
let opening: BoardOpening;

beforeEach(() => {
  server = new FakeServer();
  recentBoards = new RecentBoards(new FakeStore(), new FakeClock());
  opening = new BoardOpening(server.board.id, server, recentBoards);
});

it('opens the board and adds it to the recent boards', async () => {
  await opening.start();

  expect(opening.getSnapshot()).toMatchObject({ status: 'open', board: server.board });
  expect(recentBoards.getSnapshot()).toMatchObject([server.board]);
});

it('removes a deleted board from the recent boards', async () => {
  recentBoards.add(server.board);
  server.isDeleted = true;

  await opening.start();

  expect(opening.getSnapshot()).toMatchObject({ status: 'failed', error: { reason: 'notFound' } });
  expect(recentBoards.getSnapshot()).toEqual([]);
});

it('keeps a recent board when the server only cannot be reached', async () => {
  recentBoards.add(server.board);
  server.isReachable = false;

  await opening.start();

  expect(opening.getSnapshot()).toMatchObject({
    status: 'failed',
    error: { reason: 'unreachable' },
  });
  expect(recentBoards.getSnapshot()).toMatchObject([server.board]);
});
