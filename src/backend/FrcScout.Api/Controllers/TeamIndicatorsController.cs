using FrcScout.Application;
using FrcScout.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FrcScout.Api.Controllers;

[ApiController]
[Route("api/team-indicators")]
[Authorize]
public sealed class TeamIndicatorsController(IScoutDataStore store, TeamIndicatorService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<TeamSeasonIndicators>> List([FromQuery] int season = 2026, CancellationToken ct = default)
        => service.ListAsync(season, ct);

    [HttpGet("{teamNumber:int}")]
    public async Task<ActionResult<TeamSeasonIndicators>> Get(int teamNumber, [FromQuery] int season = 2026, CancellationToken ct = default)
        => await service.GetAsync(season, teamNumber, ct) is { } result ? Ok(result) : NotFound();

    [HttpPut("{teamNumber:int}")]
    [Authorize(Roles = "ADMIN,ANALYST")]
    public async Task<ActionResult<TeamSeasonIndicators>> Put(
        int teamNumber,
        [FromQuery] int season,
        UpdateTeamIndicatorsRequest request,
        CancellationToken ct)
    {
        var saved = await service.UpdateAsync(season, teamNumber, request, ct);
        if (saved is null) return NotFound();
        await store.WriteAuditAsync(new AuditLog
        {
            UserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "",
            UserEmail = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "",
            Action = "UPDATE_TEAM_INDICATORS",
            EntityId = saved.Id
        }, ct);
        return Ok(saved);
    }
}
