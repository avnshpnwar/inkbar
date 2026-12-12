import type { Board, BoardScene, BoardSearchItem } from '@/core/board';
import { BoardError, type BoardErrorReason } from '@/core/boardError';
import type { BoardApi } from '@/core/ports';

const reasons: Record<number, BoardErrorReason> = {
  400: 'invalid',
  404: 'notFound',
  502: 'unreachable',
  503: 'busy',
  504: 'unreachable',
};

export class HttpBoardApi implements BoardApi {
  async createBoard(name: string, isSearchable: boolean): Promise<Board> {
    const { id } = await send<{ id: string }>('/boards', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ name, isSearchable }),
    });

    return { id, name, isSearchable };
  }

  getBoard(boardId: string): Promise<Board> {
    return send<Board>(`/boards/${encodeURIComponent(boardId)}`);
  }

  getScene(boardId: string): Promise<BoardScene> {
    return send<BoardScene>(`/boards/${encodeURIComponent(boardId)}/scene`);
  }

  async searchBoards(query: string, signal: AbortSignal): Promise<BoardSearchItem[]> {
    const parameters = new URLSearchParams({ q: query, pageSize: '10' });
    const result = await send<{ items: BoardSearchItem[] }>(`/boards/search?${parameters}`, {
      signal,
    });

    return result.items;
  }
}

async function send<T>(path: string, init?: RequestInit): Promise<T> {
  let response: Response;

  try {
    response = await fetch(`/api${path}`, init);
  } catch {
    throw new BoardError('unreachable');
  }

  if (!response.ok) throw new BoardError(reasons[response.status] ?? 'unknown');

  return (await response.json()) as T;
}
