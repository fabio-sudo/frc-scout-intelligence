using FrcScout.Application;
using FrcScout.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FrcScout.Api.Controllers;

[ApiController]
[Route("api/teams")]
[Authorize]
public sealed class TeamsController(IScoutDataStore store, CompetitionService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<Team>> List([FromQuery] int season = 2026, CancellationToken ct = default) => store.GetTeamsAsync(season, ct);

    [HttpGet("{teamNumber:int}")]
    public async Task<ActionResult<Team>> Get(int teamNumber, [FromQuery] int season = 2026, CancellationToken ct = default)
        => await store.FindTeamByNumberAsync(season, teamNumber, ct) is { } team ? Ok(team) : NotFound();

    [HttpPost]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<Team>> Create(Team team, CancellationToken ct)
    {
        var saved = await service.SaveTeamAsync(team, ct);
        await Audit("CREATE_TEAM", saved.Id, ct);
        return CreatedAtAction(nameof(Get), new { teamNumber = saved.TeamNumber, season = saved.Season }, saved);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<Team>> Update(string id, Team team, CancellationToken ct)
    {
        team.Id = id;
        var saved = await service.SaveTeamAsync(team, ct);
        await Audit("UPDATE_TEAM", saved.Id, ct);
        return Ok(saved);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Delete(string id, [FromQuery] int season = 2026, CancellationToken ct = default)
    {
        if (!await service.DeleteTeamAsync(id, season, ct)) return NotFound();
        await Audit("DELETE_TEAM", id, ct);
        return NoContent();
    }

    private Task Audit(string action, string entityId, CancellationToken ct) => store.WriteAuditAsync(new AuditLog
    {
        UserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "",
        UserEmail = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "",
        Action = action,
        EntityId = entityId
    }, ct);
}

[ApiController]
[Route("api/events")]
[Authorize]
public sealed class EventsController(IScoutDataStore store) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<FrcEvent>> List([FromQuery] int season = 2026, CancellationToken ct = default) => store.GetEventsAsync(season, ct);

    [HttpPost]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<FrcEvent>> Create(FrcEvent frcEvent, CancellationToken ct)
    {
        frcEvent.EnsureValid();
        if ((await store.GetEventsAsync(frcEvent.Season, ct)).Any(item => item.EventCode.Equals(frcEvent.EventCode, StringComparison.OrdinalIgnoreCase)))
            throw new DomainValidationException($"O código {frcEvent.EventCode} já está em uso nesta temporada.");
        var saved = await store.UpsertEventAsync(frcEvent, ct);
        await Audit("CREATE_EVENT", saved.Id, ct);
        return Created("", saved);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Delete(string id, [FromQuery] int season, CancellationToken ct)
    {
        if (await store.GetEventAsync(id, season, ct) is null) return NotFound();
        await store.DeleteEventCascadeAsync(id, season, ct);
        await Audit("DELETE_EVENT_CASCADE", id, ct);
        return NoContent();
    }

    private Task Audit(string action, string entityId, CancellationToken ct) => store.WriteAuditAsync(new AuditLog
    {
        UserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "",
        UserEmail = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "",
        Action = action,
        EntityId = entityId
    }, ct);
}

[ApiController]
[Route("api/matches")]
[Authorize]
public sealed class MatchesController(IScoutDataStore store, CompetitionService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<MatchRecord>> List([FromQuery] string eventId, CancellationToken ct) => store.GetMatchesAsync(eventId, ct);

    [HttpGet("{id}")]
    public async Task<ActionResult<MatchRecord>> Get(string id, [FromQuery] string eventId, CancellationToken ct)
        => await store.GetMatchAsync(id, eventId, ct) is { } match ? Ok(match) : NotFound();

    [HttpPost]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<MatchRecord>> Create(MatchRecord match, CancellationToken ct)
    {
        var saved = await service.SaveMatchAsync(match, ct);
        await Audit("CREATE_MATCH", saved.Id, ct);
        return CreatedAtAction(nameof(Get), new { id = saved.Id, eventId = saved.EventId }, saved);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Delete(string id, [FromQuery] string eventId, CancellationToken ct)
    {
        if (await store.GetMatchAsync(id, eventId, ct) is null) return NotFound();
        await store.DeleteMatchCascadeAsync(id, eventId, ct);
        await Audit("DELETE_MATCH_CASCADE", id, ct);
        return NoContent();
    }

    private Task Audit(string action, string entityId, CancellationToken ct) => store.WriteAuditAsync(new AuditLog
    {
        UserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "",
        UserEmail = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "",
        Action = action,
        EntityId = entityId
    }, ct);
}
