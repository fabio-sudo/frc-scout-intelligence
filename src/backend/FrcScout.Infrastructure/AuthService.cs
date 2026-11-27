using FrcScout.Application;
using FrcScout.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace FrcScout.Infrastructure;

public sealed record JwtOptions(string Issuer, string Audience, string Secret, int AccessTokenMinutes, int RefreshTokenDays);

public sealed class AuthService(
    IScoutDataStore store,
    IPasswordHasher<AppUser> passwordHasher,
    JwtOptions jwt) : IAuthService
{
    public async Task<AuthResult?> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var user = await store.FindUserByEmailAsync("default", request.Email.Trim(), ct);
        if (user is null || !user.IsActive) return null;
        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed) return null;
        var result = await IssueAsync(user, ct);
        await store.WriteAuditAsync(new AuditLog { UserId = user.Id, UserEmail = user.Email, Action = "LOGIN", EntityId = user.Id }, ct);
        return result;
    }

    public async Task<AuthResult?> RefreshAsync(string refreshToken, CancellationToken ct = default)
    {
        var hash = Hash(refreshToken);
        var user = await store.FindUserByRefreshTokenHashAsync("default", hash, ct);
        if (user is null) return null;
        var old = user.RefreshTokens.Single(token => token.TokenHash == hash && token.IsActive);
        old.RevokedAt = DateTimeOffset.UtcNow;
        return await IssueAsync(user, ct);
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken ct = default)
    {
        var hash = Hash(refreshToken);
        var user = await store.FindUserByRefreshTokenHashAsync("default", hash, ct);
        var token = user?.RefreshTokens.FirstOrDefault(x => x.TokenHash == hash);
        if (user is null || token is null) return;
        token.RevokedAt = DateTimeOffset.UtcNow;
        await store.UpsertUserAsync(user, ct);
    }

    public async Task<UserSummary> CreateUserAsync(CreateUserRequest request, CancellationToken ct = default)
    {
        if (await store.FindUserByEmailAsync("default", request.Email, ct) is not null)
            throw new DomainValidationException("Já existe um usuário com este e-mail.");
        var user = new AppUser
        {
            Name = request.Name.Trim(),
            Email = request.Email.Trim().ToLowerInvariant(),
            Role = request.Role
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        await store.UpsertUserAsync(user, ct);
        await store.WriteAuditAsync(new AuditLog { Action = "USER_CREATED", EntityId = user.Id, UserEmail = user.Email }, ct);
        return Summary(user);
    }

    private async Task<AuthResult> IssueAsync(AppUser user, CancellationToken ct)
    {
        var expires = DateTimeOffset.UtcNow.AddMinutes(jwt.AccessTokenMinutes);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(ClaimTypes.Name, user.Name),
            new Claim(ClaimTypes.Role, user.Role.ToString().ToUpperInvariant()),
            new Claim("organizationId", user.OrganizationId)
        };
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Secret)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(jwt.Issuer, jwt.Audience, claims, expires: expires.UtcDateTime, signingCredentials: credentials);
        var accessToken = new JwtSecurityTokenHandler().WriteToken(token);
        var refreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        user.RefreshTokens.RemoveAll(x => !x.IsActive);
        user.RefreshTokens.Add(new RefreshTokenRecord { TokenHash = Hash(refreshToken), ExpiresAt = DateTimeOffset.UtcNow.AddDays(jwt.RefreshTokenDays) });
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await store.UpsertUserAsync(user, ct);
        return new(accessToken, refreshToken, expires, Summary(user));
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static UserSummary Summary(AppUser user) => new(user.Id, user.Name, user.Email, user.Role.ToString().ToUpperInvariant());
}
