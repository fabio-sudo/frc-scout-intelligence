using FrcScout.Domain;

namespace FrcScout.Application;

public sealed class TeamIndicatorService(IScoutDataStore store)
{
    public async Task<IReadOnlyList<TeamSeasonIndicators>> ListAsync(int season, CancellationToken ct = default)
    {
        var teams = await store.GetTeamsAsync(season, ct);
        var profiles = await store.GetTeamIndicatorsAsync(season, ct);
        var byTeamNumber = profiles.ToDictionary(profile => profile.TeamNumber);
        return teams.OrderBy(team => team.TeamNumber)
            .Select(team => byTeamNumber.TryGetValue(team.TeamNumber, out var profile) ? profile : Unassessed(team))
            .ToArray();
    }

    public async Task<TeamSeasonIndicators?> GetAsync(int season, int teamNumber, CancellationToken ct = default)
    {
        var team = await store.FindTeamByNumberAsync(season, teamNumber, ct);
        if (team is null) return null;
        return await store.FindTeamIndicatorsAsync(season, teamNumber, ct) ?? Unassessed(team);
    }

    public async Task<TeamSeasonIndicators?> UpdateAsync(
        int season,
        int teamNumber,
        UpdateTeamIndicatorsRequest request,
        CancellationToken ct = default)
    {
        var team = await store.FindTeamByNumberAsync(season, teamNumber, ct);
        if (team is null) return null;
        var indicators = await store.FindTeamIndicatorsAsync(season, teamNumber, ct) ?? Unassessed(team);

        indicators.TeamId = team.Id;
        indicators.Attack = request.Attack;
        indicators.Defense = request.Defense;
        indicators.Autonomous = request.Autonomous;
        indicators.Endgame = request.Endgame;
        indicators.Reliability = request.Reliability;
        indicators.DriverSkill = request.DriverSkill;
        indicators.Mobility = request.Mobility;
        indicators.Consistency = request.Consistency;
        indicators.PreferredRole = request.PreferredRole;
        indicators.Notes = request.Notes?.Trim() ?? "";
        indicators.IsAssessed = true;
        indicators.IsDemoData = false;
        indicators.DataSource = "Scouting local — avaliação da equipe";
        indicators.UpdatedAt = DateTimeOffset.UtcNow;
        indicators.EnsureValid();
        return await store.UpsertTeamIndicatorsAsync(indicators, ct);
    }

    private static TeamSeasonIndicators Unassessed(Team team) => new()
    {
        Id = $"indicators-{team.Season}-{team.TeamNumber}",
        Season = team.Season,
        TeamId = team.Id,
        TeamNumber = team.TeamNumber,
        IsAssessed = false,
        IsDemoData = false,
        DataSource = "Scouting local — aguardando avaliação"
    };
}

public sealed class AllianceFitService(IScoutDataStore store)
{
    private const string Disclaimer = "Estimativa de apoio à decisão. EPA é estatístico; KPIs qualitativos devem ser confirmados pelo scouting da equipe.";

    public async Task<IReadOnlyList<AllianceFitRecommendation>> RecommendAsync(AllianceFitRequest request, CancellationToken ct = default)
    {
        var teams = await store.GetTeamsAsync(request.Season, ct);
        var teamByNumber = teams.ToDictionary(x => x.TeamNumber);
        var profiles = (await store.GetTeamIndicatorsAsync(request.Season, ct))
            .Where(profile => profile.IsAssessed && teamByNumber.ContainsKey(profile.TeamNumber))
            .ToArray();
        var anchor = profiles.FirstOrDefault(x => x.TeamNumber == request.PrimaryTeamNumber);
        if (anchor is null) return [];

        var allowed = request.CandidateTeamNumbers is { Count: > 0 }
            ? request.CandidateTeamNumbers.ToHashSet()
            : null;
        var candidates = profiles
            .Where(x => x.TeamNumber != anchor.TeamNumber && (allowed is null || allowed.Contains(x.TeamNumber)))
            .ToArray();
        if (candidates.Length < 2) return [];

        var topThreeEpa = profiles.OrderByDescending(x => x.TotalEpa).Take(3).Sum(x => Math.Max(0, x.TotalEpa));
        var recommendations = new List<AllianceFitRecommendation>();
        for (var i = 0; i < candidates.Length - 1; i++)
        for (var j = i + 1; j < candidates.Length; j++)
        {
            var first = candidates[i];
            var second = candidates[j];
            var alliance = new[] { anchor, first, second };
            var coverage = AverageDimensionMaximum(alliance);
            var needCoverage = AnchorNeedCoverage(anchor, first, second);
            var reliability = alliance.Average(x => x.Reliability);
            var projectedEpa = alliance.Sum(x => x.TotalEpa);
            var epaScore = topThreeEpa <= 0 ? 0 : Math.Clamp(projectedEpa / topThreeEpa * 100m, 0m, 100m);
            var fit = coverage * .35m + needCoverage * .30m + epaScore * .20m + reliability * .15m;
            var reasons = BuildReasons(anchor, first, second);
            var gaps = BuildGaps(alliance);

            recommendations.Add(new AllianceFitRecommendation(
                0,
                ToTeam(anchor, teamByNumber),
                new[] { ToTeam(first, teamByNumber), ToTeam(second, teamByNumber) },
                Math.Round(fit, 1),
                Math.Round(projectedEpa, 1),
                Math.Round(coverage, 1),
                reasons,
                gaps,
                alliance.Any(x => x.IsDemoData),
                Disclaimer));
        }

        return recommendations
            .OrderByDescending(x => x.FitScore)
            .ThenByDescending(x => x.ProjectedEpa)
            .Take(Math.Clamp(request.Take, 1, 25))
            .Select((x, index) => x with { Position = index + 1 })
            .ToArray();
    }

    private static decimal AverageDimensionMaximum(IReadOnlyList<TeamSeasonIndicators> alliance)
        => new[]
        {
            alliance.Max(x => x.Attack),
            alliance.Max(x => x.Defense),
            alliance.Max(x => x.Autonomous),
            alliance.Max(x => x.Endgame),
            alliance.Max(x => x.Reliability)
        }.Average();

    private static decimal AnchorNeedCoverage(TeamSeasonIndicators anchor, TeamSeasonIndicators first, TeamSeasonIndicators second)
    {
        var needs = new[]
        {
            (Anchor: anchor.Attack, Partner: Math.Max(first.Attack, second.Attack)),
            (Anchor: anchor.Defense, Partner: Math.Max(first.Defense, second.Defense)),
            (Anchor: anchor.Autonomous, Partner: Math.Max(first.Autonomous, second.Autonomous)),
            (Anchor: anchor.Endgame, Partner: Math.Max(first.Endgame, second.Endgame)),
            (Anchor: anchor.Reliability, Partner: Math.Max(first.Reliability, second.Reliability))
        };
        return needs.OrderBy(x => x.Anchor).Take(2).Average(x => x.Partner);
    }

    private static IReadOnlyList<string> BuildReasons(TeamSeasonIndicators anchor, TeamSeasonIndicators first, TeamSeasonIndicators second)
    {
        var partners = new[] { first, second };
        var reasons = new List<string>();
        if (anchor.Attack >= 70 && partners.Max(x => x.Defense) >= 70)
        {
            var defender = partners.MaxBy(x => x.Defense)!;
            reasons.Add($"Seu robô sustenta o ataque; #{defender.TeamNumber} cobre a defesa.");
        }
        if (partners.Max(x => x.Autonomous) >= 75)
        {
            var auto = partners.MaxBy(x => x.Autonomous)!;
            reasons.Add($"#{auto.TeamNumber} acrescenta um autônomo forte à composição.");
        }
        if (partners.Max(x => x.Endgame) >= 75)
        {
            var endgame = partners.MaxBy(x => x.Endgame)!;
            reasons.Add($"#{endgame.TeamNumber} amplia a cobertura de fim de jogo.");
        }
        var reliable = partners.MaxBy(x => x.Reliability)!;
        reasons.Add($"#{reliable.TeamNumber} oferece a melhor confiabilidade entre os parceiros.");
        return reasons.Take(3).ToArray();
    }

    private static IReadOnlyList<string> BuildGaps(IReadOnlyList<TeamSeasonIndicators> alliance)
    {
        var gaps = new List<string>();
        if (alliance.Max(x => x.Attack) < 60) gaps.Add("Ataque ainda abaixo do ideal.");
        if (alliance.Max(x => x.Defense) < 60) gaps.Add("Falta um defensor comprovado.");
        if (alliance.Max(x => x.Autonomous) < 60) gaps.Add("Autônomo é uma lacuna da composição.");
        if (alliance.Average(x => x.Reliability) < 60) gaps.Add("Confiabilidade exige plano de contingência.");
        if (gaps.Count == 0) gaps.Add("Nenhuma lacuna crítica nos indicadores atuais.");
        return gaps;
    }

    private static AllianceFitTeam ToTeam(TeamSeasonIndicators profile, IReadOnlyDictionary<int, Team> teams)
    {
        teams.TryGetValue(profile.TeamNumber, out var team);
        return new AllianceFitTeam(
            profile.TeamNumber,
            team is null ? $"Equipe {profile.TeamNumber}" : string.IsNullOrWhiteSpace(team.Nickname) ? team.Name : team.Nickname,
            team?.City ?? "",
            team?.State ?? "",
            profile.PreferredRole,
            profile.Attack,
            profile.Defense,
            profile.Autonomous,
            profile.Endgame,
            profile.Reliability,
            profile.TotalEpa);
    }
}
