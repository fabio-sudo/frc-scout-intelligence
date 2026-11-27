using FrcScout.Application;
using FrcScout.Domain;
using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Cosmos.Linq;
using System.Net;

namespace FrcScout.Infrastructure;

public sealed class CosmosScoutDataStore(CosmosClient client, CosmosOptions options) : IScoutDataStore, IDatabaseInitializer
{
    private Database Database => client.GetDatabase(options.Database);
    private Container Users => Database.GetContainer("Users");
    private Container Teams => Database.GetContainer("Teams");
    private Container TeamIndicators => Database.GetContainer("TeamIndicators");
    private Container Events => Database.GetContainer("Events");
    private Container Matches => Database.GetContainer("Matches");
    private Container Reports => Database.GetContainer("ScoutReports");
    private Container PitReports => Database.GetContainer("PitScoutReports");
    private Container Assignments => Database.GetContainer("ScoutAssignments");
    private Container Settings => Database.GetContainer("Settings");
    private Container AuditLogs => Database.GetContainer("AuditLogs");

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        var database = await client.CreateDatabaseIfNotExistsAsync(options.Database, cancellationToken: ct);
        var containers = new[]
        {
            new ContainerProperties("Users", "/organizationId"),
            new ContainerProperties("Teams", "/season") { UniqueKeyPolicy = Unique("/season", "/teamNumber") },
            new ContainerProperties("TeamIndicators", "/season") { UniqueKeyPolicy = Unique("/season", "/teamNumber") },
            new ContainerProperties("Events", "/season") { UniqueKeyPolicy = Unique("/season", "/eventCode") },
            new ContainerProperties("Matches", "/eventId") { UniqueKeyPolicy = Unique("/eventId", "/matchType", "/matchNumber") },
            new ContainerProperties("ScoutReports", "/eventId"),
            new ContainerProperties("PitScoutReports", "/eventId"),
            new ContainerProperties("ScoutAssignments", "/eventId"),
            new ContainerProperties("Settings", "/organizationId"),
            new ContainerProperties("AuditLogs", "/organizationId")
        };
        foreach (var container in containers)
            await database.Database.CreateContainerIfNotExistsAsync(container, throughput: 400, cancellationToken: ct);
    }

    private static UniqueKeyPolicy Unique(params string[] paths)
    {
        var policy = new UniqueKeyPolicy();
        var key = new UniqueKey();
        foreach (var path in paths) key.Paths.Add(path);
        policy.UniqueKeys.Add(key);
        return policy;
    }

    public Task<IReadOnlyList<Team>> GetTeamsAsync(int season, CancellationToken ct = default)
        => QueryAsync<Team>(Teams, "SELECT * FROM c WHERE c.season = @season ORDER BY c.teamNumber", new Dictionary<string, object> { ["@season"] = season }, new PartitionKey(season), ct);

    public Task<Team?> GetTeamAsync(string id, int season, CancellationToken ct = default) => ReadAsync<Team>(Teams, id, new PartitionKey(season), ct);

    public async Task<Team?> FindTeamByNumberAsync(int season, int teamNumber, CancellationToken ct = default)
        => (await QueryAsync<Team>(Teams, "SELECT * FROM c WHERE c.season = @season AND c.teamNumber = @teamNumber OFFSET 0 LIMIT 1",
            new Dictionary<string, object> { ["@season"] = season, ["@teamNumber"] = teamNumber }, new PartitionKey(season), ct)).FirstOrDefault();

    public Task<Team> UpsertTeamAsync(Team team, CancellationToken ct = default) => UpsertAsync(Teams, team, new PartitionKey(team.Season), ct);
    public Task DeleteTeamAsync(string id, int season, CancellationToken ct = default) => DeleteAsync(Teams, id, new PartitionKey(season), ct);

    public Task<IReadOnlyList<TeamSeasonIndicators>> GetTeamIndicatorsAsync(int season, CancellationToken ct = default)
        => QueryAsync<TeamSeasonIndicators>(TeamIndicators, "SELECT * FROM c WHERE c.season = @season ORDER BY c.teamNumber", new Dictionary<string, object> { ["@season"] = season }, new PartitionKey(season), ct);

    public async Task<TeamSeasonIndicators?> FindTeamIndicatorsAsync(int season, int teamNumber, CancellationToken ct = default)
        => (await QueryAsync<TeamSeasonIndicators>(TeamIndicators, "SELECT * FROM c WHERE c.season = @season AND c.teamNumber = @teamNumber OFFSET 0 LIMIT 1",
            new Dictionary<string, object> { ["@season"] = season, ["@teamNumber"] = teamNumber }, new PartitionKey(season), ct)).FirstOrDefault();

    public Task<TeamSeasonIndicators> UpsertTeamIndicatorsAsync(TeamSeasonIndicators indicators, CancellationToken ct = default)
        => UpsertAsync(TeamIndicators, indicators, new PartitionKey(indicators.Season), ct);

    public Task DeleteTeamIndicatorsAsync(string id, int season, CancellationToken ct = default)
        => DeleteAsync(TeamIndicators, id, new PartitionKey(season), ct);

    public Task<IReadOnlyList<FrcEvent>> GetEventsAsync(int season, CancellationToken ct = default)
        => QueryAsync<FrcEvent>(Events, "SELECT * FROM c WHERE c.season = @season ORDER BY c.startDate DESC", new Dictionary<string, object> { ["@season"] = season }, new PartitionKey(season), ct);
    public Task<FrcEvent?> GetEventAsync(string id, int season, CancellationToken ct = default) => ReadAsync<FrcEvent>(Events, id, new PartitionKey(season), ct);
    public Task<FrcEvent> UpsertEventAsync(FrcEvent frcEvent, CancellationToken ct = default) => UpsertAsync(Events, frcEvent, new PartitionKey(frcEvent.Season), ct);
    public async Task DeleteEventCascadeAsync(string id, int season, CancellationToken ct = default)
    {
        await DeletePartitionAsync(Matches, id, ct);
        await DeletePartitionAsync(Reports, id, ct);
        await DeletePartitionAsync(PitReports, id, ct);
        await DeletePartitionAsync(Assignments, id, ct);
        await DeleteAsync(Events, id, new PartitionKey(season), ct);
    }

    public Task<IReadOnlyList<MatchRecord>> GetMatchesAsync(string eventId, CancellationToken ct = default)
        => QueryAsync<MatchRecord>(Matches, "SELECT * FROM c WHERE c.eventId = @eventId ORDER BY c.matchNumber", new Dictionary<string, object> { ["@eventId"] = eventId }, new PartitionKey(eventId), ct);
    public Task<MatchRecord?> GetMatchAsync(string id, string eventId, CancellationToken ct = default) => ReadAsync<MatchRecord>(Matches, id, new PartitionKey(eventId), ct);
    public Task<MatchRecord> UpsertMatchAsync(MatchRecord match, CancellationToken ct = default) => UpsertAsync(Matches, match, new PartitionKey(match.EventId), ct);
    public async Task DeleteMatchCascadeAsync(string id, string eventId, CancellationToken ct = default)
    {
        var args = new Dictionary<string, object> { ["@matchId"] = id };
        await DeleteWhereAsync(Reports, "SELECT VALUE c.id FROM c WHERE c.matchId = @matchId", args, eventId, ct);
        await DeleteWhereAsync(Assignments, "SELECT VALUE c.id FROM c WHERE c.matchId = @matchId", args, eventId, ct);
        await DeleteAsync(Matches, id, new PartitionKey(eventId), ct);
    }

    public Task<IReadOnlyList<ScoutReport>> GetScoutReportsAsync(string eventId, string? teamId = null, CancellationToken ct = default)
    {
        var query = "SELECT * FROM c WHERE c.eventId = @eventId";
        var args = new Dictionary<string, object> { ["@eventId"] = eventId };
        if (!string.IsNullOrWhiteSpace(teamId))
        {
            query += " AND c.teamId = @teamId";
            args["@teamId"] = teamId;
        }
        query += " ORDER BY c.createdAt";
        return QueryAsync<ScoutReport>(Reports, query, args, new PartitionKey(eventId), ct);
    }
    public Task<ScoutReport?> GetScoutReportAsync(string id, string eventId, CancellationToken ct = default) => ReadAsync<ScoutReport>(Reports, id, new PartitionKey(eventId), ct);
    public Task<ScoutReport> UpsertScoutReportAsync(ScoutReport report, CancellationToken ct = default) => UpsertAsync(Reports, report, new PartitionKey(report.EventId), ct);

    public Task<IReadOnlyList<PitScoutReport>> GetPitReportsAsync(string eventId, CancellationToken ct = default)
        => QueryAsync<PitScoutReport>(PitReports, "SELECT * FROM c WHERE c.eventId = @eventId", new Dictionary<string, object> { ["@eventId"] = eventId }, new PartitionKey(eventId), ct);
    public Task<PitScoutReport> UpsertPitReportAsync(PitScoutReport report, CancellationToken ct = default) => UpsertAsync(PitReports, report, new PartitionKey(report.EventId), ct);
    public Task<ScoutFormDefinition?> GetScoutFormAsync(int season, CancellationToken ct = default)
        => ReadAsync<ScoutFormDefinition>(Settings, $"scout-form-{season}", new PartitionKey("default"), ct);
    public Task<ScoutFormDefinition> UpsertScoutFormAsync(ScoutFormDefinition definition, CancellationToken ct = default)
        => UpsertAsync(Settings, definition, new PartitionKey(definition.OrganizationId), ct);
    public Task<IReadOnlyList<ScoutAssignment>> GetAssignmentsAsync(string eventId, CancellationToken ct = default)
        => QueryAsync<ScoutAssignment>(Assignments, "SELECT * FROM c WHERE c.eventId = @eventId", new Dictionary<string, object> { ["@eventId"] = eventId }, new PartitionKey(eventId), ct);
    public Task<ScoutAssignment> UpsertAssignmentAsync(ScoutAssignment assignment, CancellationToken ct = default) => UpsertAsync(Assignments, assignment, new PartitionKey(assignment.EventId), ct);

    public async Task<AppUser?> FindUserByEmailAsync(string organizationId, string email, CancellationToken ct = default)
        => (await QueryAsync<AppUser>(Users, "SELECT * FROM c WHERE c.organizationId = @organizationId AND LOWER(c.email) = @email OFFSET 0 LIMIT 1",
            new Dictionary<string, object> { ["@organizationId"] = organizationId, ["@email"] = email.ToLowerInvariant() }, new PartitionKey(organizationId), ct)).FirstOrDefault();

    public async Task<AppUser?> FindUserByRefreshTokenHashAsync(string organizationId, string tokenHash, CancellationToken ct = default)
        => (await QueryAsync<AppUser>(Users, "SELECT * FROM c WHERE c.organizationId = @organizationId",
            new Dictionary<string, object> { ["@organizationId"] = organizationId }, new PartitionKey(organizationId), ct))
            .FirstOrDefault(user => user.RefreshTokens.Any(token => token.TokenHash == tokenHash && token.IsActive));

    public Task<AppUser?> GetUserAsync(string organizationId, string id, CancellationToken ct = default) => ReadAsync<AppUser>(Users, id, new PartitionKey(organizationId), ct);
    public Task<AppUser> UpsertUserAsync(AppUser user, CancellationToken ct = default) => UpsertAsync(Users, user, new PartitionKey(user.OrganizationId), ct);

    public async Task<ScoringSettings> GetScoringSettingsAsync(string organizationId, CancellationToken ct = default)
        => await ReadAsync<ScoringSettings>(Settings, "scoring", new PartitionKey(organizationId), ct)
           ?? new ScoringSettings { Id = "scoring", OrganizationId = organizationId };
    public Task<ScoringSettings> UpsertScoringSettingsAsync(ScoringSettings settings, CancellationToken ct = default) => UpsertAsync(Settings, settings, new PartitionKey(settings.OrganizationId), ct);
    public Task WriteAuditAsync(AuditLog log, CancellationToken ct = default) => UpsertAsync(AuditLogs, log, new PartitionKey(log.OrganizationId), ct);

    private static async Task<T?> ReadAsync<T>(Container container, string id, PartitionKey partitionKey, CancellationToken ct)
    {
        try
        {
            var response = await container.ReadItemAsync<T>(id, partitionKey, cancellationToken: ct);
            return response.Resource;
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound) { return default; }
    }

    private static async Task<T> UpsertAsync<T>(Container container, T item, PartitionKey partitionKey, CancellationToken ct)
        => (await container.UpsertItemAsync(item, partitionKey, cancellationToken: ct)).Resource;

    private static async Task DeleteAsync(Container container, string id, PartitionKey partitionKey, CancellationToken ct)
        => await container.DeleteItemAsync<object>(id, partitionKey, cancellationToken: ct);

    private static Task DeletePartitionAsync(Container container, string partitionValue, CancellationToken ct)
        => DeleteWhereAsync(container, "SELECT VALUE c.id FROM c", new Dictionary<string, object>(), partitionValue, ct);

    private static async Task DeleteWhereAsync(Container container, string sql, IReadOnlyDictionary<string, object> args, string partitionValue, CancellationToken ct)
    {
        var partitionKey = new PartitionKey(partitionValue);
        var ids = await QueryAsync<string>(container, sql, args, partitionKey, ct);
        foreach (var id in ids)
            await DeleteAsync(container, id, partitionKey, ct);
    }

    private static async Task<IReadOnlyList<T>> QueryAsync<T>(Container container, string sql, IReadOnlyDictionary<string, object> args, PartitionKey partitionKey, CancellationToken ct)
    {
        var definition = new QueryDefinition(sql);
        foreach (var (key, value) in args) definition.WithParameter(key, value);
        using var iterator = container.GetItemQueryIterator<T>(definition, requestOptions: new QueryRequestOptions { PartitionKey = partitionKey });
        var items = new List<T>();
        while (iterator.HasMoreResults)
            items.AddRange(await iterator.ReadNextAsync(ct));
        return items;
    }
}

public sealed record CosmosOptions(string Endpoint, string Key, string Database, bool Emulator);
