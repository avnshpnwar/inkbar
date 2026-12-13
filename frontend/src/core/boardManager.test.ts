import { beforeEach, expect, it } from 'vitest';
import { FakeClock } from '@/testing/fakeClock';
import { FakeServer } from '@/testing/fakeServer';
import { FakeStore } from '@/testing/fakeStore';
import { BoardManager } from './boardManager';
import { RecentBoards } from './recentBoards';

let server: FakeServer;
let recentBoards: RecentBoards;
let manager: BoardManager;

beforeEach(() => {
  server = new FakeServer();
  recentBoards = new RecentBoards(new FakeStore(), new FakeClock());
  manager = new BoardManager(server, recentBoards);
});

it('renames a board, also in the recent boards', async () => {
  recentBoards.add(server.board);

  await manager.rename(server.board.id, '  Roadmap ');

  expect(server.board.name).toBe('Roadmap');
  expect(recentBoards.getSnapshot()).toMatchObject([{ name: 'Roadmap' }]);
});

it('does not add a renamed board to the recent boards', async () => {
  await manager.rename(server.board.id, 'Roadmap');

  expect(recentBoards.getSnapshot()).toEqual([]);
});

it('hides a board from search and shows it again', async () => {
  recentBoards.add(server.board);

  await manager.hideFromSearch(server.board.id);

  expect(server.board.isSearchable).toBe(false);
  expect(recentBoards.getSnapshot()).toMatchObject([{ isSearchable: false }]);

  await manager.showInSearch(server.board.id);

  expect(server.board.isSearchable).toBe(true);
  expect(recentBoards.getSnapshot()).toMatchObject([{ isSearchable: true }]);
});

it('keeps a copy in the recent boards, because a hidden one is not in search', async () => {
  const copy = await manager.copy(server.board.id, 'Private plan', false);

  expect(copy).toMatchObject({ name: 'Private plan', isSearchable: false });
  expect(copy.id).not.toBe(server.board.id);
  expect(recentBoards.getSnapshot()).toMatchObject([{ id: copy.id, isSearchable: false }]);
});

it('restores a snapshot into a new board', async () => {
  server.snapshots = [{ id: 'last night', takenAt: '2026-12-12T03:00:00Z', elementCount: 5 }];

  const [snapshot] = await manager.getSnapshots(server.board.id);
  const newBoardId = await manager.restoreSnapshot(server.board.id, snapshot?.id ?? '');

  expect(newBoardId).not.toBe(server.board.id);
});

it('deletes a board, also from the recent boards', async () => {
  recentBoards.add(server.board);

  await manager.delete(server.board.id);

  expect(server.isDeleted).toBe(true);
  expect(recentBoards.getSnapshot()).toEqual([]);
});

it('removes a deleted board from the recent boards', async () => {
  recentBoards.add(server.board);
  server.isDeleted = true;

  await expect(manager.rename(server.board.id, 'Roadmap')).rejects.toMatchObject({
    reason: 'notFound',
  });
  expect(recentBoards.getSnapshot()).toEqual([]);
});

it('keeps the old name when the server cannot be reached', async () => {
  recentBoards.add(server.board);
  server.isReachable = false;

  await expect(manager.rename(server.board.id, 'Roadmap')).rejects.toMatchObject({
    reason: 'unreachable',
  });
  expect(recentBoards.getSnapshot()).toMatchObject([{ name: 'Sprint plan' }]);
});
