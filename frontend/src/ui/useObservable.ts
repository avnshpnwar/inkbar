import { useSyncExternalStore } from 'react';

interface Source<T> {
  getSnapshot: () => T;
  subscribe: (listener: () => void) => () => void;
}

export function useObservable<T>(source: Source<T>): T {
  return useSyncExternalStore(source.subscribe, source.getSnapshot);
}
