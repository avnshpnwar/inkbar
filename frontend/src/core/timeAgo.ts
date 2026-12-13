const units = [
  { unit: 'day', ms: 86_400_000 },
  { unit: 'hour', ms: 3_600_000 },
  { unit: 'minute', ms: 60_000 },
] as const;

const format = new Intl.RelativeTimeFormat('en', { numeric: 'auto' });

export function formatTimeAgo(time: number, now: number): string {
  const elapsed = now - time;

  for (const { unit, ms } of units) {
    if (elapsed >= ms) return format.format(-Math.floor(elapsed / ms), unit);
  }

  return 'just now';
}
