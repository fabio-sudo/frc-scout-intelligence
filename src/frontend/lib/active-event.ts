'use client';

import { useMemo, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { api } from './api';
import { rememberSeason, supportedSeasons } from './season';

const STORAGE_KEY = 'frc-active-event-id';

export function rememberActiveEvent(eventId: string) {
  if (typeof window !== 'undefined') localStorage.setItem(STORAGE_KEY, eventId);
}


export function useActiveEvent() {
  const eventsQuery = useQuery({
    queryKey: ['events', ...supportedSeasons],
    queryFn: async () => (await Promise.all(supportedSeasons.map(season => api.events(season))))
      .flat()
      .sort((left, right) => right.startDate.localeCompare(left.startDate)),
  });
  const [eventId, setEventIdState] = useState(() => typeof window !== 'undefined' ? localStorage.getItem(STORAGE_KEY) ?? '' : '');

  const activeEvent = useMemo(
    () => eventsQuery.data?.find(event => event.id === eventId) ?? eventsQuery.data?.[0],
    [eventId, eventsQuery.data],
  );

  function setEventId(next: string) {
    setEventIdState(next);
    rememberActiveEvent(next);
    const selected = eventsQuery.data?.find(event => event.id === next);
    if (selected) rememberSeason(selected.season);
  }

  return { eventsQuery, events: eventsQuery.data ?? [], eventId: activeEvent?.id ?? '', activeEvent, setEventId };
}
