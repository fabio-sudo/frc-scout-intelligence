using FrcScout.Domain;

namespace FrcScout.Application;

public sealed record StatboticsTeamYearData(
    int TeamNumber,
    int Season,
    string Name,
    string Country,
    string? State,
    int? RookieYear,
    decimal TotalEpa,
    decimal AutoEpa,
    decimal TeleopEpa,
    decimal EndgameEpa,
    decimal CoralEpa,
    decimal AlgaeEpa,
    decimal WinRate,
    int MatchesPlayed,
    int CountryRank,
    decimal CountryPercentile);

public sealed record StatboticsEventData(
    string Key,
    int Season,
    string Name,
    string Country,
    string? State,
    DateOnly StartDate,
    DateOnly EndDate,
    string Type,
    int Week,
    string Status,
    int TeamCount,
    int CurrentMatch,
    int QualificationMatches,
    decimal MaxEpa,
    decimal Top8Epa,
    decimal Top24Epa,
    decimal MeanEpa,
    decimal WinPredictionAccuracy,
    decimal ScorePredictionRmse,
    string? VideoUrl);

public sealed record StatboticsEventTeamData(
    int TeamNumber,
    string Name,
    int Rank,
    decimal RankingScore,
    decimal UnitlessEpa,
    decimal TotalEpa,
    decimal AutoEpa,
    decimal TeleopEpa,
    decimal EndgameEpa,
    decimal EnergizedRpEpa,
    decimal SuperchargedRpEpa,
    decimal TraversalRpEpa,
    int Wins,
    int Losses,
    int Ties,
    int RankingPoints);

public sealed record StatboticsEventMatchData(
    string Key,
    string Name,
    bool IsElimination,
    int MatchNumber,
    string Status,
    long ScheduledTime,
    IReadOnlyList<int> RedTeams,
    IReadOnlyList<int> BlueTeams,
    string PredictedWinner,
    decimal RedWinProbability,
    decimal PredictedRedScore,
    decimal PredictedBlueScore,
    string Winner,
    decimal RedScore,
    decimal BlueScore,
    decimal RedAutoPoints,
    decimal BlueAutoPoints,
    decimal RedTeleopPoints,
    decimal BlueTeleopPoints,
    decimal RedEndgamePoints,
    decimal BlueEndgamePoints,
    string? VideoId);

public sealed record StatboticsEventDetailData(
    StatboticsEventData Event,
    IReadOnlyList<StatboticsEventTeamData> Teams,
    IReadOnlyList<StatboticsEventMatchData> Matches);

public sealed class StatboticsUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);

public interface IStatboticsClient
{
    Task<StatboticsTeamYearData?> GetTeamYearAsync(int teamNumber, int season, CancellationToken ct = default);
    Task<IReadOnlyList<StatboticsTeamYearData>> GetTeamYearsAsync(int season, string country, CancellationToken ct = default);
    Task<IReadOnlyList<StatboticsEventData>> GetEventsAsync(int season, string country, CancellationToken ct = default);
    Task<StatboticsEventDetailData?> GetEventDetailAsync(string eventKey, CancellationToken ct = default);
}

public sealed class StatboticsBrazilQueryService(IStatboticsClient client)
{
    public const string Country = "Brazil";
    public const string Source = "Consulta somente leitura — Statbotics REST API v3, Brasil.";

    public async Task<IReadOnlyList<StatboticsTeamYearData>> GetTeamsAsync(int season, CancellationToken ct = default)
    {
        if (season is < 1992 or > 2200) throw new DomainValidationException("A temporada é inválida.");
        var rows = await client.GetTeamYearsAsync(season, Country, ct);
        return rows
            .Where(row => row.Season == season && row.Country.Equals(Country, StringComparison.OrdinalIgnoreCase))
            .OrderBy(row => row.CountryRank <= 0 ? int.MaxValue : row.CountryRank)
            .ThenBy(row => row.TeamNumber)
            .ToArray();
    }

    public async Task<StatboticsTeamYearData?> GetTeamAsync(int teamNumber, int season, CancellationToken ct = default)
    {
        if (teamNumber <= 0) throw new DomainValidationException("O número da equipe é inválido.");
        if (season is < 1992 or > 2200) throw new DomainValidationException("A temporada é inválida.");

        var row = await client.GetTeamYearAsync(teamNumber, season, ct);
        return row is not null
               && row.Season == season
               && row.Country.Equals(Country, StringComparison.OrdinalIgnoreCase)
            ? row
            : null;
    }

    public async Task<IReadOnlyList<StatboticsEventData>> GetEventsAsync(int season, CancellationToken ct = default)
    {
        if (season is < 1992 or > 2200) throw new DomainValidationException("A temporada é inválida.");
        var rows = await client.GetEventsAsync(season, Country, ct);
        return rows
            .Where(row => row.Season == season && row.Country.Equals(Country, StringComparison.OrdinalIgnoreCase))
            .OrderBy(row => row.StartDate)
            .ThenBy(row => row.Name)
            .ToArray();
    }

    public async Task<StatboticsEventDetailData?> GetEventDetailAsync(string eventKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(eventKey) || eventKey.Length > 40)
            throw new DomainValidationException("O código do evento é inválido.");

        var detail = await client.GetEventDetailAsync(eventKey.Trim(), ct);
        return detail is not null
               && detail.Event.Country.Equals(Country, StringComparison.OrdinalIgnoreCase)
               && detail.Event.Key.Equals(eventKey.Trim(), StringComparison.OrdinalIgnoreCase)
            ? detail with
            {
                Teams = detail.Teams.OrderBy(team => team.Rank <= 0 ? int.MaxValue : team.Rank).ThenBy(team => team.TeamNumber).ToArray(),
                Matches = detail.Matches.OrderBy(match => match.ScheduledTime).ThenBy(match => match.MatchNumber).ToArray()
            }
            : null;
    }
}
