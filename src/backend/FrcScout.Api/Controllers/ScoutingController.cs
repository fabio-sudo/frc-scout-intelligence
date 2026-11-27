using FrcScout.Application;
using FrcScout.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FrcScout.Api.Controllers;

[ApiController]
[Route("api/scouting")]
[Authorize(Roles = "ADMIN,ANALYST,SCOUT")]
public sealed class ScoutingController(IScoutDataStore store, CompetitionService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ScoutReport>> List([FromQuery] string eventId, [FromQuery] string? teamId, CancellationToken ct)
        => store.GetScoutReportsAsync(eventId, teamId, ct);

    [HttpPost]
    public async Task<ActionResult<ScoutReport>> Save(ScoutReport report, CancellationToken ct)
    {
        var saved = await service.SaveScoutReportAsync(report, ct);
        await Audit("SAVE_SCOUT_REPORT", saved.Id, ct);
        return Ok(saved);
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
[Route("api/pit-scouting")]
[Authorize(Roles = "ADMIN,ANALYST,SCOUT")]
public sealed class PitScoutingController(IScoutDataStore store) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<PitScoutReport>> List([FromQuery] string eventId, CancellationToken ct) => store.GetPitReportsAsync(eventId, ct);

    [HttpPost]
    public async Task<ActionResult<PitScoutReport>> Save(PitScoutReport report, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(report.TeamId) || string.IsNullOrWhiteSpace(report.EventId))
            throw new DomainValidationException("Equipe e evento são obrigatórios.");
        report.Id = PitScoutReport.DeterministicId(report.EventId, report.TeamId);
        var saved = await store.UpsertPitReportAsync(report, ct);
        await Audit("SAVE_PIT_REPORT", saved.Id, ct);
        return Ok(saved);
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
[Route("api/assignments")]
[Authorize]
public sealed class AssignmentsController(IScoutDataStore store) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ScoutAssignment>> List([FromQuery] string eventId, CancellationToken ct) => store.GetAssignmentsAsync(eventId, ct);

    [HttpPost]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<ScoutAssignment>> Save(ScoutAssignment assignment, CancellationToken ct)
    {
        if (assignment.Station is < 1 or > 3) throw new DomainValidationException("A estação deve estar entre 1 e 3.");
        var saved = await store.UpsertAssignmentAsync(assignment, ct);
        await Audit("SAVE_SCOUT_ASSIGNMENT", saved.Id, ct);
        return Ok(saved);
    }

    private Task Audit(string action, string entityId, CancellationToken ct) => store.WriteAuditAsync(new AuditLog
    {
        UserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "",
        UserEmail = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "",
        Action = action,
        EntityId = entityId
    }, ct);
}
