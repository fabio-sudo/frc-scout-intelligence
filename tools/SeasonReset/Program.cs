using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Azure.Cosmos;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

return await SeasonReset.RunAsync(args);

internal static partial class SeasonReset
{
    private const string Policy = "local-season-reset-v1";
    private const string Endpoint = "https://localhost:8081";
    private const string EmulatorKey = "C2y6yDjf5/R+ob0N8A7Cgv30VRDJIWEHLM+4QDU5DE2nQ9nDuVTqobD4b8mGGyPMbIZnqyMsEcaGQy67XIw/Jw==";
    private static readonly string[] Containers = ["Teams", "TeamIndicators", "Events", "Matches", "ScoutReports", "PitScoutReports", "ScoutAssignments"];
    private static readonly string[] DeleteOrder = ["TeamIndicators", "ScoutAssignments", "ScoutReports", "Matches", "PitScoutReports", "Events", "Teams"];
    private static readonly Regex DemoMarker = new(@"\bdemo\b|dados\s+fict[ií]cios|estat[ií]sticas\s+fict[ií]cias|evento\s+fict[ií]cio", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly JsonSerializerSettings JsonSettings = new() { Formatting = Formatting.Indented, Culture = CultureInfo.InvariantCulture };

    public static async Task<int> RunAsync(string[] args)
    {
        try
        {
            if (args.SequenceEqual(["--self-test"])) return RunSelfTests();
            var options = Parse(args);
            var root = FindRoot();
            var env = ReadEnvironment(Path.Combine(root, ".env"));
            if (!bool.TryParse(Config(env, "COSMOS_EMULATOR", "true"), out var emulator) || !emulator)
                throw new InvalidOperationException("Esta ferramenta exige COSMOS_EMULATOR=true e só acessa localhost:8081.");
            var databaseName = Config(env, "COSMOS_DATABASE", "FrcScoutDB");
            var key = Config(env, "COSMOS_KEY", EmulatorKey);
            using var client = new CosmosClient(Endpoint, key, new CosmosClientOptions
            {
                ApplicationName = "FrcScoutSeasonReset",
                ConnectionMode = ConnectionMode.Gateway,
                LimitToEndpoint = true,
                RequestTimeout = TimeSpan.FromSeconds(20),
                MaxRetryAttemptsOnRateLimitedRequests = 3,
                HttpClientFactory = () => new HttpClient(new HttpClientHandler
                {
                    AllowAutoRedirect = false,
                    ServerCertificateCustomValidationCallback = (request, _, _, _) =>
                        request.RequestUri is { IsLoopback: true, Scheme: "https", Port: 8081 }
                })
            });
            var database = client.GetDatabase(databaseName);
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(8));
            Console.WriteLine($"Emulador local: {Endpoint}; banco: {databaseName}; modo: {options.Mode}.");
            var snapshot = await ReadSnapshotAsync(database, timeout.Token);
            var hash = SnapshotHash(snapshot, databaseName);
            PrintInventory(snapshot, hash);
            if (options.Mode == "restore")
            {
                RequireHash(options, hash);
                await RestoreAsync(database, databaseName, root, snapshot, options.Backup!, timeout.Token);
                return 0;
            }
            var plan = MakePlan(snapshot);
            PrintPlan(plan);
            if (options.Mode == "inspect") return 0;
            RequireHash(options, hash);
            var backup = await WriteBackupAsync(root, databaseName, snapshot, plan, timeout.Token);
            Console.WriteLine($"Backup completo e verificado: {backup}");
            var beforeWrite = await ReadSnapshotAsync(database, timeout.Token);
            if (SnapshotHash(beforeWrite, databaseName) != hash)
                throw new InvalidOperationException("O banco mudou durante o backup; nenhuma mutação foi iniciada. Execute --inspect novamente.");
            var created = new JArray();
            foreach (var copy in plan.Copies)
            {
                var response = await database.GetContainer("Teams").CreateItemAsync(copy, Key("Teams", copy), cancellationToken: timeout.Token);
                created.Add(new JObject { ["id"] = copy["id"], ["season"] = copy["season"], ["teamNumber"] = copy["teamNumber"], ["etag"] = response.ETag });
                await WriteJsonAsync(Path.Combine(backup, "created-teams.json"), created, timeout.Token);
            }
            // All copies must exist before any original team can be removed.
            var teamsAfterCopy = await ReadContainerAsync(database.GetContainer("Teams"), timeout.Token);
            VerifyTeamCoverage(snapshot["Teams"], teamsAfterCopy);
            foreach (var name in DeleteOrder)
            {
                foreach (var item in plan.Deletes[name])
                    await DeleteAsync(database.GetContainer(name), name, item, timeout.Token);
                Console.WriteLine($"{name}: {plan.Deletes[name].Count} exclusões concluídas.");
            }
            var after = await ReadSnapshotAsync(database, timeout.Token);
            VerifyTeamCoverage(snapshot["Teams"], after["Teams"]);
            if (MakePlan(after).Deletes.Values.Any(items => items.Count > 0) || MakePlan(after).Copies.Count > 0)
                throw new InvalidOperationException("A verificação final encontrou alterações concorrentes ou limpeza incompleta. Backup preservado; inspecione novamente.");
            await WriteJsonAsync(Path.Combine(backup, "completed.json"), new { completedAt = DateTimeOffset.UtcNow, snapshotHash = SnapshotHash(after, databaseName) }, timeout.Token);
            Console.WriteLine("Limpeza concluída e verificada. Usuários, configurações e auditoria fora do escopo.");
            PrintInventory(after, SnapshotHash(after, databaseName));
            return 0;
        }
        catch (CosmosException exception)
        {
            // Do not emit SDK diagnostics, connection strings, request headers or credentials.
            Console.Error.WriteLine($"Cosmos recusou a operação: HTTP {(int)exception.StatusCode}, substatus {exception.SubStatusCode}. Nenhuma exceção é ignorada; use o backup e execute --inspect.");
            return 1;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("Tempo limite atingido. Uma aplicação pode ter sido parcial; o backup é preservado. Execute --inspect antes de tentar novamente.");
            return 1;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or IOException or JsonException)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Falha de conexão/execução ({exception.GetType().Name}). Detalhes sensíveis foram omitidos. Execute --inspect antes de tentar novamente.");
            return 1;
        }
    }

    private static Options Parse(string[] args)
    {
        var mode = "inspect";
        var modeSeen = false;
        string? hash = null, backup = null;
        var resetConfirmed = false;
        var restoreConfirmed = false;
        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--inspect": case "--apply": case "--restore":
                    if (modeSeen) throw new ArgumentException("Use exatamente um modo: --inspect, --apply ou --restore.");
                    mode = args[index][2..]; modeSeen = true; break;
                case "--snapshot": hash = Next(); break;
                case "--backup": backup = Next(); break;
                case "--confirm-reset-local-2026-2027": resetConfirmed = true; break;
                case "--confirm-restore-missing-local": restoreConfirmed = true; break;
                default: throw new ArgumentException($"Argumento desconhecido: {args[index]}");
            }
            string Next() => ++index < args.Length ? args[index] : throw new ArgumentException("Falta o valor de um argumento.");
        }
        if (mode == "apply" && (!resetConfirmed || hash is null || backup is not null || restoreConfirmed))
            throw new ArgumentException("Aplicação exige --apply --snapshot HASH --confirm-reset-local-2026-2027.");
        if (mode == "restore" && (!restoreConfirmed || hash is null || backup is null || resetConfirmed))
            throw new ArgumentException("Recuperação exige --restore --backup PASTA --snapshot HASH_ATUAL --confirm-restore-missing-local.");
        if (mode == "inspect" && (hash is not null || backup is not null || resetConfirmed || restoreConfirmed))
            throw new ArgumentException("O modo --inspect não aceita argumentos de alteração.");
        return new Options(mode, hash, backup);
    }

    private static async Task<Dictionary<string, List<JObject>>> ReadSnapshotAsync(Database database, CancellationToken ct)
    {
        var snapshot = new Dictionary<string, List<JObject>>(StringComparer.Ordinal);
        foreach (var name in Containers)
        {
            var container = database.GetContainer(name);
            var properties = await container.ReadContainerAsync(cancellationToken: ct);
            if (properties.Resource.PartitionKeyPath != "/" + PartitionField(name))
                throw new InvalidOperationException($"Partition key inesperada no container {name}; operação cancelada.");
            snapshot.Add(name, await ReadContainerAsync(container, ct));
        }
        return snapshot;
    }

    private static async Task<List<JObject>> ReadContainerAsync(Container container, CancellationToken ct)
    {
        // No partition filter: include orphan records and records from unknown events/seasons.
        using var query = container.GetItemQueryIterator<JObject>("SELECT * FROM c", requestOptions: new QueryRequestOptions { MaxItemCount = 200 });
        var items = new List<JObject>();
        while (query.HasMoreResults) items.AddRange(await query.ReadNextAsync(ct));
        return items;
    }

    private static Plan MakePlan(Dictionary<string, List<JObject>> snapshot)
    {
        var teams = snapshot["Teams"];
        foreach (var team in teams)
            if (Number(team, "teamNumber") <= 0 || Number(team, "season") < 1992)
                throw new InvalidOperationException("Equipe com número/temporada inválidos. Inspecione antes de migrar.");
        var copies = new List<JObject>();
        foreach (var target in new[] { 2026, 2027 })
        {
            var existing = teams.Where(item => Number(item, "season") == target).ToList();
            var candidates = target == 2026 ? teams.Where(item => Number(item, "season") < 2026) : teams;
            foreach (var group in candidates.GroupBy(item => Number(item, "teamNumber")).OrderBy(group => group.Key))
            {
                if (existing.Any(item => Number(item, "teamNumber") == group.Key)) continue;
                var source = group.OrderByDescending(item => Number(item, "season") == 2026)
                    .ThenByDescending(item => Number(item, "season")).ThenBy(item => Text(item, "id"), StringComparer.Ordinal).First();
                var copy = Clean(source);
                copy["id"] = $"team-{target}-{group.Key}";
                copy["season"] = target;
                if (HasDemoText(copy["notes"])) copy["notes"] = "";
                if (existing.Any(item => Text(item, "id") == Text(copy, "id")))
                    throw new InvalidOperationException($"Conflito de id ao preservar equipe {group.Key} em {target}; nada será sobrescrito.");
                copies.Add(copy);
            }
        }
        var deletes = Containers.ToDictionary(name => name, _ => new List<JObject>(), StringComparer.Ordinal);
        deletes["Teams"] = teams.Where(item => Number(item, "season") < 2026).ToList();
        foreach (var name in new[] { "TeamIndicators", "Matches", "ScoutReports", "ScoutAssignments" }) deletes[name] = snapshot[name].ToList();
        deletes["Events"] = snapshot["Events"].Where(item => Number(item, "season") is > 0 and < 2026 || IsDemoEvent(item)).ToList();
        deletes["PitScoutReports"] = snapshot["PitScoutReports"].Where(IsDemoPit).ToList();
        return new Plan(copies, deletes);
    }

    private static void VerifyTeamCoverage(List<JObject> before, List<JObject> after)
    {
        foreach (var season in new[] { 2026, 2027 })
        {
            var required = before.Where(item => season == 2027 || Number(item, "season") <= 2026).Select(item => Number(item, "teamNumber")).Distinct();
            var present = after.Where(item => Number(item, "season") == season).Select(item => Number(item, "teamNumber")).ToHashSet();
            if (required.Any(number => !present.Contains(number)))
                throw new InvalidOperationException($"Faltam cópias de equipes em {season}; nenhuma exclusão adicional será feita.");
        }
    }

    private static void PrintInventory(Dictionary<string, List<JObject>> snapshot, string hash)
    {
        var events = snapshot["Events"].Select(item => Text(item, "id")).ToHashSet(StringComparer.Ordinal);
        var matches = snapshot["Matches"].Select(item => (Text(item, "eventId"), Text(item, "id"))).ToHashSet();
        Console.WriteLine($"Snapshot SHA256: {hash}");
        foreach (var name in Containers)
        {
            var items = snapshot[name];
            Console.WriteLine($"{name}: {items.Count}; por temporada: {Counts(items, "season")}; por evento: {Counts(items, "eventId")}");
            if (PartitionField(name) == "eventId")
                Console.WriteLine($"  Órfãos de evento: {items.Count(item => !events.Contains(Text(item, "eventId")))}" +
                    (name is "ScoutReports" or "ScoutAssignments" ? $"; de partida: {items.Count(item => !matches.Contains((Text(item, "eventId"), Text(item, "matchId"))))}" : ""));
            foreach (var field in new[] { "provenance", "dataSource", "isDemoData", "scoutUserId", "userId", "notes" })
            {
                var values = items.Select(item => Short(item[field])).Where(value => value.Length > 0).GroupBy(value => value).OrderByDescending(group => group.Count()).Take(8).Select(group => $"{group.Count()}x {group.Key}");
                var summary = string.Join(" | ", values);
                if (summary.Length > 0) Console.WriteLine($"  {field} (até 8 exemplos): {summary}");
            }
        }
        foreach (var item in snapshot["Events"].OrderBy(item => Number(item, "season")).ThenBy(item => Text(item, "id")))
            Console.WriteLine($"Evento id={Text(item, "id")}; season={Number(item, "season")}; nome={Short(item["name"])}; demo={IsDemoEvent(item)}");
        Console.WriteLine($"Pits demo comprovados por texto: {snapshot["PitScoutReports"].Count(IsDemoPit)}; demais pits preservados.");
    }

    private static void PrintPlan(Plan plan)
    {
        Console.WriteLine($"Plano {Policy}: criar {plan.Copies.Count} equipes ausentes ({Counts(plan.Copies, "season")}).");
        foreach (var name in Containers) Console.WriteLine($"  Excluir {name}: {plan.Deletes[name].Count}");
        Console.WriteLine("Existentes em 2026/2027 não são sobrescritos. Todo o conteúdo dos sete containers será salvo antes da primeira mutação.");
    }

    private static async Task<string> WriteBackupAsync(string root, string database, Dictionary<string, List<JObject>> snapshot, Plan? plan, CancellationToken ct)
    {
        var directory = Path.Combine(root, "Backups", "season-reset-" + DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff", CultureInfo.InvariantCulture));
        Directory.CreateDirectory(directory);
        var hashes = new JObject();
        foreach (var name in Containers)
        {
            var path = Path.Combine(directory, name + ".json");
            await WriteJsonAsync(path, snapshot[name], ct);
            hashes[name] = Hash(await File.ReadAllTextAsync(path, ct));
        }
        var manifest = new JObject
        {
            ["policy"] = Policy, ["endpoint"] = Endpoint, ["database"] = database,
            ["createdAt"] = DateTimeOffset.UtcNow, ["snapshotHash"] = SnapshotHash(snapshot, database), ["fileHashes"] = hashes
        };
        await WriteJsonAsync(Path.Combine(directory, "manifest.json"), manifest, ct);
        if (plan is not null)
            await WriteJsonAsync(Path.Combine(directory, "plan.json"), new { policy = Policy, copies = plan.Copies, deletes = plan.Deletes.ToDictionary(pair => pair.Key, pair => pair.Value.Select(item => new { id = Text(item, "id"), partition = item[PartitionField(pair.Key)], etag = Text(item, "_etag") })) }, ct);
        _ = await LoadBackupAsync(directory, database, ct);
        return directory;
    }

    private static async Task<Dictionary<string, List<JObject>>> LoadBackupAsync(string directory, string database, CancellationToken ct)
    {
        var manifest = JObject.Parse(await File.ReadAllTextAsync(Path.Combine(directory, "manifest.json"), ct));
        if (Text(manifest, "policy") != Policy || Text(manifest, "endpoint") != Endpoint || Text(manifest, "database") != database)
            throw new InvalidOperationException("Backup pertence a outra política/endpoint/banco.");
        var snapshot = new Dictionary<string, List<JObject>>(StringComparer.Ordinal);
        foreach (var name in Containers)
        {
            var json = await File.ReadAllTextAsync(Path.Combine(directory, name + ".json"), ct);
            if (Hash(json) != (string?)manifest["fileHashes"]?[name]) throw new InvalidOperationException($"Hash inválido no backup de {name}.");
            snapshot.Add(name, JArray.Parse(json).Select(token => (JObject)token).ToList());
        }
        if (SnapshotHash(snapshot, database) != Text(manifest, "snapshotHash")) throw new InvalidOperationException("Hash agregado do backup inválido.");
        return snapshot;
    }

    private static async Task RestoreAsync(Database database, string databaseName, string root, Dictionary<string, List<JObject>> current, string backupArgument, CancellationToken ct)
    {
        var backup = Path.GetFullPath(backupArgument, root);
        var backupRoot = Path.GetFullPath(Path.Combine(root, "Backups")) + Path.DirectorySeparatorChar;
        if (!backup.StartsWith(backupRoot, StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("A recuperação só aceita subpastas de Backups deste repositório.");
        var source = await LoadBackupAsync(backup, databaseName, ct);
        var safetyBackup = await WriteBackupAsync(root, databaseName, current, null, ct);
        Console.WriteLine($"Backup anterior à recuperação: {safetyBackup}");
        if (SnapshotHash(await ReadSnapshotAsync(database, ct), databaseName) != SnapshotHash(current, databaseName))
            throw new InvalidOperationException("O banco mudou; recuperação cancelada antes da primeira mutação.");
        foreach (var name in Containers)
        {
            var existing = current[name].Select(item => Identity(name, item)).ToHashSet(StringComparer.Ordinal);
            var restored = 0;
            foreach (var item in source[name])
            {
                if (existing.Contains(Identity(name, item))) continue;
                await database.GetContainer(name).CreateItemAsync(Clean(item), Key(name, item), cancellationToken: ct);
                restored++;
            }
            Console.WriteLine($"{name}: {restored} documentos ausentes recuperados; existentes preservados.");
        }
        Console.WriteLine("Recuperação aditiva concluída. As equipes criadas pela migração permanecem; created-teams.json identifica essas cópias.");
    }

    private static async Task DeleteAsync(Container container, string name, JObject item, CancellationToken ct)
    {
        var etag = Text(item, "_etag");
        if (etag.Length == 0) throw new InvalidOperationException($"Documento sem ETag em {name}; exclusão recusada.");
        await container.DeleteItemAsync<JObject>(Text(item, "id"), Key(name, item), new ItemRequestOptions { IfMatchEtag = etag }, ct);
    }

    private static string SnapshotHash(Dictionary<string, List<JObject>> snapshot, string database)
    {
        var body = new JObject { ["policy"] = Policy, ["endpoint"] = Endpoint, ["database"] = database };
        foreach (var name in Containers)
            body[name] = new JArray(snapshot[name].OrderBy(item => Identity(name, item), StringComparer.Ordinal).Select(Canonical));
        return Hash(body.ToString(Formatting.None));
    }

    private static JToken Canonical(JToken value) => value switch
    {
        JObject obj => new JObject(obj.Properties().OrderBy(property => property.Name, StringComparer.Ordinal).Select(property => new JProperty(property.Name, Canonical(property.Value)))),
        JArray array => new JArray(array.Select(Canonical)),
        _ => value.DeepClone()
    };

    private static JObject Clean(JObject source)
    {
        var result = (JObject)source.DeepClone();
        foreach (var name in new[] { "_rid", "_self", "_etag", "_attachments", "_ts" }) result.Remove(name);
        return result;
    }

    private static bool IsDemoEvent(JObject item) => item.Value<bool?>("isDemoData") == true || new[] { "id", "name", "eventCode", "notes", "provenance", "dataSource" }.Any(field => HasDemoText(item[field]));
    private static bool IsDemoPit(JObject item) => new[] { "notes", "provenance", "dataSource", "strengths", "weaknesses", "preferredStrategy", "robotName" }.Any(field => HasDemoText(item[field]));
    private static bool HasDemoText(JToken? token) => token is not null && (token.Type == JTokenType.String ? DemoMarker.IsMatch(token.Value<string>() ?? "") : token.Children().Any(HasDemoText));
    private static string PartitionField(string name) => name is "Teams" or "TeamIndicators" or "Events" ? "season" : "eventId";
    private static string Identity(string name, JObject item) => item[PartitionField(name)]?.ToString(Formatting.None) + "|" + Text(item, "id");
    private static PartitionKey Key(string name, JObject item) => item[PartitionField(name)] switch
    {
        null => PartitionKey.None,
        { Type: JTokenType.Null } => PartitionKey.Null,
        { Type: JTokenType.String } token => new PartitionKey(token.Value<string>()!),
        { Type: JTokenType.Integer or JTokenType.Float } token => new PartitionKey(token.Value<double>()),
        { Type: JTokenType.Boolean } token => new PartitionKey(token.Value<bool>()),
        _ => throw new InvalidOperationException($"Partition key inválida em {name}.")
    };
    private static int Number(JObject item, string field) => item[field]?.Type == JTokenType.Integer ? item.Value<int>(field) : 0;
    private static string Text(JObject item, string field) => item[field]?.Type == JTokenType.String ? item.Value<string>(field) ?? "" : "";
    private static string Short(JToken? token)
    {
        var value = token is null || token.Type == JTokenType.Null ? "" : token.Type == JTokenType.String ? token.Value<string>() ?? "" : token.ToString(Formatting.None);
        value = Regex.Replace(value, @"\s+", " ").Trim();
        return value.Length > 180 ? value[..177] + "..." : value;
    }
    private static string Counts(IEnumerable<JObject> items, string field) => string.Join(", ", items.GroupBy(item => Short(item[field]) is { Length: > 0 } value ? value : "(ausente)").OrderBy(group => group.Key, StringComparer.Ordinal).Take(30).Select(group => $"{group.Key}={group.Count()}"));
    private static string Hash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static Task WriteJsonAsync(string path, object value, CancellationToken ct) => File.WriteAllTextAsync(path, JsonConvert.SerializeObject(value, JsonSettings), new UTF8Encoding(false), ct);
    private static void RequireHash(Options options, string hash)
    {
        if (!string.Equals(options.Hash, hash, StringComparison.Ordinal))
            throw new InvalidOperationException("Hash não corresponde ao inventário atual. Nenhuma mutação foi iniciada; revise --inspect e passe o hash exato.");
    }
    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(Environment.CurrentDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "docker-compose.yml")) && Directory.Exists(Path.Combine(directory.FullName, "src", "backend"))) return directory.FullName;
        throw new InvalidOperationException("Execute a ferramenta a partir do repositório Scount.");
    }
    private static Dictionary<string, string> ReadEnvironment(string path)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!File.Exists(path)) return result;
        foreach (var line in File.ReadLines(path))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#')) continue;
            var separator = trimmed.IndexOf('=');
            if (separator <= 0) continue;
            result[trimmed[..separator].Trim()] = trimmed[(separator + 1)..].Trim().Trim('"', '\'');
        }
        return result;
    }
    private static string Config(Dictionary<string, string> env, string name, string fallback)
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(value)) env.TryGetValue(name, out value);
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }
    private sealed record Options(string Mode, string? Hash, string? Backup);
    private sealed record Plan(List<JObject> Copies, Dictionary<string, List<JObject>> Deletes);
}
