'use client';

import { CalendarDays, MapPin } from 'lucide-react';
import type { FrcEvent } from '@/lib/types';

export function EventSelector({ events, value, onChange }: { events: FrcEvent[]; value: string; onChange: (eventId: string) => void }) {
  const active = events.find(event => event.id === value);
  return <section className="event-selector" aria-label="Evento ativo">
    <div><CalendarDays /><span><strong>EVENTO ATIVO</strong><small>partidas, pit e análises usam este regional</small></span></div>
    <label><span className="sr-only">Selecionar evento</span><select value={value} onChange={event => onChange(event.target.value)}>{events.map(event => <option key={event.id} value={event.id}>{event.name} · {event.eventCode}</option>)}</select></label>
    {active && <p><MapPin /> {active.city || 'Brasil'}{active.state ? ` · ${active.state}` : ''}</p>}
  </section>;
}
