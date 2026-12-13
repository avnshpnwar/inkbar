export const MAX_BOARD_NAME_LENGTH = 100;

const MAX_SHORT_NAME_LENGTH = 30;

export interface Board {
  id: string;
  name: string;
  isSearchable: boolean;
}

// a missing value stays as it is
export interface BoardChanges {
  name?: string;
  isSearchable?: boolean;
}

// The drawing as it was one night.
export interface BoardSnapshot {
  id: string;
  takenAt: string;
  elementCount: number;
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

// for the title of the browser tab
export function shortenBoardName(name: string): string {
  // whole characters, because an emoji counts as two in a string
  const characters = [...name];

  if (characters.length <= MAX_SHORT_NAME_LENGTH) return name;

  return `${characters
    .slice(0, MAX_SHORT_NAME_LENGTH - 3)
    .join('')
    .trimEnd()}...`;
}

const COPY_SUFFIX = ' (copy)';

export function getCopyName(name: string): string {
  const characters = [...name];

  while (characters.join('').length + COPY_SUFFIX.length > MAX_BOARD_NAME_LENGTH) characters.pop();

  return characters.join('') + COPY_SUFFIX;
}

// The page shows several spaces in a name as one, so nobody could type them.
export function isSameBoardName(first: string, second: string): boolean {
  return simplifySpaces(first) === simplifySpaces(second);
}

function simplifySpaces(name: string): string {
  return name.trim().replace(/\s+/g, ' ');
}

export function getBoardPath(boardId: string): string {
  return `/board/${boardId}`;
}
