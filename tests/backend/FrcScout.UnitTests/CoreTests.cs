using FluentValidation;
using FrcScout.Application;
using FrcScout.Domain;
using FrcScout.Infrastructure;
using Microsoft.AspNetCore.Identity;

namespace FrcScout.UnitTests;

public sealed class CoreTests
{
    [Fact]
    public void Match_requires_exactly_three_red_and_three_blue()
    {
        var match = ValidMatch();
        match.RedAlliance.RemoveAt(0);
        var exception = Assert.Throws<DomainValidationException>(match.EnsureValid);
        Assert.Contains("exatamente 3", exception.Message);
    }

    [Fact]
    public void Match_rejects_a_team_repeated_between_alliances()
    {
        var match = ValidMatch();
        match.BlueAlliance[1] = match.RedAlliance[0];
        var exception = Assert.Throws<DomainValidationException>(match.EnsureValid);
        Assert.Contains("6 equipes", exception.Message);
    }

    [Fact]
    public void Event_rejects_an_end_date_before_its_start()
    {
        var frcEvent = new FrcEvent
        {
            Season = 2027,
            Name = "Regional de teste",
            EventCode = "BRTEST",
            StartDate = new DateOnly(2027, 3, 10),
            EndDate = new DateOnly(2027, 3, 9)
        };

        var exception = Assert.Throws<DomainValidationException>(frcEvent.EnsureValid);

        Assert.Contains("data final", exception.Message);
    }

    [Fact]
    public void Consistency_rewards_tight_performance()
    {
        var calculator = new ConsistencyCalculator();
        var stable = calculator.Score([70, 71, 69, 72]);
        var erratic = calculator.Score([30, 110, 40, 100]);
        Assert.True(stable > erratic);
        Assert.True(stable > 95);
    }

    [Fact]
    public void Game_rules_2026_calculate_fuel_and_tower()
    {
        var report = SampleReport("team-a");
        report.Auto.FuelScored = 10;
        report.Teleop.FuelScored = 40;
        report.Auto.TowerLevel1Success = true;
        report.EndGame.AchievedLevel = TowerLevel.Level3;
        Assert.Equal(95, new GameRules2026().EstimatedContribution(report));
    }

    [Fact]
    public void Scout_report_rejects_more_scored_than_attempted()
    {
        var report = SampleReport("team-a");
        report.Teleop.FuelAttempted = 5;
        report.Teleop.FuelScored = 6;
        var exception = Assert.Throws<DomainValidationException>(report.EnsureValid);
        Assert.Contains("maior", exception.Message);
    }

    [Fact]
    public void Score_exposes_formula_and_respects_weights()
    {
        var calculator = new ScoutScoreCalculator(new GameRules2026(), new ReliabilityCalculator());
        var score = calculator.Calculate(SampleReport("team-a"), new ScoringSettings());
        Assert.InRange(score.Overall, 0, 100);
        Assert.Contains("Offense 35", score.Formula);
        Assert.Equal(100, score.Reliability);
    }

    [Fact]
    public async Task Team_service_rejects_duplicate_season_and_number()
    {
        var store = new FakeDataStore();
        store.Teams.Add(new Team { Id = "existing", Season = 2026, TeamNumber = 9460, Name = "Original" });
        var service = new CompetitionService(store, new TeamValidator(), new MatchValidator(), new ScoutReportValidator());
        var duplicate = new Team { Season = 2026, TeamNumber = 9460, Name = "Duplicada" };
        await Assert.ThrowsAsync<DomainValidationException>(() => service.SaveTeamAsync(duplicate));
    }

    [Theory]
    [InlineData("red")]
    [InlineData("blue")]
    [InlineData("pit")]
    public async Task Team_deletion_rejects_references_without_removing_data(string reference)
    {
        var store = new FakeDataStore();
        store.Teams.Add(new Team { Id = "team-1", Season = 2026, TeamNumber = 1, Name = "Equipe 1" });
        store.Events.Add(new FrcEvent { Id = "event", Season = 2026 });
        store.Indicators.Add(Indicator(1, attack: 80, defense: 60));
        if (reference == "pit")
            store.PitReports.Add(new PitScoutReport { EventId = "event", TeamId = "TEAM-1" });
        else
        {
            var match = ValidMatch();
            (reference == "red" ? match.RedAlliance : match.BlueAlliance)[0] = "TEAM-1";
            store.Matches.Add(match);
        }
        var service = new CompetitionService(store, new TeamValidator(), new MatchValidator(), new ScoutReportValidator());

        var error = await Assert.ThrowsAsync<DomainValidationException>(() => service.DeleteTeamAsync("team-1", 2026));

        Assert.Contains(reference == "pit" ? "pit" : "partidas", error.Message);
        Assert.Single(store.Teams);
        Assert.Single(store.Indicators);
        Assert.Equal(1, store.Matches.Count + store.PitReports.Count);
    }

    [Fact]
    public async Task Team_deletion_removes_its_indicators_only_in_the_requested_season()
    {
        var store = new FakeDataStore();
        store.Teams.Add(new Team { Id = "team-1", Season = 2026, TeamNumber = 1, Name = "Equipe 1" });
        store.Teams.Add(new Team { Id = "team-1", Season = 2027, TeamNumber = 1, Name = "Equipe 1" });
        store.Indicators.Add(Indicator(1, attack: 80, defense: 60));
        var nextSeason = Indicator(1, attack: 50, defense: 40);
        nextSeason.Season = 2027;
        store.Indicators.Add(nextSeason);
        store.Indicators.Add(Indicator(2, attack: 70, defense: 50));
        store.Indicators.Add(new TeamSeasonIndicators { Id = "old-number", Season = 2026, TeamId = "team-1", TeamNumber = 99 });
        store.Events.Add(new FrcEvent { Id = "next-event", Season = 2027 });
        store.PitReports.Add(new PitScoutReport { EventId = "next-event", Season = 2027, TeamId = "team-1" });
        var service = new CompetitionService(store, new TeamValidator(), new MatchValidator(), new ScoutReportValidator());

        Assert.True(await service.DeleteTeamAsync("team-1", 2026));

        Assert.Equal(2027, Assert.Single(store.Teams).Season);
        Assert.Equal(2, store.Indicators.Count);
        Assert.Contains(nextSeason, store.Indicators);
        Assert.Contains(store.Indicators, profile => profile.TeamNumber == 2);
        Assert.Single(store.PitReports);
        Assert.False(await service.DeleteTeamAsync("team-1", 2026));
    }

    [Fact]
    public async Task Match_service_rejects_duplicate_number_in_the_same_event()
    {
        var store = new FakeDataStore();
        store.Events.Add(new FrcEvent { Id = "event", Season = 2026, Name = "Regional", EventCode = "BRSP", StartDate = new DateOnly(2026, 3, 1), EndDate = new DateOnly(2026, 3, 4) });
        for (var i = 0; i < 6; i++) store.Teams.Add(new Team { Id = ((char)('a' + i)).ToString(), Season = 2026, TeamNumber = 9000 + i, Name = $"Equipe {i}" });
        store.Matches.Add(ValidMatch());
        var duplicate = ValidMatch();
        duplicate.Id = "other-match";
        var service = new CompetitionService(store, new TeamValidator(), new MatchValidator(), new ScoutReportValidator());

        var exception = await Assert.ThrowsAsync<DomainValidationException>(() => service.SaveMatchAsync(duplicate));

        Assert.Contains("já existe", exception.Message);
    }

    [Fact]
    public async Task Scouting_must_match_the_team_alliance_and_station()
    {
        var store = new FakeDataStore();
        var match = ValidMatch();
        match.Id = "match";
        store.Matches.Add(match);
        var service = new CompetitionService(store, new TeamValidator(), new MatchValidator(), new ScoutReportValidator());
        var report = SampleReport("d");
        report.Alliance = AllianceColor.Red;
        report.Station = 1;

        var exception = await Assert.ThrowsAsync<DomainValidationException>(() => service.SaveScoutReportAsync(report));

        Assert.Contains("escalação", exception.Message);
    }

    [Fact]
    public async Task Login_issues_jwt_and_rotatable_refresh_token()
    {
        var store = new FakeDataStore();
        var hasher = new PasswordHasher<AppUser>();
        var user = new AppUser { Id = "admin", Name = "Admin", Email = "admin@frc.local", Role = UserRole.Admin };
        user.PasswordHash = hasher.HashPassword(user, "ChangeMe123!");
        store.Users.Add(user);
        var auth = new AuthService(store, hasher, new JwtOptions("FrcScout", "FrcScoutWeb", new string('s', 64), 15, 7));

        var login = await auth.LoginAsync(new LoginRequest(user.Email, "ChangeMe123!"));
        Assert.NotNull(login);
        Assert.False(string.IsNullOrWhiteSpace(login.AccessToken));
        var refreshed = await auth.RefreshAsync(login.RefreshToken);
        Assert.NotNull(refreshed);
        Assert.NotEqual(login.RefreshToken, refreshed.RefreshToken);
    }

    [Fact]
    public async Task Combination_generator_ignores_order_and_returns_top_results()
    {
        var store = new FakeDataStore();
        for (var i = 1; i <= 4; i++)
        {
            var team = new Team { Id = $"team-{i}", Season = 2026, TeamNumber = 9000 + i, Name = $"Team {i}" };
            store.Teams.Add(team);
            store.Reports.Add(SampleReport(team.Id));
        }
        var teamAnalytics = new TeamAnalyticsService(store, new GameRules2026(), new ScoutScoreCalculator(new GameRules2026(), new ReliabilityCalculator()), new ConsistencyCalculator());
        var combinations = new CombinationAnalyzerService(new AllianceAnalyticsService(teamAnalytics), store);
        var result = await combinations.TopAsync(2026, "event", [9001, 9002, 9003, 9004]);
        Assert.Equal(4, result.Count);
        Assert.Equal(3, result[0].Teams.Distinct().Count());
    }

    [Fact]
    public async Task Combination_generator_keeps_the_selected_primary_team_in_every_result()
    {
        var store = new FakeDataStore();
        for (var i = 1; i <= 5; i++)
        {
            var team = new Team { Id = $"team-{i}", Season = 2026, TeamNumber = 9000 + i, Name = $"Team {i}" };
            store.Teams.Add(team);
            store.Reports.Add(SampleReport(team.Id));
        }
        var teamAnalytics = new TeamAnalyticsService(store, new GameRules2026(), new ScoutScoreCalculator(new GameRules2026(), new ReliabilityCalculator()), new ConsistencyCalculator());
        var combinations = new CombinationAnalyzerService(new AllianceAnalyticsService(teamAnalytics), store);

        var result = await combinations.TopAsync(2026, "event", [9001, 9002, 9003, 9004, 9005], primaryTeamNumber: 9003);

        Assert.Equal(6, result.Count);
        Assert.All(result, item => Assert.Contains(9003, item.Teams));
    }

    [Fact]
    public async Task Empty_scouting_does_not_generate_alliances_or_rank_unobserved_teams()
    {
        var store = new FakeDataStore();
        for (var i = 1; i <= 4; i++) store.Teams.Add(new Team { Id = $"team-{i}", Season = 2026, TeamNumber = 9000 + i, Name = $"Team {i}" });
        var analytics = new TeamAnalyticsService(store, new GameRules2026(), new ScoutScoreCalculator(new GameRules2026(), new ReliabilityCalculator()), new ConsistencyCalculator());
        var alliances = new AllianceAnalyticsService(analytics);
        var combinations = new CombinationAnalyzerService(alliances, store);
        Assert.Empty(await combinations.TopAsync(2026, "event", [9001, 9002, 9003, 9004], primaryTeamNumber: 9001));
        await Assert.ThrowsAsync<DomainValidationException>(() => alliances.ProjectAsync(2026, "event", [9001, 9002, 9003]));
        for (var i = 1; i <= 3; i++) store.Reports.Add(SampleReport($"team-{i}"));
        var results = await combinations.TopAsync(2026, "event", [9001, 9002, 9003, 9004], primaryTeamNumber: 9001);
        Assert.Single(results);
        Assert.DoesNotContain(9004, results[0].Teams);
        Assert.Empty(await combinations.TopAsync(2026, "event", [9001, 9002, 9003, 9004], primaryTeamNumber: 9004));
    }

    [Fact]
    public void Team_indicators_reject_values_outside_the_scale()
    {
        var indicators = Indicator(9460, attack: 101, defense: 70);
        var exception = Assert.Throws<DomainValidationException>(indicators.EnsureValid);
        Assert.Contains("entre 0 e 100", exception.Message);
    }

    [Theory]
    [InlineData(2026)]
    [InlineData(2027)]
    public async Task Indicators_include_unassessed_zero_profiles_without_importing_other_seasons(int season)
    {
        var store = new FakeDataStore();
        store.Teams.Add(new Team { Id = "current-1", Season = season, TeamNumber = 1, Name = "Nova equipe" });
        store.Teams.Add(new Team { Id = "current-2", Season = season, TeamNumber = 2, Name = "Avaliada" });
        store.Teams.Add(new Team { Id = "old-1", Season = 2025, TeamNumber = 1, Name = "Equipe antiga" });
        var historical = Indicator(1, attack: 95, defense: 85);
        historical.Season = 2025;
        store.Indicators.Add(historical);
        var saved = Indicator(2, attack: 75, defense: 65);
        saved.Season = season;
        store.Indicators.Add(saved);
        store.Indicators.Add(new TeamSeasonIndicators { Season = season, TeamNumber = 99, IsAssessed = true });
        var service = new TeamIndicatorService(store);

        var profiles = await service.ListAsync(season);
        var unassessed = Assert.Single(profiles, profile => profile.TeamNumber == 1);

        Assert.Equal(2, profiles.Count);
        Assert.Same(saved, profiles.Single(profile => profile.TeamNumber == 2));
        Assert.Equal(season, unassessed.Season);
        Assert.Equal("current-1", unassessed.TeamId);
        Assert.False(unassessed.IsAssessed);
        Assert.False(unassessed.IsDemoData);
        Assert.Equal("Scouting local — aguardando avaliação", unassessed.DataSource);
        Assert.All(new[] { unassessed.Attack, unassessed.Defense, unassessed.Autonomous, unassessed.Endgame,
            unassessed.Reliability, unassessed.DriverSkill, unassessed.Mobility, unassessed.Consistency,
            unassessed.TotalEpa, unassessed.AutoEpa, unassessed.TeleopEpa, unassessed.EndgameEpa,
            unassessed.CoralEpa, unassessed.AlgaeEpa, unassessed.WinRate, unassessed.BrazilPercentile }, value => Assert.Equal(0m, value));
        Assert.Equal(0, unassessed.MatchesPlayed);
        Assert.Equal(0, unassessed.BrazilRank);
        Assert.Equal(unassessed.Id, (await service.GetAsync(season, 1))!.Id);
        Assert.Null(await service.GetAsync(season, 99));
        Assert.Equal(3, store.Indicators.Count);
    }

    [Theory]
    [InlineData(2026)]
    [InlineData(2027)]
    public async Task Saving_first_assessment_creates_a_local_profile_and_can_be_updated(int season)
    {
        var store = new FakeDataStore();
        store.Teams.Add(new Team { Id = "team-1", Season = season, TeamNumber = 1, Name = "Equipe 1" });
        var service = new TeamIndicatorService(store);
        var request = new UpdateTeamIndicatorsRequest(81, 52, 65, 70, 90, 75, 72, 80, RobotRole.Shooter, "  Avaliação real  ");

        var saved = await service.UpdateAsync(season, 1, request);

        Assert.NotNull(saved);
        Assert.Same(saved, Assert.Single(store.Indicators));
        Assert.Equal(season, saved.Season);
        Assert.Equal("team-1", saved.TeamId);
        Assert.True(saved.IsAssessed);
        Assert.False(saved.IsDemoData);
        Assert.Equal("Scouting local — avaliação da equipe", saved.DataSource);
        Assert.Equal("Avaliação real", saved.Notes);
        Assert.Equal(81m, saved.Attack);
        Assert.Equal(0m, saved.TotalEpa);
        Assert.Equal(0, saved.MatchesPlayed);

        var updated = await service.UpdateAsync(season, 1, request with { Attack = 0 });
        Assert.Equal(saved.Id, updated!.Id);
        Assert.Equal(0m, updated.Attack);
        Assert.True(updated.IsAssessed);
        Assert.Single(store.Indicators);
        Assert.Null(await service.UpdateAsync(season, 99, request));
        Assert.Single(store.Indicators);
    }

    [Fact]
    public void Scout_form_requires_unique_item_identifiers()
    {
        var form = ScoutFormDefinition.CreateDefault(2027);
        form.Fields[1].Id = form.Fields[0].Id;

        var exception = Assert.Throws<DomainValidationException>(form.EnsureValid);

        Assert.Contains("únicos", exception.Message);
    }

    [Fact]
    public async Task Statbotics_query_returns_only_brazil_without_writing_local_data()
    {
        var brazil = new StatboticsTeamYearData(
            1156, 2025, "Under Control", "Brazil", null, 2003,
            69.45m, 15.67m, 43m, 10.78m, 46.77m, 8.67m, .7273m, 44, 1, .9855m);
        var foreign = brazil with { TeamNumber = 254, Name = "The Cheesy Poofs", Country = "USA" };
        var service = new StatboticsBrazilQueryService(new FakeStatboticsClient([foreign, brazil]));

        var result = await service.GetTeamsAsync(2025);
        var foreignResult = await service.GetTeamAsync(254, 2025);

        Assert.Equal(1156, Assert.Single(result).TeamNumber);
        Assert.Null(foreignResult);
    }

    [Fact]
    public async Task Statbotics_event_query_returns_only_brazil_in_chronological_order()
    {
        var osasco = new StatboticsEventData(
            "2026brsp", 2026, "Regional Brazil - SESI OSASCO", "Brazil", null,
            new DateOnly(2026, 3, 12), new DateOnly(2026, 3, 15), "regional", 2, "Completed",
            49, 97, 82, 196.91m, 65.50m, 33.37m, 40.47m, .8454m, 45.5805m, null);
        var festival = osasco with
        {
            Key = "2026brba", Name = "Regional Brazil - Festival SESI de Educação", Week = 1,
            StartDate = new DateOnly(2026, 3, 5), EndDate = new DateOnly(2026, 3, 8)
        };
        var foreign = festival with { Key = "2026casf", Name = "San Francisco Regional", Country = "USA" };
        var service = new StatboticsBrazilQueryService(new FakeStatboticsClient([], [osasco, foreign, festival]));

        var result = await service.GetEventsAsync(2026);

        Assert.Equal(["2026brba", "2026brsp"], result.Select(row => row.Key));
    }

    [Fact]
    public async Task Alliance_fit_complements_an_attacker_with_a_defender()
    {
        var store = new FakeDataStore();
        foreach (var number in new[] { 1, 2, 3, 4 })
            store.Teams.Add(new Team { Id = $"team-{number}", Season = 2026, TeamNumber = number, Name = $"Team {number}" });
        store.Indicators.Add(Indicator(1, attack: 95, defense: 20));
        store.Indicators.Add(Indicator(2, attack: 55, defense: 98));
        store.Indicators.Add(Indicator(3, attack: 78, defense: 42));
        store.Indicators.Add(Indicator(4, attack: 72, defense: 40));

        var result = await new AllianceFitService(store).RecommendAsync(new AllianceFitRequest(2026, 1, Take: 1));

        Assert.Single(result);
        Assert.Contains(result[0].Partners, team => team.TeamNumber == 2);
        Assert.Contains(result[0].Reasons, reason => reason.Contains("cobre a defesa"));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    public async Task Alliance_fit_requires_an_assessed_anchor_and_two_assessed_partners(bool anchorAssessed, int assessedPartners)
    {
        var store = new FakeDataStore();
        for (var number = 1; number <= 3; number++)
        {
            store.Teams.Add(new Team { Id = $"team-{number}", Season = 2026, TeamNumber = number, Name = $"Equipe {number}" });
            var profile = Indicator(number, attack: 90, defense: 90);
            profile.IsAssessed = number == 1 ? anchorAssessed : number <= assessedPartners + 1;
            store.Indicators.Add(profile);
        }

        var result = await new AllianceFitService(store).RecommendAsync(new AllianceFitRequest(2026, 1));

        Assert.Empty(result);
    }

    [Fact]
    public async Task Alliance_fit_is_empty_until_three_current_teams_are_assessed()
    {
        var store = new FakeDataStore();
        for (var number = 1; number <= 4; number++)
            store.Teams.Add(new Team { Id = $"team-{number}", Season = 2027, TeamNumber = number, Name = $"Equipe {number}" });
        var indicators = new TeamIndicatorService(store);
        var fit = new AllianceFitService(store);
        var request = new AllianceFitRequest(2027, 1);
        Assert.Empty(await fit.RecommendAsync(request));

        for (var number = 1; number <= 3; number++)
            await indicators.UpdateAsync(2027, number, new UpdateTeamIndicatorsRequest(70, 70, 70, 70, 70, 70, 70, 70, RobotRole.Hybrid, ""));
        var orphan = Indicator(99, attack: 100, defense: 100);
        orphan.Season = 2027;
        store.Indicators.Add(orphan);

        var recommendation = Assert.Single(await fit.RecommendAsync(request));

        Assert.Equal(new[] { 2, 3 }, recommendation.Partners.Select(team => team.TeamNumber));
        Assert.False(recommendation.ContainsDemoData);
        Assert.Empty(await fit.RecommendAsync(request with { CandidateTeamNumbers = [2, 4] }));
        Assert.Empty(await fit.RecommendAsync(request with { Season = 2026 }));
    }

    private static MatchRecord ValidMatch() => new()
    {
        EventId = "event",
        MatchNumber = 1,
        RedAlliance = ["a", "b", "c"],
        BlueAlliance = ["d", "e", "f"]
    };

    private static ScoutReport SampleReport(string teamId) => new()
    {
        EventId = "event",
        MatchId = "match",
        TeamId = teamId,
        ScoutUserId = "scout",
        Auto = new AutoPerformance { FuelAttempted = 12, FuelScored = 10 },
        Teleop = new TeleopPerformance { FuelAttempted = 45, FuelScored = 40 },
        Defense = new DefensePerformance { DefenseRating = 4, ReceivedDefenseRating = 3 },
        EndGame = new EndGamePerformance { AchievedLevel = TowerLevel.Level2 },
        Reliability = new ReliabilityPerformance { ReliabilityRating = 5 },
        Ratings = new RatingPerformance { DriverSkill = 4, Mobility = 4, Maneuverability = 4 }
    };

    private static TeamSeasonIndicators Indicator(int number, decimal attack, decimal defense) => new()
    {
        Id = $"indicator-{number}", Season = 2026, TeamId = $"team-{number}", TeamNumber = number, IsAssessed = true,
        TotalEpa = 25 + number, WinRate = .6m, BrazilPercentile = .5m,
        Attack = attack, Defense = defense, Autonomous = 65, Endgame = 65,
        Reliability = 80, DriverSkill = 70, Mobility = 70, Consistency = 75
    };
}

internal sealed class FakeDataStore : IScoutDataStore
{
    public List<Team> Teams { get; } = [];
    public List<FrcEvent> Events { get; } = [];
    public List<MatchRecord> Matches { get; } = [];
    public List<ScoutReport> Reports { get; } = [];
    public List<PitScoutReport> PitReports { get; } = [];
    public List<ScoutAssignment> Assignments { get; } = [];
    public List<AppUser> Users { get; } = [];
    public List<TeamSeasonIndicators> Indicators { get; } = [];
    public List<ScoutFormDefinition> ScoutForms { get; } = [];
    public ScoringSettings Settings { get; set; } = new() { Id = "scoring" };

    public Task<IReadOnlyList<Team>> GetTeamsAsync(int season, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<Team>>(Teams.Where(x => x.Season == season).ToArray());
    public Task<Team?> GetTeamAsync(string id, int season, CancellationToken ct = default) => Task.FromResult(Teams.FirstOrDefault(x => x.Id == id && x.Season == season));
    public Task<Team?> FindTeamByNumberAsync(int season, int teamNumber, CancellationToken ct = default) => Task.FromResult(Teams.FirstOrDefault(x => x.Season == season && x.TeamNumber == teamNumber));
    public Task<Team> UpsertTeamAsync(Team team, CancellationToken ct = default) { Teams.RemoveAll(x => x.Id == team.Id); Teams.Add(team); return Task.FromResult(team); }
    public Task DeleteTeamAsync(string id, int season, CancellationToken ct = default) { Teams.RemoveAll(x => x.Id == id && x.Season == season); return Task.CompletedTask; }
    public Task<IReadOnlyList<TeamSeasonIndicators>> GetTeamIndicatorsAsync(int season, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<TeamSeasonIndicators>>(Indicators.Where(x => x.Season == season).ToArray());
    public Task<TeamSeasonIndicators?> FindTeamIndicatorsAsync(int season, int teamNumber, CancellationToken ct = default) => Task.FromResult(Indicators.FirstOrDefault(x => x.Season == season && x.TeamNumber == teamNumber));
    public Task<TeamSeasonIndicators> UpsertTeamIndicatorsAsync(TeamSeasonIndicators indicators, CancellationToken ct = default) { Indicators.RemoveAll(x => x.Id == indicators.Id); Indicators.Add(indicators); return Task.FromResult(indicators); }
    public Task DeleteTeamIndicatorsAsync(string id, int season, CancellationToken ct = default) { Indicators.RemoveAll(x => x.Id == id && x.Season == season); return Task.CompletedTask; }
    public Task<IReadOnlyList<FrcEvent>> GetEventsAsync(int season, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<FrcEvent>>(Events.Where(x => x.Season == season).ToArray());
    public Task<FrcEvent?> GetEventAsync(string id, int season, CancellationToken ct = default) => Task.FromResult(Events.FirstOrDefault(x => x.Id == id && x.Season == season));
    public Task<FrcEvent> UpsertEventAsync(FrcEvent frcEvent, CancellationToken ct = default) { Events.RemoveAll(x => x.Id == frcEvent.Id); Events.Add(frcEvent); return Task.FromResult(frcEvent); }
    public Task DeleteEventCascadeAsync(string id, int season, CancellationToken ct = default) { Events.RemoveAll(x => x.Id == id && x.Season == season); Matches.RemoveAll(x => x.EventId == id); Reports.RemoveAll(x => x.EventId == id); PitReports.RemoveAll(x => x.EventId == id); Assignments.RemoveAll(x => x.EventId == id); return Task.CompletedTask; }
    public Task<IReadOnlyList<MatchRecord>> GetMatchesAsync(string eventId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<MatchRecord>>(Matches.Where(x => x.EventId == eventId).ToArray());
    public Task<MatchRecord?> GetMatchAsync(string id, string eventId, CancellationToken ct = default) => Task.FromResult(Matches.FirstOrDefault(x => x.Id == id && x.EventId == eventId));
    public Task<MatchRecord> UpsertMatchAsync(MatchRecord match, CancellationToken ct = default) { Matches.RemoveAll(x => x.Id == match.Id); Matches.Add(match); return Task.FromResult(match); }
    public Task DeleteMatchCascadeAsync(string id, string eventId, CancellationToken ct = default) { Matches.RemoveAll(x => x.Id == id && x.EventId == eventId); Reports.RemoveAll(x => x.EventId == eventId && x.MatchId == id); Assignments.RemoveAll(x => x.EventId == eventId && x.MatchId == id); return Task.CompletedTask; }
    public Task<IReadOnlyList<ScoutReport>> GetScoutReportsAsync(string eventId, string? teamId = null, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ScoutReport>>(Reports.Where(x => x.EventId == eventId && (teamId is null || x.TeamId == teamId)).ToArray());
    public Task<ScoutReport?> GetScoutReportAsync(string id, string eventId, CancellationToken ct = default) => Task.FromResult(Reports.FirstOrDefault(x => x.Id == id && x.EventId == eventId));
    public Task<ScoutReport> UpsertScoutReportAsync(ScoutReport report, CancellationToken ct = default) { Reports.RemoveAll(x => x.Id == report.Id); Reports.Add(report); return Task.FromResult(report); }
    public Task<IReadOnlyList<PitScoutReport>> GetPitReportsAsync(string eventId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PitScoutReport>>(PitReports.Where(x => x.EventId == eventId).ToArray());
    public Task<PitScoutReport> UpsertPitReportAsync(PitScoutReport report, CancellationToken ct = default) { PitReports.RemoveAll(x => x.Id == report.Id); PitReports.Add(report); return Task.FromResult(report); }
    public Task<ScoutFormDefinition?> GetScoutFormAsync(int season, CancellationToken ct = default) => Task.FromResult(ScoutForms.FirstOrDefault(x => x.Season == season));
    public Task<ScoutFormDefinition> UpsertScoutFormAsync(ScoutFormDefinition definition, CancellationToken ct = default) { ScoutForms.RemoveAll(x => x.Season == definition.Season); ScoutForms.Add(definition); return Task.FromResult(definition); }
    public Task<IReadOnlyList<ScoutAssignment>> GetAssignmentsAsync(string eventId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ScoutAssignment>>(Assignments.Where(x => x.EventId == eventId).ToArray());
    public Task<ScoutAssignment> UpsertAssignmentAsync(ScoutAssignment assignment, CancellationToken ct = default) { Assignments.RemoveAll(x => x.Id == assignment.Id); Assignments.Add(assignment); return Task.FromResult(assignment); }
    public Task<AppUser?> FindUserByEmailAsync(string organizationId, string email, CancellationToken ct = default) => Task.FromResult(Users.FirstOrDefault(x => x.OrganizationId == organizationId && x.Email.Equals(email, StringComparison.OrdinalIgnoreCase)));
    public Task<AppUser?> FindUserByRefreshTokenHashAsync(string organizationId, string tokenHash, CancellationToken ct = default) => Task.FromResult(Users.FirstOrDefault(x => x.OrganizationId == organizationId && x.RefreshTokens.Any(t => t.TokenHash == tokenHash && t.IsActive)));
    public Task<AppUser?> GetUserAsync(string organizationId, string id, CancellationToken ct = default) => Task.FromResult(Users.FirstOrDefault(x => x.OrganizationId == organizationId && x.Id == id));
    public Task<AppUser> UpsertUserAsync(AppUser user, CancellationToken ct = default) { Users.RemoveAll(x => x.Id == user.Id); Users.Add(user); return Task.FromResult(user); }
    public Task<ScoringSettings> GetScoringSettingsAsync(string organizationId, CancellationToken ct = default) => Task.FromResult(Settings);
    public Task<ScoringSettings> UpsertScoringSettingsAsync(ScoringSettings settings, CancellationToken ct = default) { Settings = settings; return Task.FromResult(settings); }
    public Task WriteAuditAsync(AuditLog log, CancellationToken ct = default) => Task.CompletedTask;
}

internal sealed class FakeStatboticsClient(
    IReadOnlyList<StatboticsTeamYearData> rows,
    IReadOnlyList<StatboticsEventData>? events = null,
    StatboticsEventDetailData? eventDetail = null) : IStatboticsClient
{
    public Task<StatboticsTeamYearData?> GetTeamYearAsync(int teamNumber, int season, CancellationToken ct = default)
        => Task.FromResult(rows.FirstOrDefault(row => row.TeamNumber == teamNumber && row.Season == season));

    public Task<IReadOnlyList<StatboticsTeamYearData>> GetTeamYearsAsync(int season, string country, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<StatboticsTeamYearData>>(rows.Where(row => row.Season == season).ToArray());

    public Task<IReadOnlyList<StatboticsEventData>> GetEventsAsync(int season, string country, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<StatboticsEventData>>((events ?? []).Where(row => row.Season == season).ToArray());

    public Task<StatboticsEventDetailData?> GetEventDetailAsync(string eventKey, CancellationToken ct = default)
        => Task.FromResult(eventDetail);
}
