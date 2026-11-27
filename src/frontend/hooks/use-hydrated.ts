import { useSyncExternalStore } from 'react';

const subscribe = () => () => {};
const clientSnapshot = () => true;
const serverSnapshot = () => false;

// Browser preferences and the signed-in user are read after the SSR snapshot.
export function useHydrated() { return useSyncExternalStore(subscribe, clientSnapshot, serverSnapshot); }
