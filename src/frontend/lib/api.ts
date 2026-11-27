import type { AllianceFitRecommendation, AllianceProjection, AuthResult, CombinationResult, FrcEvent, MatchRecord, PitScoutReport, ScoringSettings, ScoutFormDefinition, ScoutReport, StatboticsEvent, StatboticsEventDetail, StatboticsTeamYear, Team, TeamAnalytics, TeamSeasonIndicators, UpdateTeamIndicators } from './types';

const API_URL = (import.meta.env.VITE_API_URL as string | undefined) ?? 'http://localhost:8088/api';
let refreshInFlight: Promise<AuthResult | null> | null = null;

function getSession(): AuthResult | null {
  if (typeof window === 'undefined') return null;
  const value = localStorage.getItem('frc-session');
  try { return value ? JSON.parse(value) as AuthResult : null; } catch { return null; }
}

export function saveSession(session: AuthResult | null) {
  if (typeof window === 'undefined') return;
  if (session) localStorage.setItem('frc-session', JSON.stringify(session));
  else localStorage.removeItem('frc-session');
}

export function currentUser() { return getSession()?.user ?? null; }

async function refreshSession(): Promise<AuthResult | null> {
  const session = getSession();
  if (!session?.refreshToken) return null;
  if (!refreshInFlight) {
    refreshInFlight = fetch(`${API_URL}/auth/refresh`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ refreshToken: session.refreshToken }),
    }).then(async response => {
      if (!response.ok) return null;
      const renewed = await response.json() as AuthResult;
      saveSession(renewed);
      return renewed;
    }).catch(() => null).finally(() => { refreshInFlight = null; });
  }
  return refreshInFlight;
}

async function request<T>(path: string, init?: RequestInit, canRetry = true): Promise<T> {
  const session = getSession();
  const headers = new Headers(init?.headers);
  if (!headers.has('Content-Type')) headers.set('Content-Type', 'application/json');
  if (session?.accessToken) headers.set('Authorization', `Bearer ${session.accessToken}`);
  const response = await fetch(`${API_URL}${path}`, {
    ...init,
    headers,
  });
  if (response.status === 401 && typeof window !== 'undefined' && !path.startsWith('/auth/') && canRetry) {
    if (await refreshSession()) return request<T>(path, init, false);
    saveSession(null);
    window.location.assign('/login');
    throw new Error('Sua sessão expirou. Entre novamente para continuar.');
  }
  if (!response.ok) {
    const problem = await response.json().catch(() => null) as { detail?: string; message?: string } | null;
    throw new Error(problem?.detail ?? problem?.message ?? 'Não foi possível concluir a operação.');
  }
  if (response.status === 204) return undefined as T;
  return response.json() as Promise<T>;
}

export const api = {
  login: (email: string, password: string) => request<AuthResult>('/auth/login', { method: 'POST', body: JSON.stringify({ email, password }) }),
  logout: async () => {
    const session = getSession();
    if (session) await request<void>('/auth/logout', { method: 'POST', body: JSON.stringify({ refreshToken: session.refreshToken }) }).catch(() => undefined);
    saveSession(null);
  },
  teams: (season = 2026) => request<Team[]>(`/teams?season=${season}`),
  createTeam: (team: Partial<Team>) => request<Team>('/teams', { method: 'POST', body: JSON.stringify({ ...team, season: team.season ?? 2026 }) }),
  deleteTeam: (id: string, season = 2026) => request<void>(`/teams/${id}?season=${season}`, { method: 'DELETE' }),
  events: (season = 2026) => request<FrcEvent[]>(`/events?season=${season}`),
  createEvent: (event: Partial<FrcEvent>) => request<FrcEvent>('/events', { method: 'POST', body: JSON.stringify({ ...event, season: event.season ?? 2026 }) }),
  deleteEvent: (id: string, season: number) => request<void>(`/events/${encodeURIComponent(id)}?season=${season}`, { method: 'DELETE' }),
  matches: (eventId = '') => request<MatchRecord[]>(`/matches?eventId=${encodeURIComponent(eventId)}`),
  match: (id: string, eventId = '') => request<MatchRecord>(`/matches/${encodeURIComponent(id)}?eventId=${encodeURIComponent(eventId)}`),
  createMatch: (match: Partial<MatchRecord>) => request<MatchRecord>('/matches', { method: 'POST', body: JSON.stringify(match) }),
  deleteMatch: (id: string, eventId: string) => request<void>(`/matches/${encodeURIComponent(id)}?eventId=${encodeURIComponent(eventId)}`, { method: 'DELETE' }),
  scoutReports: (eventId = '', teamId?: string) => request<ScoutReport[]>(`/scouting?eventId=${encodeURIComponent(eventId)}${teamId ? `&teamId=${encodeURIComponent(teamId)}` : ''}`),
  pitReports: (eventId = '') => request<PitScoutReport[]>(`/pit-scouting?eventId=${encodeURIComponent(eventId)}`),
  saveScoutReport: (report: ScoutReport) => request<ScoutReport>('/scouting', { method: 'POST', body: JSON.stringify(report) }),
  savePitReport: (report: Record<string, unknown>) => request<Record<string, unknown>>('/pit-scouting', { method: 'POST', body: JSON.stringify(report) }),
  scoutForm: (season: number) => request<ScoutFormDefinition>(`/scout-forms/${season}`),
  updateScoutForm: (season: number, form: ScoutFormDefinition) => request<ScoutFormDefinition>(`/scout-forms/${season}`, { method: 'PUT', body: JSON.stringify(form) }),
  teamAnalytics: (teamNumber: number, eventId = '', season = 2026) => request<TeamAnalytics>(`/analytics/team/${teamNumber}?season=${season}&eventId=${encodeURIComponent(eventId)}`),
  ranking: (eventId = '', season = 2026) => request<TeamAnalytics[]>(`/analytics/ranking?season=${season}&eventId=${encodeURIComponent(eventId)}`),
  alliance: (teamNumbers: number[], eventId = '', season = 2026) => request<AllianceProjection>('/analytics/alliance', { method: 'POST', body: JSON.stringify({ season, eventId, teamNumbers }) }),
  combinations: (teamNumbers: number[], eventId = '', season = 2026, primaryTeamNumber?: number) => request<CombinationResult[]>('/analytics/combinations', { method: 'POST', body: JSON.stringify({ season, eventId, teamNumbers, take: 10, primaryTeamNumber }) }),
  indicators: (season = 2026) => request<TeamSeasonIndicators[]>(`/team-indicators?season=${season}`),
  updateIndicators: (teamNumber: number, values: UpdateTeamIndicators, season = 2026) => request<TeamSeasonIndicators>(`/team-indicators/${teamNumber}?season=${season}`, { method: 'PUT', body: JSON.stringify(values) }),
  statboticsTeam: (teamNumber: number, season = 2026) => request<StatboticsTeamYear>(`/statbotics/team/${teamNumber}?season=${season}`),
  statboticsBrazil: (season = 2026) => request<StatboticsTeamYear[]>(`/statbotics/teams?season=${season}`),
  statboticsEvents: (season = 2026) => request<StatboticsEvent[]>(`/statbotics/events?season=${season}`),
  statboticsEvent: (eventKey: string) => request<StatboticsEventDetail>(`/statbotics/events/${encodeURIComponent(eventKey)}`),
  allianceFit: (primaryTeamNumber: number, candidateTeamNumbers?: number[], season = 2026) => request<AllianceFitRecommendation[]>('/analytics/alliance-fit', { method: 'POST', body: JSON.stringify({ season, primaryTeamNumber, candidateTeamNumbers: candidateTeamNumbers?.length ? candidateTeamNumbers : null, take: 10 }) }),
  scoring: () => request<ScoringSettings>('/settings/scoring'),
  updateScoring: (settings: ScoringSettings) => request<ScoringSettings>('/settings/scoring', { method: 'PUT', body: JSON.stringify(settings) }),
};
