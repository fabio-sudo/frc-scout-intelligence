'use client';

import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Calculator, CheckCircle2, Save, SlidersHorizontal } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { ErrorPanel, LoadingPanel, ProductShell } from '@/components/frc/ProductShell';
import { api } from '@/lib/api';
import type { ScoringSettings } from '@/lib/types';

const labels: Record<keyof Pick<ScoringSettings, 'offense' | 'auto' | 'endgame' | 'defense' | 'reliability' | 'consistency'>, string> = { offense: 'Ofensiva', auto: 'Autônomo', endgame: 'Endgame', defense: 'Defesa', reliability: 'Confiabilidade', consistency: 'Consistência' };
export default function ScoringPage() {
  const query = useQuery({ queryKey: ['scoring'], queryFn: api.scoring });
  if (query.isError) return <ProductShell title="Modelo de pontuação"><ErrorPanel error={query.error} /></ProductShell>;
  if (query.isPending || !query.data) return <ProductShell title="Modelo de pontuação"><LoadingPanel /></ProductShell>;
  return <ScoringEditor initial={query.data} />;
}

function ScoringEditor({ initial }: { initial: ScoringSettings }) {
  const client = useQueryClient();
  const [form, setForm] = useState(initial);
  const save = useMutation({ mutationFn: api.updateScoring, onSuccess: data => { setForm(data); client.setQueryData(['scoring'], data); } });
  const keys = Object.keys(labels) as (keyof typeof labels)[];
  const total = keys.reduce((sum, key) => sum + form[key], 0);
  return <ProductShell title="Modelo de pontuação" eyebrow="CONFIGURAÇÕES • ANALYTICS ENGINE"><section className="scoring-layout"><div className="scoring-editor"><div className="editor-heading"><div><p className="section-kicker">PESOS CONFIGURÁVEIS</p><h2>Overall Scout Score</h2></div><SlidersHorizontal /></div>{keys.map(key => <label className="weight-row" key={key}><span>{labels[key]}<small>{Math.round(form[key] * 100)}%</small></span><input type="range" min="0" max="100" step="5" value={form[key] * 100} onChange={e => setForm({ ...form, [key]: Number(e.target.value) / 100 })} /></label>)}<div className={`weight-total ${Math.abs(total - 1) < .001 ? 'valid' : ''}`}><span>{Math.abs(total - 1) < .001 ? <CheckCircle2 /> : <Calculator />}SOMA DOS PESOS</span><strong>{Math.round(total * 100)}%</strong></div>{save.error && <p className="form-error">{save.error.message}</p>}{save.isSuccess && <p className="form-success">Pesos atualizados.</p>}<Button disabled={Math.abs(total - 1) >= .001 || save.isPending} onClick={() => save.mutate(form)}><Save />SALVAR MODELO</Button></div><aside className="formula-preview"><p className="section-kicker">FÓRMULA TRANSPARENTE</p><h2>Como o score é calculado?</h2><div className="formula-score">87.4</div>{keys.map(key => <div key={key}><span>{labels[key]}</span><i style={{ width: `${form[key] * 100}%` }} /><strong>{Math.round(form[key] * 100)}%</strong></div>)}<p>Os componentes são normalizados de 0 a 100 e multiplicados pelos pesos ao lado. Nenhuma previsão é apresentada como resultado oficial.</p></aside></section></ProductShell>;
}
