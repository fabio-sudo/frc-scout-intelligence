'use client';

import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Bar, BarChart, CartesianGrid, Line, LineChart, PolarAngleAxis, PolarGrid, PolarRadiusAxis, Radar, RadarChart, XAxis, YAxis } from 'recharts';
import { ChartContainer, ChartTooltip, ChartTooltipContent } from '@/components/ui/chart';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { ErrorPanel, LoadingPanel, ProductShell } from './ProductShell';
import { AnalyticsNav } from './AnalyticsNav';
import { EventSelector } from './EventSelector';
import { SeasonSelector } from './SeasonSelector';
import { api } from '@/lib/api';
import { useSeason } from '@/lib/season';
import { compareMatches, fieldCatalog, isStandard, matchSeries, mean, numericValue } from '@/lib/scout-analysis';
import type { MatchRecord, PitScoutReport, ScoutFormField, ScoutReport, Team, TeamSeasonIndicators } from '@/lib/types';

export default function RobotAnalysisView({ teamNumber }: { teamNumber?: number }) {
  const { season, setSeason } = useSeason();
  return <ProductShell title={teamNumber ? `Análise do robô #${teamNumber}` : 'Análise geral dos robôs'} actions={<SeasonSelector value={season} onChange={setSeason} />}>
    <AnalyticsNav active={teamNumber ? 'Equipe' : 'Geral'} /><AnalysisWorkspace key={`${season}-${teamNumber}`} season={season} teamNumber={teamNumber} />
  </ProductShell>;
}

function AnalysisWorkspace({ season, teamNumber }: { season: number; teamNumber?: number }) {
  const [selectedEvent, setEvent] = useState(() => typeof window === 'undefined' ? '' : new URLSearchParams(window.location.search).get('eventId') ?? localStorage.getItem('frc-active-event-id') ?? '');
  const events = useQuery({ queryKey: ['events', season], queryFn: () => api.events(season) });
  const teams = useQuery({ queryKey: ['teams', season], queryFn: () => api.teams(season) });
  const eventId = events.data?.find(event => event.id === selectedEvent)?.id ?? events.data?.[0]?.id ?? '';
  const reports = useQuery({ queryKey: ['scout-reports', eventId], queryFn: () => api.scoutReports(eventId), enabled: Boolean(eventId) });
  const pits = useQuery({ queryKey: ['pit-reports', eventId], queryFn: () => api.pitReports(eventId), enabled: Boolean(eventId) });
  const matches = useQuery({ queryKey: ['matches', eventId], queryFn: () => api.matches(eventId), enabled: Boolean(eventId) });
  const form = useQuery({ queryKey: ['scout-form', season], queryFn: () => api.scoutForm(season) });
  const indicators = useQuery({ queryKey: ['indicators', season], queryFn: () => api.indicators(season) });
  if (teams.error || events.error) return <ErrorPanel error={(teams.error ?? events.error)!} />;
  if (!teams.data || !events.data) return <LoadingPanel label="Carregando equipes e eventos..." />;
  const team = teams.data.find(team => team.teamNumber === teamNumber);
  if (teamNumber && !team) return <Empty text="Equipe não cadastrada nesta temporada." href={`/teams?season=${season}`} action="Ver equipes" />;
  const teamReports = (reports.data ?? []).filter(report => !team || report.teamId === team.id);
  const teamPits = (pits.data ?? []).filter(pit => !team || pit.teamId === team.id);
  const profiles = (indicators.data ?? []).filter(profile => profile.isAssessed && (!team || profile.teamNumber === team.teamNumber));
  const fields = fieldCatalog(form.data?.fields ?? [], teamReports);
  const matchError = reports.error ?? matches.error ?? form.error;
  const loadingMatches = Boolean(eventId) && (reports.isPending || matches.isPending || form.isPending);
  return <div className="robot-analysis">
    {team && <h2>{team.nickname || team.name}</h2>}
    {events.data.length > 0 ? <EventSelector events={events.data} value={eventId} onChange={id => { setEvent(id); localStorage.setItem('frc-active-event-id', id); }} /> : <p>Nenhum evento nesta temporada. As avaliações individuais continuam disponíveis.</p>}
    <Tabs defaultValue={teamNumber ? (eventId ? 'matches' : 'individual') : 'general'}><TabsList className="analysis-tabs"><TabsTrigger value="matches">Partidas</TabsTrigger><TabsTrigger value="pit">Pit</TabsTrigger><TabsTrigger value="individual">Individual</TabsTrigger><TabsTrigger value="general">Geral · todos os robôs</TabsTrigger></TabsList>
      <TabsContent value="matches">{matchError ? <ErrorPanel error={matchError} /> : loadingMatches ? <LoadingPanel label="Carregando partidas..." /> : <MatchAnalysis reports={teamReports} matches={matches.data ?? []} fields={fields} team={team} teams={teams.data} season={season} eventId={eventId} />}</TabsContent>
      <TabsContent value="pit">{pits.error ? <ErrorPanel error={pits.error} /> : eventId && pits.isPending ? <LoadingPanel label="Carregando scouting de pit..." /> : <PitAnalysis reports={teamPits} teams={teams.data} />}</TabsContent>
      <TabsContent value="individual">
        {indicators.error ? <ErrorPanel error={indicators.error} /> : indicators.isPending ? <LoadingPanel label="Carregando avaliações individuais..." /> : <IndividualAnalysis profiles={profiles} season={season} teamNumber={teamNumber} />}
        {reports.error ? <ErrorPanel error={reports.error} /> : eventId && reports.isPending ? <LoadingPanel label="Carregando relatórios individuais..." /> : <ReportAnalysis reports={teamReports} matches={matches.data ?? []} fields={fields} teams={teams.data} />}
      </TabsContent>
      <TabsContent value="general">
        {matchError ? <ErrorPanel error={matchError} /> : loadingMatches ? <LoadingPanel label="Comparando os robôs..." /> : <GeneralAnalysis teams={teams.data} reports={reports.data ?? []} matches={matches.data ?? []} fields={fieldCatalog(form.data?.fields ?? [], reports.data ?? [])} season={season} eventId={eventId} />}
        {indicators.error ? <ErrorPanel error={indicators.error} /> : indicators.isPending ? <LoadingPanel label="Carregando avaliações..." /> : <IndividualAnalysis profiles={(indicators.data ?? []).filter(profile => profile.isAssessed)} season={season} />}
        {pits.error ? <ErrorPanel error={pits.error} /> : eventId && pits.isPending ? <LoadingPanel label="Carregando pit..." /> : <PitAnalysis reports={pits.data ?? []} teams={teams.data} compact />}
      </TabsContent>
    </Tabs>
  </div>;
}

function Empty({ text, href, action }: { text: string; href?: string; action?: string }) {
  return <div className="state-panel"><p>{text}</p>{href && <a href={href}>{action}</a>}</div>;
}

function Bars({ title, data, max, unit = '' }: { title: string; data: { name: string; value: number | null }[]; max?: number; unit?: string }) {
  const observed = data.filter((row): row is { name: string; value: number } => row.value !== null);
  return <section className="chart-panel"><div className="chart-heading"><h2>{title}</h2></div>{!observed.length ? <p className="analysis-note">Sem valores observados para este gráfico.</p> : <ChartContainer config={{ value: { label: unit || 'Nota', color: '#35d0e2' } }} className="data-chart" style={{ height: Math.max(240, observed.length * 38 + 45), minWidth: 0 }}>
    <BarChart data={observed} layout="vertical" margin={{ left: 8, right: 28 }} accessibilityLayer><CartesianGrid horizontal={false} stroke="#26313d" /><YAxis dataKey="name" type="category" width={140} tick={{ fontSize: 12 }} /><XAxis type="number" domain={[0, max ?? 'auto']} /><ChartTooltip content={<ChartTooltipContent />} /><Bar dataKey="value" fill="#35d0e2" radius={[0, 4, 4, 0]} isAnimationActive={false} /></BarChart>
  </ChartContainer>}</section>;
}

type MatchProps = { reports: ScoutReport[]; matches: MatchRecord[]; fields: ScoutFormField[]; team?: Team; teams: Team[]; season: number; eventId: string };
function MatchAnalysis({ reports, matches, fields, team, teams, season, eventId }: MatchProps) {
  const [metricId, setMetric] = useState('standard-scoring');
  const numeric = fields.filter(field => field.type === 'Rating' || field.type === 'Counter');
  const metric = numeric.find(field => field.id === metricId) ?? numeric[0];
  const series = metric ? matchSeries(reports, matches, metric.id) : [];
  const latest = series.at(-1); const previous = series.at(-2);
  const delta = latest?.value != null && previous?.value != null ? latest.value - previous.value : null;
  const radar = fields.filter(field => isStandard(field) && field.type === 'Rating').map(field => ({ name: field.label.replace(' / Trabalho em equipe', ''), value: mean(matchSeries(reports, matches, field.id).map(row => row.value).filter((value): value is number => value !== null)) }));
  const observedRadar = radar.filter((row): row is { name: string; value: number } => row.value !== null);
  if (!reports.length) return <Empty text="Sem scouting de partidas neste evento. Consulte Pit ou Individual para ver as outras avaliações." href="/matches" action="Lançar scouting de uma partida" />;
  if (!team) return <GeneralAnalysis teams={teams} reports={reports} matches={matches} fields={fields} season={season} eventId={eventId} />;
  return <><p className="analysis-note">{new Set(reports.map(report => report.matchId)).size} partidas · {reports.length} relatórios. Vários scouts na mesma partida são consolidados pela média. Não observado não vira zero.</p>
    <div className="analytics-grid"><Bars title="Perfil observado · média por critério (1–5)" data={radar} max={5} />
      <section className="chart-panel"><div className="chart-heading"><h2>Radar do robô</h2></div>{observedRadar.length >= 3 ? <ChartContainer config={{ value: { label: 'Nota', color: '#35d0e2' } }} className="data-chart" style={{ height: 420 }}><RadarChart data={observedRadar} outerRadius="65%"><PolarGrid stroke="#475569" /><PolarAngleAxis dataKey="name" tick={{ fontSize: 11, fill: '#b9c8d8' }} /><PolarRadiusAxis domain={[0, 5]} tickCount={6} /><ChartTooltip content={<ChartTooltipContent />} /><Radar dataKey="value" stroke="#35d0e2" fill="#35d0e2" fillOpacity={0.2} isAnimationActive={false} /></RadarChart></ChartContainer> : <p className="analysis-note">O radar aparece com pelo menos três critérios avaliados. As notas disponíveis aparecem nas barras ao lado.</p>}<p className="analysis-note">Em Penalidades, maior significa mais faltas (pior).</p></section>
      <section className="chart-panel wide"><div className="chart-heading"><h2>Evolução por partida</h2><label>Critério <select value={metric?.id ?? ''} onChange={event => setMetric(event.target.value)}>{numeric.map(field => <option key={field.id} value={field.id}>{field.label}{field.unit ? ` (${field.unit})` : ''}</option>)}</select></label></div>
        <p className="analysis-note">Última: {latest?.name ?? '—'} · {display(latest?.value)} | Anterior: {previous?.name ?? '—'} · {display(previous?.value)} | Variação: {delta === null ? 'sem comparação' : delta === 0 ? 'manteve' : `${delta > 0 ? '+' : ''}${delta.toFixed(1)}`}{metric?.id === 'standard-penalties' || metric?.id.endsWith('-seconds') || metric?.id === 'standard-fouls' ? ' · menor é melhor' : ''}</p>
        {series.some(row => row.value !== null) ? <ChartContainer config={{ value: { label: metric?.label, color: '#35d0e2' } }} className="data-chart"><LineChart data={series} accessibilityLayer><CartesianGrid stroke="#26313d" /><XAxis dataKey="name" /><YAxis domain={metric?.type === 'Rating' ? [0, 5] : [0, 'auto']} /><ChartTooltip content={<ChartTooltipContent />} /><Line dataKey="value" stroke="#35d0e2" strokeWidth={3} dot={{ r: 5 }} connectNulls={false} isAnimationActive={false} /></LineChart></ChartContainer> : <p className="analysis-note">Este critério ainda não foi observado. Escolha outro critério ou registre uma avaliação.</p>}
      </section>
    </div><LegacyAnalysis reports={reports} /><ReportAnalysis reports={reports} matches={matches} fields={fields} teams={teams} />
  </>;
}

function GeneralAnalysis({ teams, reports, matches, fields, season, eventId }: MatchProps) {
  const [metricId, setMetric] = useState('standard-scoring');
  const numeric = fields.filter(field => field.type === 'Rating' || field.type === 'Counter');
  const field = numeric.find(field => field.id === metricId) ?? numeric[0];
  const rows = teams.map(team => { const own = reports.filter(report => report.teamId === team.id); return { team, reports: own.length, matches: new Set(own.map(report => report.matchId)).size, value: field ? mean(matchSeries(own, matches, field.id).map(row => row.value).filter((value): value is number => value !== null)) : null }; });
  if (!reports.length) return <Empty text="Ainda não há scouting de partidas para comparar. As avaliações individuais e de pit disponíveis aparecem abaixo." />;
  return <section className="general-analysis"><h2>Comparar todos os robôs · partidas do evento</h2><label>Critério <select value={field?.id ?? ''} onChange={event => setMetric(event.target.value)}>{numeric.map(field => <option key={field.id} value={field.id}>{field.label}{field.unit && ` (${field.unit})`}</option>)}</select></label><p className="analysis-note">Uma média por partida, depois uma média por robô. Penalidades e tempos: menor é melhor.</p>
    <Bars title={field?.label ?? 'Avaliações de partidas'} max={field?.type === 'Rating' ? 5 : undefined} unit={field?.unit} data={rows.map(row => ({ name: `#${row.team.teamNumber}`, value: row.value }))} />
    <div className="responsive-table"><table><thead><tr><th>Robô</th><th>Partidas</th><th>Relatórios</th><th>{field?.label ?? 'Avaliação'}</th></tr></thead><tbody>{rows.map(row => <tr key={row.team.id}><td><a href={`/analytics/team/${row.team.teamNumber}?season=${season}&eventId=${encodeURIComponent(eventId)}`}>#{row.team.teamNumber} · {row.team.nickname || row.team.name}</a></td><td>{row.matches}</td><td>{row.reports}</td><td>{display(row.value)}</td></tr>)}</tbody></table></div>
  </section>;
}

function PitAnalysis({ reports, teams, compact }: { reports: PitScoutReport[]; teams: Team[]; compact?: boolean }) {
  if (!reports.length) return <Empty text="Nenhum scouting de pit neste evento para esta seleção." href="/pit-scouting" action="Registrar scouting de pit" />;
  const name = (report: PitScoutReport) => `#${teams.find(team => team.id === report.teamId)?.teamNumber ?? report.teamId}`;
  return <section><h2>Scouting de pit · capacidades declaradas</h2><p className="analysis-note">Informações fornecidas no pit. Compare com o desempenho observado nas partidas.</p><div className="analytics-grid"><Bars title="Velocidade estimada (m/s)" unit="m/s" data={reports.map(report => ({ name: name(report), value: report.estimatedMaxSpeed }))} /><Bars title="Rotinas autônomas disponíveis" unit="rotinas" data={reports.map(report => ({ name: name(report), value: report.numberOfAutoRoutines }))} /></div>
    {!compact && reports.map(report => <article className="pit-analysis-card" key={report.id}><h3>{name(report)} · {report.robotName || 'Robô'}</h3><dl><dt>Locomoção</dt><dd>{report.drivetrain}</dd><dt>Função</dt><dd>{report.robotRole}</dd><dt>Autônomo disponível</dt><dd>{report.autonomousAvailable ? 'Sim' : 'Não'}</dd><dt>Endgame / torre</dt><dd>{report.towerCapability}</dd><dt>Estratégia</dt><dd>{report.preferredStrategy || 'Não informado'}</dd><dt>Pontos fortes</dt><dd>{report.strengths || 'Não informado'}</dd><dt>Pontos fracos</dt><dd>{report.weaknesses || 'Não informado'}</dd><dt>Observações</dt><dd>{report.notes || 'Não informado'}</dd></dl></article>)}
  </section>;
}

const profileMetrics = [['attack', 'Ataque'], ['defense', 'Defesa'], ['autonomous', 'Autônomo'], ['endgame', 'Endgame'], ['reliability', 'Confiabilidade'], ['driverSkill', 'Driver'], ['mobility', 'Locomoção'], ['consistency', 'Consistência']] as const;
function IndividualAnalysis({ profiles, season, teamNumber }: { profiles: TeamSeasonIndicators[]; season: number; teamNumber?: number }) {
  if (!profiles.length) return <Empty text="Nenhuma avaliação individual da temporada para esta seleção." href={`/indicators?season=${season}${teamNumber ? `&team=${teamNumber}` : ''}`} action="Avaliar equipe" />;
  return <section><h2>Avaliação individual · temporada {season}</h2><p className="analysis-note">Notas da avaliação da equipe (0–100), independentes das partidas e do pit.</p>{profiles.map(profile => <section key={profile.teamNumber}><Bars title={`#${profile.teamNumber} · avaliação da equipe`} max={100} data={profileMetrics.map(([key, name]) => ({ name, value: profile[key] }))} />{profile.notes && <p className="analysis-note">{profile.notes}</p>}<a href={`/indicators?team=${profile.teamNumber}&season=${season}`}>Abrir avaliação #{profile.teamNumber}</a></section>)}</section>;
}

function ReportAnalysis({ reports, matches, fields, teams }: { reports: ScoutReport[]; matches: MatchRecord[]; fields: ScoutFormField[]; teams: Team[] }) {
  const [selectedId, setReport] = useState('');
  const ordered = [...reports].sort((a, b) => {
    const left = matches.find(match => match.id === a.matchId); const right = matches.find(match => match.id === b.matchId);
    return (left && right ? compareMatches(right, left) : 0) || (b.updatedAt ?? '').localeCompare(a.updatedAt ?? '');
  });
  const selected = ordered.find(report => report.id === selectedId) ?? ordered[0];
  if (!selected) return null;
  const values = selected.customValues ?? [];
  const ratings = fields.filter(field => field.type === 'Rating').map(field => ({ name: field.label, value: numericValue(selected, field.id) }));
  const pieces = numericValue(selected, 'standard-pieces'); const attempts = numericValue(selected, 'standard-attempts');
  const autoSuccesses = numericValue(selected, 'standard-auto-successes'); const autoAttempts = numericValue(selected, 'standard-auto-attempts');
  return <section className="report-analysis"><h2>Scouting individual da partida</h2><label>Relatório <select value={selected.id ?? ''} onChange={event => setReport(event.target.value)}>{ordered.map((report, i) => <option key={report.id ?? i} value={report.id}>#{teams.find(team => team.id === report.teamId)?.teamNumber} · partida {matches.find(match => match.id === report.matchId)?.matchNumber ?? report.matchId} · observação {i + 1}{report.updatedAt ? ` · ${new Date(report.updatedAt).toLocaleString('pt-BR')}` : ''}</option>)}</select></label>
    <Bars title="Notas deste relatório (1–5)" data={ratings} max={5} />
    {attempts !== null && attempts > 0 && pieces !== null && <p className="analysis-note">Eficiência observada: {(pieces / attempts * 100).toFixed(1)}% · {pieces}/{attempts} tentativas convertidas.</p>}
    {autoAttempts !== null && autoAttempts > 0 && autoSuccesses !== null && <p className="analysis-note">Sucesso no autônomo: {(autoSuccesses / autoAttempts * 100).toFixed(1)}% · {autoSuccesses}/{autoAttempts} tentativas.</p>}
    <dl className="report-values">{values.filter(value => !fields.some(field => field.id === value.fieldId && field.type === 'Rating')).map(value => <div key={value.fieldId}><dt>{fields.find(field => field.id === value.fieldId)?.label ?? value.label ?? value.fieldId}</dt><dd>{value.numberValue ?? (value.booleanValue != null ? value.booleanValue ? 'Sim' : 'Não' : value.textValue)} {value.unit}</dd></div>)}</dl>
    {selected.notes.comments && <p className="analysis-note">{selected.notes.comments}</p>}<LegacyAnalysis reports={[selected]} />
  </section>;
}

function LegacyAnalysis({ reports }: { reports: ScoutReport[] }) {
  const detailed = reports.filter(report => report.hasDetailedPerformance !== false);
  if (!detailed.length) return null;
  return <section><h2>Registros detalhados anteriores · FUEL / TOWER</h2><Bars title="Médias observadas nos relatórios detalhados" unit="pontos" data={[
    { name: 'FUEL autônomo', value: mean(detailed.map(report => report.auto.fuelScored)) }, { name: 'FUEL teleoperado', value: mean(detailed.map(report => report.teleop.fuelScored)) },
    { name: 'Torre no autônomo', value: mean(detailed.map(report => report.auto.towerLevel1Success ? 15 : 0)) },
    { name: 'Torre no endgame', value: mean(detailed.map(report => ({ None: 0, Level1: 10, Level2: 20, Level3: 30 }[report.endGame.achievedLevel] ?? 0))) },
  ]} /></section>;
}

function display(value: number | null | undefined) { return value == null ? 'Não observado' : value.toFixed(1); }
