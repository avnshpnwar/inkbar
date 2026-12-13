import type {
  Board,
  BoardChanges,
  BoardFile,
  BoardScene,
  BoardSearchItem,
  BoardSnapshot,
} from '@/core/board';
import { BoardError, type BoardErrorReason } from '@/core/boardError';
import type { BoardApi } from '@/core/ports';

const reasons: Record<number, BoardErrorReason> = {
  400: 'invalid',
  404: 'notFound',
  413: 'tooLarge',
  415: 'unsupportedType',
  502: 'unreachable',
  503: 'busy',
  504: 'unreachable',
};

export class HttpBoardApi implements BoardApi {
  createBoard(name: string, isSearchable: boolean): Promise<Board> {
    return sendNewBoard('/boards', name, isSearchable);
  }

  getBoard(boardId: string): Promise<Board> {
    return send<Board>(`/boards/${encodeURIComponent(boardId)}`);
  }

  updateBoard(boardId: string, changes: BoardChanges): Promise<Board> {
    return send<Board>(`/boards/${encodeURIComponent(boardId)}`, {
      method: 'PATCH',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(changes),
    });
  }

  async deleteBoard(boardId: string): Promise<void> {
    await request(`/boards/${encodeURIComponent(boardId)}`, { method: 'DELETE' });
  }

  copyBoard(boardId: string, name: string, isSearchable: boolean): Promise<Board> {
    return sendNewBoard(`/boards/${encodeURIComponent(boardId)}/copy`, name, isSearchable);
  }

  getSnapshots(boardId: string): Promise<BoardSnapshot[]> {
    return send<BoardSnapshot[]>(`/boards/${encodeURIComponent(boardId)}/snapshots`);
  }

  async restoreSnapshot(boardId: string, snapshotId: string): Promise<string> {
    const path = `/boards/${encodeURIComponent(boardId)}/snapshots/${encodeURIComponent(snapshotId)}`;
    const { id } = await send<{ id: string }>(`${path}/restore`, { method: 'POST' });

    return id;
  }

  getScene(boardId: string): Promise<BoardScene> {
    return send<BoardScene>(`/boards/${encodeURIComponent(boardId)}/scene`);
  }

  async uploadFile(boardId: string, { id, mimeType, dataUrl }: BoardFile): Promise<void> {
    const content = await fetch(dataUrl);

    await request(getFilePath(boardId, id), {
      method: 'PUT',
      headers: { 'Content-Type': mimeType },
      body: await content.blob(),
    });
  }

  async getFile(boardId: string, fileId: string): Promise<BoardFile> {
    const response = await request(getFilePath(boardId, fileId));
    const content = await readBody(() => response.blob());

    return { id: fileId, mimeType: content.type, dataUrl: await toDataUrl(content) };
  }

  async searchBoards(query: string, signal: AbortSignal): Promise<BoardSearchItem[]> {
    const parameters = new URLSearchParams({ q: query, pageSize: '10' });
    const result = await send<{ items: BoardSearchItem[] }>(`/boards/search?${parameters}`, {
      signal,
    });

    return result.items;
  }
}

async function sendNewBoard(path: string, name: string, isSearchable: boolean): Promise<Board> {
  const { id } = await send<{ id: string }>(path, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ name, isSearchable }),
  });

  return { id, name, isSearchable };
}

function getFilePath(boardId: string, fileId: string): string {
  return `/boards/${encodeURIComponent(boardId)}/files/${encodeURIComponent(fileId)}`;
}

function toDataUrl(content: Blob): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();

    reader.onload = () => resolve(String(reader.result));
    reader.onerror = () => reject(reader.error);
    reader.readAsDataURL(content);
  });
}

async function send<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await request(path, init);

  return (await response.json()) as T;
}

// the connection can also break in the middle of a large answer
async function readBody<T>(read: () => Promise<T>): Promise<T> {
  try {
    return await read();
  } catch {
    throw new BoardError('unreachable');
  }
}

async function request(path: string, init?: RequestInit): Promise<Response> {
  let response: Response;

  try {
    response = await fetch(`/api${path}`, init);
  } catch {
    throw new BoardError('unreachable');
  }

  if (!response.ok) throw new BoardError(reasons[response.status] ?? 'unknown');

  return response;
}
