export interface Member {
  userId: string;
  name: string;
}

export type Activity = 'active' | 'idle' | 'away';

export interface Pointer {
  x: number;
  y: number;
  tool: 'pointer' | 'laser';
  isPressed: boolean;
}

// what others see of a person
export interface Presence {
  pointer: Pointer | null;
  selectedIds: readonly string[];
  activity: Activity;
}

export interface Person extends Member {
  isMe: boolean;
  presence: Presence | null;
}

// the part of the drawing that someone sees
export interface Viewport {
  left: number;
  top: number;
  right: number;
  bottom: number;
}

// The server refuses a presence over 2 KB, which about 70 shapes already reach.
export const MAX_SHARED_SELECTION = 50;

// There is no login, so anything can arrive from another browser.
export function parsePresence(payload: unknown): Presence | null {
  if (!isRecord(payload)) return null;

  const { pointer, selectedIds, activity } = payload;

  return {
    pointer: parsePointer(pointer),
    selectedIds: Array.isArray(selectedIds)
      ? selectedIds.filter((id) => typeof id === 'string').slice(0, MAX_SHARED_SELECTION)
      : [],
    activity: activity === 'idle' || activity === 'away' ? activity : 'active',
  };
}

export function parseViewport(payload: unknown): Viewport | null {
  if (!isRecord(payload)) return null;

  const { left, top, right, bottom } = payload;

  if (!isNumber(left) || !isNumber(top) || !isNumber(right) || !isNumber(bottom)) return null;

  return left < right && top < bottom ? { left, top, right, bottom } : null;
}

function parsePointer(payload: unknown): Pointer | null {
  if (!isRecord(payload) || !isNumber(payload.x) || !isNumber(payload.y)) return null;

  return {
    x: payload.x,
    y: payload.y,
    tool: payload.tool === 'laser' ? 'laser' : 'pointer',
    isPressed: payload.isPressed === true,
  };
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null;
}

function isNumber(value: unknown): value is number {
  return Number.isFinite(value);
}
