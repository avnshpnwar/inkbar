import type { Clock } from '@/core/ports';

interface ScheduledCall {
  time: number;
  callback: () => void;
}

// A clock that only moves when a test says so.
export class FakeClock implements Clock {
  #now = 0;
  readonly #calls = new Set<ScheduledCall>();

  now(): number {
    return this.#now;
  }

  schedule(callback: () => void, delayMs: number): () => void {
    const call = { time: this.#now + delayMs, callback };

    this.#calls.add(call);

    return () => {
      this.#calls.delete(call);
    };
  }

  // Runs everything that is due in this time, in the right order.
  async advance(ms: number) {
    const end = this.#now + ms;

    await settle();

    for (let call = this.#next(end); call !== undefined; call = this.#next(end)) {
      this.#calls.delete(call);
      this.#now = call.time;
      call.callback();
      await settle();
    }

    this.#now = end;
  }

  #next(end: number): ScheduledCall | undefined {
    return [...this.#calls].filter((call) => call.time <= end).sort((a, b) => a.time - b.time)[0];
  }
}

// Waits until every promise that can finish has finished.
export function settle(): Promise<void> {
  return new Promise((resolve) => setImmediate(resolve));
}
