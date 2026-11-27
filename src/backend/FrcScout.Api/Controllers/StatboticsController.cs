using FrcScout.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FrcScout.Api.Controllers;

[ApiController]
[Route("api/statbotics")]
[Authorize]
public sealed class StatboticsController(StatboticsBrazilQueryService queryService) : ControllerBase
{
    [HttpGet("teams")]
    public Task<IReadOnlyList<StatboticsTeamYearData>> Teams([FromQuery] int season, CancellationToken ct)
        => queryService.GetTeamsAsync(season, ct);

    [HttpGet("team/{teamNumber:int}")]
    public async Task<ActionResult<StatboticsTeamYearData>> Team(int teamNumber, [FromQuery] int season, CancellationToken ct)
        => await queryService.GetTeamAsync(teamNumber, season, ct) is { } data ? Ok(data) : NotFound();

    [HttpGet("events")]
    public Task<IReadOnlyList<StatboticsEventData>> Events([FromQuery] int season, CancellationToken ct)
        => queryService.GetEventsAsync(season, ct);

    [HttpGet("events/{eventKey}")]
    public async Task<ActionResult<StatboticsEventDetailData>> Event(string eventKey, CancellationToken ct)
        => await queryService.GetEventDetailAsync(eventKey, ct) is { } data ? Ok(data) : NotFound();
}
