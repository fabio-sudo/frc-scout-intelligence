'use client';

/* oxlint-disable next/no-html-link-for-pages, jsx-a11y/label-has-associated-control -- vinext uses native links and the Input component renders the nested form controls. */

import { useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { CalendarDays, MapPin, Plus, Radio, Trash2, Trophy } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { ErrorPanel, LoadingPanel, ProductShell } from '@/components/frc/ProductShell';
import { useActiveEvent } from '@/lib/active-event';
import { api, currentUser } from '@/lib/api';
import type { FrcEvent } from '@/lib/types';

export default function CompetitionPage() {
  const client = useQueryClient();
  const canManage = currentUser()?.role === 'ADMIN';
  const { eventsQuery: query, eventId, setEventId } = useActiveEvent();
  const [open, setOpen] = useState(false);
  const [form, setForm] = useState({ season: 2027, name: '', eventCode: '', city: '', state: '', startDate: '2027-01-01', endDate: '2027-01-04' });
  const create = useMutation({ mutationFn: api.createEvent, onSuccess: saved => { setEventId(saved.id); void client.invalidateQueries({ queryKey: ['events'] }); setOpen(false); } });
  const remove = useMutation({
    mutationFn: (event: FrcEvent) => api.deleteEvent(event.id, event.season),
    onSuccess: (_, deleted) => {
      if (eventId === deleted.id) setEventId('');
      void client.invalidateQueries({ queryKey: ['events'] });
    },
  });
  return <ProductShell title="Competição" eyebrow="TEMPORADAS 2026–2027" actions={canManage ? <Button onClick={() => setOpen(!open)}><Plus /> NOVO EVENTO</Button> : null}>
    {open && <form className="editor-panel" onSubmit={event => { event.preventDefault(); create.mutate({ ...form, country: 'Brasil', eventType: 'Regional' }); }}><div className="editor-heading"><div><p className="section-kicker">CALENDÁRIO</p><h2>Cadastrar evento</h2></div></div><div className="form-grid"><label>TEMPORADA<select value={form.season} onChange={e => setForm({ ...form, season: Number(e.target.value) })}><option value="2026">2026</option><option value="2027">2027</option></select></label><label>NOME<Input value={form.name} onChange={e => setForm({ ...form, name: e.target.value })} required /></label><label>CÓDIGO<Input value={form.eventCode} onChange={e => setForm({ ...form, eventCode: e.target.value })} required /></label><label>CIDADE<Input value={form.city} onChange={e => setForm({ ...form, city: e.target.value })} /></label><label>ESTADO<Input value={form.state} onChange={e => setForm({ ...form, state: e.target.value })} /></label><label>INÍCIO<Input type="date" value={form.startDate} onChange={e => setForm({ ...form, startDate: e.target.value })} /></label><label>FIM<Input type="date" value={form.endDate} onChange={e => setForm({ ...form, endDate: e.target.value })} /></label></div><div className="editor-actions"><Button variant="outline" type="button" onClick={() => setOpen(false)}>CANCELAR</Button><Button type="submit" disabled={create.isPending}>SALVAR EVENTO</Button></div>{create.error && <p className="form-error">{create.error.message}</p>}</form>}
    {remove.error && <p className="form-error event-delete-error" role="alert">{remove.error.message}</p>}
    {query.isPending ? <LoadingPanel /> : query.isError ? <ErrorPanel error={query.error} /> : <section className="event-grid">{query.data.map(event => { const active = event.id === eventId; return <article className={active ? 'event-card active-event' : 'event-card'} key={event.id}><div className="event-live"><Radio /> {active ? 'EVENTO ATIVO' : 'DISPONÍVEL'}</div>{canManage && <button type="button" className="event-delete" aria-label={`Excluir regional ${event.name}`} disabled={remove.isPending} onClick={() => { if (window.confirm(`Excluir o regional “${event.name}”?\n\nTodas as partidas, scoutings, pit scoutings e atribuições deste regional serão removidos. Esta ação não pode ser desfeita.`)) remove.mutate(event); }}><Trash2 /></button>}<Trophy className="event-trophy" /><p>{event.eventType.replaceAll(/([A-Z])/g, ' $1').toUpperCase()}</p><h2>{event.name}</h2><div><span><CalendarDays />{new Date(event.startDate).toLocaleDateString('pt-BR')} — {new Date(event.endDate).toLocaleDateString('pt-BR')}</span><span><MapPin />{event.city} — {event.state}</span></div><footer><strong>{event.eventCode}</strong><a href="/matches" onClick={() => setEventId(event.id)}>{active ? 'ABRIR MATCH CENTER' : 'USAR ESTE EVENTO'}</a></footer></article>; })}</section>}
  </ProductShell>;
}
