'use client';

/* oxlint-disable next/no-html-link-for-pages -- Internal navigation uses native links. */

import { useQuery } from '@tanstack/react-query';
import { CalendarDays, ClipboardCheck, Users, Trophy } from 'lucide-react';
import { EventSelector } from '@/components/frc/EventSelector';
import { ErrorPanel, LoadingPanel, ProductShell } from '@/components/frc/ProductShell';
import { useActiveEvent } from '@/lib/active-event';
import { useSeason } from '@/lib/season';
import { api, currentUser } from '@/lib/api';

export default function Home() {
  const { eventsQuery, events, activeEvent, eventId, setEventId } = useActiveEvent();
  const { season: savedSeason } = useSeason();
  const season = activeEvent?.season ?? savedSeason;
  const teams = useQuery({ queryKey: ['teams', season], queryFn: () => api.teams(season) });
  const matches = useQuery({ queryKey: ['matches', eventId], queryFn: () => api.matches(eventId), enabled: Boolean(eventId) });
  const reports = useQuery({ queryKey: ['reports', eventId], queryFn: () => api.scoutReports(eventId), enabled: Boolean(eventId) });
  const user = currentUser();
  const canAnalyze = user?.role === 'ADMIN' || user?.role === 'ANALYST';
  const ranking = useQuery({ queryKey: ['ranking', eventId], queryFn: () => api.ranking(eventId, season), enabled: canAnalyze && Boolean(eventId && reports.data?.length) });
  const observed = ranking.data?.filter(team => team.matchesScouted > 0) ?? [];
  const top = observed[0];
  const upcoming = matches.data?.filter(match => match.status !== 'Completed' && match.status !== 'Cancelled').slice(0, 5) ?? [];
  const error = eventsQuery.error ?? teams.error ?? matches.error ?? reports.error;
  if (eventsQuery.isPending || teams.isPending || (eventId && (matches.isPending || reports.isPending))) return <ProductShell title="Visão geral"><LoadingPanel /></ProductShell>;
  if (error) return <ProductShell title="Visão geral"><ErrorPanel error={error} /></ProductShell>;
  const metrics = [
    { label: 'Equipes cadastradas', value: teams.data?.length ?? 0, detail: `Temporada ${season}`, icon: Users },
    { label: 'Partidas do regional', value: matches.data?.length ?? 0, detail: activeEvent?.name ?? 'Nenhum regional selecionado', icon: CalendarDays },
    { label: 'Relatórios de scouting', value: reports.data?.length ?? 0, detail: 'Registros salvos neste regional', icon: ClipboardCheck },
    { label: 'Equipe com maior nota', value: top ? `#${top.teamNumber}` : '—', detail: top ? top.teamName : 'Aguardando coleta de scouting', icon: Trophy },
  ];
  return <ProductShell title="Visão geral" eyebrow={`FRC • TEMPORADA ${season}`}>
    {events.length > 0 ? <EventSelector events={events} value={eventId} onChange={setEventId} /> : <section className="state-panel"><h2>Comece seu campeonato</h2><p>As equipes estão no cadastro. Crie um regional, monte as partidas e registre as observações dos robôs.</p><a href="/competition">CRIAR REGIONAL</a></section>}
    <section className="kpi-grid" aria-label="Dados do regional">{metrics.map(({ label, value, detail, icon: Icon }, index) => <article className="kpi-card" key={label}><div className={`kpi-icon tone-${index}`}><Icon size={18} /></div><span>{label}</span><strong>{value}</strong><small>{detail}</small></article>)}</section>
    <div className="content-grid">
      <section className="panel match-panel"><div className="panel-heading"><div><p className="section-kicker">AGENDA DO REGIONAL</p><h2>Próximas partidas</h2></div><a href="/matches">Ver partidas</a></div>
        {upcoming.length === 0 ? <div className="state-panel"><CalendarDays /><p>{eventId ? 'Nenhuma partida pendente. Monte uma partida para iniciar o scouting.' : 'Selecione ou crie um regional para montar as partidas.'}</p></div> : <div className="dashboard-match-list">{upcoming.map(match => <a key={match.id} href={`/matches/${match.id}?eventId=${encodeURIComponent(eventId)}`}><strong>Partida {match.matchNumber}</strong><span>{new Date(match.scheduledTime).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })}</span><span>ABRIR 6 ROBÔS</span></a>)}</div>}
      </section>
      <section className="panel ranking-panel"><div className="panel-heading"><div><p className="section-kicker">SCOUTING DO REGIONAL</p><h2>Equipes observadas</h2></div>{canAnalyze && <a href="/analytics/ranking">Ver ranking</a>}</div>
        {ranking.error ? <ErrorPanel error={ranking.error} /> : ranking.isFetching ? <LoadingPanel label="Calculando notas..." /> : observed.length === 0 ? <div className="state-panel"><p>{canAnalyze ? 'As notas aparecerão após salvar os relatórios das partidas.' : 'Registre o scouting de cada robô pela agenda de partidas.'}</p></div> : observed.slice(0, 5).map(team => <div className="team-row" key={team.teamNumber}><div><strong>#{team.teamNumber}</strong><small>{team.teamName}</small></div><div className="team-score"><strong>{team.overallScore}</strong><span>{team.matchesScouted} relatórios</span></div></div>)}
      </section>
    </div>
  </ProductShell>;
}
