using FrcScout.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FrcScout.Api.Controllers;

[ApiController]
[AllowAnonymous]
public sealed class HealthController(IScoutDataStore store, IWebHostEnvironment environment) : ControllerBase
{
    [HttpGet("/health")]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        try
        {
            await store.GetTeamsAsync(2026, ct);
            return Ok(new { status = "healthy", api = "healthy", database = "healthy", timestamp = DateTimeOffset.UtcNow, environment = environment.EnvironmentName });
        }
        catch
        {
            return StatusCode(503, new { status = "unhealthy", api = "healthy", database = "unhealthy", timestamp = DateTimeOffset.UtcNow, environment = environment.EnvironmentName });
        }
    }
}
