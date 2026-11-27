using FrcScout.Application;
using FrcScout.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;

namespace FrcScout.Infrastructure;

// Initialization never recreates user-deleted teams, events or observations.
public sealed class DemoDataSeeder(
    IDatabaseInitializer initializer,
    IScoutDataStore store,
    IPasswordHasher<AppUser> passwordHasher,
    IConfiguration configuration)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        await initializer.InitializeAsync(ct);
        var email = (configuration["BOOTSTRAP_ADMIN_EMAIL"] ?? "admin@frc.local").Trim().ToLowerInvariant();
        if (await store.FindUserByEmailAsync("default", email, ct) is not null) return;
        var user = new AppUser
        {
            Id = "bootstrap-admin",
            Name = "Administrador FRC",
            Email = email,
            Role = UserRole.Admin
        };
        user.PasswordHash = passwordHasher.HashPassword(user, configuration["BOOTSTRAP_ADMIN_PASSWORD"] ?? "ChangeMe123!");
        await store.UpsertUserAsync(user, ct);
    }
}
