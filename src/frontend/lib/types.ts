export type User = { id: string; name: string; email: string; role: 'ADMIN' | 'ANALYST' | 'SCOUT' };
export type AuthResult = { accessToken: string; refreshToken: string; expiresAt: string; user: User };
export type Team = {
  id: string; season: number; teamNumber: number; name: string; nickname: string; city: string;
  state: string; country: string; website?: string; rookieYear?: number; notes?: string;
};
export type FrcEvent = {
  id: string; season: number; name: string; eventCode: string; city: string; state: string;
  country: string; eventType: string; startDate: string; endDate: string; notes?: string; createdAt?: string;
};
export type MatchRecord = {
  id: string; eventId: string; season: number; matchType: string; matchNumber: number;
  scheduledTime: string; redAlliance: string[]; blueAlliance: string[]; status: string;
};
export type PitScoutReport = {
  id: string; eventId: string; teamId: string; season: number; scoutUserId: string;
  robotName: string; drivetrain: string; robotRole: string; intake: string; shooting: string;
  estimatedMaxSpeed: number; estimatedFuelCapacity: number; canCrossBump: boolean; canUseTrench: boolean;
  autonomousAvailable: boolean; numberOfAutoRoutines: number; estimatedAutoFuel: number;
  autoTowerLevel1: boolean; towerCapability: string; preferredStrategy: string;
  strengths: string; weaknesses: string; notes: string;
};
export type ScoutReport = {
  createdAt?: string; updatedAt?: string; hasDetailedPerformance?: boolean;
  id?: string; eventId: string; matchId: string; teamId: string; scoutUserId: string;
  alliance: 'Red' | 'Blue'; station: number;
  auto: { started: boolean; fuelAttempted: number; fuelScored: number; startingPosition: string; autoRoutine: string; robotMovement: boolean; canCollectFuel: boolean; fuelCollected: number; towerAttempt: boolean; towerLevel1Success: boolean; autonomousFailure: boolean; disconnectedDuringAuto: boolean; quickNotes: string };
  teleop: { fuelAttempted: number; fuelScored: number; fuelByShift: Record<string, number>; fuelCollectedFromGround: number; fuelCollectedFromDepot: number; fuelCollectedFromOutpost: number; cycles: number; shootingWhileMoving: boolean; canShootUnderDefense: boolean; bumpCrossings: number; trenchUses: number };
  defense: { defenseRating: number; defenseTimeSeconds: number; blockedOpponentCycles: number; forcedOpponentErrors: number; receivedDefenseRating: number };
  endGame: { climbAttempted: boolean; requestedLevel: string; achievedLevel: string; climbSuccess: boolean; climbStartTime: number; climbDurationSeconds: number; fellFromTower: boolean; assistedByPartner: boolean };
  reliability: { robotDisconnected: boolean; disconnectDuration: number; mechanicalFailure: boolean; electricalFailure: boolean; tippedOver: boolean; stuck: boolean; disabled: boolean; returnedToMatch: boolean; reliabilityRating: number };
  penalties: { minorFouls: number; majorFouls: number; yellowCard: boolean; redCard: boolean; observedByScoutNotes: string };
  ratings: { driverSkill: number; mobility: number; maneuverability: number };
  notes: { comments: string; strengths: string; weaknesses: string; observedProblems: string; strategyAgainst: string; strategyWith: string; tags: string[] };
  customValues?: ScoutCustomValue[];
};
export type ScoutFieldType = 'Counter' | 'Toggle' | 'Rating' | 'Text';
export type ScoutPhase = 'Autonomous' | 'Teleop' | 'Defense' | 'Endgame' | 'Reliability' | 'Notes';
export type ScoutFormField = {
  id: string; phase: ScoutPhase; type: ScoutFieldType; label: string; translation: string;
  unit: string; required: boolean; order: number;
  importance?: number;
};
export type ScoutFormDefinition = {
  id: string; organizationId: string; season: number; name: string; isPublished: boolean; fields: ScoutFormField[];
};
export type ScoutCustomValue = { fieldId: string; label?: string; unit?: string; fieldType?: ScoutFieldType; numberValue?: number | null; booleanValue?: boolean | null; textValue?: string };
export type TeamAnalytics = {
  teamNumber: number; teamName: string; matchesScouted: number; averageEstimatedPoints: number;
  averageAutoFuel: number; averageTeleopFuel: number; averageTowerPoints: number; defenseRating: number;
  reliability: number; driverSkill: number; median: number; minimum: number; maximum: number;
  standardDeviation: number; consistencyScore: number; overallScore: number; formula: string;
  matches: { matchId: string; alliance: string; auto: number; teleop: number; tower: number; defense: number; estimatedContribution: number }[];
};
export type AllianceProjection = {
  teams: number[]; projectedScore: number; projectedAuto: number; projectedFuel: number; projectedTower: number;
  defense: number; reliability: number; consistency: number; synergy: number; confidence: number;
  complements: string[]; strengths: string[]; weaknesses: string[]; risks: string[];
};
export type CombinationResult = { teams: number[]; projectedScore: number; synergy: number; confidence: number; decisionScore: number; insight: string; complements: string[]; risks: string[] };
export type ScoringSettings = { id: string; organizationId: string; offense: number; auto: number; endgame: number; defense: number; reliability: number; consistency: number };
export type RobotRole = 'Shooter' | 'Collector' | 'Defender' | 'Hybrid' | 'Support';
export type TeamSeasonIndicators = {
  id: string; season: number; teamId: string; teamNumber: number;
  totalEpa: number; autoEpa: number; teleopEpa: number; endgameEpa: number;
  coralEpa: number; algaeEpa: number; winRate: number; matchesPlayed: number;
  brazilRank: number; brazilPercentile: number;
  attack: number; defense: number; autonomous: number; endgame: number;
  reliability: number; driverSkill: number; mobility: number; consistency: number;
  preferredRole: RobotRole; isDemoData: boolean; isAssessed: boolean; dataSource: string; notes: string;
};
export type UpdateTeamIndicators = Pick<TeamSeasonIndicators,
  'attack' | 'defense' | 'autonomous' | 'endgame' | 'reliability' | 'driverSkill' | 'mobility' | 'consistency' | 'preferredRole' | 'notes'>;
export type StatboticsTeamYear = {
  teamNumber: number; season: number; name: string; country: string; state?: string; rookieYear?: number;
  totalEpa: number; autoEpa: number; teleopEpa: number; endgameEpa: number; coralEpa: number; algaeEpa: number;
  winRate: number; matchesPlayed: number; countryRank: number; countryPercentile: number;
};
export type StatboticsEvent = {
  key: string; season: number; name: string; country: string; state?: string;
  startDate: string; endDate: string; type: string; week: number; status: string;
  teamCount: number; currentMatch: number; qualificationMatches: number;
  maxEpa: number; top8Epa: number; top24Epa: number; meanEpa: number;
  winPredictionAccuracy: number; scorePredictionRmse: number; videoUrl?: string;
};
export type StatboticsEventTeam = {
  teamNumber: number; name: string; rank: number; rankingScore: number; unitlessEpa: number;
  totalEpa: number; autoEpa: number; teleopEpa: number; endgameEpa: number;
  energizedRpEpa: number; superchargedRpEpa: number; traversalRpEpa: number;
  wins: number; losses: number; ties: number; rankingPoints: number;
};
export type StatboticsEventMatch = {
  key: string; name: string; isElimination: boolean; matchNumber: number; status: string; scheduledTime: number;
  redTeams: number[]; blueTeams: number[]; predictedWinner: string; redWinProbability: number;
  predictedRedScore: number; predictedBlueScore: number; winner: string; redScore: number; blueScore: number;
  redAutoPoints: number; blueAutoPoints: number; redTeleopPoints: number; blueTeleopPoints: number;
  redEndgamePoints: number; blueEndgamePoints: number; videoId?: string;
};
export type StatboticsEventDetail = { event: StatboticsEvent; teams: StatboticsEventTeam[]; matches: StatboticsEventMatch[] };
export type AllianceFitTeam = {
  teamNumber: number; teamName: string; city: string; state: string; preferredRole: RobotRole;
  attack: number; defense: number; autonomous: number; endgame: number; reliability: number; totalEpa: number;
};
export type AllianceFitRecommendation = {
  position: number; primaryTeam: AllianceFitTeam; partners: AllianceFitTeam[];
  fitScore: number; projectedEpa: number; coverage: number; reasons: string[];
  gaps: string[]; containsDemoData: boolean; disclaimer: string;
};
