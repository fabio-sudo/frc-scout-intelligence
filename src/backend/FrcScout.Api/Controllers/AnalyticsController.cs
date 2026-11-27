using FrcScout.Application;
using FrcScout.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FrcScout.Api.Controllers;

[ApiController]
[Route("api/analytics")]
[Authorize(Roles = "ADMIN,ANALYST")]
public sealed class AnalyticsController(
    IScoutDataStore store,
    TeamAnalyticsService teams,
    AllianceAnalyticsService alliances,
    CombinationAnalyzerService combinations,
    AllianceFitService allianceFit) : ControllerBase
{
    [HttpGet("team/{teamNumber:int}")]
    public async Task<ActionResult<TeamAnalytics>> Team(int teamNumber, [FromQuery] string eventId, [FromQuery] int season = 2026, CancellationToken ct = default)
        => await teams.GetAsync(season, teamNumber, eventId, ct) is { } result ? Ok(result) : NotFound();

    [HttpPost("alliance")]
    public async Task<ActionResult<AllianceProjection>> Alliance(AllianceRequest request, CancellationToken ct)
        => await alliances.ProjectAsync(request.Season, request.EventId, request.TeamNumbers, ct) is { } result ? Ok(result) : NotFound();

    [HttpPost("combinations")]
    public Task<IReadOnlyList<CombinationResult>> Combinations(CombinationRequest request, CancellationToken ct)
        => combinations.TopAsync(request.Season, request.EventId, request.TeamNumbers, request.Take, request.PrimaryTeamNumber, ct);

    [HttpGet("ranking")]
    public async Task<IReadOnlyList<TeamAnalytics>> Ranking([FromQuery] string eventId, [FromQuery] int season = 2026, CancellationToken ct = default)
    {
        var ranking = new List<TeamAnalytics>();
        foreach (var team in await store.GetTeamsAsync(season, ct))
            if (await teams.GetAsync(season, team.TeamNumber, eventId, ct) is { MatchesScouted: > 0 } analytics)
                ranking.Add(analytics);
        return ranking.OrderByDescending(x => x.OverallScore).ToArray();
    }

    [HttpPost("alliance-fit")]
    public Task<IReadOnlyList<AllianceFitRecommendation>> AllianceFit(AllianceFitRequest request, CancellationToken ct)
        => allianceFit.RecommendAsync(request, ct);
}

public sealed record AllianceRequest(int Season, string EventId, IReadOnlyList<int> TeamNumbers);
public sealed record CombinationRequest(int Season, string EventId, IReadOnlyList<int> TeamNumbers, int Take = 10, int? PrimaryTeamNumber = null);

[ApiController]
[Route("api/settings/scoring")]
[Authorize(Roles = "ADMIN,ANALYST")]
public sealed class ScoringSettingsController(IScoutDataStore store) : ControllerBase
{
    [HttpGet]
    public Task<ScoringSettings> Get(CancellationToken ct) => store.GetScoringSettingsAsync("default", ct);

    [HttpPut]
    public async Task<ActionResult<ScoringSettings>> Put(ScoringSettings settings, CancellationToken ct)
    {
        settings.Id = "scoring";
        settings.OrganizationId = "default";
        settings.EnsureValid();
        return Ok(await store.UpsertScoringSettingsAsync(settings, ct));
    }
}
