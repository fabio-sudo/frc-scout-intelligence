'use client';

import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Button } from '@/components/ui/button';
import { api, currentUser } from '@/lib/api';
import { emptyReport, isStandard, numericValue, previousReport, ratingLabels } from '@/lib/scout-analysis';
import type { MatchRecord, ScoutFormDefinition, ScoutFormField, ScoutReport, Team } from '@/lib/types';
import { ErrorPanel, LoadingPanel } from './ProductShell';

export default function QuickScoutMode({ matchId, teamId, eventId }: { matchId: string; teamId: string; eventId: string }) {
  const match = useQuery({ queryKey: ['match', eventId, matchId], queryFn: () => api.match(matchId, eventId), enabled: Boolean(eventId) });
  const season = match.data?.season;
  const form = useQuery({ queryKey: ['scout-form', season], queryFn: () => api.scoutForm(season!), enabled: Boolean(season) });
  const teams = useQuery({ queryKey: ['teams', season], queryFn: () => api.teams(season!), enabled: Boolean(season) });
  const reports = useQuery({ queryKey: ['scout-reports', eventId, teamId], queryFn: () => api.scoutReports(eventId, teamId), enabled: Boolean(eventId) });
  const matches = useQuery({ queryKey: ['matches', eventId], queryFn: () => api.matches(eventId), enabled: Boolean(eventId) });
  const error = match.error ?? form.error ?? teams.error ?? reports.error ?? matches.error;
  if (!eventId) return <ErrorPanel error={new Error('Selecione uma partida de um evento para lançar o scouting.')} />;
  if (error) return <ErrorPanel error={error} />;
  if (!match.data || !form.data || !teams.data || !reports.data || !matches.data) return <LoadingPanel label="Carregando formulário e última partida..." />;
  const team = teams.data.find(team => team.id === teamId);
  if (!team) return <ErrorPanel error={new Error('Equipe não encontrada nesta temporada.')} />;
  return <QuickEditor key={`${eventId}-${matchId}-${teamId}`} match={match.data} team={team} form={form.data} reports={reports.data} matches={matches.data} />;
}

function QuickEditor({ match, team, form, reports, matches }: { match: MatchRecord; team: Team; form: ScoutFormDefinition; reports: ScoutReport[]; matches: MatchRecord[] }) {
  const client = useQueryClient();
  const scoutId = currentUser()?.id ?? '';
  const existing = reports.find(report => report.matchId === match.id && report.scoutUserId === scoutId);
  const [base, setBase] = useState(() => existing ?? emptyReport(match, team.id, scoutId));
  const [values, setValues] = useState<Record<string, number | boolean | string>>(() => Object.fromEntries((existing?.customValues ?? []).map(value => [value.fieldId, value.numberValue ?? value.booleanValue ?? value.textValue ?? ''])));
  const [comments, setComments] = useState(existing?.notes.comments ?? '');
  const [message, setMessage] = useState('');
  const last = previousReport(reports, matches, match, scoutId);
  const fields = form.fields.filter(field => form.isPublished || isStandard(field));
  const ratings = fields.filter(field => isStandard(field) && field.type === 'Rating');
  const extra = fields.filter(field => !ratings.includes(field));
  const completed = ratings.filter(field => typeof values[field.id] === 'number').length;
  const save = useMutation({ mutationFn: api.saveScoutReport, onSuccess: report => {
    setBase(report); setMessage('Scouting salvo. Esta partida ficará no histórico para a próxima comparação.');
    for (const key of ['scout-reports', 'analytics', 'ranking', 'team-analysis']) void client.invalidateQueries({ queryKey: [key] });
  } });
  function change(id: string, value: number | boolean | string | undefined) {
    setValues(current => { const next = { ...current }; if (value === undefined) delete next[id]; else next[id] = value; return next; });
    setMessage(''); save.reset();
  }
  function submit(event: React.SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    const missing = fields.find(field => field.required && (values[field.id] === undefined || (field.type === 'Text' && !String(values[field.id]).trim())));
    if (missing) { setMessage(`Preencha: ${missing.label}.`); return; }
    if (!Object.keys(values).length && !comments.trim() && !existing) { setMessage('Avalie pelo menos um item ou registre uma observação.'); return; }
    save.mutate({ ...base, notes: { ...base.notes, comments }, customValues: Object.entries(values).map(([fieldId, value]) => ({
      fieldId, numberValue: typeof value === 'number' ? value : null, booleanValue: typeof value === 'boolean' ? value : null, textValue: typeof value === 'string' ? value : '',
      label: fields.find(field => field.id === fieldId)?.label ?? base.customValues?.find(item => item.fieldId === fieldId)?.label,
      fieldType: fields.find(field => field.id === fieldId)?.type ?? base.customValues?.find(item => item.fieldId === fieldId)?.fieldType,
      unit: fields.find(field => field.id === fieldId)?.unit ?? base.customValues?.find(item => item.fieldId === fieldId)?.unit,
    })) });
  }
  return <main className="quick-scout-page">
    <header className="quick-header"><a href={`/matches/${match.id}?eventId=${encodeURIComponent(match.eventId)}`}>← Partida {match.matchNumber}</a><h1>#{team.teamNumber} · {team.nickname || team.name}</h1><a href={`/analytics/team/${team.teamNumber}?season=${match.season}&eventId=${encodeURIComponent(match.eventId)}`}>Ver análise</a></header>
    <form onSubmit={submit}>
      <fieldset disabled={save.isPending} className="quick-fieldset">
      <section className="quick-reference"><h2>Avaliação rápida</h2><p>Toque no nível observado. Itens em branco ficam como “Não observado”.</p>
        {last ? <><p>Referência: partida {last.match.matchNumber}{last.report.scoutUserId !== scoutId ? ' · observação de outro scout' : ''}. Compare as notas abaixo.</p><Button type="button" variant="outline" onClick={() => {
          setValues(current => ({ ...current, ...Object.fromEntries(ratings.flatMap(field => { const value = numericValue(last.report, field.id); return value === null ? [] : [[field.id, value]]; })) })); setMessage('Notas anteriores aplicadas. Revise o que mudou nesta partida.'); save.reset();
        }}>Manter notas da última partida</Button></> : <p>Primeira observação disponível deste robô no evento.</p>}
      </section>
      <div className="quick-ratings">{ratings.map(field => <QuickRating key={field.id} field={field} value={typeof values[field.id] === 'number' ? values[field.id] as number : undefined} previous={last ? numericValue(last.report, field.id) : null} onChange={value => change(field.id, value)} />)}</div>
      <details className="quick-details" open={extra.some(field => field.required) || undefined}><summary>Contagens, tempos e itens da temporada ({extra.length})</summary><div className="quick-extras">{extra.map(field => <ExtraField key={field.id} field={field} value={values[field.id]} onChange={value => change(field.id, value)} />)}</div></details>
      <label className="quick-comments">Observação da partida<textarea value={comments} onChange={event => { setComments(event.target.value); setMessage(''); save.reset(); }} placeholder="O que melhorou? Houve falha ou alguma estratégia importante?" /></label>
      </fieldset>
      <footer className="quick-save"><span>{completed}/{ratings.length} critérios avaliados</span><Button type="submit" disabled={save.isPending}>{save.isPending ? 'Salvando...' : base.id ? 'Salvar alterações' : 'Salvar scouting'}</Button></footer>
      {message && <output className="quick-message">{message}</output>}{save.error && <p role="alert" className="form-error">{save.error.message}</p>}
    </form>
  </main>;
}

export function QuickRating({ field, value, previous, onChange }: { field: ScoutFormField; value?: number; previous?: number | null; onChange: (value: number | undefined) => void }) {
  return <section className="quick-rating"><div><h3>{field.label}{field.required ? ' *' : ''}</h3>{field.importance ? <span aria-label={`Importância ${field.importance} de 5`} className="importance">{'★'.repeat(field.importance)}</span> : null}</div><p>{field.translation}</p>
    <fieldset className="quick-scale" aria-label={field.label}>{ratingLabels.map((label, i) => <button type="button" key={label} aria-pressed={value === i + 1} onClick={() => onChange(i + 1)}><b>{i + 1}</b>{label}</button>)}</fieldset>
    <div className="quick-rating-meta"><button type="button" onClick={() => onChange(undefined)} aria-pressed={value === undefined}>Não observado</button><span>{previous != null ? `Anterior: ${ratingLabels[previous - 1] ?? previous}${value != null ? value === previous ? ' · manteve' : (value > previous) !== (field.id === 'standard-penalties') ? ' · melhorou' : ' · caiu' : ''}` : 'Sem nota anterior'}</span></div>
  </section>;
}

function ExtraField({ field, value, onChange }: { field: ScoutFormField; value?: number | boolean | string; onChange: (value: number | boolean | string | undefined) => void }) {
  if (field.type === 'Rating') return <QuickRating field={field} value={typeof value === 'number' ? value : undefined} onChange={onChange} />;
  return <label className="quick-extra"><strong>{field.label}{field.required ? ' *' : ''} {field.unit && `(${field.unit})`}</strong><small>{field.translation}</small>
    {field.type === 'Toggle' ? <select value={value === undefined ? '' : String(value)} onChange={event => onChange(event.target.value === '' ? undefined : event.target.value === 'true')}><option value="">Não observado</option><option value="true">Sim</option><option value="false">Não</option></select>
      : field.type === 'Text' ? <input list={field.id === 'standard-drivetrain' ? 'drivetrains' : undefined} value={typeof value === 'string' ? value : ''} onChange={event => onChange(event.target.value || undefined)} />
      : <input type="number" min="0" step="any" inputMode="decimal" placeholder="Não observado" value={typeof value === 'number' ? value : ''} onChange={event => onChange(event.target.value === '' ? undefined : Number(event.target.value))} />}
    {field.id === 'standard-drivetrain' && <datalist id="drivetrains"><option value="Swerve">Swerve</option><option value="Tank">Tank</option><option value="Mecanum">Mecanum</option><option value="Outro">Outro</option></datalist>}
  </label>;
}
