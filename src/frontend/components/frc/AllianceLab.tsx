'use client';

/* oxlint-disable next/no-html-link-for-pages -- Native navigation matches the existing Vinext application. */

import { useState } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';
import { Bot, Check, FlaskConical, ShieldAlert, Sparkles, Target, Trophy, Zap } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { AnalyticsNav } from './AnalyticsNav';
import { EventSelector } from './EventSelector';
import { ErrorPanel, LoadingPanel, ProductShell } from './ProductShell';
import { useActiveEvent } from '@/lib/active-event';
import { api } from '@/lib/api';

export function AllianceLab({ mode }: { mode: 'alliance' | 'combinations' }) {
  const { eventsQuery, events, eventId, activeEvent, setEventId } = useActiveEvent();
  const season = activeEvent?.season ?? 2026;
  const teams = useQuery({ queryKey: ['teams', season], queryFn: () => api.teams(season), enabled: Boolean(activeEvent) });
  const [selected, setSelected] = useState<number[]>([]);
  const alliance = useMutation({ mutationFn: () => api.alliance(selected, eventId, season) });
  const combinations = useMutation({ mutationFn: () => api.combinations((teams.data ?? []).map(team => team.teamNumber), eventId, season, selected[0]) });
  const mutation = mode === 'alliance' ? alliance : combinations;
  const limit = mode === 'alliance' ? 3 : 1;
  function toggle(number: number) {
    setSelected(current => current.includes(number) ? current.filter(value => value !== number) : current.length < limit ? [...current, number] : current);
  }
  if (eventsQuery.isPending || (eventId && teams.isPending)) return <ProductShell title="Análise de alianças"><LoadingPanel /></ProductShell>;
  if (eventsQuery.isError || teams.isError) return <ProductShell title="Análise de alianças"><ErrorPanel error={(eventsQuery.error ?? teams.error)!} /></ProductShell>;
  if (!activeEvent) return <ProductShell title="Análise de alianças"><AnalyticsNav active={mode === 'alliance' ? 'Alianças' : 'Combinações'} /><div className="state-panel"><p>Crie um regional e registre o scouting das partidas para iniciar as análises.</p><a href="/competition">CRIAR REGIONAL</a></div></ProductShell>;
  if (teams.isPending) return <ProductShell title="Análise de alianças"><LoadingPanel /></ProductShell>;
  return (
    <ProductShell title={mode === 'alliance' ? 'Analisador de aliança' : 'Combinações de aliança'} eyebrow="ANALYTICS • ALLIANCE SELECTION">
      <AnalyticsNav active={mode === 'alliance' ? 'Alianças' : 'Combinações'} />
      <EventSelector events={events} value={eventId} onChange={next => { setEventId(next); setSelected([]); alliance.reset(); combinations.reset(); }} />
      <section className="selection-panel">
        <div className="selection-head"><div><p className="section-kicker">{mode === 'alliance' ? 'SIMULADOR DE 3 ROBÔS' : 'TOP 10 ESTRATÉGICO'}</p><h2>{mode === 'alliance' ? 'Selecione exatamente 3 equipes' : 'Selecione uma equipe-base; o sistema encontra as duas melhores parceiras'}</h2></div><span><strong>{selected.length}</strong> {mode === 'alliance' ? '/ 3' : '/ 1 EQUIPE-BASE'}</span></div>
        <div className="team-picker">{teams.data.map(team => <button key={team.id} className={selected.includes(team.teamNumber) ? 'selected' : ''} onClick={() => toggle(team.teamNumber)}><span><Bot />#{team.teamNumber}</span><small>{team.nickname || team.name}</small>{selected.includes(team.teamNumber) && <Check />}</button>)}</div>
        <div className="selection-actions"><Button variant="outline" onClick={() => setSelected([])}>LIMPAR</Button><Button disabled={mutation.isPending || (mode === 'alliance' ? selected.length !== 3 : selected.length !== 1 || teams.data.length < 3)} onClick={() => mutation.mutate()}><FlaskConical />{mutation.isPending ? 'CALCULANDO...' : mode === 'alliance' ? 'PROJETAR ALIANÇA' : 'GERAR TOP 10 PARA MINHA EQUIPE'}</Button></div>
        {mutation.error && <p className="form-error">{mutation.error.message}</p>}
      </section>
      {mode === 'alliance' && alliance.data && <AllianceResult data={alliance.data} />}
      {mode === 'combinations' && combinations.data && (
        <section className="combination-results">
          <div className="chart-heading"><div><p className="section-kicker">TOP 10 • ROBUST RANKING</p><h2>Melhores alianças para #{selected[0]} por desempenho + complementaridade</h2></div><span>EQUIPE-BASE FIXA</span></div>
          {combinations.data.length === 0 && <div className="state-panel"><p>Sem dados suficientes: registre scouting da equipe-base e de pelo menos duas parceiras neste regional.</p></div>}{combinations.data.map((item, index) => <article key={item.teams.join('-')}><span className="combo-rank">{(index + 1).toString().padStart(2, '0')}</span><div className="combo-teams">{item.teams.map(team => <b key={team}>#{team}</b>)}</div><div className="combo-insight"><Sparkles /><span>{item.insight}</span></div><div className="combo-value"><span>DECISION SCORE<small>nota de decisão</small></span><strong>{item.decisionScore}</strong></div><div className="combo-value"><span>SYNERGY<small>sinergia</small></span><strong>{item.synergy}</strong></div><div className="combo-value"><span>CONFIDENCE<small>confiança</small></span><strong>{item.confidence}%</strong></div></article>)}
        </section>
      )}
    </ProductShell>
  );
}

function AllianceResult({ data }: { data: Awaited<ReturnType<typeof api.alliance>> }) {
  const metrics: Array<{ label: string; value: number; Icon: typeof Zap }> = [
    { label: 'AUTO', value: data.projectedAuto, Icon: Zap },
    { label: 'FUEL', value: data.projectedFuel, Icon: Target },
    { label: 'TOWER', value: data.projectedTower, Icon: Trophy },
    { label: 'DEFESA', value: data.defense, Icon: ShieldAlert },
    { label: 'CONFIABILIDADE', value: data.reliability, Icon: Check },
    { label: 'CONFIDENCE', value: data.confidence, Icon: Sparkles },
  ];
  return <section className="alliance-result"><div className="projected-score"><p>PROJECTED ALLIANCE SCORE <small>pontuação projetada da aliança</small></p><strong>{data.projectedScore}</strong><span>SYNERGY {data.synergy} • CONFIDENCE {data.confidence}%</span><small>Estimativa robusta baseada em média + mediana • não é resultado oficial</small></div><div className="complement-callout"><Sparkles />{data.complements.map(item => <span key={item}>{item}</span>)}</div><div className="alliance-metrics">{metrics.map(({ label, value, Icon }) => <div key={label}><Icon /><span>{label}</span><strong>{value}</strong></div>)}</div><div className="insight-columns"><div><h3>FORÇAS</h3>{data.strengths.map(item => <p key={item}><Check />{item}</p>)}</div><div><h3>LACUNAS</h3>{data.weaknesses.map(item => <p key={item}><ShieldAlert />{item}</p>)}</div><div><h3>RISCOS</h3>{data.risks.map(item => <p key={item}><ShieldAlert />{item}</p>)}</div></div></section>;
}
