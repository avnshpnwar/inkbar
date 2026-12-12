export const MAX_BOARD_NAME_LENGTH = 100;

export interface Board {
  id: string;
  name: string;
  isSearchable: boolean;
}

export interface BoardSearchItem {
  id: string;
  name: string;
}

// Excalidraw's shapes. Only features/board knows what is inside.
export type SceneElements = readonly unknown[];

export function getBoardPath(boardId: string): string {
  return `/board/${boardId}`;
}
