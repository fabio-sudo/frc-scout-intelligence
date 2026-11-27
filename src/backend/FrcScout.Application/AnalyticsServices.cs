using FrcScout.Domain;

namespace FrcScout.Application;

public sealed class ConsistencyCalculator
{
    public decimal StandardDeviation(IEnumerable<decimal> values)
    {
        var data = values.ToArray();
        if (data.Length < 2) return 0;
        var mean = data.Average();
        var variance = data.Sum(value => (value - mean) * (value - mean)) / data.Length;
        return (decimal)Math.Sqrt((double)variance);
    }

    public decimal Score(IEnumerable<decimal> values)
    {
        var data = values.ToArray();
        if (data.Length < 2) return data.Length == 1 ? 100 : 0;
        var mean = Math.Abs(data.Average());
        if (mean == 0) return 100;
        var coefficient = StandardDeviation(data) / mean;
        return Math.Round(Math.Clamp(100m - coefficient * 100m, 0m, 100m), 1);
    }
}

public sealed class ReliabilityCalculator
{
    public decimal Calculate(ScoutReport report)
    {
        var reliability = report.Reliability.ReliabilityRating * 20m;
        if (report.Reliability.RobotDisconnected) reliability -= 20;
        if (report.Reliability.MechanicalFailure) reliability -= 18;
        if (report.Reliability.ElectricalFailure) reliability -= 18;
        if (report.Reliability.TippedOver) reliability -= 12;
        if (report.Reliability.Disabled) reliability -= 20;
        return Math.Clamp(reliability, 0, 100);
    }
}

public sealed record ScoutScore(
    decimal Offense,
    decimal Auto,
    decimal Endgame,
    decimal Defense,
    decimal Reliability,
    decimal Consistency,
    decimal Overall,
    string Formula);

public sealed class ScoutScoreCalculator(IGameRulesProvider rules, ReliabilityCalculator reliabilityCalculator)
{
    public ScoutScore Calculate(ScoutReport report, ScoringSettings weights, decimal consistency = 100)
    {
        weights.EnsureValid();
        var offense = Math.Clamp(report.Teleop.FuelScored * 2m, 0, 100);
        var auto = Math.Clamp((report.Auto.FuelScored + (report.Auto.TowerLevel1Success ? 15 : 0)) * 3m, 0, 100);
        var tower = Math.Clamp(rules.TowerPoints(report.EndGame.AchievedLevel, false) / 30m * 100m, 0, 100);
        var defense = Math.Clamp(report.Defense.DefenseRating * 20m, 0, 100);
        var reliability = reliabilityCalculator.Calculate(report);
        var overall = offense * weights.Offense
            + auto * weights.Auto
            + tower * weights.Endgame
            + defense * weights.Defense
            + reliability * weights.Reliability
            + consistency * weights.Consistency;
        return new(
            Math.Round(offense, 1),
            Math.Round(auto, 1),
            Math.Round(tower, 1),
            Math.Round(defense, 1),
            Math.Round(reliability, 1),
            Math.Round(consistency, 1),
            Math.Round(overall, 1),
            $"Offense {weights.Offense:P0} + Auto {weights.Auto:P0} + Endgame {weights.Endgame:P0} + Defense {weights.Defense:P0} + Reliability {weights.Reliability:P0} + Consistency {weights.Consistency:P0}");
    }
}

public sealed class TeamAnalyticsService(
    IScoutDataStore store,
    IGameRulesProvider rules,
    ScoutScoreCalculator scoreCalculator,
    ConsistencyCalculator consistencyCalculator)
{
    public async Task<TeamAnalytics?> GetAsync(int season, int teamNumber, string eventId, CancellationToken ct = default)
    {
        var team = await store.FindTeamByNumberAsync(season, teamNumber, ct);
        if (team is null) return null;
        var reports = (await store.GetScoutReportsAsync(eventId, team.Id, ct))
            .Where(report => report.HasDetailedPerformance).OrderBy(report => report.CreatedAt).ToList();
        var weights = await store.GetScoringSettingsAsync("default", ct);
        var contributions = reports.Select(r => rules.EstimatedContribution(r)).ToArray();
        var consistency = consistencyCalculator.Score(contributions);
        var scores = reports.Select(r => scoreCalculator.Calculate(r, weights, consistency)).ToArray();
        var ordered = contributions.OrderBy(x => x).ToArray();
        var median = ordered.Length == 0 ? 0 : ordered.Length % 2 == 1 ? ordered[ordered.Length / 2] : (ordered[ordered.Length / 2 - 1] + ordered[ordered.Length / 2]) / 2m;
        var matchRows = reports.Select(r => new MatchContribution(
            r.MatchId,
            r.Alliance.ToString().ToUpperInvariant(),
            r.Auto.FuelScored + (r.Auto.TowerLevel1Success ? 15 : 0),
            r.Teleop.FuelScored,
            rules.TowerPoints(r.EndGame.AchievedLevel, false),
            r.Defense.DefenseRating,
            rules.EstimatedContribution(r))).ToArray();

        return new TeamAnalytics(
            team.TeamNumber,
            string.IsNullOrWhiteSpace(team.Nickname) ? team.Name : team.Nickname,
            reports.Count,
            Average(contributions),
            Average(reports.Select(r => (decimal)r.Auto.FuelScored)),
            Average(reports.Select(r => (decimal)r.Teleop.FuelScored)),
            Average(reports.Select(r => (decimal)rules.TowerPoints(r.EndGame.AchievedLevel, false))),
            Average(reports.Select(r => (decimal)r.Defense.DefenseRating)),
            Average(scores.Select(s => s.Reliability)),
            Average(reports.Select(r => (decimal)r.Ratings.DriverSkill)),
            median,
            ordered.FirstOrDefault(),
            ordered.LastOrDefault(),
            Math.Round(consistencyCalculator.StandardDeviation(contributions), 1),
            consistency,
            Average(scores.Select(s => s.Overall)),
            matchRows,
            scores.FirstOrDefault()?.Formula ?? "Sem partidas suficientes para calcular.");
    }

    private static decimal Average(IEnumerable<decimal> values)
    {
        var array = values.ToArray();
        return array.Length == 0 ? 0 : Math.Round(array.Average(), 1);
    }
}

public sealed class AllianceAnalyticsService(TeamAnalyticsService teamAnalytics)
{
    public async Task<AllianceProjection?> ProjectAsync(int season, string eventId, IReadOnlyList<int> teamNumbers, CancellationToken ct = default)
    {
        if (teamNumbers.Count != 3 || teamNumbers.Distinct().Count() != 3)
            throw new DomainValidationException("Selecione exatamente 3 equipes diferentes.");
        var teams = new List<TeamAnalytics>();
        foreach (var number in teamNumbers)
        {
            var analytics = await teamAnalytics.GetAsync(season, number, eventId, ct);
            if (analytics is null) return null;
            if (analytics.MatchesScouted == 0)
                throw new DomainValidationException($"Registre scouting da equipe #{number} neste regional antes de projetar a aliança.");
            teams.Add(analytics);
        }

        var auto = teams.Sum(x => x.AverageAutoFuel);
        var fuel = teams.Sum(x => x.AverageAutoFuel + x.AverageTeleopFuel);
        var tower = teams.Sum(x => x.AverageTowerPoints);
        var defense = teams.Max(x => x.DefenseRating) * 14m + teams.Average(x => x.DefenseRating) * 6m;
        var reliability = teams.Average(x => x.Reliability);
        var consistency = teams.Average(x => x.ConsistencyScore);
        var coverage = new[]
        {
            Math.Clamp(teams.Max(x => x.AverageTeleopFuel) * 2m, 0m, 100m),
            Math.Clamp(teams.Max(x => x.AverageAutoFuel) * 5m, 0m, 100m),
            Math.Clamp(teams.Max(x => x.AverageTowerPoints) / 30m * 100m, 0m, 100m),
            Math.Clamp(teams.Max(x => x.DefenseRating) * 20m, 0m, 100m),
            Math.Clamp(teams.Max(x => x.Reliability), 0m, 100m)
        }.Average();
        var complementary = Math.Clamp(coverage * .65m + reliability * .20m + consistency * .15m, 0m, 100m);
        var confidence = teams.Average(x => Math.Clamp(x.MatchesScouted * 20m, 0m, 100m));
        var robustContribution = teams.Sum(x => x.MatchesScouted == 0 ? 0m : x.AverageEstimatedPoints * .65m + x.Median * .35m);
        var projected = robustContribution * (.9m + complementary / 1000m);
        var strengths = new List<string>();
        var weaknesses = new List<string>();
        var risks = new List<string>();
        var complements = new List<string>();
        var scorer = teams.MaxBy(x => x.AverageTeleopFuel)!;
        var defender = teams.MaxBy(x => x.DefenseRating)!;
        var autonomous = teams.MaxBy(x => x.AverageAutoFuel)!;
        var endgame = teams.MaxBy(x => x.AverageTowerPoints)!;
        if (scorer.TeamNumber != defender.TeamNumber)
            complements.Add($"#{scorer.TeamNumber} lidera o ataque; #{defender.TeamNumber} cobre a defesa.");
        if (autonomous.TeamNumber != endgame.TeamNumber)
            complements.Add($"#{autonomous.TeamNumber} fortalece o autônomo; #{endgame.TeamNumber} sustenta o fim de jogo.");
        if (complements.Count == 0) complements.Add("As três equipes têm perfis semelhantes; valide conflitos de função antes da escolha.");
        if (fuel >= 100) strengths.Add("Alto poder ofensivo projetado.");
        if (tower >= 60) strengths.Add("Cobertura forte de TOWER.");
        if (defense >= 70) strengths.Add("Boa presença defensiva.");
        if (fuel < 65) weaknesses.Add("Potencial ofensivo abaixo das melhores combinações.");
        if (tower < 30) weaknesses.Add("Baixa cobertura de TOWER.");
        if (reliability < 70) risks.Add("Confiabilidade exige plano de contingência.");
        if (consistency < 70) risks.Add("Variação relevante entre partidas.");
        if (confidence < 60) risks.Add("Amostra pequena: colete mais partidas antes da decisão final.");
        if (strengths.Count == 0) strengths.Add("Perfil equilibrado e sem dependência extrema.");
        if (weaknesses.Count == 0) weaknesses.Add("Nenhuma lacuna crítica identificada nos dados atuais.");
        if (risks.Count == 0) risks.Add("Risco operacional baixo nos relatórios observados.");
        return new(teamNumbers, Math.Round(projected, 1), auto, fuel, tower, Math.Round(defense, 1), Math.Round(reliability, 1), Math.Round(consistency, 1), Math.Round(complementary, 1), Math.Round(confidence, 1), complements, strengths, weaknesses, risks);
    }
}

public sealed class CombinationAnalyzerService(AllianceAnalyticsService allianceAnalytics, IScoutDataStore store)
{
    public async Task<IReadOnlyList<CombinationResult>> TopAsync(
        int season,
        string eventId,
        IReadOnlyList<int> candidates,
        int take = 10,
        int? primaryTeamNumber = null,
        CancellationToken ct = default)
    {
        var unique = candidates.Distinct().ToArray();
        if (unique.Length < 3) throw new DomainValidationException("Selecione pelo menos 3 equipes candidatas.");
        if (primaryTeamNumber is { } primary && !unique.Contains(primary))
            throw new DomainValidationException("A equipe-base precisa fazer parte das equipes candidatas.");

        // A missing observation is not a zero-performance robot.
        var observedIds = (await store.GetScoutReportsAsync(eventId, null, ct))
            .Where(report => report.HasDetailedPerformance).Select(report => report.TeamId).ToHashSet();
        var observedNumbers = (await store.GetTeamsAsync(season, ct)).Where(team => observedIds.Contains(team.Id)).Select(team => team.TeamNumber).ToHashSet();
        unique = unique.Where(observedNumbers.Contains).ToArray();
        if (unique.Length < 3 || (primaryTeamNumber is { } required && !unique.Contains(required))) return [];

        var combinations = new List<CombinationResult>();

        async Task AddAsync(IReadOnlyList<int> teamNumbers)
        {
            var projection = await allianceAnalytics.ProjectAsync(season, eventId, teamNumbers, ct);
            if (projection is null) return;
            var decisionScore = projection.ProjectedScore
                * (.75m + projection.Synergy / 400m)
                * (.70m + projection.Confidence * .003m);
            var insight = projection.Complements.FirstOrDefault() ?? projection.Strengths.FirstOrDefault() ?? projection.Risks.FirstOrDefault() ?? "Combinação equilibrada.";
            combinations.Add(new(projection.Teams, projection.ProjectedScore, projection.Synergy, projection.Confidence, Math.Round(decisionScore, 1), insight, projection.Complements, projection.Risks));
        }

        if (primaryTeamNumber is { } anchor)
        {
            var partners = unique.Where(number => number != anchor).ToArray();
            for (var i = 0; i < partners.Length - 1; i++)
            for (var j = i + 1; j < partners.Length; j++)
                await AddAsync([anchor, partners[i], partners[j]]);
        }
        else
        {
            for (var i = 0; i < unique.Length - 2; i++)
            for (var j = i + 1; j < unique.Length - 1; j++)
            for (var k = j + 1; k < unique.Length; k++)
                await AddAsync([unique[i], unique[j], unique[k]]);
        }

        return combinations.OrderByDescending(x => x.DecisionScore).ThenByDescending(x => x.Synergy).Take(Math.Clamp(take, 1, 50)).ToArray();
    }
}
