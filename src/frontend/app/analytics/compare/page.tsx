'use client';

/* oxlint-disable next/no-html-link-for-pages -- Native navigation matches the existing Vinext application. */

import { useMutation, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { Bar, BarChart, CartesianGrid, XAxis, YAxis } from 'recharts';
import { Bot, Check, GitCompareArrows } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { ChartContainer, ChartTooltip, ChartTooltipContent } from '@/components/ui/chart';
import { AnalyticsNav } from '@/components/frc/AnalyticsNav';
import { EventSelector } from '@/components/frc/EventSelector';
import { ErrorPanel, LoadingPanel, ProductShell } from '@/components/frc/ProductShell';
import { useActiveEvent } from '@/lib/active-event';
import { api } from '@/lib/api';

export default function ComparePage() {
  const { eventsQuery, events, eventId, activeEvent, setEventId } = useActiveEvent();
  const season = activeEvent?.season ?? 2026;
  const teams = useQuery({ queryKey: ['teams', season], queryFn: () => api.teams(season), enabled: Boolean(activeEvent) });
  const [selected, setSelected] = useState<number[]>([]);
  const compare = useMutation({ mutationFn: () => Promise.all(selected.map(number => api.teamAnalytics(number, eventId, season))) });
  if (eventsQuery.isPending || (eventId && teams.isPending)) return <ProductShell title="Comparar equipes"><LoadingPanel /></ProductShell>;
  if (!activeEvent && !eventsQuery.isError) return <ProductShell title="Comparar equipes"><AnalyticsNav active="Comparar" /><div className="state-panel"><p>Crie um regional e registre scouting para iniciar as análises.</p><a href="/competition">CRIAR REGIONAL</a></div></ProductShell>;
  if (teams.isPending && activeEvent) return <ProductShell title="Comparar equipes"><LoadingPanel /></ProductShell>;
  if (eventsQuery.isError || teams.isError) return <ProductShell title="Comparar equipes"><ErrorPanel error={(eventsQuery.error ?? teams.error)!} /></ProductShell>;
  return <ProductShell title="Comparar equipes" eyebrow="ANALYTICS • 2 A 6 ROBÔS"><AnalyticsNav active="Comparar" /><EventSelector events={events} value={eventId} onChange={next => { setEventId(next); setSelected([]); compare.reset(); }} /><section className="selection-panel"><div className="selection-head"><div><p className="section-kicker">COMPARAÇÃO LADO A LADO</p><h2>Selecione entre 2 e 6 equipes</h2></div><span><strong>{selected.length}</strong> / 6</span></div><div className="team-picker compact-picker">{(teams.data ?? []).map(team => <button key={team.id} className={selected.includes(team.teamNumber) ? 'selected' : ''} onClick={() => setSelected(current => current.includes(team.teamNumber) ? current.filter(x => x !== team.teamNumber) : current.length < 6 ? [...current, team.teamNumber] : current)}><span><Bot />#{team.teamNumber}</span><small>{team.nickname}</small>{selected.includes(team.teamNumber) && <Check />}</button>)}</div><div className="selection-actions"><Button disabled={selected.length < 2 || compare.isPending} onClick={() => compare.mutate()}><GitCompareArrows />{compare.isPending ? 'COMPARANDO...' : 'COMPARAR EQUIPES'}</Button></div></section>{compare.data && <><section className="chart-panel comparison-chart"><div className="chart-heading"><div><p className="section-kicker">VISÃO COMPARATIVA</p><h2>Overall scout score</h2></div></div><ChartContainer config={{ overall: { label: 'Overall', color: '#35d0e2' } }} className="data-chart"><BarChart data={compare.data.map(team => ({ name: `#${team.teamNumber}`, overall: team.overallScore }))}><CartesianGrid vertical={false} stroke="#26313d" /><XAxis dataKey="name" tickLine={false} axisLine={false} /><YAxis domain={[0, 100]} tickLine={false} axisLine={false} /><ChartTooltip content={<ChartTooltipContent />} /><Bar dataKey="overall" fill="var(--color-overall)" radius={[5,5,0,0]} /></BarChart></ChartContainer></section><section className="data-table-panel"><div className="responsive-table"><table><thead><tr><th>TEAM</th><th>AUTO</th><th>FUEL</th><th>TOWER</th><th>DEFESA</th><th>RELIABILITY</th><th>DRIVER</th><th>OVERALL</th></tr></thead><tbody>{compare.data.map(team => <tr key={team.teamNumber}><td><strong>#{team.teamNumber}</strong></td><td>{team.averageAutoFuel}</td><td>{team.averageTeleopFuel}</td><td>{team.averageTowerPoints}</td><td>{team.defenseRating}</td><td>{team.reliability}</td><td>{team.driverSkill}</td><td><strong>{team.overallScore}</strong></td></tr>)}</tbody></table></div></section></>}</ProductShell>;
}
