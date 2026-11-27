'use client';

import { supportedSeasons } from '@/lib/season';

export function SeasonSelector({ value, onChange }: { value: number; onChange: (value: number) => void }) {
  return <label className="season-selector">Temporada<select aria-label="Temporada" value={value} onChange={event => onChange(Number(event.target.value))}>{supportedSeasons.map(year => <option key={year} value={year}>{year}</option>)}</select></label>;
}
