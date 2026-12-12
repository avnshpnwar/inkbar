const FIRST_DELAY_MS = 5_000;
const MAX_DELAY_MS = 30_000;

// Random, so that a restarted server is not hit by everyone at once. The first delay
// is 0 to 5 s, later ones grow up to 30 s.
export function getReconnectDelay(failedAttempts: number, random: number): number {
  const longest = Math.min(MAX_DELAY_MS, FIRST_DELAY_MS * 2 ** failedAttempts);
  const shortest = failedAttempts === 0 ? 0 : longest / 2;

  return shortest + random * (longest - shortest);
}
