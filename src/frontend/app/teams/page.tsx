'use client';

import { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Bot, Globe2, MapPin, Plus, Search, Trash2, Users } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { ErrorPanel, LoadingPanel, ProductShell } from '@/components/frc/ProductShell';
import { api, currentUser } from '@/lib/api';
import { useSeason } from '@/lib/season';
import { SeasonSelector } from '@/components/frc/SeasonSelector';
import type { Team } from '@/lib/types';

const emptyTeam = { teamNumber: '', name: '', nickname: '', city: '', state: '', country: 'Brasil' };

export default function TeamsPage() {
  const client = useQueryClient();
  const canManage = currentUser()?.role === 'ADMIN';
  const { season, setSeason } = useSeason();
  const [search, setSearch] = useState('');
  const [creating, setCreating] = useState(false);
  const [form, setForm] = useState(emptyTeam);
  const [message, setMessage] = useState('');
  const teams = useQuery({ queryKey: ['teams', season], queryFn: () => api.teams(season) });
  const create = useMutation({
    mutationFn: api.createTeam,
    onSuccess: () => { void client.invalidateQueries({ queryKey: ['indicators'] }); void client.invalidateQueries({ queryKey: ['teams', season] }); setCreating(false); setForm(emptyTeam); setMessage('Equipe cadastrada com sucesso.'); },
    onError: error => setMessage(error.message),
  });
  const remove = useMutation({ mutationFn: (id: string) => api.deleteTeam(id, season), onSuccess: () => {
    void client.invalidateQueries({ queryKey: ['teams'] });
    void client.invalidateQueries({ queryKey: ['indicators'] });
    void client.invalidateQueries({ queryKey: ['alliance-fit'] });
  } });
  const filtered = useMemo(() => (teams.data ?? []).filter(team =>
    `${team.teamNumber} ${team.name} ${team.nickname} ${team.city}`.toLowerCase().includes(search.toLowerCase())), [teams.data, search]);

  function submit(event: React.SyntheticEvent<HTMLFormElement, SubmitEvent>) {
    event.preventDefault();
    setMessage('');
    create.mutate({ ...form, teamNumber: Number(form.teamNumber), season });
  }

  return (
    <ProductShell title="Equipes" eyebrow="COMPETIÇÃO • BASE DE ROBÔS" actions={canManage ? <Button onClick={() => setCreating(!creating)}><Plus /> NOVA EQUIPE</Button> : null}>
      <section className="toolbar-panel">
        <label className="data-search" htmlFor="team-search"><Search size={17} /><span className="sr-only">Pesquisar equipes</span><Input id="team-search" placeholder="Número, nome ou cidade..." value={search} onChange={e => setSearch(e.target.value)} /></label>
        <SeasonSelector value={season} onChange={next => { setSeason(next); setCreating(false); setForm(emptyTeam); setMessage(''); remove.reset(); }} />
        <div className="toolbar-stat"><Users size={16} /><span><strong>{teams.data?.length ?? 0}</strong> equipes em {season}</span></div>
      </section>

      {remove.error && <p className="form-error" role="alert">{remove.error.message}</p>}
      {remove.isSuccess && <output className="form-success">Equipe removida desta temporada.</output>}

      {creating && (
        <form className="editor-panel" onSubmit={submit}>
          <div className="editor-heading"><div><p className="section-kicker">NOVO REGISTRO</p><h2>Cadastrar equipe FRC</h2></div><span>Temporada {season}</span></div>
          <div className="form-grid">
            <label htmlFor="team-number">NÚMERO<Input id="team-number" inputMode="numeric" value={form.teamNumber} onChange={e => setForm({ ...form, teamNumber: e.target.value })} placeholder="9460" required /></label>
            <label htmlFor="team-name">NOME OFICIAL<Input id="team-name" value={form.name} onChange={e => setForm({ ...form, name: e.target.value })} placeholder="Steel Bulls Robotics" required /></label>
            <label htmlFor="team-nickname">APELIDO<Input id="team-nickname" value={form.nickname} onChange={e => setForm({ ...form, nickname: e.target.value })} placeholder="Steel Bulls" /></label>
            <label htmlFor="team-city">CIDADE<Input id="team-city" value={form.city} onChange={e => setForm({ ...form, city: e.target.value })} placeholder="Sertãozinho" /></label>
            <label htmlFor="team-state">ESTADO<Input id="team-state" value={form.state} onChange={e => setForm({ ...form, state: e.target.value.toUpperCase().slice(0, 2) })} placeholder="SP" /></label>
            <label htmlFor="team-country">PAÍS<Input id="team-country" value={form.country} onChange={e => setForm({ ...form, country: e.target.value })} /></label>
          </div>
          <div className="editor-actions"><Button type="button" variant="outline" onClick={() => setCreating(false)}>CANCELAR</Button><Button type="submit" disabled={create.isPending}>{create.isPending ? 'SALVANDO...' : 'SALVAR EQUIPE'}</Button></div>
          {message && <p className={create.isError ? 'form-error inline-message' : 'form-success'}>{message}</p>}
        </form>
      )}

      {teams.isPending ? <LoadingPanel label="Sincronizando equipes..." /> : teams.isError ? <ErrorPanel error={teams.error} /> : (
        <>
          <div className="team-grid">
            {filtered.map((team: Team) => (
              <article className="team-card" key={team.id}>
                <div className="team-card-top"><div className="robot-glyph"><Bot size={23} /></div><span>FRC • {team.season}</span>{canManage && <button disabled={remove.isPending} aria-label={`Excluir equipe ${team.teamNumber}`} onClick={() => confirm(`Remover a equipe #${team.teamNumber} da temporada ${season}? A avaliação desta temporada também será removida. Equipes usadas em partidas ou Pit precisam ter esses vínculos removidos primeiro.`) && remove.mutate(team.id)}><Trash2 size={15} /></button>}</div>
                <strong>#{team.teamNumber}</strong>
                <h2><a href={`/analytics/team/${team.teamNumber}?season=${season}`}>{team.nickname || team.name}</a></h2>
                <p><MapPin size={14} /> {team.city || 'Cidade não informada'}{team.state ? ` — ${team.state}` : ''}</p>
                <p><Globe2 size={14} /> {team.country}</p>
                <div className="team-card-footer"><a href={`/analytics/team/${team.teamNumber}?season=${season}`}>VER GRÁFICOS</a><a href={`/indicators?team=${team.teamNumber}&season=${season}`}>AVALIAR EQUIPE</a></div>
              </article>
            ))}
          </div>
          {filtered.length === 0 && <div className="state-panel"><Search size={23} /><p>Nenhuma equipe encontrada.</p></div>}
        </>
      )}
    </ProductShell>
  );
}
