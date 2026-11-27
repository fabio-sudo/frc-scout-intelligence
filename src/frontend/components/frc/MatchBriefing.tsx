'use client';

import { useMemo } from 'react';
import { useQuery } from '@tanstack/react-query';
/* oxlint-disable next/no-html-link-for-pages -- Native anchors are intentional: vinext client navigation is unavailable in this build. */
import { ArrowLeft, Bot, CheckCircle2, ChevronRight, ClipboardCheck, Gauge, Radio, ShieldCheck, Swords } from 'lucide-react';
import { ErrorPanel, LoadingPanel, ProductShell } from './ProductShell';
import { api } from '@/lib/api';
import type { MatchRecord, PitScoutReport, ScoutReport, Team } from '@/lib/types';

type AllianceColor = 'Red' | 'Blue';

export default function MatchBriefing({ matchId, eventId }: { matchId: string; eventId: string }) {
  const match = useQuery({ queryKey: ['match', eventId, matchId], queryFn: () => api.match(matchId, eventId) });
  const season = match.data?.season;
  const teams = useQuery({ queryKey: ['teams', season], queryFn: () => api.teams(season!), enabled: Boolean(season) });
  const reports = useQuery({ queryKey: ['scout-reports', eventId], queryFn: () => api.scoutReports(eventId) });
  const pitReports = useQuery({ queryKey: ['pit-reports', eventId], queryFn: () => api.pitReports(eventId) });
  const loading = match.isPending || reports.isPending || pitReports.isPending || (Boolean(season) && teams.isPending);
  const firstError = teams.error ?? match.error ?? reports.error ?? pitReports.error;
  const teamById = useMemo(() => new Map((teams.data ?? []).map(team => [team.id, team])), [teams.data]);

  if (loading) return <ProductShell title="Preparação da partida"><LoadingPanel label="Montando as seis estações de scouting..." /></ProductShell>;
  if (firstError) return <ProductShell title="Preparação da partida"><ErrorPanel error={firstError} /></ProductShell>;

  const current = match.data!;
  const coverage = [...current.redAlliance, ...current.blueAlliance].filter(teamId => reports.data!.some(report => report.matchId === matchId && report.teamId === teamId)).length;
  const firstPending = [...current.redAlliance, ...current.blueAlliance].find(teamId => !reports.data!.some(report => report.matchId === matchId && report.teamId === teamId));

  return <ProductShell title={`Partida ${current.matchNumber}`} eyebrow="MATCH BRIEFING • 6 ROBÔS" actions={<a className="back-action" href="/matches"><ArrowLeft size={15} /> AGENDA</a>}>
    <section className="match-briefing-head">
      <div><p>QUALIFICATION MATCH <small>partida de qualificação</small></p><h2>RED <span>3</span> <Swords /> BLUE <span>3</span></h2><small>Cada cartão abre um relatório individual vinculado à equipe, partida, aliança e estação corretas.</small></div>
      <div className="coverage-status"><span><i style={{ width: `${coverage / 6 * 100}%` }} /></span><strong>{coverage}/6</strong><p>SCOUT REPORTS<small>relatórios concluídos</small></p></div>
    </section>

    <section className="six-robot-board">
      <AllianceColumn color="Red" ids={current.redAlliance} match={current} teams={teamById} reports={reports.data!} pitReports={pitReports.data!} />
      <div className="match-briefing-core"><span>QUAL</span><strong>{current.matchNumber.toString().padStart(2, '0')}</strong><i>{new Date(current.scheduledTime).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })}</i><b>{current.status}</b></div>
      <AllianceColumn color="Blue" ids={current.blueAlliance} match={current} teams={teamById} reports={reports.data!} pitReports={pitReports.data!} />
    </section>

    <section className="briefing-actions">
      <div><ShieldCheck /><span><strong>VALIDAÇÃO DA PARTIDA</strong><small>3 equipes vermelhas + 3 azuis, sem repetição</small></span></div>
      <div><ClipboardCheck /><span><strong>COBERTURA INDIVIDUAL</strong><small>{coverage === 6 ? 'Todos os robôs possuem relatório' : `Faltam ${6 - coverage} relatórios nesta partida`}</small></span></div>
      {firstPending ? <a href={`/scouting/match/${matchId}/${firstPending}?eventId=${encodeURIComponent(eventId)}`}><Radio /> INICIAR PRÓXIMO SCOUT <ChevronRight /></a> : <a href="/analytics/combinations"><Gauge /> ANALISAR COMBINAÇÕES <ChevronRight /></a>}
    </section>
  </ProductShell>;
}

function AllianceColumn({ color, ids, match, teams, reports, pitReports }: {
  color: AllianceColor; ids: string[]; match: MatchRecord; teams: Map<string, Team>;
  reports: ScoutReport[]; pitReports: PitScoutReport[];
}) {
  return <div className={`briefing-alliance ${color.toLowerCase()}`}>
    <header><span>{color === 'Red' ? 'RED ALLIANCE' : 'BLUE ALLIANCE'}</span><strong>{color === 'Red' ? 'Aliança vermelha' : 'Aliança azul'}</strong></header>
    {ids.map((teamId, index) => {
      const team = teams.get(teamId);
      const reportCount = reports.filter(report => report.matchId === match.id && report.teamId === teamId).length;
      const hasPit = pitReports.some(report => report.teamId === teamId);
      return <article className="briefing-robot-card" key={teamId}>
        <div className="station-badge"><span>{color === 'Red' ? 'R' : 'B'}{index + 1}</span><Bot /></div>
        <div className="briefing-team-name"><strong>#{team?.teamNumber ?? teamId}</strong><span>{team?.nickname || team?.name || 'Equipe FRC'}</span><small>{team?.city}{team?.state ? ` · ${team.state}` : ''}</small></div>
        <div className="briefing-evidence"><span className={hasPit ? 'complete' : ''}>{hasPit ? <CheckCircle2 /> : <Gauge />} PIT<small>{hasPit ? 'cadastrado' : 'pendente'}</small></span><span className={reportCount ? 'complete' : ''}>{reportCount ? <CheckCircle2 /> : <ClipboardCheck />} MATCH<small>{reportCount ? `${reportCount} relatório(s)` : 'não iniciado'}</small></span></div>
        <a href={`/scouting/match/${match.id}/${teamId}?eventId=${encodeURIComponent(match.eventId)}`}>{reportCount ? 'REVISAR SCOUT' : 'FAZER SCOUT'} <ChevronRight /></a>
      </article>;
    })}
  </div>;
}
