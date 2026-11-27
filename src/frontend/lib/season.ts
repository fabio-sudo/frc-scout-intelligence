'use client';

import { useState } from 'react';
import { useHydrated } from '@/hooks/use-hydrated';

export const supportedSeasons = [2026, 2027];
const STORAGE_KEY = 'frc-active-season';

export function rememberSeason(season: number) {
  if (typeof window !== 'undefined') localStorage.setItem(STORAGE_KEY, String(season));
}

export function useSeason() {
  const hydrated = useHydrated();
  const [selected, setValue] = useState<number | null>(null);
  const requested = hydrated ? Number(new URLSearchParams(window.location.search).get('season') ?? localStorage.getItem(STORAGE_KEY)) : 2026;
  const season = selected ?? (supportedSeasons.includes(requested) ? requested : 2026);
  function setSeason(next: number) { setValue(next); rememberSeason(next); }
  return { season, setSeason };
}
