using FrcScout.Domain;

namespace FrcScout.Application;

public interface IScoutDataStore
{
    Task<IReadOnlyList<Team>> GetTeamsAsync(int season, CancellationToken ct = default);
    Task<Team?> GetTeamAsync(string id, int season, CancellationToken ct = default);
    Task<Team?> FindTeamByNumberAsync(int season, int teamNumber, CancellationToken ct = default);
    Task<Team> UpsertTeamAsync(Team team, CancellationToken ct = default);
    Task DeleteTeamAsync(string id, int season, CancellationToken ct = default);

    Task<IReadOnlyList<TeamSeasonIndicators>> GetTeamIndicatorsAsync(int season, CancellationToken ct = default);
    Task<TeamSeasonIndicators?> FindTeamIndicatorsAsync(int season, int teamNumber, CancellationToken ct = default);
    Task<TeamSeasonIndicators> UpsertTeamIndicatorsAsync(TeamSeasonIndicators indicators, CancellationToken ct = default);
    Task DeleteTeamIndicatorsAsync(string id, int season, CancellationToken ct = default);

    Task<IReadOnlyList<FrcEvent>> GetEventsAsync(int season, CancellationToken ct = default);
    Task<FrcEvent?> GetEventAsync(string id, int season, CancellationToken ct = default);
    Task<FrcEvent> UpsertEventAsync(FrcEvent frcEvent, CancellationToken ct = default);
    Task DeleteEventCascadeAsync(string id, int season, CancellationToken ct = default);

    Task<IReadOnlyList<MatchRecord>> GetMatchesAsync(string eventId, CancellationToken ct = default);
    Task<MatchRecord?> GetMatchAsync(string id, string eventId, CancellationToken ct = default);
    Task<MatchRecord> UpsertMatchAsync(MatchRecord match, CancellationToken ct = default);
    Task DeleteMatchCascadeAsync(string id, string eventId, CancellationToken ct = default);

    Task<IReadOnlyList<ScoutReport>> GetScoutReportsAsync(string eventId, string? teamId = null, CancellationToken ct = default);
    Task<ScoutReport?> GetScoutReportAsync(string id, string eventId, CancellationToken ct = default);
    Task<ScoutReport> UpsertScoutReportAsync(ScoutReport report, CancellationToken ct = default);

    Task<IReadOnlyList<PitScoutReport>> GetPitReportsAsync(string eventId, CancellationToken ct = default);
    Task<PitScoutReport> UpsertPitReportAsync(PitScoutReport report, CancellationToken ct = default);
    Task<ScoutFormDefinition?> GetScoutFormAsync(int season, CancellationToken ct = default);
    Task<ScoutFormDefinition> UpsertScoutFormAsync(ScoutFormDefinition definition, CancellationToken ct = default);
    Task<IReadOnlyList<ScoutAssignment>> GetAssignmentsAsync(string eventId, CancellationToken ct = default);
    Task<ScoutAssignment> UpsertAssignmentAsync(ScoutAssignment assignment, CancellationToken ct = default);

    Task<AppUser?> FindUserByEmailAsync(string organizationId, string email, CancellationToken ct = default);
    Task<AppUser?> FindUserByRefreshTokenHashAsync(string organizationId, string tokenHash, CancellationToken ct = default);
    Task<AppUser?> GetUserAsync(string organizationId, string id, CancellationToken ct = default);
    Task<AppUser> UpsertUserAsync(AppUser user, CancellationToken ct = default);

    Task<ScoringSettings> GetScoringSettingsAsync(string organizationId, CancellationToken ct = default);
    Task<ScoringSettings> UpsertScoringSettingsAsync(ScoringSettings settings, CancellationToken ct = default);
    Task WriteAuditAsync(AuditLog log, CancellationToken ct = default);
}

public interface IDatabaseInitializer
{
    Task InitializeAsync(CancellationToken ct = default);
}

public interface IAuthService
{
    Task<AuthResult?> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<AuthResult?> RefreshAsync(string refreshToken, CancellationToken ct = default);
    Task LogoutAsync(string refreshToken, CancellationToken ct = default);
    Task<UserSummary> CreateUserAsync(CreateUserRequest request, CancellationToken ct = default);
}

public sealed record LoginRequest(string Email, string Password);
public sealed record RefreshRequest(string RefreshToken);
public sealed record AuthResult(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAt, UserSummary User);
public sealed record UserSummary(string Id, string Name, string Email, string Role);
public sealed record CreateUserRequest(string Name, string Email, string Password, UserRole Role);

public sealed record TeamAnalytics(
    int TeamNumber,
    string TeamName,
    int MatchesScouted,
    decimal AverageEstimatedPoints,
    decimal AverageAutoFuel,
    decimal AverageTeleopFuel,
    decimal AverageTowerPoints,
    decimal DefenseRating,
    decimal Reliability,
    decimal DriverSkill,
    decimal Median,
    decimal Minimum,
    decimal Maximum,
    decimal StandardDeviation,
    decimal ConsistencyScore,
    decimal OverallScore,
    IReadOnlyList<MatchContribution> Matches,
    string Formula);

public sealed record MatchContribution(string MatchId, string Alliance, decimal Auto, decimal Teleop, decimal Tower, decimal Defense, decimal EstimatedContribution);

public sealed record AllianceProjection(
    IReadOnlyList<int> Teams,
    decimal ProjectedScore,
    decimal ProjectedAuto,
    decimal ProjectedFuel,
    decimal ProjectedTower,
    decimal Defense,
    decimal Reliability,
    decimal Consistency,
    decimal Synergy,
    decimal Confidence,
    IReadOnlyList<string> Complements,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> Weaknesses,
    IReadOnlyList<string> Risks);

public sealed record CombinationResult(
    IReadOnlyList<int> Teams,
    decimal ProjectedScore,
    decimal Synergy,
    decimal Confidence,
    decimal DecisionScore,
    string Insight,
    IReadOnlyList<string> Complements,
    IReadOnlyList<string> Risks);

public sealed record UpdateTeamIndicatorsRequest(
    decimal Attack,
    decimal Defense,
    decimal Autonomous,
    decimal Endgame,
    decimal Reliability,
    decimal DriverSkill,
    decimal Mobility,
    decimal Consistency,
    RobotRole PreferredRole,
    string Notes);

public sealed record AllianceFitRequest(
    int Season,
    int PrimaryTeamNumber,
    IReadOnlyList<int>? CandidateTeamNumbers = null,
    int Take = 10);

public sealed record AllianceFitTeam(
    int TeamNumber,
    string TeamName,
    string City,
    string State,
    RobotRole PreferredRole,
    decimal Attack,
    decimal Defense,
    decimal Autonomous,
    decimal Endgame,
    decimal Reliability,
    decimal TotalEpa);

public sealed record AllianceFitRecommendation(
    int Position,
    AllianceFitTeam PrimaryTeam,
    IReadOnlyList<AllianceFitTeam> Partners,
    decimal FitScore,
    decimal ProjectedEpa,
    decimal Coverage,
    IReadOnlyList<string> Reasons,
    IReadOnlyList<string> Gaps,
    bool ContainsDemoData,
    string Disclaimer);
