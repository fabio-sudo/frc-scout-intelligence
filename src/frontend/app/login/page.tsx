'use client';

import { useState } from 'react';
import { ArrowRight, Eye, EyeOff, LockKeyhole, Mail, ShieldCheck } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { api, saveSession } from '@/lib/api';

export default function LoginPage() {
  const [email, setEmail] = useState('admin@frc.local');
  const [password, setPassword] = useState('ChangeMe123!');
  const [show, setShow] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  async function submit(event: React.SyntheticEvent<HTMLFormElement, SubmitEvent>) {
    event.preventDefault();
    setBusy(true); setError('');
    try {
      const session = await api.login(email, password);
      saveSession(session);
      window.location.href = '/';
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Falha ao entrar.');
    } finally { setBusy(false); }
  }

  return (
    <main className="login-page">
      <section className="login-visual" aria-label="FRC Scout Intelligence">
        <div className="login-grid" />
        <div className="login-brand"><div className="brand-mark"><span /><span /><span /></div><div><strong>FRC SCOUT</strong><small>INTELLIGENCE</small></div></div>
        <div className="login-copy">
          <p><span /> REBUILT • TEMPORADA 2026</p>
          <h1>Transforme observações em <em>vantagem competitiva.</em></h1>
          <p>Scouting de campo, análises e estratégia de aliança em uma única central de inteligência.</p>
        </div>
        <div className="login-signal">
          <span>DATA PIPELINE</span><i /><i /><i /><strong>ONLINE</strong>
        </div>
      </section>
      <section className="login-form-side">
        <form className="login-card" onSubmit={submit}>
          <div className="login-icon"><LockKeyhole size={22} /></div>
          <p className="section-kicker">ACESSO SEGURO</p>
          <h2>Bem-vindo de volta</h2>
          <p>Entre com suas credenciais para acessar a central.</p>
          <label htmlFor="login-email">E-MAIL<div className="input-wrap"><Mail size={16} /><Input id="login-email" type="email" value={email} onChange={e => setEmail(e.target.value)} required /></div></label>
          <label htmlFor="login-password">SENHA<div className="input-wrap"><LockKeyhole size={16} /><Input id="login-password" type={show ? 'text' : 'password'} value={password} onChange={e => setPassword(e.target.value)} required /><button type="button" aria-label={show ? 'Ocultar senha' : 'Mostrar senha'} onClick={() => setShow(!show)}>{show ? <EyeOff size={16} /> : <Eye size={16} />}</button></div></label>
          {error && <div className="form-error" role="alert">{error}</div>}
          <Button type="submit" className="login-submit" size="lg" disabled={busy}>{busy ? 'AUTENTICANDO...' : 'ENTRAR NA CENTRAL'}<ArrowRight size={16} /></Button>
          <div className="demo-note"><ShieldCheck size={15} /><span><strong>Ambiente de demonstração</strong>Use as credenciais já preenchidas.</span></div>
        </form>
        <footer>FRC SCOUT INTELLIGENCE • ACESSO PROTEGIDO</footer>
      </section>
    </main>
  );
}
