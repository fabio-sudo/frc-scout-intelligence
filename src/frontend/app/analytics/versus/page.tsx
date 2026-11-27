'use client';

/* oxlint-disable next/no-html-link-for-pages -- Native navigation matches the existing Vinext application. */

import { useState } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';
import { Bot, Check, Swords } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { AnalyticsNav } from '@/components/frc/AnalyticsNav';
import { EventSelector } from '@/components/frc/EventSelector';
import { ErrorPanel, LoadingPanel, ProductShell } from '@/components/frc/ProductShell';
import { useActiveEvent } from '@/lib/active-event';
import { api } from '@/lib/api';

export default function VersusPage() {
  const { eventsQuery, events, eventId, activeEvent, setEventId } = useActiveEvent();
  const season = activeEvent?.season ?? 2026;
  const teams = useQuery({ queryKey: ['teams', season], queryFn: () => api.teams(season), enabled: Boolean(activeEvent) });
  const [red, setRed] = useState<number[]>([]);
  const [blue, setBlue] = useState<number[]>([]);
  const compare = useMutation({ mutationFn: () => Promise.all([api.alliance(red, eventId, season), api.alliance(blue, eventId, season)]) });
  if (eventsQuery.isPending || (eventId && teams.isPending)) return <ProductShell title="Red vs Blue"><LoadingPanel /></ProductShell>;
  if (!activeEvent && !eventsQuery.isError) return <ProductShell title="Red vs Blue"><AnalyticsNav active="Red vs Blue" /><div className="state-panel"><p>Crie um regional e registre scouting para iniciar as análises.</p><a href="/competition">CRIAR REGIONAL</a></div></ProductShell>;
  if (teams.isPending && activeEvent) return <ProductShell title="Red vs Blue"><LoadingPanel /></ProductShell>;
  if (eventsQuery.isError || teams.isError) return <ProductShell title="Red vs Blue"><ErrorPanel error={(eventsQuery.error ?? teams.error)!} /></ProductShell>;
  function toggle(color: 'red' | 'blue', number: number) {
    const own = color === 'red' ? red : blue;
    const other = color === 'red' ? blue : red;
    if (other.includes(number)) return;
    const next = own.includes(number) ? own.filter(x => x !== number) : own.length < 3 ? [...own, number] : own;
    if (color === 'red') setRed(next);
    else setBlue(next);
  }
  return <ProductShell title="Red vs Blue" eyebrow="ANALYTICS • COMPARAÇÃO DE ALIANÇAS"><AnalyticsNav active="Red vs Blue" /><EventSelector events={events} value={eventId} onChange={next => { setEventId(next); setRed([]); setBlue([]); compare.reset(); }} /><section className="versus-builder"><AlliancePicker label="ALIANÇA VERMELHA" color="red" selected={red} teams={teams.data ?? []} disabled={blue} onToggle={number => toggle('red', number)} /><div className="big-versus"><Swords /><strong>VS</strong><small>6 EQUIPES ÚNICAS</small></div><AlliancePicker label="ALIANÇA AZUL" color="blue" selected={blue} teams={teams.data ?? []} disabled={red} onToggle={number => toggle('blue', number)} /></section><div className="selection-actions versus-action"><Button disabled={red.length !== 3 || blue.length !== 3 || compare.isPending} onClick={() => compare.mutate()}><Swords />{compare.isPending ? 'CALCULANDO...' : 'COMPARAR PROJEÇÕES'}</Button></div>{compare.error && <p className="form-error">{compare.error.message}</p>}{compare.data && <section className="versus-score"><div className="red"><span>RED ALLIANCE</span><strong>{compare.data[0].projectedScore}</strong><small>PROJECTED SCORE</small></div><div className="advantage"><span>DATA-BASED ADVANTAGE</span><strong>{Math.abs(compare.data[0].projectedScore - compare.data[1].projectedScore).toFixed(1)}</strong><p>{compare.data[0].projectedScore === compare.data[1].projectedScore ? 'Projeção equilibrada' : compare.data[0].projectedScore > compare.data[1].projectedScore ? 'Vantagem projetada RED' : 'Vantagem projetada BLUE'}</p><small>Estimativa, não previsão de vitória</small></div><div className="blue"><span>BLUE ALLIANCE</span><strong>{compare.data[1].projectedScore}</strong><small>PROJECTED SCORE</small></div><footer>{(['projectedAuto','projectedFuel','projectedTower','defense','reliability'] as const).map(metric => <div key={metric}><span>{metric.replace('projected','').toUpperCase()}</span><b className={compare.data[0][metric] >= compare.data[1][metric] ? 'red-win' : ''}>{compare.data[0][metric]}</b><i /><b className={compare.data[1][metric] >= compare.data[0][metric] ? 'blue-win' : ''}>{compare.data[1][metric]}</b></div>)}</footer></section>}</ProductShell>;
}

function AlliancePicker({ label, color, selected, teams, disabled, onToggle }: { label: string; color: 'red' | 'blue'; selected: number[]; teams: Awaited<ReturnType<typeof api.teams>>; disabled: number[]; onToggle: (number: number) => void }) {
  return <section className={`versus-picker ${color}`}><div><span>{label}</span><strong>{selected.length}/3</strong></div><div>{teams.map(team => <button key={team.id} disabled={disabled.includes(team.teamNumber)} className={selected.includes(team.teamNumber) ? 'selected' : ''} onClick={() => onToggle(team.teamNumber)}><Bot /><span>#{team.teamNumber}<small>{team.nickname}</small></span>{selected.includes(team.teamNumber) && <Check />}</button>)}</div></section>;
}
