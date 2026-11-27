'use client';

import { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Bot, Check, Gauge, Save, Search, Settings2, Target, TowerControl } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { EventSelector } from '@/components/frc/EventSelector';
import { ErrorPanel, LoadingPanel, ProductShell } from '@/components/frc/ProductShell';
import { useActiveEvent } from '@/lib/active-event';
import { api, currentUser } from '@/lib/api';
import type { PitScoutReport } from '@/lib/types';

const emptyForm = {
  robotName: '', drivetrain: 'Swerve', robotRole: 'Hybrid', intake: 'Multiple', shooting: 'Moving',
  estimatedMaxSpeed: 0, estimatedFuelCapacity: 0, numberOfAutoRoutines: 1, estimatedAutoFuel: 0,
  towerCapability: 'Level3', canCrossBump: true, canUseTrench: true, autonomousAvailable: true,
  preferredStrategy: '', strengths: '', weaknesses: '', notes: '',
};
type PitForm = typeof emptyForm;

const translations: Record<string, string> = {
  Swerve: 'direção independente', Tank: 'tração diferencial', Mecanum: 'rodas mecanum', Other: 'outro',
  Shooter: 'pontuador', Collector: 'coletor', Defender: 'defensor', Hybrid: 'híbrido', Support: 'suporte',
  Ground: 'chão', Depot: 'depósito', Outpost: 'posto', Multiple: 'múltiplas opções',
  Stationary: 'parado', Moving: 'em movimento', MultiplePositions: 'várias posições',
  None: 'nenhum', Level1: 'nível 1', Level2: 'nível 2', Level3: 'nível 3',
};

function formFromReport(report?: PitScoutReport): PitForm {
  if (!report) return { ...emptyForm };
  return {
    robotName: report.robotName ?? '', drivetrain: report.drivetrain ?? 'Swerve', robotRole: report.robotRole ?? 'Hybrid',
    intake: report.intake ?? 'Multiple', shooting: report.shooting ?? 'Moving', estimatedMaxSpeed: report.estimatedMaxSpeed ?? 0,
    estimatedFuelCapacity: report.estimatedFuelCapacity ?? 0, numberOfAutoRoutines: report.numberOfAutoRoutines ?? 1,
    estimatedAutoFuel: report.estimatedAutoFuel ?? 0, towerCapability: report.towerCapability ?? 'Level3',
    canCrossBump: report.canCrossBump ?? true, canUseTrench: report.canUseTrench ?? true,
    autonomousAvailable: report.autonomousAvailable ?? true, preferredStrategy: report.preferredStrategy ?? '',
    strengths: report.strengths ?? '', weaknesses: report.weaknesses ?? '', notes: report.notes ?? '',
  };
}

export default function PitScoutingPage() {
  const client = useQueryClient();
  const { eventsQuery, events, eventId, activeEvent, setEventId } = useActiveEvent();
  const season = activeEvent?.season ?? 2026;
  const teams = useQuery({ queryKey: ['teams', season], queryFn: () => api.teams(season), enabled: Boolean(activeEvent) });
  const pitReports = useQuery({ queryKey: ['pit-reports', eventId], queryFn: () => api.pitReports(eventId), enabled: Boolean(eventId) });
  const [teamId, setTeamId] = useState('');
  const [search, setSearch] = useState('');
  const [form, setForm] = useState<PitForm>({ ...emptyForm });
  const filteredTeams = useMemo(() => (teams.data ?? []).filter(team => `${team.teamNumber} ${team.name} ${team.nickname} ${team.city}`.toLowerCase().includes(search.toLowerCase())), [search, teams.data]);
  const selectedTeam = teams.data?.find(team => team.id === teamId);
  const existing = pitReports.data?.find(report => report.teamId === teamId);
  const save = useMutation({
    mutationFn: () => api.savePitReport({ ...form, eventId, teamId, season, scoutUserId: currentUser()?.id ?? 'bootstrap-admin', autoTowerLevel1: false }),
    onSuccess: () => client.invalidateQueries({ queryKey: ['pit-reports', eventId] }),
  });

  function selectTeam(nextTeamId: string) {
    setTeamId(nextTeamId);
    setForm(formFromReport(pitReports.data?.find(report => report.teamId === nextTeamId)));
    save.reset();
  }

  function changeEvent(nextEventId: string) {
    setEventId(nextEventId);
    setTeamId('');
    setForm({ ...emptyForm });
    save.reset();
  }

  const firstError = eventsQuery.error ?? teams.error ?? pitReports.error;
  const loading = eventsQuery.isPending || (Boolean(activeEvent) && teams.isPending) || (Boolean(eventId) && pitReports.isPending);
  return <ProductShell title="Pit scouting" eyebrow="PRÉ-JOGO • CAPACIDADES DO ROBÔ">
    {events.length > 0 && <EventSelector events={events} value={eventId} onChange={changeEvent} />}
    {loading ? <LoadingPanel label="Carregando equipes e fichas de pit..." /> : firstError ? <ErrorPanel error={firstError} /> : !activeEvent ? <div className="state-panel"><p>Cadastre um regional antes de iniciar o Pit Scouting.</p></div> : <section className="pit-layout">
      <aside className="pit-team-list">
        <p className="section-kicker">SELECIONE QUALQUER EQUIPE</p>
        <label className="pit-search" htmlFor="pit-team-search"><Search /><span className="sr-only">Pesquisar equipe</span><Input id="pit-team-search" value={search} onChange={event => setSearch(event.target.value)} placeholder="Número ou nome..." /></label>
        <small className="pit-progress">{pitReports.data?.length ?? 0}/{teams.data?.length ?? 0} fichas cadastradas neste evento</small>
        {filteredTeams.map(team => { const hasReport = pitReports.data?.some(report => report.teamId === team.id); return <button type="button" key={team.id} className={teamId === team.id ? 'selected' : ''} onClick={() => selectTeam(team.id)}><Bot /><span><strong>#{team.teamNumber}</strong><small>{team.nickname || team.name}</small></span>{hasReport ? <Check className="registered" /> : teamId === team.id ? <Check /> : null}</button>; })}
      </aside>
      <form className="pit-form" onSubmit={event => { event.preventDefault(); save.mutate(); }}>
        <div className="pit-form-head"><div className="robot-glyph"><Bot /></div><div><p className="section-kicker">ROBOT PROFILE <small>perfil do robô</small></p><h2>{selectedTeam ? `#${selectedTeam.teamNumber} · ${selectedTeam.nickname || selectedTeam.name}` : 'Escolha uma equipe à esquerda'}</h2>{existing && <span className="existing-report"><Check /> ficha já cadastrada — você pode atualizar</span>}</div></div>
        <div className="pit-sections">
          <Fieldset title="IDENTIDADE" icon={Settings2}><label htmlFor="pit-robot-name">NOME DO ROBÔ<Input id="pit-robot-name" disabled={!teamId} value={form.robotName} onChange={e => setForm({ ...form, robotName: e.target.value })} /></label><Choice label="DRIVETRAIN" translation="tipo de tração" options={['Swerve','Tank','Mecanum','Other']} value={form.drivetrain} onChange={value => setForm({ ...form, drivetrain: value })} /><Choice label="FUNÇÃO PRINCIPAL" translation="papel estratégico" options={['Shooter','Collector','Defender','Hybrid','Support']} value={form.robotRole} onChange={value => setForm({ ...form, robotRole: value })} /></Fieldset>
          <Fieldset title="MOVIMENTAÇÃO" icon={Gauge}><label htmlFor="pit-max-speed">VELOCIDADE MÁX. ESTIMADA<Input id="pit-max-speed" disabled={!teamId} type="number" min="0" step="0.1" value={form.estimatedMaxSpeed} onChange={e => setForm({ ...form, estimatedMaxSpeed: Number(e.target.value) })} /></label><Choice label="INTAKE" translation="forma de coleta" options={['Ground','Depot','Outpost','Multiple']} value={form.intake} onChange={value => setForm({ ...form, intake: value })} /><Toggle label="CRUZA BUMP" value={form.canCrossBump} onChange={value => setForm({ ...form, canCrossBump: value })} /><Toggle label="USA TRENCH" value={form.canUseTrench} onChange={value => setForm({ ...form, canUseTrench: value })} /></Fieldset>
          <Fieldset title="AUTO & SCORING" icon={Target}><Toggle label="AUTÔNOMO DISPONÍVEL" value={form.autonomousAvailable} onChange={value => setForm({ ...form, autonomousAvailable: value })} /><label htmlFor="pit-auto-routines">ROTINAS AUTO<Input id="pit-auto-routines" disabled={!teamId} type="number" min="0" value={form.numberOfAutoRoutines} onChange={e => setForm({ ...form, numberOfAutoRoutines: Number(e.target.value) })} /></label><label htmlFor="pit-auto-fuel">FUEL ESTIMADO NO AUTO<Input id="pit-auto-fuel" disabled={!teamId} type="number" min="0" value={form.estimatedAutoFuel} onChange={e => setForm({ ...form, estimatedAutoFuel: Number(e.target.value) })} /></label><label htmlFor="pit-fuel-capacity">CAPACIDADE DE FUEL<Input id="pit-fuel-capacity" disabled={!teamId} type="number" min="0" value={form.estimatedFuelCapacity} onChange={e => setForm({ ...form, estimatedFuelCapacity: Number(e.target.value) })} /></label><Choice label="SHOOTING" translation="forma de pontuar" options={['Stationary','Moving','MultiplePositions']} value={form.shooting} onChange={value => setForm({ ...form, shooting: value })} /></Fieldset>
          <Fieldset title="TOWER & ESTRATÉGIA" icon={TowerControl}><Choice label="NÍVEL MÁXIMO" options={['None','Level1','Level2','Level3']} value={form.towerCapability} onChange={value => setForm({ ...form, towerCapability: value })} /><label htmlFor="pit-strategy">ESTRATÉGIA PREFERIDA<textarea id="pit-strategy" disabled={!teamId} value={form.preferredStrategy} onChange={e => setForm({ ...form, preferredStrategy: e.target.value })} placeholder="Ex.: ataque rápido e subida no fim..." /></label><label htmlFor="pit-strengths">PONTOS FORTES<textarea id="pit-strengths" disabled={!teamId} value={form.strengths} onChange={e => setForm({ ...form, strengths: e.target.value })} /></label><label htmlFor="pit-weaknesses">PONTOS FRACOS<textarea id="pit-weaknesses" disabled={!teamId} value={form.weaknesses} onChange={e => setForm({ ...form, weaknesses: e.target.value })} /></label></Fieldset>
        </div>
        <label className="pit-notes" htmlFor="pit-notes">OBSERVAÇÕES<textarea id="pit-notes" disabled={!teamId} value={form.notes} onChange={e => setForm({ ...form, notes: e.target.value })} placeholder="Registre evidências verificáveis da inspeção..." /></label>
        {save.error && <p className="form-error">{save.error.message}</p>}{save.isSuccess && <p className="form-success">Ficha de Pit Scouting salva para #{selectedTeam?.teamNumber} neste regional.</p>}
        <div className="editor-actions"><Button type="submit" disabled={!teamId || save.isPending}><Save />{save.isPending ? 'SALVANDO...' : existing ? 'ATUALIZAR PIT SCOUTING' : 'SALVAR PIT SCOUTING'}</Button></div>
      </form>
    </section>}
  </ProductShell>;
}

function Fieldset({ title, icon: Icon, children }: { title: string; icon: typeof Bot; children: React.ReactNode }) { return <fieldset><legend><Icon />{title}</legend>{children}</fieldset>; }
function Choice({ label, translation, options, value, onChange }: { label: string; translation?: string; options: string[]; value: string; onChange: (value: string) => void }) { return <div className="choice-control"><label>{label}{translation && <small>{translation}</small>}</label><div>{options.map(option => <button type="button" key={option} className={value === option ? 'selected' : ''} onClick={() => onChange(option)}>{option}<small>{translations[option]}</small></button>)}</div></div>; }
function Toggle({ label, value, onChange }: { label: string; value: boolean; onChange: (value: boolean) => void }) { return <button type="button" className={`pit-toggle ${value ? 'selected' : ''}`} onClick={() => onChange(!value)}>{label}<span>{value ? 'SIM' : 'NÃO'}</span></button>; }
