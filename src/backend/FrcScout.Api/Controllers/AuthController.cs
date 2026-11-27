using FrcScout.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FrcScout.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService auth) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        var result = await auth.LoginAsync(request, ct);
        return result is null ? Unauthorized(new { message = "E-mail ou senha inválidos." }) : Ok(result);
    }

    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(RefreshRequest request, CancellationToken ct)
    {
        var result = await auth.RefreshAsync(request.RefreshToken, ct);
        return result is null ? Unauthorized(new { message = "Refresh token inválido ou expirado." }) : Ok(result);
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(RefreshRequest request, CancellationToken ct)
    {
        await auth.LogoutAsync(request.RefreshToken, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/users")]
[Authorize(Roles = "ADMIN")]
public sealed class UsersController(IAuthService auth) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<UserSummary>> Create(CreateUserRequest request, CancellationToken ct)
        => Created("", await auth.CreateUserAsync(request, ct));
}
