import type { Person, Viewport } from '@/core/people';
import type { BoardView } from '@/core/ports';

// Remembers what the person would see.
export class FakeView implements BoardView {
  selectedIds: readonly string[] = [];
  viewport: Viewport = { left: 0, top: 0, right: 100, bottom: 100 };
  people: readonly Person[] = [];
  isFollowing = false;

  getSelectedIds(): readonly string[] {
    return this.selectedIds;
  }

  getViewport(): Viewport {
    return this.viewport;
  }

  showViewport(viewport: Viewport) {
    this.viewport = viewport;
  }

  showPeople(people: readonly Person[]) {
    this.people = people;
  }

  stopFollowing() {
    this.isFollowing = false;
  }
}
