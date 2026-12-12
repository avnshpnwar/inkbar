import type { Clock } from '@/core/ports';

export class BrowserClock implements Clock {
  now(): number {
    return Date.now();
  }

  schedule(callback: () => void, delayMs: number): () => void {
    const timer = setTimeout(callback, delayMs);

    return () => clearTimeout(timer);
  }
}
