import { useEffect } from 'react';
import type { BoardPeople } from '@/core/sync/boardPeople';

const USE_EVENTS = ['pointermove', 'pointerdown', 'keydown', 'wheel'] as const;

// Tells the others whether this person is using the page.
export function usePageActivity(people: BoardPeople) {
  useEffect(() => {
    const handleUse = () => people.pageUsed();
    const handleVisibility = () => {
      if (document.hidden) people.pageHidden();
      else people.pageUsed();
    };

    for (const event of USE_EVENTS) {
      window.addEventListener(event, handleUse, { capture: true, passive: true });
    }

    document.addEventListener('visibilitychange', handleVisibility);
    handleVisibility();

    return () => {
      for (const event of USE_EVENTS) {
        window.removeEventListener(event, handleUse, { capture: true });
      }

      document.removeEventListener('visibilitychange', handleVisibility);
    };
  }, [people]);
}
