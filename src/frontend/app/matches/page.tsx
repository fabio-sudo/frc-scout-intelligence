'use client';

import { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CalendarClock, CheckCircle2, Plus, ShieldAlert, Swords, Trash2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { EventSelector } from '@/components/frc/EventSelector';
import { ErrorPanel, LoadingPanel, ProductShell } from '@/components/frc/ProductShell';
import { useActiveEvent } from '@/lib/active-event';
import { api, currentUser } from '@/lib/api';
import type { Team } from '@/lib/types';

const slots = Array(6).fill('');

export default function MatchesPage() {
  const client = useQueryClient();
  const canManage = currentUser()?.role === 'ADMIN';
  const { eventsQuery, events, eventId, activeEvent, setEventId } = useActiveEvent();
  const season = activeEvent?.season ?? 2026;
  const teams = useQuery({ queryKey: ['teams', season], queryFn: () => api.teams(season), enabled: Boolean(activeEvent) });
  const matches = useQuery({ queryKey: ['matches', eventId], queryFn: () => api.matches(eventId), enabled: Boolean(eventId) });
  const [creating, setCreating] = useState(false);
  const [number, setNumber] = useState('1');
  const [selected, setSelected] = useState<string[]>(slots);
  const [error, setError] = useState('');
  const create = useMutation({
    mutationFn: api.createMatch,
    onSuccess: () => { void client.invalidateQueries({ queryKey: ['matches'] }); setCreating(false); setSelected([...slots]); },
    onError: reason => setError(reason.message),
  });
  const remove = useMutation({
    mutationFn: ({ id, matchEventId }: { id: string; matchEventId: string }) => api.deleteMatch(id, matchEventId),
    onSuccess: () => void client.invalidateQueries({ queryKey: ['matches', eventId] }),
    onError: reason => setError(reason.message),
  });
  const unique = useMemo(() => selected.filter(Boolean).length === new Set(selected.filter(Boolean)).size, [selected]);
  const valid = selected.every(Boolean) && unique;

  function choose(index: number, value: string) {
    const next = [...selected]; next[index] = value; setSelected(next);
  }
  function submit(event: React.SyntheticEvent<HTMLFormElement, SubmitEvent>) {
    event.preventDefault();
    if (!eventId) { setError('Selecione um evento antes de criar a partida.'); return; }
    if (!valid) { setError('Selecione 6 equipes diferentes: 3 vermelhas e 3 azuis.'); return; }
    create.mutate({ eventId, season, matchType: 'Qualification', matchNumber: Number(number), scheduledTime: new Date().toISOString(), redAlliance: selected.slice(0, 3), blueAlliance: selected.slice(3), status: 'Scheduled' });
  }

  return (
    <ProductShell title="Partidas" eyebrow="COMPETIÇÃO • MATCH CENTER" actions={canManage ? <Button disabled={!eventId} onClick={() => { setNumber(String(Math.max(0, ...(matches.data ?? []).map(match => match.matchNumber)) + 1)); setCreating(current => !current); setError(''); }}><Plus /> NOVA PARTIDA</Button> : null}>
      {eventsQuery.isPending ? <LoadingPanel label="Carregando eventos..." /> : eventsQuery.isError ? <ErrorPanel error={eventsQuery.error} /> : events.length === 0 ? <div className="state-panel"><p>Cadastre um regional na tela Competição antes de montar partidas.</p></div> : <EventSelector events={events} value={eventId} onChange={next => { setEventId(next); setCreating(false); setSelected([...slots]); setError(''); }} />}
      {teams.isPending && activeEvent ? <LoadingPanel label="Carregando equipes da temporada..." /> : teams.isError ? <ErrorPanel error={teams.error} /> : null}
      {creating && (
        <form className="match-builder" onSubmit={submit}>
          <div className="builder-head"><div><p className="section-kicker">MONTAGEM DE PARTIDA</p><h2>QUALIFICAÇÃO <Input aria-label="Número da partida" value={number} onChange={e => setNumber(e.target.value)} /></h2></div><span className={valid ? 'validation-ok' : ''}>{valid ? <CheckCircle2 /> : <ShieldAlert />}{valid ? '6 EQUIPES ÚNICAS' : 'PREENCHA OS 6 SLOTS'}</span></div>
          <div className="alliance-builder">
            <AllianceSlots color="red" title="ALIANÇA VERMELHA" offset={0} selected={selected} teams={teams.data ?? []} onChange={choose} />
            <div className="builder-versus"><Swords /><strong>VS</strong><small>MATCH {number}</small></div>
            <AllianceSlots color="blue" title="ALIANÇA AZUL" offset={3} selected={selected} teams={teams.data ?? []} onChange={choose} />
          </div>
          {error && <p className="form-error" role="alert">{error}</p>}
          <div className="editor-actions"><Button type="button" variant="outline" onClick={() => setCreating(false)}>CANCELAR</Button><Button type="submit" disabled={!valid || create.isPending}>{create.isPending ? 'CRIANDO...' : 'CRIAR PARTIDA'}</Button></div>
        </form>
      )}

      {!eventId || teams.isPending || teams.isError ? null : matches.isPending ? <LoadingPanel label="Carregando agenda..." /> : matches.isError ? <ErrorPanel error={matches.error} /> : (
        <section className="schedule-panel">
          <div className="schedule-head"><div><CalendarClock /><span><strong>{activeEvent?.name ?? 'Regional FRC'}</strong><small>{matches.data?.length ?? 0} partidas cadastradas</small></span></div>{activeEvent?.notes?.includes('DEMO DATA') && <span className="demo-badge">DEMO DATA</span>}</div>
          {matches.data?.map(match => (
            <article className="schedule-row" key={match.id}>
              <div className="schedule-number"><span>QUAL</span><strong>{match.matchNumber.toString().padStart(2, '0')}</strong></div>
              <div className="schedule-time">{new Date(match.scheduledTime).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })}<small>{match.status}</small></div>
              <AllianceNames ids={match.redAlliance} teams={teams.data ?? []} color="red" />
              <Swords className="versus" />
              <AllianceNames ids={match.blueAlliance} teams={teams.data ?? []} color="blue" />
              <div className="schedule-actions"><a className="open-match" href={`/matches/${match.id}?eventId=${encodeURIComponent(match.eventId)}`}>ABRIR 6 ROBÔS</a>{canManage && <button type="button" aria-label={`Excluir partida ${match.matchNumber}`} disabled={remove.isPending} onClick={() => { if (window.confirm(`Excluir a partida ${match.matchNumber}?\n\nOs scoutings e as atribuições ligados a esta partida também serão removidos.`)) remove.mutate({ id: match.id, matchEventId: match.eventId }); }}><Trash2 /></button>}</div>
            </article>
          ))}
          {matches.data?.length === 0 && <div className="state-panel"><CalendarClock /><p>Nenhuma partida neste regional. Use “Nova partida” e escolha as seis equipes.</p></div>}
        </section>
      )}
    </ProductShell>
  );
}

function AllianceSlots({ color, title, offset, selected, teams, onChange }: { color: 'red' | 'blue'; title: string; offset: number; selected: string[]; teams: Team[]; onChange: (index: number, value: string) => void }) {
  return <section className={`builder-alliance ${color}`}><h3>{title}</h3>{[0, 1, 2].map(position => <label key={position}><span>{color === 'red' ? 'R' : 'B'}{position + 1}</span><select aria-label={`${title} posição ${position + 1}`} value={selected[offset + position]} onChange={e => onChange(offset + position, e.target.value)}><option value="">Selecionar equipe...</option>{teams.map(team => <option key={team.id} value={team.id} disabled={selected.includes(team.id) && selected[offset + position] !== team.id}>#{team.teamNumber} • {team.nickname || team.name}</option>)}</select></label>)}</section>;
}

function AllianceNames({ ids, teams, color }: { ids: string[]; teams: Team[]; color: 'red' | 'blue' }) {
  return <div className={`schedule-alliance ${color}`}><b>{color === 'red' ? 'RED' : 'BLUE'}</b>{ids.map(id => { const team = teams.find(value => value.id === id); return <span key={id}>#{team?.teamNumber ?? id.replace('team-', '')}</span>; })}</div>;
}
