import { expect, it } from 'vitest';
import { shortenBoardName } from './board';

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
