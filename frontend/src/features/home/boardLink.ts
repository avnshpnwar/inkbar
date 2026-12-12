import { getBoardPath } from '@/core/board';

export function getBoardLink(boardId: string): string {
  return window.location.origin + getBoardPath(boardId);
}
