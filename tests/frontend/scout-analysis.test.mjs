import test from 'node:test';
import assert from 'node:assert/strict';
import { matchSeries, mean, previousReport, fieldCatalog, emptyReport } from '../../src/frontend/lib/scout-analysis.ts';

const match = n => ({ id: `m${n}`, eventId: 'event', season: 2026, matchType: 'Qualification', matchNumber: n, scheduledTime: '2026-03-01T12:00:00Z', redAlliance: ['a', 'b', 'c'], blueAlliance: ['d', 'e', 'f'] });
const report = (n, value, scout = 's') => ({ ...emptyReport(match(n), 'a', scout), customValues: value == null ? [] : [{ fieldId: 'standard-driver', numberValue: value }] });

test('missing stays null, zero is retained, and observations are averaged per match', () => {
  const rows = matchSeries([report(1, 1), report(1, 3, 'other'), report(2, null), report(3, 0)], [match(3), match(2), match(1)], 'standard-driver');
  assert.deepEqual(rows.map(row => row.value), [2, null, 0]);
  assert.equal(mean(rows.map(row => row.value).filter(value => value !== null)), 1);
});
test('previous match excludes current and future matches even if they were edited later', () => {
  const rows = [report(1, 2), report(2, 3, 'other'), report(2, 4), report(3, 5), report(4, 5)];
  const previous = previousReport(rows, [match(4), match(1), match(3), match(2)], match(3), 's');
  assert.equal(previous.match.id, 'm2');
  assert.equal(previous.report.customValues[0].numberValue, 4);
  assert.equal(previousReport(rows, [match(1)], match(1), 's'), null);
});
test('retired season markers retain their labels and units', () => {
  const old = report(1, null);
  old.customValues = [{ fieldId: 'retired', label: 'Alvo da temporada', fieldType: 'Counter', unit: 'peças', numberValue: 12 }];
  assert.deepEqual(fieldCatalog([], [old]).map(field => [field.id, field.label, field.type, field.unit]), [['retired', 'Alvo da temporada', 'Counter', 'peças']]);
});
test('a new scout has no invented standard ratings or copied match results', () => {
  const fresh = emptyReport(match(2), 'e', 's');
  assert.equal(fresh.alliance, 'Blue'); assert.equal(fresh.station, 2);
  assert.equal(fresh.hasDetailedPerformance, false); assert.deepEqual(fresh.customValues, []);
});
