using FluentValidation;
using FrcScout.Api;
using FrcScout.Application;
using FrcScout.Domain;
using FrcScout.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails();
builder.Services.AddValidatorsFromAssemblyContaining<TeamValidator>();

builder.Services.AddSingleton<IGameRulesProvider, GameRules2026>();
builder.Services.AddSingleton<ConsistencyCalculator>();
builder.Services.AddSingleton<ReliabilityCalculator>();
builder.Services.AddSingleton<ScoutScoreCalculator>();
builder.Services.AddScoped<CompetitionService>();
builder.Services.AddScoped<TeamAnalyticsService>();
builder.Services.AddScoped<AllianceAnalyticsService>();
builder.Services.AddScoped<CombinationAnalyzerService>();
builder.Services.AddScoped<TeamIndicatorService>();
builder.Services.AddScoped<AllianceFitService>();
builder.Services.AddScoped<StatboticsBrazilQueryService>();
builder.Services.AddScoped<DemoDataSeeder>();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment.IsDevelopment());

var jwtSecret = builder.Configuration["JWT_SECRET"] ?? throw new InvalidOperationException("JWT_SECRET não foi configurado.");
if (Encoding.UTF8.GetByteCount(jwtSecret) < 32)
    throw new InvalidOperationException("JWT_SECRET precisa ter pelo menos 32 bytes.");
if (!builder.Environment.IsDevelopment() && jwtSecret.StartsWith("CHANGE_ME", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("JWT_SECRET de exemplo não pode ser usado fora do ambiente de desenvolvimento.");
var jwtIssuer = builder.Configuration["JWT_ISSUER"] ?? "FrcScout";
var jwtAudience = builder.Configuration["JWT_AUDIENCE"] ?? "FrcScoutWeb";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtIssuer,
        ValidAudience = jwtAudience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
        ClockSkew = TimeSpan.FromSeconds(20)
    };
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});

var origins = (builder.Configuration["CORS_ORIGINS"] ?? "http://localhost:5173,http://localhost:3000")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    .Concat(builder.Environment.IsDevelopment()
        ? ["http://localhost:5173", "http://127.0.0.1:5173", "http://localhost:3000", "http://127.0.0.1:3000"]
        : [])
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

app.UseMiddleware<ApiExceptionMiddleware>();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

using (var scope = app.Services.CreateScope())
{
    var seeder = scope.ServiceProvider.GetRequiredService<DemoDataSeeder>();
    await seeder.SeedAsync();
}

app.Run();

public partial class Program;
