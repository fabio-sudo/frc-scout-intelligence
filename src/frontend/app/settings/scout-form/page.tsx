'use client';

import { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowDown, ArrowUp, Check, ClipboardList, Eye, Plus, Save, Trash2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { ErrorPanel, LoadingPanel, ProductShell } from '@/components/frc/ProductShell';
import { api } from '@/lib/api';
import type { ScoutFieldType, ScoutFormDefinition, ScoutFormField, ScoutPhase } from '@/lib/types';
import { useSeason } from '@/lib/season';
import { SeasonSelector } from '@/components/frc/SeasonSelector';
import { isStandard } from '@/lib/scout-analysis';

const phaseLabels: Record<ScoutPhase, string> = {
  Autonomous: 'Autônomo', Teleop: 'Teleoperado', Defense: 'Defesa', Endgame: 'Fim de jogo', Reliability: 'Confiabilidade', Notes: 'Observações',
};
const typeLabels: Record<ScoutFieldType, string> = {
  Counter: 'Contador +/−', Toggle: 'Sim / Não', Rating: 'Nota de 1 a 5', Text: 'Texto livre',
};

function newField(order: number): ScoutFormField {
  return { id: crypto.randomUUID().replaceAll('-', ''), phase: 'Teleop', type: 'Counter', label: 'Novo item', translation: '', unit: 'un.', required: false, order };
}

export default function ScoutFormBuilderPage() {
  const { season, setSeason } = useSeason();
  return <ProductShell title={`Formulário Scout ${season}`} actions={<SeasonSelector value={season} onChange={setSeason} />}><ScoutFormBuilder key={season} season={season} /></ProductShell>;
}

function ScoutFormBuilder({ season }: { season: number }) {
  const client = useQueryClient();
  const query = useQuery({ queryKey: ['scout-form', season], queryFn: () => api.scoutForm(season) });
  const [draft, setForm] = useState<ScoutFormDefinition | null>(null);
  const form = useMemo(() => draft ?? (query.data ? { ...query.data, fields: [...query.data.fields].sort((a, b) => a.order - b.order) } : null), [draft, query.data]);
  const save = useMutation({
    mutationFn: (draft: ScoutFormDefinition) => api.updateScoutForm(season, draft),
    onSuccess: saved => { setForm(saved); client.setQueryData(['scout-form', season], saved); },
  });
  const grouped = useMemo(() => Object.entries(phaseLabels).map(([phase, label]) => ({ phase: phase as ScoutPhase, label, fields: form?.fields.filter(field => field.phase === phase) ?? [] })).filter(group => group.fields.length), [form]);

  if (query.isError) return <ErrorPanel error={query.error} />;
  if (query.isPending || !form) return <LoadingPanel label="Carregando construtor..." />;

  function updateField(id: string, changes: Partial<ScoutFormField>) {
    setForm({ ...form!, fields: form!.fields.map(field => field.id === id ? { ...field, ...changes,
      id: changes.type && changes.type !== field.type ? crypto.randomUUID().replaceAll('-', '') : field.id,
    } : field) });
    save.reset();
  }
  function move(index: number, direction: -1 | 1) {
    if (!form) return;
    const target = index + direction;
    if (target < 0 || target >= form.fields.length) return;
    const fields = [...form.fields];
    [fields[index], fields[target]] = [fields[target], fields[index]];
    setForm({ ...form, fields });
    save.reset();
  }
  function remove(id: string) {
    if (!form) return;
    if (form.fields.length === 1) return;
    setForm({ ...form, fields: form.fields.filter(field => field.id !== id) });
    save.reset();
  }

  return <>
    <section className="builder-intro">
      <div><p className="section-kicker"><ClipboardList /> CRITÉRIOS DE SCOUTING</p><h2>Critérios comuns prontos. Acrescente os desafios de {season}.</h2><p>A avaliação padrão fica disponível para todos os robôs. Cadastre abaixo os itens específicos desta temporada.</p></div>
      <label className="publish-switch" aria-label="Ativar itens da temporada"><input type="checkbox" checked={form.isPublished} onChange={event => setForm({ ...form, isPublished: event.target.checked })} /><span><strong>{form.isPublished ? 'ITENS DA TEMPORADA ATIVOS' : 'ITENS EM RASCUNHO'}</strong><small>A avaliação padrão continua disponível.</small></span></label>
    </section>

    <div className="scout-form-workspace">
      <section className="field-builder">
        <header><label htmlFor="scout-form-name">NOME DO MODELO<Input id="scout-form-name" value={form.name} onChange={event => setForm({ ...form, name: event.target.value })} /></label><span><strong>{form.fields.length}</strong> itens</span></header>
        <div className="field-list">
          {form.fields.filter(isStandard).map(field => <div className="standard-field-summary" key={field.id}><strong>{field.label}</strong><span>{field.type === 'Rating' ? 'Baixo → Altíssimo' : typeLabels[field.type]} · padrão</span></div>)}
          {form.fields.map((field, index) => isStandard(field) ? null : <article className="field-editor-row" key={field.id}>
            <div className="field-order"><button type="button" aria-label="Mover item para cima" disabled={index === 0} onClick={() => move(index, -1)}><ArrowUp /></button><b>{index + 1}</b><button type="button" aria-label="Mover item para baixo" disabled={index === form.fields.length - 1} onClick={() => move(index, 1)}><ArrowDown /></button></div>
            <div className="field-core"><label htmlFor={`${field.id}-label`}>NOME DO ITEM<Input id={`${field.id}-label`} value={field.label} onChange={event => updateField(field.id, { label: event.target.value })} /></label><label htmlFor={`${field.id}-translation`}>TRADUÇÃO / AJUDA<Input id={`${field.id}-translation`} value={field.translation} onChange={event => updateField(field.id, { translation: event.target.value })} placeholder="explicação curta em português" /></label></div>
            <div className="field-options"><label htmlFor={`${field.id}-phase`}>FASE<select id={`${field.id}-phase`} value={field.phase} onChange={event => updateField(field.id, { phase: event.target.value as ScoutPhase })}>{Object.entries(phaseLabels).map(([value, label]) => <option key={value} value={value}>{label}</option>)}</select></label><label htmlFor={`${field.id}-type`}>TIPO DE RESPOSTA<select id={`${field.id}-type`} value={field.type} onChange={event => updateField(field.id, { type: event.target.value as ScoutFieldType })}>{Object.entries(typeLabels).map(([value, label]) => <option key={value} value={value}>{label}</option>)}</select></label><label htmlFor={`${field.id}-unit`}>UNIDADE<Input id={`${field.id}-unit`} value={field.unit} onChange={event => updateField(field.id, { unit: event.target.value })} disabled={field.type === 'Toggle' || field.type === 'Text'} /></label></div>
            <label className="field-required" htmlFor={`${field.id}-required`}><input id={`${field.id}-required`} type="checkbox" checked={field.required} onChange={event => updateField(field.id, { required: event.target.checked })} /><span>OBRIGATÓRIO<small>impede salvar sem resposta</small></span></label>
            <button type="button" className="field-remove" aria-label={`Excluir ${field.label}`} disabled={form.fields.length === 1} onClick={() => remove(field.id)}><Trash2 /></button>
          </article>)}
        </div>
        <div className="builder-actions"><Button type="button" variant="outline" onClick={() => setForm({ ...form, fields: [...form.fields, newField(form.fields.length * 10 + 10)] })}><Plus /> ADICIONAR ITEM</Button><Button type="button" disabled={!form.name.trim() || form.fields.some(field => !field.label.trim()) || save.isPending} onClick={() => save.mutate(form)}><Save />{save.isPending ? 'SALVANDO...' : `SALVAR FORMULÁRIO ${season}`}</Button></div>
        {save.error && <p className="form-error">{save.error.message}</p>}{save.isSuccess && <p className="form-success"><Check /> Formulário salvo para a temporada {season}.</p>}
      </section>

      <aside className="form-preview">
        <header><Eye /><span><strong>PRÉ-VISUALIZAÇÃO</strong><small>como o Scout verá os itens</small></span></header>
        {grouped.map(group => <section key={group.phase}><h3>{group.label}</h3>{group.fields.map(field => <div className="preview-field" key={field.id}><span><strong>{field.label}{field.required && <i>*</i>}</strong><small>{field.translation || typeLabels[field.type]}</small></span><PreviewControl field={field} /></div>)}</section>)}
      </aside>
    </div>
  </>;
}

function PreviewControl({ field }: { field: ScoutFormField }) {
  if (field.type === 'Toggle') return <div className="preview-toggle">NÃO</div>;
  if (field.type === 'Rating') return <div className="preview-rating">1 2 <b>3</b> 4 5</div>;
  if (field.type === 'Text') return <div className="preview-text">Escrever observação...</div>;
  return <div className="preview-counter"><b>−</b><strong>0</strong><b>+</b><small>{field.unit}</small></div>;
}
