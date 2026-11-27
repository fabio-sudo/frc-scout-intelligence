'use client';

import { useMemo, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { AlertTriangle, Bot, BrainCircuit, CheckCircle2, ChevronRight, Crosshair, Database, MapPin, Search, Shield, Sparkles, Swords } from 'lucide-react';
import { Input } from '@/components/ui/input';
import { AnalyticsNav } from '@/components/frc/AnalyticsNav';
import { ErrorPanel, LoadingPanel, ProductShell } from '@/components/frc/ProductShell';
import { api } from '@/lib/api';
import { useSeason } from '@/lib/season';
import { SeasonSelector } from '@/components/frc/SeasonSelector';
import type { AllianceFitRecommendation, AllianceFitTeam, RobotRole } from '@/lib/types';

const roleLabels: Record<RobotRole, string> = {
  Shooter: 'Pontuador', Collector: 'Coletor', Defender: 'Defensor', Hybrid: 'Híbrido', Support: 'Suporte',
};

function TeamMiniCard({ team, primary = false }: { team: AllianceFitTeam; primary?: boolean }) {
  return <article className={primary ? 'fit-team-card primary' : 'fit-team-card'}>
    <div className="fit-team-id"><span>{primary ? 'MEU ROBÔ' : 'PARCEIRO'}</span><strong>#{team.teamNumber}</strong></div>
    <div className="fit-team-copy"><h4>{team.teamName}</h4><p><MapPin size={12} /> {team.city || 'Brasil'}{team.state ? ` · ${team.state}` : ''}</p><span className="role-chip">{team.preferredRole}<small>{roleLabels[team.preferredRole]}</small></span></div>
    <div className="fit-team-stats"><span><b>{team.attack.toFixed(0)}</b><small>ATTACK<br />ataque</small></span><span><b>{team.defense.toFixed(0)}</b><small>DEFENSE<br />defesa</small></span><span><b>{team.reliability.toFixed(0)}</b><small>RELIABILITY<br />confiabilidade</small></span></div>
  </article>;
}

function RecommendationCard({ item, featured = false }: { item: AllianceFitRecommendation; featured?: boolean }) {
  return <article className={featured ? 'fit-result-card featured' : 'fit-result-card'}>
    <header>
      <div className="fit-rank"><span>{featured ? 'MELHOR ENCAIXE' : `OPÇÃO ${item.position}`}</span><strong>#{item.position.toString().padStart(2, '0')}</strong></div>
      <div className="fit-score-ring"><strong>{item.fitScore.toFixed(1)}</strong><span>FIT SCORE<small>compatibilidade</small></span></div>
      <div className="fit-projection"><span>PROJECTED EPA<small>EPA disponível na base local</small></span><strong>{item.projectedEpa ? item.projectedEpa.toFixed(1) : '—'}</strong></div>
    </header>
    <div className="alliance-team-chain">
      <TeamMiniCard team={item.primaryTeam} primary />
      <ChevronRight className="chain-arrow" />
      <TeamMiniCard team={item.partners[0]} />
      <ChevronRight className="chain-arrow" />
      <TeamMiniCard team={item.partners[1]} />
    </div>
    <div className="fit-insight-grid">
      <div><h5><CheckCircle2 size={15} /> POR QUE FUNCIONA</h5>{item.reasons.map(reason => <p key={reason}>{reason}</p>)}</div>
      <div><h5><AlertTriangle size={15} /> PONTOS DE ATENÇÃO</h5>{item.gaps.map(gap => <p key={gap}>{gap}</p>)}</div>
      <div className="coverage-meter"><span>CAPABILITY COVERAGE <small>cobertura de capacidades</small></span><strong>{item.coverage.toFixed(0)}%</strong><i><b style={{ width: `${item.coverage}%` }} /></i></div>
    </div>
    {item.containsDemoData && <p className="fit-disclaimer"><Database size={13} /> Contém KPIs qualitativos de teste. Valide-os na tela Indicadores antes da decisão final.</p>}
  </article>;
}

export default function PartnersPage() {
  const { season, setSeason } = useSeason();
  return <PartnersWorkspace key={season} season={season} setSeason={setSeason} />;
}

function PartnersWorkspace({ season, setSeason }: { season: number; setSeason: (season: number) => void }) {
  const [selectedNumber, setSelectedNumber] = useState(0);
  const [search, setSearch] = useState('');
  const teams = useQuery({ queryKey: ['teams', season], queryFn: () => api.teams(season) });
  const indicators = useQuery({ queryKey: ['indicators', season], queryFn: () => api.indicators(season) });
  const effectiveNumber = selectedNumber || indicators.data?.[0]?.teamNumber || 0;
  const recommendations = useQuery({
    queryKey: ['alliance-fit', season, effectiveNumber],
    queryFn: () => api.allianceFit(effectiveNumber, undefined, season),
    enabled: effectiveNumber > 0 && Boolean(teams.data?.length && indicators.data?.length),
  });
  const teamByNumber = useMemo(() => new Map((teams.data ?? []).map(team => [team.teamNumber, team])), [teams.data]);
  const filtered = useMemo(() => (indicators.data ?? []).filter(profile => {
    const team = teamByNumber.get(profile.teamNumber);
    return `${profile.teamNumber} ${team?.name ?? ''} ${team?.city ?? ''} ${team?.state ?? ''}`.toLowerCase().includes(search.toLowerCase());
  }), [indicators.data, search, teamByNumber]);
  const anchor = indicators.data?.find(profile => profile.teamNumber === effectiveNumber);
  const anchorTeam = teamByNumber.get(effectiveNumber);

  return <ProductShell title="Parceiros ideais" eyebrow={`ALLIANCE SELECTION • TEMPORADA ${season}`} actions={<><SeasonSelector value={season} onChange={setSeason} /><div className="season-chip"><BrainCircuit size={15} /> FIT ANALYTICS</div></>}>
    <AnalyticsNav active="Parceiros ideais" />
    <section className="partner-hero">
      <div><p className="section-kicker">COMPLEMENTARY ALLIANCE <small>aliança complementar</small></p><h2>Monte uma aliança que cobre o que seu robô não faz.</h2><p>Escolha sua equipe. O sistema cruza ataque, defesa, autônomo, fim de jogo, confiabilidade e EPA para encontrar as duplas com melhor encaixe.</p></div>
      <div className="fit-formula"><Sparkles size={19} /><span><strong>FÓRMULA TRANSPARENTE</strong><small>35% cobertura · 30% necessidades do seu robô · 20% EPA · 15% confiabilidade</small></span></div>
    </section>

    <div className="partner-layout">
      <aside className="robot-picker-panel">
        <header><Crosshair size={18} /><div><strong>SELECT YOUR ROBOT</strong><small>selecione seu robô</small></div></header>
        <label className="data-search" htmlFor="partner-team-search"><Search size={17} /><span className="sr-only">Pesquisar robô</span><Input id="partner-team-search" placeholder="Número, equipe ou cidade..." value={search} onChange={event => setSearch(event.target.value)} /></label>
        <div className="robot-picker-list">
          {filtered.map(profile => {
            const team = teamByNumber.get(profile.teamNumber);
            return <button key={profile.id} onClick={() => setSelectedNumber(profile.teamNumber)} className={effectiveNumber === profile.teamNumber ? 'robot-picker-row active' : 'robot-picker-row'}>
              <span><Bot size={17} /></span><div><strong>#{profile.teamNumber} · {team?.name}</strong><small>{team?.city} · {team?.state}</small></div><b><small>{profile.isAssessed ? 'AVALIADO' : 'PENDENTE'}</small></b>
            </button>;
          })}
        </div>
        {anchor && <div className="anchor-profile">
          <p>PERFIL SELECIONADO</p><h3>#{effectiveNumber}</h3><strong>{anchorTeam?.name}</strong>
          <div><span><Swords size={13} /> Ataque <b>{anchor.attack.toFixed(0)}</b></span><span><Shield size={13} /> Defesa <b>{anchor.defense.toFixed(0)}</b></span></div>
          <a href={`/indicators?team=${effectiveNumber}&season=${season}`}>EDITAR INDICADORES <ChevronRight size={13} /></a>
        </div>}
      </aside>

      <section className="fit-results">
        <header className="fit-results-header"><div><p>TOP 10 COMBINATIONS <small>melhores combinações</small></p><h2>Alianças recomendadas para {effectiveNumber ? `#${effectiveNumber}` : 'a equipe selecionada'}</h2></div><span><i /> {indicators.data?.filter(profile => profile.isAssessed).length ?? 0} EQUIPES AVALIADAS</span></header>
        {(teams.isPending || indicators.isPending || recommendations.isFetching) && <LoadingPanel label="Calculando complementaridade entre as equipes..." />}
        {teams.isError && <ErrorPanel error={teams.error} />}
        {indicators.isError && <ErrorPanel error={indicators.error} />}
        {recommendations.isError && <ErrorPanel error={recommendations.error} />}
        {!teams.isPending && !indicators.isPending && !teams.isError && !indicators.isError && !recommendations.isFetching && !recommendations.isError && !recommendations.data?.length && <div className="state-panel"><h3>Aguardando avaliações</h3><p>Avalie sua equipe e pelo menos duas possíveis parceiras na mesma temporada para gerar combinações. Equipes não avaliadas não recebem uma classificação.</p><a href={`/indicators?season=${season}&team=${effectiveNumber}`}>AVALIAR EQUIPES</a></div>}
        {recommendations.data?.map((item, index) => <RecommendationCard key={`${item.partners[0].teamNumber}-${item.partners[1].teamNumber}`} item={item} featured={index === 0} />)}
        {recommendations.data?.[0] && <p className="analytics-disclaimer"><AlertTriangle size={14} /> {recommendations.data[0].disclaimer} A recomendação não afirma qual aliança vencerá.</p>}
      </section>
    </div>
  </ProductShell>;
}
