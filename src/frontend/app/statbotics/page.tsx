'use client';

/* oxlint-disable next/no-html-link-for-pages -- vinext requires native navigation for internal links. */

import { useMemo, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import {
  Activity, BarChart3, CalendarDays, CheckCircle2, Database, ExternalLink, MapPin,
  Medal, PlayCircle, RefreshCw, Search, ShieldCheck, Target, Trophy, Users,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { ErrorPanel, LoadingPanel, ProductShell } from '@/components/frc/ProductShell';
import { api } from '@/lib/api';
import type { StatboticsEvent, StatboticsTeamYear } from '@/lib/types';

type View = 'teams' | 'events';
type SortKey = 'rank' | 'epa' | 'auto' | 'teleop' | 'endgame' | 'winrate';

const sorters: Record<SortKey, (left: StatboticsTeamYear, right: StatboticsTeamYear) => number> = {
  rank: (left, right) => (left.countryRank || Number.MAX_SAFE_INTEGER) - (right.countryRank || Number.MAX_SAFE_INTEGER),
  epa: (left, right) => right.totalEpa - left.totalEpa,
  auto: (left, right) => right.autoEpa - left.autoEpa,
  teleop: (left, right) => right.teleopEpa - left.teleopEpa,
  endgame: (left, right) => right.endgameEpa - left.endgameEpa,
  winrate: (left, right) => right.winRate - left.winRate,
};

function MetricCard({ icon: Icon, label, translation, value, detail }: {
  icon: typeof Database; label: string; translation: string; value: string; detail: string;
}) {
  return <article className="api-summary-card"><Icon /><div><span>{label}<small>{translation}</small></span><strong>{value}</strong><p>{detail}</p></div></article>;
}

function Breakdown({ label, translation, value, maximum }: { label: string; translation: string; value: number; maximum: number }) {
  const width = maximum > 0 ? Math.max(3, Math.min(100, value / maximum * 100)) : 0;
  return <div className="api-breakdown"><span><b>{label}</b><small>{translation}</small></span><strong>{value.toFixed(2)}</strong><i><b style={{ width: `${width}%` }} /></i></div>;
}

function formatDate(value: string) {
  return new Date(`${value}T12:00:00`).toLocaleDateString('pt-BR', { day: '2-digit', month: 'short', year: 'numeric' });
}

function statusLabel(status: string) {
  return status.toLowerCase() === 'completed' ? 'Concluído' : status;
}

export default function StatboticsPage() {
  const [view, setView] = useState<View>('events');
  const [teamSeason, setTeamSeason] = useState(2026);
  const [eventSeason, setEventSeason] = useState(2026);
  const [search, setSearch] = useState('');
  const [sort, setSort] = useState<SortKey>('rank');
  const [selectedNumber, setSelectedNumber] = useState<number | null>(null);

  const teamsQuery = useQuery({
    queryKey: ['statbotics-brazil', teamSeason],
    queryFn: () => api.statboticsBrazil(teamSeason),
    staleTime: 10 * 60 * 1000,
    retry: 1,
    enabled: view === 'teams',
  });
  const eventsQuery = useQuery({
    queryKey: ['statbotics-events-brazil', eventSeason],
    queryFn: () => api.statboticsEvents(eventSeason),
    staleTime: 10 * 60 * 1000,
    retry: 1,
    enabled: view === 'events',
  });

  const teams = useMemo(() => teamsQuery.data ?? [], [teamsQuery.data]);
  const filteredTeams = useMemo(() => teams
    .filter(team => `${team.teamNumber} ${team.name} ${team.state ?? ''}`.toLowerCase().includes(search.trim().toLowerCase()))
    .sort(sorters[sort]), [teams, search, sort]);
  const selected = teams.find(team => team.teamNumber === selectedNumber) ?? filteredTeams[0];
  const leader = teams.reduce<StatboticsTeamYear | undefined>((best, team) => !best || team.totalEpa > best.totalEpa ? team : best, undefined);
  const bestAuto = teams.reduce<StatboticsTeamYear | undefined>((best, team) => !best || team.autoEpa > best.autoEpa ? team : best, undefined);
  const averageEpa = teams.length ? teams.reduce((total, team) => total + team.totalEpa, 0) / teams.length : 0;
  const maximumPhase = selected ? Math.max(selected.autoEpa, selected.teleopEpa, selected.endgameEpa, 1) : 1;

  const events = useMemo(() => eventsQuery.data ?? [], [eventsQuery.data]);
  const filteredEvents = useMemo(() => events.filter(event => `${event.name} ${event.key} ${event.state ?? ''}`.toLowerCase().includes(search.trim().toLowerCase())), [events, search]);
  const completedEvents = events.filter(event => event.status.toLowerCase() === 'completed').length;
  const totalRegistrations = events.reduce((total, event) => total + event.teamCount, 0);
  const eventMeanEpa = events.length ? events.reduce((total, event) => total + event.meanEpa, 0) / events.length : 0;
  const activeQuery = view === 'events' ? eventsQuery : teamsQuery;

  const actions = <>
    <Button className="statbotics-sync" variant="outline" disabled={activeQuery.isFetching} onClick={() => void activeQuery.refetch()}>
      <RefreshCw className={activeQuery.isFetching ? 'spin' : ''} />{activeQuery.isFetching ? 'CONSULTANDO...' : 'ATUALIZAR CONSULTA'}
    </Button>
    <span className="api-country-lock"><ShieldCheck size={14} /> BRASIL</span>
  </>;

  return <ProductShell title="Consulta Statbotics" eyebrow="DADOS EXTERNOS • SOMENTE BRASIL" actions={actions}>
    <section className="api-query-notice">
      <div><Database size={21} /><p><strong>Consulta externa para alunos</strong><span>Dados de equipes e eventos disponíveis pela Statbotics. Esta tela não cadastra informações e não altera o scouting ou os cálculos do analytics.</span></p></div>
      <a href="https://www.statbotics.io/docs/rest" target="_blank" rel="noreferrer">DOCUMENTAÇÃO DA API <ExternalLink size={13} /></a>
    </section>

    <nav className="api-section-tabs" aria-label="Tipo de consulta Statbotics">
      <button type="button" className={view === 'events' ? 'active' : ''} onClick={() => { setView('events'); setSearch(''); }}><CalendarDays size={16} /><span>EVENTS<small>eventos brasileiros</small></span></button>
      <button type="button" className={view === 'teams' ? 'active' : ''} onClick={() => { setView('teams'); setSearch(''); }}><Users size={16} /><span>TEAMS<small>equipes brasileiras</small></span></button>
    </nav>

    {view === 'events' ? <EventsView
      season={eventSeason} setSeason={setEventSeason} search={search} setSearch={setSearch}
      query={eventsQuery} events={events} filteredEvents={filteredEvents} completedEvents={completedEvents}
      totalRegistrations={totalRegistrations} meanEpa={eventMeanEpa}
    /> : <TeamsView
      season={teamSeason} setSeason={setTeamSeason} search={search} setSearch={setSearch}
      sort={sort} setSort={setSort} query={teamsQuery} teams={teams} filtered={filteredTeams}
      selected={selected} setSelectedNumber={setSelectedNumber} leader={leader} bestAuto={bestAuto}
      averageEpa={averageEpa} maximumPhase={maximumPhase}
    />}
  </ProductShell>;
}

function EventsView({ season, setSeason, search, setSearch, query, events, filteredEvents, completedEvents, totalRegistrations, meanEpa }: {
  season: number; setSeason: (value: number) => void; search: string; setSearch: (value: string) => void;
  query: ReturnType<typeof useQuery<StatboticsEvent[]>>; events: StatboticsEvent[]; filteredEvents: StatboticsEvent[];
  completedEvents: number; totalRegistrations: number; meanEpa: number;
}) {
  if (query.isPending) return <LoadingPanel label={`Consultando eventos brasileiros de ${season}...`} />;
  if (query.isError) return <ErrorPanel error={query.error} />;

  return <>
    <section className="api-summary-grid">
      <MetricCard icon={CalendarDays} label="BRAZIL EVENTS" translation="eventos brasileiros" value={events.length.toString()} detail={`Temporada ${season}`} />
      <MetricCard icon={CheckCircle2} label="COMPLETED" translation="eventos concluídos" value={completedEvents.toString()} detail="Status na Statbotics" />
      <MetricCard icon={Users} label="REGISTRATIONS" translation="inscrições somadas" value={totalRegistrations.toString()} detail="Pode incluir equipes repetidas" />
      <MetricCard icon={BarChart3} label="AVERAGE EPA" translation="EPA médio dos eventos" value={meanEpa.toFixed(2)} detail="Referência dos regionais" />
    </section>

    <section className="api-browser api-events-browser">
      <div className="api-toolbar api-toolbar-events">
        <label className="api-search" htmlFor="statbotics-event-search"><Search size={16} /><span className="sr-only">Pesquisar evento brasileiro</span><Input id="statbotics-event-search" value={search} onChange={event => setSearch(event.target.value)} placeholder="Nome ou código do evento..." /></label>
        <label><span>TEMPORADA<small>season</small></span><select value={season} onChange={event => setSeason(Number(event.target.value))}><option value={2026}>2026</option></select></label>
        <p><strong>{filteredEvents.length}</strong><span>EVENTOS<small>events</small></span></p>
      </div>
      {filteredEvents.length ? <div className="api-event-grid">{filteredEvents.map(event => <a className="api-event-card" key={event.key} href={`/statbotics/events/${event.key}`} aria-label={`Abrir dados do evento ${event.name}`}>
        <header><span><CalendarDays size={16} /> SEMANA {event.week}<small>week {event.week}</small></span><b><CheckCircle2 size={13} /> {statusLabel(event.status)}</b></header>
        <div className="api-event-title"><small>{event.key.toUpperCase()}</small><h2>{event.name}</h2><p><MapPin size={13} /> Brasil{event.state ? ` · ${event.state}` : ''}</p><p className="api-event-hint">CLIQUE PARA VER RANKING E PARTIDAS <small>open event details</small></p></div>
        <div className="api-event-dates"><strong>{formatDate(event.startDate)}</strong><span>ATÉ<small>to</small></span><strong>{formatDate(event.endDate)}</strong></div>
        <dl><div><dt>TEAMS<small>equipes</small></dt><dd>{event.teamCount}</dd></div><div><dt>QUAL MATCHES<small>partidas classificatórias</small></dt><dd>{event.qualificationMatches}</dd></div><div><dt>MAX EPA<small>maior EPA</small></dt><dd>{event.maxEpa.toFixed(2)}</dd></div><div><dt>MEAN EPA<small>EPA médio</small></dt><dd>{event.meanEpa.toFixed(2)}</dd></div></dl>
        <footer><span><Target size={13} /> PREVISÃO DE VITÓRIA <strong>{(event.winPredictionAccuracy * 100).toFixed(1)}%</strong><small>win prediction accuracy</small></span>{event.videoUrl && <span className="api-event-video"><PlayCircle size={15} /> VÍDEO DISPONÍVEL <small>video available</small></span>}</footer>
      </a>)}</div> : <div className="api-no-results"><Search size={22} /><strong>Nenhum evento brasileiro encontrado</strong><span>Tente outra temporada ou pesquisa.</span></div>}
    </section>
  </>;
}

function TeamsView({ season, setSeason, search, setSearch, sort, setSort, query, teams, filtered, selected, setSelectedNumber, leader, bestAuto, averageEpa, maximumPhase }: {
  season: number; setSeason: (value: number) => void; search: string; setSearch: (value: string) => void;
  sort: SortKey; setSort: (value: SortKey) => void; query: ReturnType<typeof useQuery<StatboticsTeamYear[]>>;
  teams: StatboticsTeamYear[]; filtered: StatboticsTeamYear[]; selected?: StatboticsTeamYear;
  setSelectedNumber: (value: number | null) => void; leader?: StatboticsTeamYear; bestAuto?: StatboticsTeamYear;
  averageEpa: number; maximumPhase: number;
}) {
  if (query.isPending) return <LoadingPanel label={`Consultando equipes brasileiras de ${season}...`} />;
  if (query.isError) return <ErrorPanel error={query.error} />;

  return <>
    <section className="api-summary-grid">
      <MetricCard icon={Database} label="BRAZIL TEAMS" translation="equipes brasileiras" value={teams.length.toString()} detail={`Temporada ${season}`} />
      <MetricCard icon={Trophy} label="EPA LEADER" translation="líder em EPA" value={leader ? `#${leader.teamNumber}` : '—'} detail={leader ? `${leader.totalEpa.toFixed(2)} EPA` : 'Sem dados'} />
      <MetricCard icon={Target} label="AUTO LEADER" translation="melhor autônomo" value={bestAuto ? `#${bestAuto.teamNumber}` : '—'} detail={bestAuto ? `${bestAuto.autoEpa.toFixed(2)} Auto EPA` : 'Sem dados'} />
      <MetricCard icon={BarChart3} label="AVERAGE EPA" translation="EPA médio Brasil" value={averageEpa.toFixed(2)} detail="Referência nacional" />
    </section>

    <section className="api-browser">
      <div className="api-toolbar">
        <label className="api-search" htmlFor="statbotics-search"><Search size={16} /><span className="sr-only">Pesquisar equipe brasileira</span><Input id="statbotics-search" value={search} onChange={event => setSearch(event.target.value)} placeholder="Número, nome da equipe ou estado..." /></label>
        <label><span>TEMPORADA<small>season</small></span><select value={season} onChange={event => { setSeason(Number(event.target.value)); setSelectedNumber(null); }}><option value={2026}>2026</option></select></label>
        <label><span>ORDENAR POR<small>sort by</small></span><select value={sort} onChange={event => setSort(event.target.value as SortKey)}><option value="rank">Ranking Brasil</option><option value="epa">Total EPA</option><option value="auto">Auto EPA</option><option value="teleop">Teleop EPA</option><option value="endgame">Endgame EPA</option><option value="winrate">Taxa de vitórias</option></select></label>
        <p><strong>{filtered.length}</strong><span>RESULTADOS<small>results</small></span></p>
      </div>

      <div className="api-browser-grid">
        <div className="api-table-wrap">
          <table className="api-team-table">
            <thead><tr><th>RANK<small>posição</small></th><th>TEAM<small>equipe</small></th><th>UF<small>estado</small></th><th>TOTAL EPA<small>estimativa total</small></th><th>AUTO<small>autônomo</small></th><th>TELEOP<small>controle</small></th><th>ENDGAME<small>fim de jogo</small></th><th>WIN RATE<small>vitórias</small></th><th>MATCHES<small>partidas</small></th></tr></thead>
            <tbody>{filtered.map(team => <tr key={team.teamNumber} className={selected?.teamNumber === team.teamNumber ? 'selected' : ''}>
              <td><span className={team.countryRank <= 3 ? 'api-medal-rank' : ''}>{team.countryRank <= 3 && <Medal size={13} />}#{team.countryRank || '—'}</span></td>
              <td><button type="button" aria-label={`Consultar equipe ${team.teamNumber} — ${team.name}`} onClick={() => setSelectedNumber(team.teamNumber)}><strong>#{team.teamNumber}</strong><small>{team.name}</small></button></td>
              <td>{team.state || 'BR'}</td><td><b>{team.totalEpa.toFixed(2)}</b></td><td>{team.autoEpa.toFixed(2)}</td><td>{team.teleopEpa.toFixed(2)}</td><td>{team.endgameEpa.toFixed(2)}</td><td>{(team.winRate * 100).toFixed(1)}%</td><td>{team.matchesPlayed}</td>
            </tr>)}</tbody>
          </table>
          {filtered.length === 0 && <div className="api-no-results"><Search size={22} /><strong>Nenhuma equipe brasileira encontrada</strong><span>Tente outro número, nome ou estado.</span></div>}
        </div>

        {selected && <aside className="api-team-detail">
          <header><span>TEAM SNAPSHOT<small>resumo da equipe</small></span><strong>#{selected.teamNumber}</strong><h2>{selected.name}</h2><p><MapPin size={13} /> {selected.state || 'Brasil'} · Brasil</p></header>
          <div className="api-detail-rank"><Trophy size={18} /><span><small>RANKING BRASIL</small><strong>#{selected.countryRank || '—'}</strong></span><span><small>PERCENTIL NACIONAL</small><strong>{(selected.countryPercentile * 100).toFixed(1)}%</strong></span></div>
          <section><Breakdown label="AUTO EPA" translation="autônomo" value={selected.autoEpa} maximum={maximumPhase} /><Breakdown label="TELEOP EPA" translation="controle do piloto" value={selected.teleopEpa} maximum={maximumPhase} /><Breakdown label="ENDGAME EPA" translation="fim de jogo" value={selected.endgameEpa} maximum={maximumPhase} /></section>
          <div className="api-detail-total"><span><Activity size={15} /> TOTAL EPA<small>estimativa total</small></span><strong>{selected.totalEpa.toFixed(2)}</strong></div>
          <footer><ShieldCheck size={13} /><span><strong>SOMENTE LEITURA</strong><small>Consultado em {query.dataUpdatedAt ? new Date(query.dataUpdatedAt).toLocaleString('pt-BR') : 'tempo real'}</small></span></footer>
        </aside>}
      </div>
    </section>
  </>;
}
