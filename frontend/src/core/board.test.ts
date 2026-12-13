import { describe, expect, it } from 'vitest';
import { getCopyName, isSameBoardName, MAX_BOARD_NAME_LENGTH, shortenBoardName } from './board';

describe('the name of a copy', () => {
  it('says that it is a copy', () => {
    expect(getCopyName('Sprint plan')).toBe('Sprint plan (copy)');
  });

  it('is never too long', () => {
    const copyName = getCopyName('🎨'.repeat(MAX_BOARD_NAME_LENGTH / 2));

    expect(copyName).toBe(`${'🎨'.repeat(46)} (copy)`);
  });
});

it('recognises a name that was typed the way the page shows it', () => {
  expect(isSameBoardName('Sprint plan ', 'Sprint  plan')).toBe(true);
  expect(isSameBoardName('sprint plan', 'Sprint plan')).toBe(false);
  expect(isSameBoardName('', 'Sprint plan')).toBe(false);
});

it('keeps a short name as it is', () => {
  expect(shortenBoardName('Sprint plan')).toBe('Sprint plan');
});

it('cuts a long name and shows that something is missing', () => {
  const name = 'AVPA - TEST 001 Drawing Board for everyone';

  expect(shortenBoardName(name)).toBe('AVPA - TEST 001 Drawing Boa...');
});

it('does not cut an emoji in half', () => {
  expect(shortenBoardName('🎨'.repeat(40))).toBe(`${'🎨'.repeat(27)}...`);
});
