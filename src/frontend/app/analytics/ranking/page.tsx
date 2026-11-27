'use client';

/* oxlint-disable next/no-html-link-for-pages -- Native navigation matches the existing Vinext application. */

import { useQuery } from '@tanstack/react-query';
import { Activity, Bot, Crosshair, Medal, ShieldCheck, Trophy, Zap } from 'lucide-react';
import { AnalyticsNav } from '@/components/frc/AnalyticsNav';
import { EventSelector } from '@/components/frc/EventSelector';
import { ErrorPanel, LoadingPanel, ProductShell } from '@/components/frc/ProductShell';
import { useActiveEvent } from '@/lib/active-event';
import { api } from '@/lib/api';

export default function RankingPage() {
  const { eventsQuery, events, eventId, activeEvent, setEventId } = useActiveEvent();
  const season = activeEvent?.season ?? 2026;
  const query = useQuery({ queryKey: ['ranking', eventId], queryFn: () => api.ranking(eventId, season), enabled: Boolean(eventId) });
  return <ProductShell title="Ranking de equipes" eyebrow="ANALYTICS • POWER RANKING"><AnalyticsNav active="Ranking" />{events.length > 0 && <EventSelector events={events} value={eventId} onChange={setEventId} />}{eventsQuery.isPending || (eventId && query.isPending) ? <LoadingPanel label="Calculando ranking..." /> : eventsQuery.isError || query.isError ? <ErrorPanel error={(eventsQuery.error ?? query.error)!} /> : !query.data?.length ? <div className="state-panel"><p>Sem equipes avaliadas por partida neste regional. Cadastre o evento e registre scouting para formar o ranking.</p><a href="/competition">ABRIR COMPETIÇÃO</a></div> : <section className="ranking-board">{query.data?.map((team, index) => <article key={team.teamNumber} className={index < 3 ? 'podium' : ''}><span className="ranking-position">{index < 3 ? <Medal /> : null}{(index + 1).toString().padStart(2, '0')}</span><div className="ranking-robot"><Bot /></div><div className="ranking-name"><strong>#{team.teamNumber}</strong><span>{team.teamName}</span></div><Metric icon={Zap} label="AUTO" value={team.averageAutoFuel} /><Metric icon={Crosshair} label="FUEL" value={team.averageTeleopFuel} /><Metric icon={ShieldCheck} label="DEFESA" value={team.defenseRating * 20} /><Metric icon={Activity} label="RELIAB." value={team.reliability} /><div className="ranking-overall"><span>OVERALL</span><strong>{team.overallScore}</strong></div><a href={`/analytics/team/${team.teamNumber}`} aria-label={`Abrir análise da equipe ${team.teamNumber}`}><Trophy /></a></article>)}</section>}</ProductShell>;
}
function Metric({ icon: Icon, label, value }: { icon: typeof Zap; label: string; value: number }) { return <div className="ranking-metric"><Icon /><span>{label}</span><strong>{value}</strong></div>; }
