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

// An Excalidraw shape. Only features/board knows what else is inside.
export interface SceneElement {
  readonly id: string;
  readonly version: number;
  readonly versionNonce: number;
  readonly isDeleted: boolean;
  // only images have one
  readonly fileId?: string | null;
}

// An image on a board. The content of an id never changes.
export interface BoardFile {
  id: string;
  mimeType: string;
  dataUrl: string;
}

export type SceneElements = readonly SceneElement[];

// The epoch is new each time the server loads the board, and seq counts the updates
// since then. Together they name a moment of the drawing.
export interface BoardScene {
  epoch: string;
  seq: number;
  elements: SceneElements;
}

export function getBoardPath(boardId: string): string {
  return `/board/${boardId}`;
}
