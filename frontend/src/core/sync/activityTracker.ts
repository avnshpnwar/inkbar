import type { Activity } from '../people';
import type { Clock } from '../ports';

const IDLE_AFTER_MS = 60_000;

// Whether this person is using the page, left it alone, or looks at another tab.
export class ActivityTracker {
  readonly #clock: Clock;
  readonly #onChange: () => void;
  #activity: Activity = 'active';
  #lastUsedAt = 0;
  #cancelCheck: (() => void) | null = null;

  constructor(clock: Clock, onChange: () => void) {
    this.#clock = clock;
    this.#onChange = onChange;
  }

  get activity(): Activity {
    return this.#activity;
  }

  // cheap, because it is called for every move of the pointer
  used() {
    this.#lastUsedAt = this.#clock.now();
    this.#cancelCheck ??= this.#clock.schedule(() => this.#check(), IDLE_AFTER_MS);
    this.#change('active');
  }

  hidden() {
    this.stop();
    this.#change('away');
  }

  stop() {
    this.#cancelCheck?.();
    this.#cancelCheck = null;
  }

  #check() {
    const restMs = this.#lastUsedAt + IDLE_AFTER_MS - this.#clock.now();

    this.#cancelCheck = null;

    if (restMs > 0) {
      this.#cancelCheck = this.#clock.schedule(() => this.#check(), restMs);
    } else {
      this.#change('idle');
    }
  }

  #change(activity: Activity) {
    if (activity === this.#activity) return;

    this.#activity = activity;
    this.#onChange();
  }
}
