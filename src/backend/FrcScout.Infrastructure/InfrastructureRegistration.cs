using FrcScout.Application;
using FrcScout.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FrcScout.Infrastructure;

public static class InfrastructureRegistration
{
    public const string EmulatorKey = "C2y6yDjf5/R+ob0N8A7Cgv30VRDJIWEHLM+4QDU5DE2nQ9nDuVTqobD4b8mGGyPMbIZnqyMsEcaGQy67XIw/Jw==";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, bool isDevelopment)
    {
        var emulator = bool.TryParse(configuration["COSMOS_EMULATOR"], out var useEmulator) && useEmulator;
        var cosmos = new CosmosOptions(
            configuration["COSMOS_ENDPOINT"] ?? "https://localhost:8081",
            configuration["COSMOS_KEY"] is { Length: > 0 } key ? key : EmulatorKey,
            configuration["COSMOS_DATABASE"] ?? "FrcScoutDB",
            emulator);
        var jwt = new JwtOptions(
            configuration["JWT_ISSUER"] ?? "FrcScout",
            configuration["JWT_AUDIENCE"] ?? "FrcScoutWeb",
            configuration["JWT_SECRET"] ?? throw new InvalidOperationException("JWT_SECRET não foi configurado."),
            int.TryParse(configuration["JWT_ACCESS_TOKEN_MINUTES"], out var minutes) ? minutes : 15,
            int.TryParse(configuration["JWT_REFRESH_TOKEN_DAYS"], out var days) ? days : 7);

        services.AddSingleton(cosmos);
        services.AddSingleton(jwt);
        services.AddSingleton(_ =>
        {
            var clientOptions = new CosmosClientOptions
            {
                ConnectionMode = ConnectionMode.Gateway,
                UseSystemTextJsonSerializerWithOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)
                {
                    Converters = { new JsonStringEnumConverter() }
                }
            };
            if (isDevelopment && emulator)
            {
                clientOptions.HttpClientFactory = () => new HttpClient(new HttpClientHandler
                {
                    ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
                });
            }
            return new CosmosClient(cosmos.Endpoint, cosmos.Key, clientOptions);
        });
        services.AddSingleton<CosmosScoutDataStore>();
        services.AddSingleton<IScoutDataStore>(sp => sp.GetRequiredService<CosmosScoutDataStore>());
        services.AddSingleton<IDatabaseInitializer>(sp => sp.GetRequiredService<CosmosScoutDataStore>());
        services.AddSingleton<IStatboticsClient>(_ => new StatboticsClient(
            configuration["STATBOTICS_BASE_URL"] ?? "https://api.statbotics.io/v3"));
        services.AddSingleton<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
        services.AddScoped<IAuthService, AuthService>();
        return services;
    }
}
