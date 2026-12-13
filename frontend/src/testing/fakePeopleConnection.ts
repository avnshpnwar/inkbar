import type { Presence, Viewport } from '@/core/people';
import type { PeopleConnection } from '@/core/ports';

// Remembers what was sent to the other people.
export class FakePeopleConnection implements PeopleConnection {
  readonly presences: Presence[] = [];
  readonly viewports: Viewport[] = [];
  readonly summons: Viewport[] = [];
  readonly startedPresentations: Viewport[] = [];
  readonly stoppedPresenterIds: string[] = [];
  followedUserId: string | null = null;

  updatePresence(presence: Presence) {
    this.presences.push(presence);
  }

  follow(userId: string) {
    this.followedUserId = userId;
  }

  unfollow() {
    this.followedUserId = null;
  }

  updateViewport(viewport: Viewport) {
    this.viewports.push(viewport);
  }

  summon(viewport: Viewport) {
    this.summons.push(viewport);
  }

  startPresenting(viewport: Viewport) {
    this.startedPresentations.push(viewport);
  }

  stopPresenting(presenterUserId: string) {
    this.stoppedPresenterIds.push(presenterUserId);
  }
}
