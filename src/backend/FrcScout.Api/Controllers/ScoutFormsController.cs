using FrcScout.Application;
using FrcScout.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FrcScout.Api.Controllers;

[ApiController]
[Route("api/scout-forms")]
[Authorize(Roles = "ADMIN,ANALYST,SCOUT")]
public sealed class ScoutFormsController(IScoutDataStore store) : ControllerBase
{
    [HttpGet("{season:int}")]
    public async Task<ActionResult<ScoutFormDefinition>> Get(int season, CancellationToken ct)
        => Ok(StandardScoutFields.IncludeIn(await store.GetScoutFormAsync(season, ct) ?? ScoutFormDefinition.CreateDefault(season)));

    [HttpPut("{season:int}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<ScoutFormDefinition>> Put(int season, ScoutFormDefinition definition, CancellationToken ct)
    {
        definition.Id = $"scout-form-{season}";
        definition.OrganizationId = "default";
        definition.Season = season;
        StandardScoutFields.IncludeIn(definition);
        for (var index = 0; index < definition.Fields.Count; index++)
        {
            if (string.IsNullOrWhiteSpace(definition.Fields[index].Id))
                definition.Fields[index].Id = Guid.NewGuid().ToString("N");
            definition.Fields[index].Order = (index + 1) * 10;
        }
        definition.UpdatedAt = DateTimeOffset.UtcNow;
        definition.EnsureValid();
        return Ok(await store.UpsertScoutFormAsync(definition, ct));
    }
}
