'use client';

import { useMemo, useReducer, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowLeft, Check, ClipboardList, Minus, Plus, Radio, Save, Shield, Signal, Target, Trophy, Wrench } from 'lucide-react';
import { Button } from '@/components/ui/button';
import Link from 'next/link';
import { api, currentUser } from '@/lib/api';
import type { ScoutCustomValue, ScoutFormField, ScoutPhase, ScoutReport } from '@/lib/types';

type CounterKey = 'autoAttempted' | 'autoScored' | 'teleopAttempted' | 'teleopScored' | 'cycles' | 'fouls' | 'majorFouls' | 'defenseSeconds' | 'blockedCycles' | 'forcedErrors';
type State = Record<CounterKey, number>;
const initial: State = { autoAttempted: 0, autoScored: 0, teleopAttempted: 0, teleopScored: 0, cycles: 0, fouls: 0, majorFouls: 0, defenseSeconds: 0, blockedCycles: 0, forcedErrors: 0 };

function counterReducer(state: State, action: { key: CounterKey; delta: number }): State {
  const next = { ...state, [action.key]: Math.max(0, state[action.key] + action.delta) };
  if (action.key === 'autoScored' && next.autoScored > next.autoAttempted) next.autoAttempted = next.autoScored;
  if (action.key === 'teleopScored' && next.teleopScored > next.teleopAttempted) next.teleopAttempted = next.teleopScored;
  if (action.key === 'autoAttempted') next.autoAttempted = Math.max(next.autoAttempted, next.autoScored);
  if (action.key === 'teleopAttempted') next.teleopAttempted = Math.max(next.teleopAttempted, next.teleopScored);
  return next;
}

export default function ScoutMode({ matchId, teamId, eventId }: { matchId: string; teamId: string; eventId: string }) {
  const client = useQueryClient();
  const [counts, dispatch] = useReducer(counterReducer, initial);
  const [defense, setDefense] = useState(3);
  const [receivedDefense, setReceivedDefense] = useState(3);
  const [reliability, setReliability] = useState(5);
  const [driverSkill, setDriverSkill] = useState(3);
  const [mobility, setMobility] = useState(3);
  const [maneuverability, setManeuverability] = useState(3);
  const [tower, setTower] = useState('None');
  const [autoTower, setAutoTower] = useState(false);
  const [tags, setTags] = useState<string[]>([]);
  const [shootingWhileMoving, setShootingWhileMoving] = useState(false);
  const [shootingUnderDefense, setShootingUnderDefense] = useState(false);
  const [disconnected, setDisconnected] = useState(false);
  const [mechanicalFailure, setMechanicalFailure] = useState(false);
  const [disabled, setDisabled] = useState(false);
  const [yellowCard, setYellowCard] = useState(false);
  const [redCard, setRedCard] = useState(false);
  const [strengths, setStrengths] = useState('');
  const [weaknesses, setWeaknesses] = useState('');
  const [comments, setComments] = useState('');
  const [saved, setSaved] = useState(false);
  const [customValues, setCustomValues] = useState<Record<string, number | boolean | string>>({});
  const matchQuery = useQuery({ queryKey: ['match', eventId, matchId], queryFn: () => api.match(matchId, eventId) });
  const match = matchQuery.data;
  const teams = useQuery({ queryKey: ['teams', match?.season], queryFn: () => api.teams(match!.season), enabled: Boolean(match?.season) });
  const customForm = useQuery({ queryKey: ['scout-form', match?.season], queryFn: () => api.scoutForm(match!.season), enabled: Boolean(match?.season && match.season >= 2027) });
  const customMode = Boolean(match?.season && match.season >= 2027);
  const team = teams.data?.find(value => value.id === teamId);
  const alliance = match?.redAlliance.includes(teamId) ? 'Red' : 'Blue';
  const allianceTeams = alliance === 'Red' ? match?.redAlliance : match?.blueAlliance;
  const station = Math.max(1, (allianceTeams?.indexOf(teamId) ?? 0) + 1);
  const estimate = useMemo(() => customMode
    ? Object.values(customValues).reduce<number>((sum, value) => sum + (typeof value === 'number' ? value : 0), 0)
    : counts.autoScored + counts.teleopScored + (autoTower ? 15 : 0) + ({ None: 0, Level1: 10, Level2: 20, Level3: 30 }[tower] ?? 0), [counts, tower, autoTower, customMode, customValues]);
  const save = useMutation({
    mutationFn: api.saveScoutReport,
    onSuccess: () => {
      setSaved(true);
      void client.invalidateQueries({ queryKey: ['scout-reports', eventId] });
      setTimeout(() => setSaved(false), 3500);
    },
  });

  function toggleTag(tag: string) {
    setTags(tags.includes(tag) ? tags.filter(value => value !== tag) : [...tags, tag]);
  }

  function submit() {
    const user = currentUser();
    const customReportValues: ScoutCustomValue[] = customMode && customForm.data ? customForm.data.fields.map(field => {
      const fallback = field.type === 'Rating' ? 3 : field.type === 'Counter' ? 0 : field.type === 'Toggle' ? false : '';
      const value = customValues[field.id] ?? fallback;
      return {
        fieldId: field.id,
        numberValue: typeof value === 'number' ? value : null,
        booleanValue: typeof value === 'boolean' ? value : null,
        textValue: typeof value === 'string' ? value : '',
      };
    }) : [];
    const report: ScoutReport = {
      eventId, matchId, teamId, scoutUserId: user?.id ?? 'bootstrap-admin', alliance, station,
      auto: { started: true, fuelAttempted: counts.autoAttempted, fuelScored: counts.autoScored, startingPosition: station.toString(), autoRoutine: 'Padrão', robotMovement: true, canCollectFuel: false, fuelCollected: 0, towerAttempt: autoTower, towerLevel1Success: autoTower, autonomousFailure: false, disconnectedDuringAuto: disconnected, quickNotes: '' },
      teleop: { fuelAttempted: counts.teleopAttempted, fuelScored: counts.teleopScored, fuelByShift: {}, fuelCollectedFromGround: 0, fuelCollectedFromDepot: 0, fuelCollectedFromOutpost: 0, cycles: counts.cycles, shootingWhileMoving, canShootUnderDefense: shootingUnderDefense, bumpCrossings: 0, trenchUses: 0 },
      defense: { defenseRating: defense, defenseTimeSeconds: counts.defenseSeconds, blockedOpponentCycles: counts.blockedCycles, forcedOpponentErrors: counts.forcedErrors, receivedDefenseRating: receivedDefense },
      endGame: { climbAttempted: tower !== 'None', requestedLevel: tower, achievedLevel: tower, climbSuccess: tower !== 'None', climbStartTime: 0, climbDurationSeconds: 0, fellFromTower: false, assistedByPartner: false },
      reliability: { robotDisconnected: disconnected, disconnectDuration: 0, mechanicalFailure, electricalFailure: false, tippedOver: false, stuck: false, disabled, returnedToMatch: false, reliabilityRating: reliability },
      penalties: { minorFouls: counts.fouls, majorFouls: counts.majorFouls, yellowCard, redCard, observedByScoutNotes: 'Observado pelo scout; não é resultado oficial.' },
      ratings: { driverSkill, mobility, maneuverability },
      notes: { comments, strengths, weaknesses, observedProblems: [disconnected && 'Desconexão', mechanicalFailure && 'Falha mecânica', disabled && 'Robô desabilitado'].filter(Boolean).join(', '), strategyAgainst: '', strategyWith: '', tags },
      customValues: customReportValues,
    };
    save.mutate(report);
  }

  if (matchQuery.isPending || (Boolean(match?.season) && teams.isPending) || (customMode && customForm.isPending)) return <main className="scout-mode"><div className="scout-loading">Carregando estação de scouting...</div></main>;
  if (teams.isError || matchQuery.isError || customForm.isError || !match || !team) return <main className="scout-mode"><div className="scout-loading error">Não foi possível localizar a equipe ou o formulário desta partida. Volte à central da partida.</div></main>;

  return (
    <main className="scout-mode">
      <header className="scout-header">
        <a href={`/matches/${matchId}?eventId=${encodeURIComponent(eventId)}`} aria-label="Voltar para a central da partida"><ArrowLeft /></a>
        <div><span>QUALIFICAÇÃO</span><strong>MATCH {match.matchNumber}</strong></div>
        <div className={`scout-alliance ${alliance.toLowerCase()}`}><span>{alliance === 'Red' ? 'RED' : 'BLUE'} {station}</span><strong>#{team.teamNumber}</strong><small>{team.nickname || team.name}</small></div>
        <div className="scout-live"><Radio /> SCOUTING INDIVIDUAL</div>
      </header>

      <div className="scout-body">
        {customMode && customForm.data ? <CustomScoutForm formName={customForm.data.name} published={customForm.data.isPublished} fields={customForm.data.fields} values={customValues} onChange={(fieldId, value) => setCustomValues(current => ({ ...current, [fieldId]: value }))} /> : <>
        <section className="phase-card auto-phase">
          <div className="phase-heading"><div><Target /><span><strong>AUTÔNOMO</strong><small>20 SEGUNDOS</small></span></div><span className="phase-status"><i /> ATIVO</span></div>
          <Counter label="FUEL TENTADO" value={counts.autoAttempted} onChange={delta => dispatch({ key: 'autoAttempted', delta })} />
          <Counter label="FUEL MARCADO" value={counts.autoScored} onChange={delta => dispatch({ key: 'autoScored', delta })} accent />
          <Toggle label="TOWER LEVEL 1" translation="nível 1 da torre" value={autoTower} onChange={setAutoTower} />
        </section>

        <section className="phase-card teleop-phase">
          <div className="phase-heading"><div><Signal /><span><strong>TELEOP</strong><small>2 MIN 20 SEG</small></span></div><span className="phase-status"><i /> AO VIVO</span></div>
          <Counter label="FUEL TENTADO" value={counts.teleopAttempted} onChange={delta => dispatch({ key: 'teleopAttempted', delta })} />
          <Counter label="FUEL MARCADO" value={counts.teleopScored} onChange={delta => dispatch({ key: 'teleopScored', delta })} accent />
          <Counter label="CICLOS" value={counts.cycles} onChange={delta => dispatch({ key: 'cycles', delta })} compact />
          <div className="binary-grid"><Toggle label="SHOOTING WHILE MOVING" translation="pontua em movimento" value={shootingWhileMoving} onChange={setShootingWhileMoving} /><Toggle label="UNDER DEFENSE" translation="pontua sob defesa" value={shootingUnderDefense} onChange={setShootingUnderDefense} /></div>
        </section>

        <section className="phase-card ratings-phase">
          <div className="phase-heading"><div><Shield /><span><strong>DEFESA & PILOTAGEM</strong><small>EVIDÊNCIA OBSERVADA</small></span></div></div>
          <Rating label="DEFESA" value={defense} onChange={setDefense} />
          <Rating label="RESISTÊNCIA À DEFESA" value={receivedDefense} onChange={setReceivedDefense} />
          <Rating label="HABILIDADE DO PILOTO" value={driverSkill} onChange={setDriverSkill} />
          <div className="scout-mini-counters"><Counter label="SEGUNDOS DEFENDENDO" value={counts.defenseSeconds} onChange={delta => dispatch({ key: 'defenseSeconds', delta: delta * 5 })} compact /><Counter label="CICLOS BLOQUEADOS" value={counts.blockedCycles} onChange={delta => dispatch({ key: 'blockedCycles', delta })} compact /><Counter label="ERROS FORÇADOS" value={counts.forcedErrors} onChange={delta => dispatch({ key: 'forcedErrors', delta })} compact /></div>
        </section>

        <section className="phase-card endgame-phase">
          <div className="phase-heading"><div><Trophy /><span><strong>ENDGAME & CONFIABILIDADE</strong><small>FIM DE JOGO E RISCO</small></span></div></div>
          <div className="tower-control"><span className="tower-label">TOWER / CLIMB <small>torre / escalada</small></span><div>{['None', 'Level1', 'Level2', 'Level3'].map((level, index) => <button type="button" key={level} className={tower === level ? 'selected' : ''} onClick={() => setTower(level)}>{index === 0 ? 'NENHUM' : `L${index}`}</button>)}</div></div>
          <Rating label="CONFIABILIDADE" value={reliability} onChange={setReliability} />
          <div className="binary-grid reliability-flags"><Toggle label="DISCONNECTED" translation="desconectou" value={disconnected} onChange={setDisconnected} danger /><Toggle label="MECHANICAL FAILURE" translation="falha mecânica" value={mechanicalFailure} onChange={setMechanicalFailure} danger /><Toggle label="DISABLED" translation="desabilitado" value={disabled} onChange={setDisabled} danger /></div>
          <div className="rating-pair"><Rating label="MOBILIDADE" value={mobility} onChange={setMobility} /><Rating label="MANOBRABILIDADE" value={maneuverability} onChange={setManeuverability} /></div>
        </section>

        <section className="phase-card evidence-phase">
          <div className="phase-heading"><div><Wrench /><span><strong>EVIDÊNCIAS PÓS-PARTIDA</strong><small>O QUE EXPLICA OS NÚMEROS</small></span></div></div>
          <div className="quick-tags">{[['FAST','rápido'],['GOOD SHOOTER','bom pontuador'],['GREAT DEFENSE','ótima defesa'],['CONSISTENT','consistente'],['UNRELIABLE','não confiável'],['GOOD DRIVER','bom piloto'],['DEFENSE RESISTANT','resiste à defesa']].map(([tag, translation]) => <button type="button" key={tag} className={tags.includes(tag) ? 'selected' : ''} onClick={() => toggleTag(tag)}>{tags.includes(tag) && <Check />} <span>{tag}<small>{translation}</small></span></button>)}</div>
          <div className="scout-notes-grid"><label>PONTOS FORTES<textarea value={strengths} onChange={event => setStrengths(event.target.value)} placeholder="Ex.: mantém ciclos rápidos sob defesa..." /></label><label>PONTOS FRACOS<textarea value={weaknesses} onChange={event => setWeaknesses(event.target.value)} placeholder="Ex.: perde precisão no lado esquerdo..." /></label><label>CONTEXTO / OBSERVAÇÃO<textarea value={comments} onChange={event => setComments(event.target.value)} placeholder="Registre o que aconteceu e por quê..." /></label></div>
        </section>

        <section className="phase-card penalty-phase">
          <div className="phase-heading"><div><Shield /><span><strong>PENALIDADES OBSERVADAS</strong><small>NÃO É RESULTADO OFICIAL</small></span></div></div>
          <Counter label="FOULS MENORES" value={counts.fouls} onChange={delta => dispatch({ key: 'fouls', delta })} compact />
          <Counter label="FOULS MAIORES" value={counts.majorFouls} onChange={delta => dispatch({ key: 'majorFouls', delta })} compact />
          <div className="binary-grid"><Toggle label="YELLOW CARD" translation="cartão amarelo" value={yellowCard} onChange={setYellowCard} danger /><Toggle label="RED CARD" translation="cartão vermelho" value={redCard} onChange={setRedCard} danger /></div>
        </section>
        </>}
      </div>

      <footer className="scout-footer">
        <div><span>CONTRIBUIÇÃO ESTIMADA</span><strong>{estimate}</strong><small>SCOUTED • NÃO OFICIAL</small></div>
        {save.error && <p className="form-error">{save.error.message}</p>}
        <Button onClick={submit} disabled={save.isPending || (customMode && !customForm.data?.isPublished)}>{saved ? <Check /> : <Save />}{save.isPending ? 'SALVANDO...' : saved ? 'RELATÓRIO SALVO' : customMode ? 'SALVAR SCOUT 2027' : 'SALVAR SCOUT REPORT'}</Button>
      </footer>
    </main>
  );
}

const phaseOrder: ScoutPhase[] = ['Autonomous', 'Teleop', 'Defense', 'Endgame', 'Reliability', 'Notes'];
const phaseMeta: Record<ScoutPhase, { label: string; translation: string; icon: typeof Target }> = {
  Autonomous: { label: 'AUTÔNOMO', translation: 'período autônomo', icon: Target },
  Teleop: { label: 'TELEOPERADO', translation: 'controle dos pilotos', icon: Signal },
  Defense: { label: 'DEFESA', translation: 'impacto no adversário', icon: Shield },
  Endgame: { label: 'FIM DE JOGO', translation: 'ações finais', icon: Trophy },
  Reliability: { label: 'CONFIABILIDADE', translation: 'falhas e robustez', icon: Wrench },
  Notes: { label: 'OBSERVAÇÕES', translation: 'contexto e evidências', icon: ClipboardList },
};

function CustomScoutForm({ formName, published, fields, values, onChange }: {
  formName: string; published: boolean; fields: ScoutFormField[]; values: Record<string, number | boolean | string>;
  onChange: (fieldId: string, value: number | boolean | string) => void;
}) {
  const groups = phaseOrder.map(phase => ({ phase, fields: fields.filter(field => field.phase === phase).sort((a, b) => a.order - b.order) })).filter(group => group.fields.length);
  return <>
    <section className="custom-form-banner"><span>FORMULÁRIO CONFIGURÁVEL • 2027</span><strong>{formName}</strong><small>{published ? `${fields.length} itens ativos para esta temporada` : 'O formulário está como rascunho nas configurações.'}</small></section>
    {!published ? <section className="custom-form-unpublished"><Wrench /><strong>Publique o formulário 2027 em Configurações antes de iniciar o Scout.</strong><Link href="/settings/scout-form">ABRIR CONSTRUTOR</Link></section> : groups.map(group => {
      const meta = phaseMeta[group.phase];
      const Icon = meta.icon;
      return <section className="phase-card custom-form-phase" key={group.phase}>
        <div className="phase-heading"><div><Icon /><span><strong>{meta.label}</strong><small>{meta.translation}</small></span></div><span className="phase-status"><i /> 2027</span></div>
        {group.fields.map(field => <DynamicScoutField key={field.id} field={field} value={values[field.id]} onChange={value => onChange(field.id, value)} />)}
      </section>;
    })}
  </>;
}

function DynamicScoutField({ field, value, onChange }: { field: ScoutFormField; value: number | boolean | string | undefined; onChange: (value: number | boolean | string) => void }) {
  const label = `${field.label}${field.required ? ' *' : ''}`;
  if (field.type === 'Toggle') return <Toggle label={label} translation={field.translation} value={typeof value === 'boolean' ? value : false} onChange={onChange} />;
  if (field.type === 'Rating') return <div className="dynamic-field"><label>{label}<small>{field.translation || 'avaliação de 1 a 5'}</small></label><Rating label="NOTA" value={typeof value === 'number' ? value : 3} onChange={onChange} /></div>;
  if (field.type === 'Text') return <label className="dynamic-text-field"><span>{label}<small>{field.translation}</small></span><textarea value={typeof value === 'string' ? value : ''} onChange={event => onChange(event.target.value)} placeholder="Registre o que aconteceu e por quê..." /></label>;
  const number = typeof value === 'number' ? value : 0;
  return <div className="scout-counter dynamic-counter"><label>{label}<small>{field.translation}</small></label><div><button type="button" aria-label={`Diminuir ${field.label}`} onClick={() => onChange(Math.max(0, number - 1))}><Minus /></button><strong>{number}</strong>{field.unit && <small>{field.unit}</small>}<button type="button" aria-label={`Aumentar ${field.label}`} onClick={() => onChange(number + 1)}><Plus /></button></div></div>;
}

function Counter({ label, value, onChange, accent, compact }: { label: string; value: number; onChange: (delta: number) => void; accent?: boolean; compact?: boolean }) {
  return <div className={`scout-counter ${accent ? 'accent' : ''} ${compact ? 'compact' : ''}`}><label>{label}</label><div><button type="button" aria-label={`Diminuir ${label}`} onClick={() => onChange(-1)}><Minus /></button><strong>{value}</strong><button type="button" aria-label={`Aumentar ${label}`} onClick={() => onChange(1)}><Plus /></button></div></div>;
}
function Rating({ label, value, onChange }: { label: string; value: number; onChange: (value: number) => void }) {
  const labels = ['MUITO RUIM', 'RUIM', 'NORMAL', 'ALTA', 'ALTÍSSIMA'];
  return <div className="rating-control"><label>{label}<span>{labels[value - 1]}</span></label><div>{[1,2,3,4,5].map(rate => <button type="button" key={rate} className={value === rate ? 'selected' : ''} onClick={() => onChange(rate)}>{rate}</button>)}</div></div>;
}
function Toggle({ label, translation, value, onChange, danger = false }: { label: string; translation?: string; value: boolean; onChange: (value: boolean) => void; danger?: boolean }) {
  return <button type="button" className={`scout-toggle ${value ? 'selected' : ''} ${danger ? 'danger' : ''}`} onClick={() => onChange(!value)}><span>{label}{translation && <small>{translation}</small>}</span><i>{value ? 'SIM' : 'NÃO'}</i></button>;
}
