import { afterEach, describe, expect, it, vi } from 'vitest';
import { HttpBoardApi } from './httpBoardApi';

const api = new HttpBoardApi();

afterEach(() => {
  vi.unstubAllGlobals();
});

function answerWith(response: Response) {
  const fakeFetch = vi.fn<typeof fetch>().mockResolvedValue(response);

  vi.stubGlobal('fetch', fakeFetch);

  return fakeFetch;
}

it('creates a board', async () => {
  const fakeFetch = answerWith(Response.json({ id: 'board-1' }));

  const board = await api.createBoard('Sprint plan', false);

  expect(board).toEqual({ id: 'board-1', name: 'Sprint plan', isSearchable: false });
  expect(fakeFetch).toHaveBeenCalledWith('/api/boards', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: '{"name":"Sprint plan","isSearchable":false}',
  });
});

it('deletes a board, which has no answer to read', async () => {
  const fakeFetch = answerWith(new Response(null, { status: 204 }));

  await api.deleteBoard('board-1');

  expect(fakeFetch).toHaveBeenCalledWith('/api/boards/board-1', { method: 'DELETE' });
});

it('copies a board', async () => {
  const fakeFetch = answerWith(Response.json({ id: 'board-2' }));

  const copy = await api.copyBoard('board-1', 'Private plan', false);

  expect(copy).toEqual({ id: 'board-2', name: 'Private plan', isSearchable: false });
  expect(fakeFetch).toHaveBeenCalledWith(
    '/api/boards/board-1/copy',
    expect.objectContaining({ method: 'POST' }),
  );
});

it('changes only what was asked for', async () => {
  const fakeFetch = answerWith(Response.json({}));

  await api.updateBoard('board-1', { isSearchable: false });

  expect(fakeFetch).toHaveBeenCalledWith('/api/boards/board-1', {
    method: 'PATCH',
    headers: { 'Content-Type': 'application/json' },
    body: '{"isSearchable":false}',
  });
});

it('returns the new board when a snapshot is restored', async () => {
  const fakeFetch = answerWith(Response.json({ id: 'board-2' }));

  expect(await api.restoreSnapshot('board-1', 'snapshot-1')).toBe('board-2');
  expect(fakeFetch).toHaveBeenCalledWith('/api/boards/board-1/snapshots/snapshot-1/restore', {
    method: 'POST',
  });
});

it('keeps special characters in the search text', async () => {
  const fakeFetch = answerWith(Response.json({ items: [] }));
  const { signal } = new AbortController();

  await api.searchBoards('a&b=c', signal);

  expect(fakeFetch).toHaveBeenCalledWith('/api/boards/search?q=a%26b%3Dc&pageSize=10', { signal });
});

it('uploads the content of an image, not its data URL', async () => {
  const realFetch = fetch;
  const fakeFetch = vi.fn<typeof fetch>(async (url, init) =>
    String(url).startsWith('data:') ? realFetch(url, init) : new Response(null, { status: 204 }),
  );

  vi.stubGlobal('fetch', fakeFetch);

  await api.uploadFile('board-1', {
    id: 'photo',
    mimeType: 'image/png',
    dataUrl: `data:image/png;base64,${btoa('the content')}`,
  });

  const [url, init] = fakeFetch.mock.lastCall ?? [];

  expect(url).toBe('/api/boards/board-1/files/photo');
  expect(init).toMatchObject({ method: 'PUT', headers: { 'Content-Type': 'image/png' } });
  expect(await new Response(init?.body).text()).toBe('the content');
});

describe('errors', () => {
  it.each([
    { status: 400, reason: 'invalid' },
    { status: 404, reason: 'notFound' },
    { status: 413, reason: 'tooLarge' },
    { status: 415, reason: 'unsupportedType' },
    { status: 500, reason: 'unknown' },
    { status: 502, reason: 'unreachable' },
    { status: 503, reason: 'busy' },
    { status: 504, reason: 'unreachable' },
  ])('reports status $status as $reason', async ({ status, reason }) => {
    answerWith(new Response(null, { status }));

    await expect(api.getBoard('board-1')).rejects.toMatchObject({ reason });
  });

  it('reports a request that never arrived as unreachable', async () => {
    vi.stubGlobal('fetch', vi.fn<typeof fetch>().mockRejectedValue(new TypeError()));

    await expect(api.getBoard('board-1')).rejects.toMatchObject({ reason: 'unreachable' });
  });
});
