'use client';

/* oxlint-disable next/no-html-link-for-pages -- vinext requires native navigation for internal links. */

import { useMemo, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import {
  ArrowLeft, BarChart3, CalendarDays, CheckCircle2, Clock3, ExternalLink, ListOrdered,
  MapPin, PlayCircle, RefreshCw, Search, ShieldCheck, Swords, Target, Trophy, Users,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { ErrorPanel, LoadingPanel, ProductShell } from '@/components/frc/ProductShell';
import { api } from '@/lib/api';
import type { StatboticsEventMatch, StatboticsEventTeam } from '@/lib/types';

type DetailTab = 'ranking' | 'matches';
type MatchFilter = 'all' | 'qual' | 'elim';

function formatDate(value: string) {
  return new Date(`${value}T12:00:00`).toLocaleDateString('pt-BR', { day: '2-digit', month: 'long', year: 'numeric' });
}

function formatMatchTime(value: number) {
  if (!value) return 'Horário não informado';
  return new Date(value * 1000).toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' });
}

function completed(status: string) {
  return status.toLowerCase() === 'completed';
}

export default function StatboticsEventView({ eventKey }: { eventKey: string }) {
  const [tab, setTab] = useState<DetailTab>('ranking');
  const [search, setSearch] = useState('');
  const [matchFilter, setMatchFilter] = useState<MatchFilter>('all');
  const query = useQuery({
    queryKey: ['statbotics-event', eventKey],
    queryFn: () => api.statboticsEvent(eventKey),
    staleTime: 10 * 60 * 1000,
    retry: 1,
  });

  const teams = useMemo(() => (query.data?.teams ?? []).filter(team => `${team.teamNumber} ${team.name}`.toLowerCase().includes(search.trim().toLowerCase())), [query.data?.teams, search]);
  const matches = useMemo(() => (query.data?.matches ?? []).filter(match => matchFilter === 'all' || (matchFilter === 'elim' ? match.isElimination : !match.isElimination)), [query.data?.matches, matchFilter]);
  const actions = <>
    <a className="api-back-link" href="/statbotics"><ArrowLeft size={15} /> VOLTAR A EVENTOS</a>
    <Button className="statbotics-sync" variant="outline" disabled={query.isFetching} onClick={() => void query.refetch()}><RefreshCw className={query.isFetching ? 'spin' : ''} /> ATUALIZAR</Button>
  </>;

  return <ProductShell title={query.data?.event.name ?? 'Dados do evento'} eyebrow="STATBOTICS • DETALHES DO REGIONAL" actions={actions}>
    {query.isPending ? <LoadingPanel label="Consultando ranking e partidas do evento..." /> : query.isError ? <ErrorPanel error={query.error} /> : query.data && <>
      <section className="event-detail-hero">
        <div><span><ShieldCheck size={15} /> EVENTO BRASILEIRO VERIFICADO<small>verified Brazil event</small></span><h2>{query.data.event.name}</h2><p><MapPin size={14} /> Brasil · Semana {query.data.event.week} <i /> <CalendarDays size={14} /> {formatDate(query.data.event.startDate)} a {formatDate(query.data.event.endDate)}</p></div>
        <strong>{query.data.event.key.toUpperCase()}<small>{query.data.event.status === 'Completed' ? 'Concluído' : query.data.event.status}</small></strong>
      </section>

      <section className="event-detail-summary">
        <article><Users /><span>TEAMS<small>equipes</small></span><strong>{query.data.teams.length}</strong></article>
        <article><Swords /><span>MATCHES<small>partidas</small></span><strong>{query.data.matches.length}</strong></article>
        <article><Trophy /><span>MAX EPA<small>maior EPA</small></span><strong>{query.data.event.maxEpa.toFixed(2)}</strong></article>
        <article><Target /><span>PREDICTION ACCURACY<small>precisão das previsões</small></span><strong>{(query.data.event.winPredictionAccuracy * 100).toFixed(1)}%</strong></article>
      </section>

      <nav className="event-detail-tabs" aria-label="Dados do evento">
        <button type="button" className={tab === 'ranking' ? 'active' : ''} onClick={() => setTab('ranking')}><ListOrdered size={16} /> TEAM INSIGHTS <small>ranking das equipes</small></button>
        <button type="button" className={tab === 'matches' ? 'active' : ''} onClick={() => setTab('matches')}><Swords size={16} /> MATCHES <small>partidas do evento</small></button>
      </nav>

      {tab === 'ranking' ? <TeamRanking teams={teams} search={search} setSearch={setSearch} /> : <MatchList matches={matches} filter={matchFilter} setFilter={setMatchFilter} />}
    </>}
  </ProductShell>;
}

function TeamRanking({ teams, search, setSearch }: { teams: StatboticsEventTeam[]; search: string; setSearch: (value: string) => void }) {
  return <section className="event-data-panel">
    <header><div><BarChart3 size={18} /><span>TEAM INSIGHTS<small>indicadores das equipes no regional</small></span></div><label className="event-detail-search" htmlFor="event-team-search"><Search size={15} /><span className="sr-only">Pesquisar equipe</span><Input id="event-team-search" value={search} onChange={event => setSearch(event.target.value)} placeholder="Número ou nome da equipe..." /></label></header>
    <div className="event-ranking-wrap"><table className="event-ranking-table">
      <thead><tr><th>RANK<small>posição</small></th><th>TEAM<small>equipe</small></th><th>RANKING SCORE<small>pontuação no ranking</small></th><th>UNITLESS EPA<small>EPA normalizado</small></th><th>EPA<small>pontos esperados</small></th><th>AUTO EPA<small>autônomo</small></th><th>TELEOP EPA<small>controle</small></th><th>ENDGAME EPA<small>fim de jogo</small></th><th>ENERGIZED RP<small>ranking point</small></th><th>RECORD<small>campanha</small></th><th>RPs<small>pontos de ranking</small></th></tr></thead>
      <tbody>{teams.map(team => <tr key={team.teamNumber}><td><b>#{team.rank || '—'}</b></td><td><strong>#{team.teamNumber}</strong><span>{team.name}</span></td><td>{team.rankingScore.toFixed(2)}</td><td>{team.unitlessEpa.toFixed(0)}</td><td><em>{team.totalEpa.toFixed(1)}</em></td><td>{team.autoEpa.toFixed(1)}</td><td>{team.teleopEpa.toFixed(1)}</td><td>{team.endgameEpa.toFixed(1)}</td><td>{team.energizedRpEpa.toFixed(2)}</td><td>{team.wins}-{team.losses}-{team.ties}</td><td>{team.rankingPoints}</td></tr>)}</tbody>
    </table></div>
    {teams.length === 0 && <div className="api-no-results"><Search size={22} /><strong>Nenhuma equipe encontrada</strong><span>Confira o número ou nome pesquisado.</span></div>}
  </section>;
}

function MatchList({ matches, filter, setFilter }: { matches: StatboticsEventMatch[]; filter: MatchFilter; setFilter: (value: MatchFilter) => void }) {
  return <section className="event-data-panel">
    <header><div><Swords size={18} /><span>MATCHES<small>resultados e previsões das partidas</small></span></div><div className="event-match-filters"><button type="button" className={filter === 'all' ? 'active' : ''} onClick={() => setFilter('all')}>TODAS</button><button type="button" className={filter === 'qual' ? 'active' : ''} onClick={() => setFilter('qual')}>QUALIFICAÇÃO</button><button type="button" className={filter === 'elim' ? 'active' : ''} onClick={() => setFilter('elim')}>ELIMINATÓRIAS</button></div></header>
    <div className="event-match-list">{matches.map(match => <article className="event-match-row" key={match.key}>
      <div className="event-match-name"><span>{match.isElimination ? 'ELIM' : 'QUAL'}<small>{match.isElimination ? 'eliminatória' : 'qualificação'}</small></span><strong>{match.name}</strong><p><Clock3 size={12} /> {formatMatchTime(match.scheduledTime)}</p></div>
      <Alliance color="red" teams={match.redTeams} score={match.redScore} winner={match.winner === 'red'} />
      <div className="event-match-versus"><b>VS</b><span>{completed(match.status) ? 'FINAL' : 'PREVISÃO'}<small>{completed(match.status) ? 'resultado oficial' : 'prediction'}</small></span></div>
      <Alliance color="blue" teams={match.blueTeams} score={match.blueScore} winner={match.winner === 'blue'} />
      <div className="event-match-prediction"><Target size={14} /><span>RED WIN<small>chance vermelha</small></span><strong>{(match.redWinProbability * 100).toFixed(1)}%</strong>{match.videoId && <a href={`https://www.youtube.com/watch?v=${match.videoId}`} target="_blank" rel="noreferrer" aria-label={`Assistir ${match.name}`}><PlayCircle size={17} /><ExternalLink size={10} /></a>}</div>
    </article>)}</div>
    {matches.length === 0 && <div className="api-no-results"><Swords size={22} /><strong>Nenhuma partida nesta categoria</strong><span>Escolha outro filtro.</span></div>}
  </section>;
}

function Alliance({ color, teams, score, winner }: { color: 'red' | 'blue'; teams: number[]; score: number; winner: boolean }) {
  return <div className={`event-match-alliance ${color} ${winner ? 'winner' : ''}`}><span>{color === 'red' ? 'RED ALLIANCE' : 'BLUE ALLIANCE'}<small>{color === 'red' ? 'aliança vermelha' : 'aliança azul'}</small></span><div>{teams.map(team => <b key={team}>#{team}</b>)}</div><strong>{score.toFixed(0)}</strong>{winner && <CheckCircle2 size={14} />}</div>;
}
