using FrcScout.Application;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace FrcScout.Infrastructure;

public sealed class StatboticsClient : IStatboticsClient, IDisposable
{
    private readonly HttpClient httpClient;

    public StatboticsClient(string baseUrl)
    {
        httpClient = new HttpClient
        {
            BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(25)
        };
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("FrcScoutIntelligence/1.0");
    }

    public async Task<StatboticsTeamYearData?> GetTeamYearAsync(int teamNumber, int season, CancellationToken ct = default)
    {
        using var response = await GetWithRetryAsync($"team_year/{teamNumber}/{season}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        return Map(await ReadAsync(response, ct));
    }

    public async Task<IReadOnlyList<StatboticsTeamYearData>> GetTeamYearsAsync(int season, string country, CancellationToken ct = default)
    {
        var path = $"team_years?year={season}&country={Uri.EscapeDataString(country)}&limit=500";
        using var response = await GetWithRetryAsync(path, ct);
        var rows = await response.Content.ReadFromJsonAsync<List<TeamYearDto>>(cancellationToken: ct) ?? [];
        return rows.Select(Map).OrderBy(row => row.CountryRank <= 0 ? int.MaxValue : row.CountryRank).ThenBy(row => row.TeamNumber).ToArray();
    }

    public async Task<IReadOnlyList<StatboticsEventData>> GetEventsAsync(int season, string country, CancellationToken ct = default)
    {
        var path = $"events?year={season}&country={Uri.EscapeDataString(country)}&limit=100";
        using var response = await GetWithRetryAsync(path, ct);
        var rows = await response.Content.ReadFromJsonAsync<List<EventDto>>(cancellationToken: ct) ?? [];
        return rows.Select(Map).OrderBy(row => row.StartDate).ThenBy(row => row.Name).ToArray();
    }

    public async Task<StatboticsEventDetailData?> GetEventDetailAsync(string eventKey, CancellationToken ct = default)
    {
        using var eventResponse = await GetWithRetryAsync($"event/{Uri.EscapeDataString(eventKey)}", ct);
        if (eventResponse.StatusCode == HttpStatusCode.NotFound) return null;
        var eventRow = await eventResponse.Content.ReadFromJsonAsync<EventDto>(cancellationToken: ct)
            ?? throw new StatboticsUnavailableException("A Statbotics retornou um evento vazio.");

        using var teamsResponse = await GetWithRetryAsync($"team_events?event={Uri.EscapeDataString(eventKey)}&limit=1000", ct);
        using var matchesResponse = await GetWithRetryAsync($"matches?event={Uri.EscapeDataString(eventKey)}&limit=1000", ct);
        var teamRows = await teamsResponse.Content.ReadFromJsonAsync<List<TeamEventDto>>(cancellationToken: ct) ?? [];
        var matchRows = await matchesResponse.Content.ReadFromJsonAsync<List<MatchDto>>(cancellationToken: ct) ?? [];

        return new StatboticsEventDetailData(
            Map(eventRow),
            teamRows.Select(Map).ToArray(),
            matchRows.Select(Map).ToArray());
    }

    private async Task<HttpResponseMessage> GetWithRetryAsync(string path, CancellationToken ct)
    {
        Exception? lastError = null;
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                var response = await httpClient.GetAsync(path, ct);
                if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.NotFound) return response;
                if (response.StatusCode != HttpStatusCode.TooManyRequests && (int)response.StatusCode < 500)
                {
                    var status = (int)response.StatusCode;
                    response.Dispose();
                    throw new StatboticsUnavailableException($"A Statbotics recusou a consulta (HTTP {status}).");
                }

                lastError = new HttpRequestException($"HTTP {(int)response.StatusCode}");
                response.Dispose();
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                lastError = new TimeoutException("Tempo limite excedido.");
            }
            catch (HttpRequestException ex)
            {
                lastError = ex;
            }

            if (attempt < 3) await Task.Delay(TimeSpan.FromMilliseconds(250 * attempt * attempt), ct);
        }

        throw new StatboticsUnavailableException("A Statbotics está temporariamente indisponível. Os dados locais continuam disponíveis; tente consultar novamente mais tarde.", lastError);
    }

    private static async Task<TeamYearDto> ReadAsync(HttpResponseMessage response, CancellationToken ct)
        => await response.Content.ReadFromJsonAsync<TeamYearDto>(cancellationToken: ct)
           ?? throw new StatboticsUnavailableException("A Statbotics retornou uma resposta vazia.");

    private static StatboticsTeamYearData Map(TeamYearDto row) => new(
        row.Team,
        row.Year,
        row.Name,
        row.Country,
        row.State,
        row.RookieYear,
        row.Epa.TotalPoints,
        row.Epa.Breakdown.AutoPoints,
        row.Epa.Breakdown.TeleopPoints,
        row.Epa.Breakdown.EndgamePoints,
        row.Epa.Breakdown.TotalCoralPoints,
        row.Epa.Breakdown.TotalAlgaePoints,
        row.Record.WinRate,
        row.Record.Count,
        row.Epa.Ranks.Country.Rank,
        row.Epa.Ranks.Country.Percentile);

    private static StatboticsEventData Map(EventDto row) => new(
        row.Key,
        row.Year,
        row.Name,
        row.Country,
        row.State,
        DateOnly.Parse(row.StartDate),
        DateOnly.Parse(row.EndDate),
        row.Type,
        row.Week,
        string.IsNullOrWhiteSpace(row.StatusString) ? row.Status : row.StatusString,
        row.NumberOfTeams,
        row.CurrentMatch,
        row.QualificationMatches,
        row.Epa?.Max ?? 0,
        row.Epa?.Top8 ?? 0,
        row.Epa?.Top24 ?? 0,
        row.Epa?.Mean ?? 0,
        row.Metrics?.WinProbability?.Accuracy ?? 0,
        row.Metrics?.ScorePrediction?.RootMeanSquareError ?? 0,
        row.Video);

    private static StatboticsEventTeamData Map(TeamEventDto row) => new(
        row.Team,
        row.TeamName,
        row.Record?.Qualification?.Rank ?? 0,
        row.Record?.Qualification?.RankingPointsPerMatch ?? 0,
        row.Epa?.Unitless ?? 0,
        row.Epa?.TotalPoints ?? 0,
        row.Epa?.Breakdown?.AutoPoints ?? 0,
        row.Epa?.Breakdown?.TeleopPoints ?? 0,
        row.Epa?.Breakdown?.EndgamePoints ?? 0,
        row.Epa?.Breakdown?.EnergizedRankingPoint ?? 0,
        row.Epa?.Breakdown?.SuperchargedRankingPoint ?? 0,
        row.Epa?.Breakdown?.TraversalRankingPoint ?? 0,
        row.Record?.Qualification?.Wins ?? 0,
        row.Record?.Qualification?.Losses ?? 0,
        row.Record?.Qualification?.Ties ?? 0,
        row.Record?.Qualification?.RankingPoints ?? 0);

    private static StatboticsEventMatchData Map(MatchDto row) => new(
        row.Key,
        row.MatchName,
        row.Elimination,
        row.MatchNumber,
        row.Status,
        row.Time,
        row.Alliances?.Red?.TeamKeys ?? [],
        row.Alliances?.Blue?.TeamKeys ?? [],
        row.Prediction?.Winner ?? "",
        row.Prediction?.RedWinProbability ?? 0,
        row.Prediction?.RedScore ?? 0,
        row.Prediction?.BlueScore ?? 0,
        row.Result?.Winner ?? "",
        row.Result?.RedScore ?? 0,
        row.Result?.BlueScore ?? 0,
        row.Result?.RedAutoPoints ?? 0,
        row.Result?.BlueAutoPoints ?? 0,
        row.Result?.RedTeleopPoints ?? 0,
        row.Result?.BlueTeleopPoints ?? 0,
        row.Result?.RedEndgamePoints ?? 0,
        row.Result?.BlueEndgamePoints ?? 0,
        row.Video);

    public void Dispose() => httpClient.Dispose();

    private sealed class TeamYearDto
    {
        public int Team { get; set; }
        public int Year { get; set; }
        public string Name { get; set; } = "";
        public string Country { get; set; } = "";
        public string? State { get; set; }
        [JsonPropertyName("rookie_year")] public int? RookieYear { get; set; }
        public EpaDto Epa { get; set; } = new();
        public RecordDto Record { get; set; } = new();
    }

    private sealed class EpaDto
    {
        [JsonPropertyName("total_points")] public decimal TotalPoints { get; set; }
        public BreakdownDto Breakdown { get; set; } = new();
        public RanksDto Ranks { get; set; } = new();
    }

    private sealed class BreakdownDto
    {
        [JsonPropertyName("auto_points")] public decimal AutoPoints { get; set; }
        [JsonPropertyName("teleop_points")] public decimal TeleopPoints { get; set; }
        [JsonPropertyName("endgame_points")] public decimal EndgamePoints { get; set; }
        [JsonPropertyName("total_coral_points")] public decimal TotalCoralPoints { get; set; }
        [JsonPropertyName("total_algae_points")] public decimal TotalAlgaePoints { get; set; }
    }

    private sealed class RanksDto { public RankDto Country { get; set; } = new(); }
    private sealed class RankDto { public int Rank { get; set; } public decimal Percentile { get; set; } }
    private sealed class RecordDto { public int Count { get; set; } [JsonPropertyName("winrate")] public decimal WinRate { get; set; } }

    private sealed class EventDto
    {
        public string Key { get; set; } = "";
        public int Year { get; set; }
        public string Name { get; set; } = "";
        public string Country { get; set; } = "";
        public string? State { get; set; }
        [JsonPropertyName("start_date")] public string StartDate { get; set; } = "0001-01-01";
        [JsonPropertyName("end_date")] public string EndDate { get; set; } = "0001-01-01";
        public string Type { get; set; } = "";
        public int Week { get; set; }
        public string? Video { get; set; }
        public string Status { get; set; } = "";
        [JsonPropertyName("status_str")] public string StatusString { get; set; } = "";
        [JsonPropertyName("num_teams")] public int NumberOfTeams { get; set; }
        [JsonPropertyName("current_match")] public int CurrentMatch { get; set; }
        [JsonPropertyName("qual_matches")] public int QualificationMatches { get; set; }
        public EventEpaDto? Epa { get; set; }
        public EventMetricsDto? Metrics { get; set; }
    }

    private sealed class EventEpaDto
    {
        public decimal Max { get; set; }
        [JsonPropertyName("top_8")] public decimal Top8 { get; set; }
        [JsonPropertyName("top_24")] public decimal Top24 { get; set; }
        public decimal Mean { get; set; }
    }

    private sealed class EventMetricsDto
    {
        [JsonPropertyName("win_prob")] public WinProbabilityDto? WinProbability { get; set; }
        [JsonPropertyName("score_pred")] public ScorePredictionDto? ScorePrediction { get; set; }
    }

    private sealed class WinProbabilityDto
    {
        [JsonPropertyName("acc")] public decimal Accuracy { get; set; }
    }

    private sealed class ScorePredictionDto
    {
        [JsonPropertyName("rmse")] public decimal RootMeanSquareError { get; set; }
    }

    private sealed class TeamEventDto
    {
        public int Team { get; set; }
        [JsonPropertyName("team_name")] public string TeamName { get; set; } = "";
        public TeamEventEpaDto? Epa { get; set; }
        public TeamEventRecordDto? Record { get; set; }
    }

    private sealed class TeamEventEpaDto
    {
        [JsonPropertyName("total_points")] public decimal? TotalPoints { get; set; }
        public decimal? Unitless { get; set; }
        public TeamEventBreakdownDto? Breakdown { get; set; }
    }

    private sealed class TeamEventBreakdownDto
    {
        [JsonPropertyName("auto_points")] public decimal? AutoPoints { get; set; }
        [JsonPropertyName("teleop_points")] public decimal? TeleopPoints { get; set; }
        [JsonPropertyName("endgame_points")] public decimal? EndgamePoints { get; set; }
        [JsonPropertyName("energized_rp")] public decimal? EnergizedRankingPoint { get; set; }
        [JsonPropertyName("supercharged_rp")] public decimal? SuperchargedRankingPoint { get; set; }
        [JsonPropertyName("traversal_rp")] public decimal? TraversalRankingPoint { get; set; }
    }

    private sealed class TeamEventRecordDto
    {
        [JsonPropertyName("qual")] public QualificationRecordDto? Qualification { get; set; }
    }

    private sealed class QualificationRecordDto
    {
        public int? Wins { get; set; }
        public int? Losses { get; set; }
        public int? Ties { get; set; }
        public int? Rank { get; set; }
        [JsonPropertyName("rps")] public int? RankingPoints { get; set; }
        [JsonPropertyName("rps_per_match")] public decimal? RankingPointsPerMatch { get; set; }
    }

    private sealed class MatchDto
    {
        public string Key { get; set; } = "";
        [JsonPropertyName("match_name")] public string MatchName { get; set; } = "";
        [JsonPropertyName("elim")] public bool Elimination { get; set; }
        [JsonPropertyName("match_number")] public int MatchNumber { get; set; }
        public string Status { get; set; } = "";
        public long Time { get; set; }
        public string? Video { get; set; }
        public MatchAlliancesDto? Alliances { get; set; }
        [JsonPropertyName("pred")] public MatchPredictionDto? Prediction { get; set; }
        public MatchResultDto? Result { get; set; }
    }

    private sealed class MatchAlliancesDto
    {
        public MatchAllianceDto? Red { get; set; }
        public MatchAllianceDto? Blue { get; set; }
    }

    private sealed class MatchAllianceDto
    {
        [JsonPropertyName("team_keys")] public int[] TeamKeys { get; set; } = [];
    }

    private sealed class MatchPredictionDto
    {
        public string? Winner { get; set; }
        [JsonPropertyName("red_win_prob")] public decimal? RedWinProbability { get; set; }
        [JsonPropertyName("red_score")] public decimal? RedScore { get; set; }
        [JsonPropertyName("blue_score")] public decimal? BlueScore { get; set; }
    }

    private sealed class MatchResultDto
    {
        public string? Winner { get; set; }
        [JsonPropertyName("red_score")] public decimal? RedScore { get; set; }
        [JsonPropertyName("blue_score")] public decimal? BlueScore { get; set; }
        [JsonPropertyName("red_auto_points")] public decimal? RedAutoPoints { get; set; }
        [JsonPropertyName("blue_auto_points")] public decimal? BlueAutoPoints { get; set; }
        [JsonPropertyName("red_teleop_points")] public decimal? RedTeleopPoints { get; set; }
        [JsonPropertyName("blue_teleop_points")] public decimal? BlueTeleopPoints { get; set; }
        [JsonPropertyName("red_endgame_points")] public decimal? RedEndgamePoints { get; set; }
        [JsonPropertyName("blue_endgame_points")] public decimal? BlueEndgamePoints { get; set; }
    }
}
