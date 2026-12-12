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

  return {
    boardApi,
    boardConnector: new SignalRBoardConnector(),
    clock,
    boardSearch: new BoardSearch(boardApi, clock),
    recentBoards: new RecentBoards(store, clock),
    userName: new UserName(store),
  };
}

export type Services = ReturnType<typeof createServices>;
