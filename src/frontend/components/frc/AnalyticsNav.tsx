export function AnalyticsNav({ active }: { active: string }) {
  const links = [
    ['/analytics', 'Geral'],
    ['/teams', 'Equipe'],
    ['/analytics/ranking', 'Ranking'],
    ['/analytics/compare', 'Comparar'],
    ['/analytics/alliance', 'Alianças'],
    ['/analytics/versus', 'Red vs Blue'],
    ['/analytics/combinations', 'Combinações'],
    ['/analytics/partners', 'Parceiros ideais'],
  ];
  return <nav className="analytics-nav" aria-label="Navegação de análises">{links.map(([href, label]) => <a key={href} href={href} className={active === label ? 'active' : ''}>{label}</a>)}</nav>;
}
