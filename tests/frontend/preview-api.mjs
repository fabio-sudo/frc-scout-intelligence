// Isolated browser QA fixture. Memory only; never connects to the real database.
// Start only while the development API is stopped; close after browser QA.
import { createServer } from 'node:http';
import { readFileSync } from 'node:fs';
import { emptyReport } from '../../src/frontend/lib/scout-analysis.ts';

const source = readFileSync(new URL('../../src/backend/FrcScout.Domain/StandardScoutFields.cs', import.meta.url), 'utf8');
const fields = [...source.matchAll(/Rating\("([^"]+)", "([^"]+)", "([^"]+)", (\d)\)/g)].map(([, id, label, translation, importance], order) => ({ id: `standard-${id}`, label, translation, importance: Number(importance), type: 'Rating', phase: 'Teleop', required: false, unit: '', order }));
for (const [, id, label, type, help] of source.matchAll(/Detail\("([^"]+)", "([^"]+)", ScoutFieldType\.(\w+), "([^"]*)"\)/g)) fields.push({ id: `standard-${id}`, label, translation: type === 'Text' ? help : '', type, phase: 'Notes', required: false, unit: type === 'Counter' ? help : '', order: fields.length });
fields.push({ id: 'qa-target', label: 'Alvo da temporada', type: 'Counter', phase: 'Teleop', required: false, unit: 'peças', order: 90 });
const teams = [1, 2, 3, 4, 5, 6].map(n => ({ id: `t${n}`, season: 2026, teamNumber: 99000 + n, name: `Robô de teste ${n}`, nickname: `TESTE ${n}`, city: 'Teste local', state: 'SP', country: 'Brasil' }));
const event = { id: 'qa-event', season: 2026, name: 'TESTE LOCAL — dados fictícios', eventCode: 'QA', city: 'Teste', state: 'SP', country: 'Brasil', eventType: 'Training', startDate: '2026-03-01', endDate: '2026-03-02' };
const matches = [1, 2, 3].map(n => ({ id: `m${n}`, eventId: event.id, season: 2026, matchType: 'Qualification', matchNumber: n, scheduledTime: `2026-03-01T1${n}:00:00Z`, redAlliance: ['t1', 't2', 't3'], blueAlliance: ['t4', 't5', 't6'], status: 'Completed' }));
const reports = [1, 2].flatMap(n => ['t1', 't2'].map(team => ({ ...emptyReport(matches[n - 1], team, ''), id: `r${n}-${team}`, createdAt: `2026-03-01T1${n}:00:00Z`, updatedAt: `2026-03-01T1${n}:00:00Z`, customValues: fields.filter(field => field.type === 'Rating').map((field, i) => ({ fieldId: field.id, label: field.label, fieldType: field.type, numberValue: (i + n) % 5 + 1 })) })));
const profiles = [1, 3].map(n => ({ id: `i${n}`, season: 2026, teamId: `t${n}`, teamNumber: 99000 + n, isAssessed: true, attack: 80, defense: 60, autonomous: 70, endgame: 80, reliability: 90, driverSkill: 60, mobility: 80, consistency: 70, notes: 'Avaliação fictícia para QA', preferredRole: 'Hybrid' }));
const pits = [1, 4].map(n => ({ id: `pit${n}`, eventId: event.id, teamId: `t${n}`, season: 2026, robotName: 'Robô de teste', drivetrain: 'Swerve', robotRole: 'Hybrid', estimatedMaxSpeed: 4.5, numberOfAutoRoutines: 3, autonomousAvailable: true, towerCapability: 'Level2', strengths: 'Dado fictício', notes: 'Somente teste local' }));
const form = { id: 'scout-form-2026', organizationId: 'default', season: 2026, name: 'Scout padrão · QA local', isPublished: true, fields };
createServer(async (req, res) => {
  res.setHeader('Access-Control-Allow-Origin', 'http://localhost:5173');
  res.setHeader('Access-Control-Allow-Headers', 'Content-Type, Authorization');
  res.setHeader('Access-Control-Allow-Methods', 'GET, POST, PUT, OPTIONS');
  res.setHeader('Content-Type', 'application/json');
  if (req.method === 'OPTIONS') { res.end(); return; }
  const url = new URL(req.url, 'http://localhost:8088');
  let result = [];
  if (url.pathname === '/api/scouting' && req.method === 'POST') {
    let body = ''; for await (const chunk of req) body += chunk;
    const report = JSON.parse(body); report.id ||= `qa-${report.matchId}-${report.teamId}`; report.updatedAt = new Date().toISOString();
    const index = reports.findIndex(item => item.id === report.id); if (index >= 0) reports[index] = report; else reports.push(report); result = report;
  } else if (url.pathname.startsWith('/api/scout-forms/')) {
    if (req.method === 'PUT') { let body = ''; for await (const chunk of req) body += chunk; Object.assign(form, JSON.parse(body)); }
    result = form;
  } else if (url.pathname === '/api/events') result = url.searchParams.get('season') === '2026' ? [event] : [];
  else if (url.pathname === '/api/teams') result = url.searchParams.get('season') === '2026' ? teams : [];
  else if (url.pathname === '/api/matches') result = matches;
  else if (url.pathname.startsWith('/api/matches/')) result = matches.find(match => match.id === url.pathname.split('/').at(-1));
  else if (url.pathname === '/api/scouting') result = reports.filter(report => !url.searchParams.get('teamId') || report.teamId === url.searchParams.get('teamId'));
  else if (url.pathname === '/api/pit-scouting') result = pits;
  else if (url.pathname === '/api/team-indicators') result = profiles;
  res.end(JSON.stringify(result));
}).listen(8088, '127.0.0.1', () => console.log('QA fixture API on 8088 — memory only, no real data'));
