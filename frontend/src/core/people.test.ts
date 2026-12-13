import { describe, expect, it } from 'vitest';
import { parsePresence, parseViewport } from './people';

// There is no login, so another browser can send anything.

describe('parsePresence', () => {
  it('reads what our own pages send', () => {
    const presence = {
      pointer: { x: 1, y: 2, tool: 'laser', isPressed: true },
      selectedIds: ['circle'],
      activity: 'idle',
    };

    expect(parsePresence(presence)).toEqual(presence);
  });

  it.each([null, undefined, 'text', 5])('ignores %s', (payload) => {
    expect(parsePresence(payload)).toBeNull();
  });

  it('leaves out what it does not understand', () => {
    const payload = {
      pointer: { x: 'left', y: 2 },
      selectedIds: ['circle', 5, null],
      activity: 'sleeping',
    };

    expect(parsePresence(payload)).toEqual({
      pointer: null,
      selectedIds: ['circle'],
      activity: 'active',
    });
  });
});

describe('parseViewport', () => {
  it('reads what our own pages send', () => {
    const viewport = { left: -10, top: 0, right: 10, bottom: 5 };

    expect(parseViewport(viewport)).toEqual(viewport);
  });

  it.each([
    { what: 'nothing', payload: null },
    { what: 'a missing side', payload: { left: 0, top: 0, right: 10 } },
    { what: 'text as a side', payload: { left: 0, top: 0, right: 10, bottom: '10' } },
    { what: 'an endless view', payload: { left: 0, top: 0, right: Infinity, bottom: 10 } },
    { what: 'a view without a width', payload: { left: 5, top: 0, right: 5, bottom: 10 } },
  ])('ignores $what', ({ payload }) => {
    expect(parseViewport(payload)).toBeNull();
  });
});
