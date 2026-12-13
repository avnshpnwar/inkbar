import { BoardManager } from '@/core/boardManager';
import { BoardSearch } from '@/core/boardSearch';
import { RecentBoards } from '@/core/recentBoards';
import { UserName } from '@/core/userName';
import { BrowserClock } from '@/infra/browserClock';
import { BrowserStore } from '@/infra/browserStore';
import { HttpBoardApi } from '@/infra/httpBoardApi';
import { SignalRBoardConnector } from '@/infra/signalRBoardConnector';

export function createServices() {
  const clock = new BrowserClock();
  const store = new BrowserStore();
  const boardApi = new HttpBoardApi();
  const recentBoards = new RecentBoards(store, clock);

  return {
    boardApi,
    boardConnector: new SignalRBoardConnector(),
    clock,
    boardManager: new BoardManager(boardApi, recentBoards),
    boardSearch: new BoardSearch(boardApi, clock),
    recentBoards,
    userName: new UserName(store),
  };
}

export type Services = ReturnType<typeof createServices>;
