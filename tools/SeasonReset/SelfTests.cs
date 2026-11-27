using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

internal static partial class SeasonReset
{
    // Pure in-memory regression checks for destructive-scope selection and approval gates.
    private static int RunSelfTests()
    {
        var passed = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("Autoteste falhou: " + name);
            passed++;
        }
        void Refuses(Action action, string name)
        {
            try { action(); }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException) { passed++; return; }
            throw new InvalidOperationException("Autoteste falhou (deveria recusar): " + name);
        }
        var data = Containers.ToDictionary(name => name, _ => new List<JObject>(), StringComparer.Ordinal);
        JObject Team(int season, int number, string notes = "") => new()
        {
            ["id"] = $"team-{season}-{number}", ["season"] = season, ["teamNumber"] = number,
            ["name"] = $"Equipe {number}", ["notes"] = notes, ["_etag"] = "version-1"
        };
        data["Teams"] = [Team(2025, 1), Team(2025, 2, "DEMO DATA — estatísticas fictícias"), Team(2026, 1, "Observação real"), Team(2027, 3)];
        data["Events"] = [JObject.Parse("{id:'old',season:2025}"), JObject.Parse("{id:'demo-event',season:2026}"), JObject.Parse("{id:'real',season:2027,notes:'Evento presencial'}")];
        data["PitScoutReports"] = [JObject.Parse("{id:'pit-1',eventId:'demo-event',scoutUserId:'demo-scout-1',notes:'Observação real'}"), JObject.Parse("{id:'pit-2',eventId:'real',notes:'DEMO DATA'}"), JObject.Parse("{id:'pit-3',eventId:'orphan',notes:'Demonstração do robô'}")];
        foreach (var name in new[] { "TeamIndicators", "Matches", "ScoutReports", "ScoutAssignments" })
            data[name].Add(JObject.Parse("{id:'orphan',eventId:'missing',season:2027}"));
        var plan = MakePlan(data);
        Check(plan.Copies.Count == 3, "cópias apenas ausentes por número");
        Check(plan.Copies.Count(item => Number(item, "season") == 2026) == 1, "preservar existentes 2026");
        Check(plan.Copies.All(item => item["_etag"] is null), "não copiar metadados Cosmos");
        Check(plan.Copies.Where(item => Number(item, "teamNumber") == 2).All(item => Text(item, "notes") == ""), "remover notas demo das cópias");
        Check(data["Teams"].Single(item => Number(item, "season") == 2026)["notes"]!.Value<string>() == "Observação real", "não modificar equipe original");
        Check(plan.Deletes["Teams"].Count == 2, "excluir somente equipes anteriores a 2026");
        Check(plan.Deletes["Events"].Count == 2 && plan.Deletes["Events"].All(item => Text(item, "id") != "real"), "preservar evento real futuro");
        Check(plan.Deletes["PitScoutReports"].Count == 1 && Text(plan.Deletes["PitScoutReports"][0], "id") == "pit-2", "pit exige marcador próprio, preserva órfãos reais");
        Check(new[] { "TeamIndicators", "Matches", "ScoutReports", "ScoutAssignments" }.All(name => plan.Deletes[name].Count == 1), "limpar inclusive partições órfãs");
        Refuses(() => VerifyTeamCoverage(data["Teams"], data["Teams"]), "exigir presença de cópias antes de excluir originais");
        var completed = data.ToDictionary(pair => pair.Key, pair => pair.Value.Where(item => !plan.Deletes[pair.Key].Contains(item)).ToList(), StringComparer.Ordinal);
        completed["Teams"].AddRange(plan.Copies);
        VerifyTeamCoverage(data["Teams"], completed["Teams"]);
        Check(MakePlan(completed).Copies.Count == 0 && MakePlan(completed).Deletes.Values.All(items => items.Count == 0), "plano idempotente após conclusão");
        var initialHash = SnapshotHash(data, "test");
        var reordered = data.ToDictionary(pair => pair.Key, pair => pair.Value.AsEnumerable().Reverse().ToList(), StringComparer.Ordinal);
        Check(initialHash == SnapshotHash(reordered, "test"), "hash independe da ordem da consulta");
        var roundTrip = data.ToDictionary(pair => pair.Key, pair => JArray.Parse(JsonConvert.SerializeObject(pair.Value, JsonSettings)).Select(item => (JObject)item).ToList(), StringComparer.Ordinal);
        Check(initialHash == SnapshotHash(roundTrip, "test"), "hash sobrevive ao formato do backup");
        data["Teams"][0]["_etag"] = "version-2";
        Check(initialHash != SnapshotHash(data, "test"), "hash detecta alteração concorrente");
        Refuses(() => Parse(["--apply"]), "apply sem hash e flag");
        Refuses(() => Parse(["--apply", "--snapshot", initialHash]), "apply sem confirmação exata");
        Refuses(() => Parse(["--apply", "--snapshot", initialHash, "--confirm-reset-local-2026-2027", "--inspect"]), "modos misturados");
        Refuses(() => RequireHash(new Options("apply", initialHash, null), SnapshotHash(data, "test")), "hash expirado");
        Check(Parse([]).Mode == "inspect", "modo padrão somente leitura");
        Check(Parse(["--apply", "--snapshot", initialHash, "--confirm-reset-local-2026-2027"]).Mode == "apply", "combinação exata aceita");
        Console.WriteLine($"{passed} autotestes de segurança passaram; nenhum acesso ao banco.");
        return 0;
    }
}
