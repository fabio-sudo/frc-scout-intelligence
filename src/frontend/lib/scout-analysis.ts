import type { MatchRecord, ScoutFormField, ScoutReport } from './types';

export const ratingLabels = ['Baixo', 'Regular', 'Médio', 'Alto', 'Altíssimo'];
export const isStandard = (field: ScoutFormField) => field.id.startsWith('standard-');
export const mean = (values: number[]) => values.length ? values.reduce((sum, n) => sum + n, 0) / values.length : null;
export function numericValue(report: ScoutReport, fieldId: string): number | null {
  const value = report.customValues?.find(value => value.fieldId === fieldId)?.numberValue;
  return typeof value === 'number' && Number.isFinite(value) ? value : null;
}
export function compareMatches(a: MatchRecord, b: MatchRecord) {
  const phases = ['Practice', 'Qualification', 'Playoff', 'Final'];
  return phases.indexOf(a.matchType) - phases.indexOf(b.matchType) || a.matchNumber - b.matchNumber || a.scheduledTime.localeCompare(b.scheduledTime) || a.id.localeCompare(b.id);
}
export function matchSeries(reports: ScoutReport[], matches: MatchRecord[], fieldId: string) {
  return [...matches].sort(compareMatches).filter(match => reports.some(report => report.matchId === match.id)).map(match => ({
    match, name: `${({ Practice: 'Treino', Qualification: 'Q', Playoff: 'P', Final: 'F' } as Record<string, string>)[match.matchType] ?? match.matchType} ${match.matchNumber}`,
    value: mean(reports.filter(report => report.matchId === match.id).map(report => numericValue(report, fieldId)).filter((n): n is number => n !== null)),
  }));
}
export function previousReport(reports: ScoutReport[], matches: MatchRecord[], current: MatchRecord, scoutId: string) {
  const earlier = [...matches].filter(match => compareMatches(match, current) < 0).sort(compareMatches).reverse();
  for (const match of earlier) {
    const candidates = reports.filter(report => report.matchId === match.id).sort((a, b) => (b.updatedAt ?? '').localeCompare(a.updatedAt ?? ''));
    const report = candidates.find(report => report.scoutUserId === scoutId) ?? candidates[0];
    if (report) return { report, match };
  }
  return null;
}
export function fieldCatalog(fields: ScoutFormField[], reports: ScoutReport[]): ScoutFormField[] {
  const catalog = new Map(fields.map(field => [field.id, field]));
  for (const report of reports) for (const value of report.customValues ?? []) {
    if (!catalog.has(value.fieldId)) catalog.set(value.fieldId, {
      id: value.fieldId, label: value.label || value.fieldId, type: value.fieldType ?? (value.numberValue != null ? 'Counter' : value.booleanValue != null ? 'Toggle' : 'Text'),
      unit: value.unit ?? '', phase: 'Notes', translation: 'Item de um formulário anterior', required: false, order: 999,
    });
  }
  return [...catalog.values()];
}
export function emptyReport(match: MatchRecord, teamId: string, scoutUserId: string): ScoutReport {
  const alliance = match.redAlliance.includes(teamId) ? 'Red' : 'Blue';
  return {
    eventId: match.eventId, matchId: match.id, teamId, scoutUserId, alliance,
    station: (alliance === 'Red' ? match.redAlliance : match.blueAlliance).indexOf(teamId) + 1,
    hasDetailedPerformance: false,
    auto: { started: false, fuelAttempted: 0, fuelScored: 0, startingPosition: '', autoRoutine: '', robotMovement: false, canCollectFuel: false, fuelCollected: 0, towerAttempt: false, towerLevel1Success: false, autonomousFailure: false, disconnectedDuringAuto: false, quickNotes: '' },
    teleop: { fuelAttempted: 0, fuelScored: 0, fuelByShift: {}, fuelCollectedFromGround: 0, fuelCollectedFromDepot: 0, fuelCollectedFromOutpost: 0, cycles: 0, shootingWhileMoving: false, canShootUnderDefense: false, bumpCrossings: 0, trenchUses: 0 },
    defense: { defenseRating: 3, defenseTimeSeconds: 0, blockedOpponentCycles: 0, forcedOpponentErrors: 0, receivedDefenseRating: 3 },
    endGame: { climbAttempted: false, requestedLevel: 'None', achievedLevel: 'None', climbSuccess: false, climbStartTime: 0, climbDurationSeconds: 0, fellFromTower: false, assistedByPartner: false },
    reliability: { robotDisconnected: false, disconnectDuration: 0, mechanicalFailure: false, electricalFailure: false, tippedOver: false, stuck: false, disabled: false, returnedToMatch: false, reliabilityRating: 3 },
    penalties: { minorFouls: 0, majorFouls: 0, yellowCard: false, redCard: false, observedByScoutNotes: '' },
    ratings: { driverSkill: 3, mobility: 3, maneuverability: 3 },
    notes: { comments: '', strengths: '', weaknesses: '', observedProblems: '', strategyAgainst: '', strategyWith: '', tags: [] }, customValues: [],
  };
}
