'use client';

/* oxlint-disable next/no-html-link-for-pages -- vinext requires native navigation for these shell links. */

import {
  BarChart3, Bot, CalendarDays, ChevronRight, Crosshair, Gauge, LayoutDashboard,
  Database, ListChecks, LogOut, Menu, Settings, Trophy, Users,
} from 'lucide-react';
import { usePathname } from 'next/navigation';
import { useState } from 'react';
import { api, currentUser } from '@/lib/api';
import { useHydrated } from '@/hooks/use-hydrated';

const items = [
  { href: '/', label: 'Visão geral', icon: LayoutDashboard },
  { href: '/competition', label: 'Competição', icon: Trophy },
  { href: '/teams', label: 'Equipes', icon: Users },
  { href: '/statbotics', label: 'Consulta API', icon: Database },
  { href: '/indicators', label: 'Indicadores', icon: Gauge },
  { href: '/matches', label: 'Partidas', icon: CalendarDays },
  { href: '/scouting', label: 'Scouting', icon: Crosshair },
  { href: '/pit-scouting', label: 'Pit scouting', icon: Bot },
  { href: '/analytics', label: 'Análises', icon: BarChart3 },
  { href: '/settings/scout-form', label: 'Formulário Scout', icon: ListChecks },
  { href: '/settings/scoring', label: 'Configurações', icon: Settings },
];

const mobileItems = [
  { href: '/', label: 'Início', icon: LayoutDashboard },
  { href: '/matches', label: 'Partidas', icon: CalendarDays },
  { href: '/teams', label: 'Equipes', icon: Users },
  { href: '/analytics', label: 'Análises', icon: BarChart3 },
];

function Mark() {
  return <div className="brand-mark" aria-hidden="true"><span /><span /><span /></div>;
}

export function ProductShell({ children, title, eyebrow, actions }: {
  children: React.ReactNode;
  title: string;
  eyebrow?: string;
  actions?: React.ReactNode;
}) {
  const pathname = usePathname();
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);
  const hydrated = useHydrated();
  const user = (hydrated ? currentUser() : null) ?? { name: 'Usuário', role: 'SCOUT' as const, email: '', id: '' };
  return (
    <div className="app-shell inner-shell">
      <aside className="sidebar">
        <a className="brand" href="/">
          <Mark />
          <div><strong>FRC SCOUT</strong><small>INTELLIGENCE</small></div>
        </a>
        <nav aria-label="Navegação principal">
          <p className="nav-eyebrow">OPERAÇÕES</p>
          {items.map(({ href, label, icon: Icon }) => (
            <a key={href} href={href} className={pathname === href || (href !== '/' && pathname.startsWith(href.split('/').slice(0, 2).join('/'))) ? 'nav-item active' : 'nav-item'}>
              <Icon size={18} aria-hidden="true" /><span>{label}</span>
            </a>
          ))}
        </nav>
        <div className="profile-card">
          <div className="avatar">{user.name.split(' ').map(x => x[0]).join('').slice(0, 2).toUpperCase()}</div>
          <div><strong>{user.name}</strong><span><i /> {user.role}</span></div>
          <button className="profile-logout" aria-label="Sair" onClick={async () => { await api.logout(); window.location.href = '/login'; }}><LogOut size={15} /></button>
        </div>
      </aside>
      <nav className="mobile-navigation" aria-label="Navegação no celular">
        {mobileItems.map(({ href, label, icon: Icon }) => <a key={href} href={href} aria-current={pathname === href || (href !== '/' && pathname.startsWith(`${href}/`)) ? 'page' : undefined}><Icon size={20} aria-hidden="true" /><span>{label}</span></a>)}
        <div className="mobile-more">
          <button type="button" className="mobile-more-toggle" aria-expanded={mobileMenuOpen} aria-controls="mobile-more-panel" onClick={() => setMobileMenuOpen(open => !open)}><Menu size={20} aria-hidden="true" /><span>Mais</span></button>
          {mobileMenuOpen && <div className="mobile-more-panel" id="mobile-more-panel">
            {items.filter(item => !mobileItems.some(primary => primary.href === item.href) && item.href !== '/scouting').map(({ href, label, icon: Icon }) => <a key={href} href={href}><Icon size={18} aria-hidden="true" />{label}</a>)}
            <button type="button" onClick={async () => { await api.logout(); window.location.href = '/login'; }}><LogOut size={18} aria-hidden="true" />Sair</button>
          </div>}
        </div>
      </nav>
      <main className="main-content">
        <header className="inner-topbar">
          <div>
            <p>{eyebrow ?? 'FRC • SCOUTING E ESTRATÉGIA'}</p>
            <h1>{title}</h1>
          </div>
          <div className="inner-actions">{actions}<a className="quick-scout" href="/matches"><Crosshair size={16} /> ESCOLHER SCOUT <ChevronRight size={14} /></a></div>
        </header>
        <div className="inner-content">{children}</div>
      </main>
    </div>
  );
}

export function LoadingPanel({ label = 'Carregando dados...' }: { label?: string }) {
  return <div className="state-panel"><div className="data-spinner" /><p>{label}</p></div>;
}

export function ErrorPanel({ error }: { error: Error }) {
  return <div className="state-panel error-state"><strong>Não foi possível carregar</strong><p>{error.message}</p><div className="error-actions"><button type="button" onClick={() => window.location.reload()}>Tentar novamente</button><a href="/login">Entrar novamente</a></div></div>;
}
