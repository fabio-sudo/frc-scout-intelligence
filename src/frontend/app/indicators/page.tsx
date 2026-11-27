'use client';

/* oxlint-disable next/no-html-link-for-pages -- Internal navigation uses native links in this deployment. */

import { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { BarChart3, MapPin, Save, Search } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { SeasonSelector } from '@/components/frc/SeasonSelector';
import { ErrorPanel, LoadingPanel, ProductShell } from '@/components/frc/ProductShell';
import { api, currentUser } from '@/lib/api';
import { useSeason } from '@/lib/season';
import type { RobotRole, TeamSeasonIndicators, UpdateTeamIndicators } from '@/lib/types';

const kpis = [
  ['attack', 'Attack', 'Ataque'], ['defense', 'Defense', 'Defesa'],
  ['autonomous', 'Autonomous', 'Autônomo'], ['endgame', 'Endgame', 'Fim de jogo'],
  ['reliability', 'Reliability', 'Confiabilidade'], ['driverSkill', 'Driver skill', 'Habilidade do piloto'],
  ['mobility', 'Mobility', 'Mobilidade'], ['consistency', 'Consistency', 'Consistência'],
] as const;
const roleLabels: Record<RobotRole, string> = {
  Shooter: 'Pontuador', Collector: 'Coletor', Defender: 'Defensor', Hybrid: 'Híbrido', Support: 'Suporte',
};
function draftFrom(profile: TeamSeasonIndicators): UpdateTeamIndicators {
  return { attack: profile.attack, defense: profile.defense, autonomous: profile.autonomous,
    endgame: profile.endgame, reliability: profile.reliability, driverSkill: profile.driverSkill,
    mobility: profile.mobility, consistency: profile.consistency, preferredRole: profile.preferredRole, notes: profile.notes };
}

export default function IndicatorsPage() {
  const { season, setSeason } = useSeason();
  return <ProductShell title={`Indicadores ${season}`} eyebrow="AVALIAÇÃO DAS EQUIPES • SCOUTING LOCAL"
    actions={<SeasonSelector value={season} onChange={setSeason} />}>
    <IndicatorsWorkspace key={season} season={season} />
  </ProductShell>;
}

function IndicatorsWorkspace({ season }: { season: number }) {
  const client = useQueryClient();
  const canEdit = ['ADMIN', 'ANALYST'].includes(currentUser()?.role ?? '');
  const [search, setSearch] = useState('');
  const [selectedNumber, setSelectedNumber] = useState(() => typeof window === 'undefined' ? 0 : Number(new URLSearchParams(window.location.search).get('team') ?? 0));
  const [draftOverride, setDraft] = useState<UpdateTeamIndicators | null>(null);
  const [confirmed, setConfirmed] = useState(false);
  const teams = useQuery({ queryKey: ['teams', season], queryFn: () => api.teams(season) });
  const indicators = useQuery({ queryKey: ['indicators', season], queryFn: () => api.indicators(season) });
  const profiles = indicators.data ?? [];
  const teamByNumber = useMemo(() => new Map((teams.data ?? []).map(team => [team.teamNumber, team])), [teams.data]);
  const selected = profiles.find(profile => profile.teamNumber === selectedNumber) ?? profiles[0];
  const draft = draftOverride ?? (selected ? draftFrom(selected) : null);
  const filtered = profiles.filter(profile => {
    const team = teamByNumber.get(profile.teamNumber);
    return `${profile.teamNumber} ${team?.name ?? ''} ${team?.city ?? ''} ${team?.state ?? ''}`.toLowerCase().includes(search.toLowerCase());
  });
  const save = useMutation({
    mutationFn: ({ teamNumber, values }: { teamNumber: number; values: UpdateTeamIndicators }) => api.updateIndicators(teamNumber, values, season),
    onSuccess: saved => {
      client.setQueryData<TeamSeasonIndicators[]>(['indicators', season], current => current?.map(item => item.teamNumber === saved.teamNumber ? saved : item));
      void client.invalidateQueries({ queryKey: ['alliance-fit', season] });
      setDraft(null); setConfirmed(false);
    },
  });
  function edit(values: UpdateTeamIndicators) { setDraft(values); setConfirmed(false); save.reset(); }
  if (teams.isPending || indicators.isPending) return <LoadingPanel label="Carregando equipes da temporada..." />;
  if (teams.isError || indicators.isError) return <ErrorPanel error={(teams.error ?? indicators.error)!} />;
  if (!selected || !draft) return <div className="state-panel"><p>Nenhuma equipe nesta temporada. Cadastre as equipes para começar a avaliação.</p><a href={`/teams?season=${season}`}>CADASTRAR EQUIPES</a></div>;
  const team = teamByNumber.get(selected.teamNumber);
  return <>
    <section className="api-query-notice"><p><strong>Avaliações da temporada {season}</strong><span>As notas começam em zero e ficam como “Não avaliado” até você registrar suas observações. Use Parceiros ideais para comparar as equipes avaliadas.</span></p><a href="/statbotics">CONSULTAR DADOS REAIS</a></section>
    <div className="indicator-workspace">
      <aside className="indicator-team-panel">
        <label className="data-search" htmlFor="indicator-team-search"><Search size={17} /><span className="sr-only">Pesquisar equipes</span><Input id="indicator-team-search" placeholder="Número, equipe, cidade ou UF..." value={search} onChange={event => setSearch(event.target.value)} /></label>
        <p className="indicator-result-count">{filtered.length} equipes · {profiles.filter(profile => profile.isAssessed).length} avaliadas</p>
        <div className="indicator-team-list">{filtered.map(profile => {
          const item = teamByNumber.get(profile.teamNumber);
          return <button key={profile.teamNumber} className={selected.teamNumber === profile.teamNumber ? 'indicator-team-row active' : 'indicator-team-row'} onClick={() => { setSelectedNumber(profile.teamNumber); setDraft(null); setConfirmed(false); save.reset(); }}>
            <span className="team-number-box">#{profile.teamNumber}</span><span><strong>{item?.name ?? `Equipe ${profile.teamNumber}`}</strong><small>{item?.city || 'Brasil'}{item?.state ? ` · ${item.state}` : ''}</small></span><b><small>{profile.isAssessed ? 'AVALIADO' : 'PENDENTE'}</small></b>
          </button>;
        })}</div>
      </aside>
      <section className="indicator-editor">
        <header className="indicator-team-header"><div><p>TEAM PROFILE <small>perfil da equipe</small></p><h2>#{selected.teamNumber} <span>{team?.name}</span></h2><p className="team-place"><MapPin size={14} /> {team?.city} · {team?.state}</p></div><span className={selected.isAssessed ? 'validated-badge' : 'demo-badge'}>{selected.isAssessed ? 'AVALIADO PELO SCOUTING' : 'NÃO AVALIADO'}</span></header>
        <div className="editor-section-title"><div><BarChart3 size={18} /><span><strong>SCOUTING KPIs</strong><small>indicadores de scouting · notas de 0 a 100</small></span></div><span>{canEdit ? 'EDITÁVEL' : 'SOMENTE LEITURA'}</span></div>
        <div className="kpi-editor-grid">{kpis.map(([key, label, translation]) => <div className="kpi-control" key={key}>
          <label htmlFor={`indicator-${key}`}><strong>{label}</strong><small>{translation}</small></label>
          <div><input aria-label={`${translation} — ajuste`} type="range" min="0" max="100" step="1" value={draft[key]} disabled={!canEdit || save.isPending} onChange={event => edit({ ...draft, [key]: Number(event.target.value) })} /><Input id={`indicator-${key}`} type="number" min="0" max="100" step="1" value={draft[key]} disabled={!canEdit || save.isPending} onChange={event => edit({ ...draft, [key]: Math.max(0, Math.min(100, Number(event.target.value))) })} /></div>
        </div>)}</div>
        <div className="indicator-meta-grid">
          <label><span>PREFERRED ROLE <small>função preferida</small></span><select disabled={!canEdit || save.isPending} value={draft.preferredRole} onChange={event => edit({ ...draft, preferredRole: event.target.value as RobotRole })}>{Object.entries(roleLabels).map(([value, label]) => <option key={value} value={value}>{value} — {label}</option>)}</select></label>
          <label><span>SCOUT NOTES <small>evidências da avaliação</small></span><textarea rows={3} disabled={!canEdit || save.isPending} value={draft.notes} onChange={event => edit({ ...draft, notes: event.target.value })} placeholder="Descreva as observações que justificam suas notas..." /></label>
        </div>
        {canEdit && <label className="assessment-confirm"><input type="checkbox" checked={confirmed} disabled={save.isPending} onChange={event => setConfirmed(event.target.checked)} />Revisei as notas com base nas observações da equipe.</label>}
        <footer className="indicator-save-row"><div>{save.error && <p className="form-error" role="alert">{save.error.message}</p>}{save.isSuccess && <output className="form-success">Avaliação salva.</output>}</div>{canEdit && <Button disabled={!confirmed || save.isPending} onClick={() => save.mutate({ teamNumber: selected.teamNumber, values: draft })}><Save size={16} />{save.isPending ? 'SALVANDO...' : 'SALVAR AVALIAÇÃO'}</Button>}</footer>
      </section>
    </div>
  </>;
}
