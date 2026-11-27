namespace FrcScout.Domain;

public abstract class EntityBase
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public enum UserRole { Admin, Analyst, Scout }
public enum EventType { Regional, District, DistrictChampionship, FirstChampionship, Offseason, Training }
public enum MatchType { Practice, Qualification, Playoff, Final }
public enum MatchStatus { Scheduled, Scouting, Completed, Cancelled }
public enum AllianceColor { Red, Blue }
public enum DrivetrainType { Swerve, Tank, Mecanum, Other }
public enum RobotRole { Shooter, Collector, Defender, Hybrid, Support }
public enum IntakeType { Ground, Depot, Outpost, Multiple }
public enum ShootingType { Stationary, Moving, MultiplePositions }
public enum TowerLevel { None, Level1, Level2, Level3 }
public enum ScoutFieldType { Counter, Toggle, Rating, Text }
public enum ScoutPhase { Autonomous, Teleop, Defense, Endgame, Reliability, Notes }

public sealed class Team : EntityBase
{
    public int Season { get; set; } = 2026;
    public int TeamNumber { get; set; }
    public string Name { get; set; } = "";
    public string Nickname { get; set; } = "";
    public string City { get; set; } = "";
    public string State { get; set; } = "";
    public string Country { get; set; } = "Brasil";
    public string Website { get; set; } = "";
    public int? RookieYear { get; set; }
    public string Notes { get; set; } = "";

    public void EnsureValid()
    {
        if (TeamNumber <= 0) throw new DomainValidationException("O número da equipe deve ser maior que zero.");
        if (string.IsNullOrWhiteSpace(Name)) throw new DomainValidationException("O nome da equipe é obrigatório.");
    }
}

public sealed class TeamSeasonIndicators : EntityBase
{
    public int Season { get; set; } = 2026;
    public string TeamId { get; set; } = "";
    public int TeamNumber { get; set; }

    // Dados estatísticos da temporada, preservados separadamente dos indicadores de scouting.
    public decimal TotalEpa { get; set; }
    public decimal AutoEpa { get; set; }
    public decimal TeleopEpa { get; set; }
    public decimal EndgameEpa { get; set; }
    public decimal CoralEpa { get; set; }
    public decimal AlgaeEpa { get; set; }
    public decimal WinRate { get; set; }
    public int MatchesPlayed { get; set; }
    public int BrazilRank { get; set; }
    public decimal BrazilPercentile { get; set; }

    // KPIs qualitativos de scouting (0–100), editáveis pela equipe.
    public decimal Attack { get; set; }
    public decimal Defense { get; set; }
    public decimal Autonomous { get; set; }
    public decimal Endgame { get; set; }
    public decimal Reliability { get; set; }
    public decimal DriverSkill { get; set; }
    public decimal Mobility { get; set; }
    public decimal Consistency { get; set; }
    public RobotRole PreferredRole { get; set; } = RobotRole.Hybrid;
    public bool IsAssessed { get; set; }
    public bool IsDemoData { get; set; }
    public string DataSource { get; set; } = "";
    public string Notes { get; set; } = "";

    public void EnsureValid()
    {
        if (TeamNumber <= 0) throw new DomainValidationException("O número da equipe deve ser maior que zero.");
        foreach (var value in new[] { Attack, Defense, Autonomous, Endgame, Reliability, DriverSkill, Mobility, Consistency })
            if (value is < 0 or > 100) throw new DomainValidationException("Os indicadores precisam estar entre 0 e 100.");
        if (WinRate is < 0 or > 1 || BrazilPercentile is < 0 or > 1)
            throw new DomainValidationException("Taxa de vitórias e percentil precisam estar entre 0 e 1.");
    }
}

public sealed class FrcEvent : EntityBase
{
    public int Season { get; set; } = 2026;
    public string Name { get; set; } = "";
    public string EventCode { get; set; } = "";
    public string City { get; set; } = "";
    public string State { get; set; } = "";
    public string Country { get; set; } = "Brasil";
    public EventType EventType { get; set; } = EventType.Regional;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string Notes { get; set; } = "";

    public void EnsureValid()
    {
        if (Season is < 1992 or > 2200) throw new DomainValidationException("A temporada do evento é inválida.");
        if (string.IsNullOrWhiteSpace(Name) || string.IsNullOrWhiteSpace(EventCode))
            throw new DomainValidationException("Nome e código do evento são obrigatórios.");
        if (StartDate == default || EndDate == default) throw new DomainValidationException("As datas do evento são obrigatórias.");
        if (EndDate < StartDate) throw new DomainValidationException("A data final não pode ser anterior à data inicial.");
    }
}

public sealed class MatchRecord : EntityBase
{
    public string EventId { get; set; } = "";
    public int Season { get; set; } = 2026;
    public MatchType MatchType { get; set; } = MatchType.Qualification;
    public int MatchNumber { get; set; }
    public DateTimeOffset ScheduledTime { get; set; }
    public List<string> RedAlliance { get; set; } = [];
    public List<string> BlueAlliance { get; set; } = [];
    public MatchStatus Status { get; set; } = MatchStatus.Scheduled;

    public void EnsureValid()
    {
        if (string.IsNullOrWhiteSpace(EventId)) throw new DomainValidationException("O evento é obrigatório.");
        if (MatchNumber <= 0) throw new DomainValidationException("O número da partida deve ser maior que zero.");
        if (RedAlliance.Count != 3) throw new DomainValidationException("A aliança vermelha deve possuir exatamente 3 equipes.");
        if (BlueAlliance.Count != 3) throw new DomainValidationException("A aliança azul deve possuir exatamente 3 equipes.");
        if (RedAlliance.Concat(BlueAlliance).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 6)
            throw new DomainValidationException("As 6 equipes da partida precisam ser diferentes.");
    }
}

public sealed class ScoutAssignment : EntityBase
{
    public string EventId { get; set; } = "";
    public string MatchId { get; set; } = "";
    public string TeamId { get; set; } = "";
    public string UserId { get; set; } = "";
    public AllianceColor Alliance { get; set; }
    public int Station { get; set; }
}

public sealed class PitScoutReport : EntityBase
{
    public string EventId { get; set; } = "";
    public string TeamId { get; set; } = "";
    public int Season { get; set; } = 2026;
    public string ScoutUserId { get; set; } = "";
    public string RobotName { get; set; } = "";
    public DrivetrainType Drivetrain { get; set; }
    public decimal EstimatedMaxSpeed { get; set; }
    public RobotRole RobotRole { get; set; }
    public IntakeType Intake { get; set; }
    public ShootingType Shooting { get; set; }
    public int EstimatedFuelCapacity { get; set; }
    public bool CanCrossBump { get; set; }
    public bool CanUseTrench { get; set; }
    public bool AutonomousAvailable { get; set; }
    public int NumberOfAutoRoutines { get; set; }
    public int EstimatedAutoFuel { get; set; }
    public bool AutoTowerLevel1 { get; set; }
    public TowerLevel TowerCapability { get; set; }
    public string PreferredStrategy { get; set; } = "";
    public string Strengths { get; set; } = "";
    public string Weaknesses { get; set; } = "";
    public string Notes { get; set; } = "";

    public static string DeterministicId(string eventId, string teamId)
        => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes($"{eventId}|{teamId}".ToLowerInvariant()))).ToLowerInvariant();
}

public sealed class ScoutFormDefinition : EntityBase
{
    public string OrganizationId { get; set; } = "default";
    public int Season { get; set; } = 2027;
    public string Name { get; set; } = "Scout FRC 2027";
    public bool IsPublished { get; set; } = true;
    public List<ScoutFormField> Fields { get; set; } = [];

    public void EnsureValid()
    {
        if (Season is < 1992 or > 2200) throw new DomainValidationException("A temporada do formulário é inválida.");
        if (string.IsNullOrWhiteSpace(Name)) throw new DomainValidationException("Informe um nome para o formulário.");
        if (Fields.Count is < 1 or > 90) throw new DomainValidationException("O formulário precisa ter entre 1 e 90 itens.");
        if (Fields.Any(field => string.IsNullOrWhiteSpace(field.Id) || string.IsNullOrWhiteSpace(field.Label)))
            throw new DomainValidationException("Todos os itens precisam ter identificador e nome.");
        if (Fields.Select(field => field.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Fields.Count)
            throw new DomainValidationException("Os identificadores dos itens precisam ser únicos.");
    }

    public void EnsureValidValues(ScoutReport report)
    {
        if (report.CustomValues.Select(value => value.FieldId).Distinct(StringComparer.OrdinalIgnoreCase).Count() != report.CustomValues.Count)
            throw new DomainValidationException("Cada item pode ter apenas uma resposta por relatório.");
        var values = report.CustomValues.GroupBy(value => value.FieldId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Last(), StringComparer.OrdinalIgnoreCase);
        foreach (var field in Fields)
        {
            values.TryGetValue(field.Id, out var value);
            var missing = value is null || field.Type switch
            {
                ScoutFieldType.Counter or ScoutFieldType.Rating => value.NumberValue is null,
                ScoutFieldType.Toggle => value.BooleanValue is null,
                ScoutFieldType.Text => string.IsNullOrWhiteSpace(value.TextValue),
                _ => true
            };
            if (field.Required && missing) throw new DomainValidationException($"Preencha o item obrigatório: {field.Label}.");
            if (value?.NumberValue is < 0) throw new DomainValidationException($"O item {field.Label} não pode ser negativo.");
            if (field.Type == ScoutFieldType.Rating && value?.NumberValue is { } rating && rating is < 1 or > 5)
                throw new DomainValidationException($"A avaliação {field.Label} precisa estar entre 1 e 5.");
        }
    }

    public static ScoutFormDefinition CreateDefault(int season) => new()
    {
        Id = $"scout-form-{season}",
        Season = season,
        Name = $"Scout FRC {season} — configurável",
        IsPublished = true,
        Fields = StandardScoutFields.Create()
    };
}

public sealed class ScoutFormField
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public ScoutPhase Phase { get; set; }
    public ScoutFieldType Type { get; set; }
    public string Label { get; set; } = "";
    public string Translation { get; set; } = "";
    public string Unit { get; set; } = "";
    public bool Required { get; set; }
    public int Order { get; set; }
    public int Importance { get; set; }
}

public sealed class ScoutCustomValue
{
    public string FieldId { get; set; } = "";
    public string Label { get; set; } = "";
    public string Unit { get; set; } = "";
    public ScoutFieldType? FieldType { get; set; }
    public decimal? NumberValue { get; set; }
    public bool? BooleanValue { get; set; }
    public string TextValue { get; set; } = "";
}

public sealed class ScoutReport : EntityBase
{
    public string EventId { get; set; } = "";
    public string MatchId { get; set; } = "";
    public string TeamId { get; set; } = "";
    public string ScoutUserId { get; set; } = "";
    public AllianceColor Alliance { get; set; }
    public int Station { get; set; }
    public AutoPerformance Auto { get; set; } = new();
    public TeleopPerformance Teleop { get; set; } = new();
    public DefensePerformance Defense { get; set; } = new();
    public EndGamePerformance EndGame { get; set; } = new();
    public ReliabilityPerformance Reliability { get; set; } = new();
    public PenaltyPerformance Penalties { get; set; } = new();
    public RatingPerformance Ratings { get; set; } = new();
    public ScoutNotes Notes { get; set; } = new();
    public List<ScoutCustomValue> CustomValues { get; set; } = [];
    public bool HasDetailedPerformance { get; set; } = true;

    public static string DeterministicId(string eventId, string matchId, string teamId, string scoutUserId)
        => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes($"{eventId}|{matchId}|{teamId}|{scoutUserId}".ToLowerInvariant()))).ToLowerInvariant();

    public void EnsureValid()
    {
        if (Auto.FuelAttempted < 0 || Auto.FuelScored < 0 || Teleop.FuelAttempted < 0 || Teleop.FuelScored < 0)
            throw new DomainValidationException("Os contadores não podem ser negativos.");
        if (Auto.FuelScored > Auto.FuelAttempted || Teleop.FuelScored > Teleop.FuelAttempted)
            throw new DomainValidationException("A quantidade marcada não pode ser maior que a quantidade tentada.");
        foreach (var rating in new[] { Defense.DefenseRating, Defense.ReceivedDefenseRating, Ratings.DriverSkill, Ratings.Mobility, Ratings.Maneuverability, Reliability.ReliabilityRating })
            if (rating is < 1 or > 5) throw new DomainValidationException("As avaliações precisam estar entre 1 e 5.");
    }
}

public sealed class AutoPerformance
{
    public bool Started { get; set; }
    public int FuelAttempted { get; set; }
    public int FuelScored { get; set; }
    public string StartingPosition { get; set; } = "";
    public string AutoRoutine { get; set; } = "";
    public bool RobotMovement { get; set; }
    public bool CanCollectFuel { get; set; }
    public int FuelCollected { get; set; }
    public bool TowerAttempt { get; set; }
    public bool TowerLevel1Success { get; set; }
    public bool AutonomousFailure { get; set; }
    public bool DisconnectedDuringAuto { get; set; }
    public string QuickNotes { get; set; } = "";
}

public sealed class TeleopPerformance
{
    public int FuelAttempted { get; set; }
    public int FuelScored { get; set; }
    public Dictionary<string, int> FuelByShift { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public int FuelCollectedFromGround { get; set; }
    public int FuelCollectedFromDepot { get; set; }
    public int FuelCollectedFromOutpost { get; set; }
    public int Cycles { get; set; }
    public bool ShootingWhileMoving { get; set; }
    public bool CanShootUnderDefense { get; set; }
    public int BumpCrossings { get; set; }
    public int TrenchUses { get; set; }
}

public sealed class DefensePerformance
{
    public int DefenseRating { get; set; } = 3;
    public int DefenseTimeSeconds { get; set; }
    public int BlockedOpponentCycles { get; set; }
    public int ForcedOpponentErrors { get; set; }
    public int ReceivedDefenseRating { get; set; } = 3;
}

public sealed class EndGamePerformance
{
    public bool ClimbAttempted { get; set; }
    public TowerLevel RequestedLevel { get; set; }
    public TowerLevel AchievedLevel { get; set; }
    public bool ClimbSuccess { get; set; }
    public int ClimbStartTime { get; set; }
    public int ClimbDurationSeconds { get; set; }
    public bool FellFromTower { get; set; }
    public bool AssistedByPartner { get; set; }
}

public sealed class ReliabilityPerformance
{
    public bool RobotDisconnected { get; set; }
    public int DisconnectDuration { get; set; }
    public bool MechanicalFailure { get; set; }
    public bool ElectricalFailure { get; set; }
    public bool TippedOver { get; set; }
    public bool Stuck { get; set; }
    public bool Disabled { get; set; }
    public bool ReturnedToMatch { get; set; }
    public int ReliabilityRating { get; set; } = 5;
}

public sealed class PenaltyPerformance
{
    public int MinorFouls { get; set; }
    public int MajorFouls { get; set; }
    public bool YellowCard { get; set; }
    public bool RedCard { get; set; }
    public string ObservedByScoutNotes { get; set; } = "";
}

public sealed class RatingPerformance
{
    public int DriverSkill { get; set; } = 3;
    public int Mobility { get; set; } = 3;
    public int Maneuverability { get; set; } = 3;
}

public sealed class ScoutNotes
{
    public string Comments { get; set; } = "";
    public string Strengths { get; set; } = "";
    public string Weaknesses { get; set; } = "";
    public string ObservedProblems { get; set; } = "";
    public string StrategyAgainst { get; set; } = "";
    public string StrategyWith { get; set; } = "";
    public List<string> Tags { get; set; } = [];
}

public sealed class AppUser : EntityBase
{
    public string OrganizationId { get; set; } = "default";
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;
    public List<RefreshTokenRecord> RefreshTokens { get; set; } = [];
}

public sealed class RefreshTokenRecord
{
    public string TokenHash { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public bool IsActive => RevokedAt is null && ExpiresAt > DateTimeOffset.UtcNow;
}

public sealed class ScoringSettings : EntityBase
{
    public string OrganizationId { get; set; } = "default";
    public decimal Offense { get; set; } = .35m;
    public decimal Auto { get; set; } = .20m;
    public decimal Endgame { get; set; } = .15m;
    public decimal Defense { get; set; } = .15m;
    public decimal Reliability { get; set; } = .10m;
    public decimal Consistency { get; set; } = .05m;

    public void EnsureValid()
    {
        var values = new[] { Offense, Auto, Endgame, Defense, Reliability, Consistency };
        if (values.Any(x => x < 0) || Math.Abs(values.Sum() - 1m) > .0001m)
            throw new DomainValidationException("A soma dos pesos deve ser exatamente 100%.");
    }
}

public sealed class AuditLog : EntityBase
{
    public string OrganizationId { get; set; } = "default";
    public string UserId { get; set; } = "";
    public string UserEmail { get; set; } = "";
    public string Action { get; set; } = "";
    public string EntityId { get; set; } = "";
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class DomainValidationException(string message) : Exception(message);
