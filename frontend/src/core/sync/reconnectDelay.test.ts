import { expect, it } from 'vitest';
import { getReconnectDelay } from './reconnectDelay';

it.each([
  { failedAttempts: 0, shortest: 0, longest: 5_000 },
  { failedAttempts: 1, shortest: 5_000, longest: 10_000 },
  { failedAttempts: 2, shortest: 10_000, longest: 20_000 },
  { failedAttempts: 3, shortest: 15_000, longest: 30_000 },
  { failedAttempts: 50, shortest: 15_000, longest: 30_000 },
])('waits $shortest to $longest ms after $failedAttempts failed attempts', (expected) => {
  expect(getReconnectDelay(expected.failedAttempts, 0)).toBe(expected.shortest);
  expect(getReconnectDelay(expected.failedAttempts, 1)).toBe(expected.longest);
});
