using FrcScout.Application;
using FrcScout.Domain;

namespace FrcScout.UnitTests;

public sealed class StandardScoutingTests
{
    [Theory]
    [InlineData(2026)]
    [InlineData(2027)]
    public void Standard_fields_are_optional_and_custom_fields_survive(int season)
    {
        var form = new ScoutFormDefinition { Season = season, Fields = [new() { Id = "game-target", Label = "Alvo do jogo", Type = ScoutFieldType.Counter }] };
        StandardScoutFields.IncludeIn(form);
        StandardScoutFields.IncludeIn(form);
        form.EnsureValid();
        Assert.Equal(14, form.Fields.Count(field => field.Type == ScoutFieldType.Rating));
        Assert.Single(form.Fields, field => field.Id == "game-target");
        Assert.All(form.Fields, field => Assert.False(field.Required));
        form.EnsureValidValues(new ScoutReport());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void Standard_ratings_reject_out_of_range_values(int value)
    {
        var report = Report();
        report.CustomValues = [new() { FieldId = "standard-defense", NumberValue = value }];
        Assert.Throws<DomainValidationException>(() => ScoutFormDefinition.CreateDefault(2026).EnsureValidValues(report));
    }

    [Theory]
    [InlineData(2026)]
    [InlineData(2027)]
    public async Task Saves_each_match_separately_and_keeps_field_metadata(int season)
    {
        var store = Store(season);
        var service = Service(store);
        var first = Report();
        first.CustomValues = [new() { FieldId = "standard-defense", NumberValue = 2 }];
        var saved = await service.SaveScoutReportAsync(first);
        Assert.Equal("Defesa", saved.CustomValues[0].Label);
        Assert.Equal(ScoutFieldType.Rating, saved.CustomValues[0].FieldType);
        var second = Report(); second.MatchId = "match-2";
        second.CustomValues = [new() { FieldId = "standard-defense", NumberValue = 4 }];
        await service.SaveScoutReportAsync(second);
        Assert.Equal(2, store.Reports.Count);
        Assert.Equal(2, store.Reports[0].CustomValues[0].NumberValue);
        second.CustomValues[0].NumberValue = 5;
        await service.SaveScoutReportAsync(second);
        Assert.Equal(2, store.Reports.Count);
    }

    [Fact]
    public async Task Required_season_items_are_validated_in_2026_and_drafts_do_not_block_standard_scout()
    {
        var store = Store(2026);
        store.ScoutForms.Add(new() { Season = 2026, Fields = [new() { Id = "game-target", Label = "Alvo", Type = ScoutFieldType.Counter, Required = true }] });
        await Assert.ThrowsAsync<DomainValidationException>(() => Service(store).SaveScoutReportAsync(Report()));
        store.ScoutForms[0].IsPublished = false;
        await Service(store).SaveScoutReportAsync(Report());
        Assert.Single(store.Reports);
    }

    [Fact]
    public async Task Converted_pieces_cannot_exceed_attempts()
    {
        var report = Report();
        report.CustomValues = [new() { FieldId = "standard-pieces", NumberValue = 8 }, new() { FieldId = "standard-attempts", NumberValue = 5 }];
        await Assert.ThrowsAsync<DomainValidationException>(() => Service(Store(2026)).SaveScoutReportAsync(report));
    }

    [Fact]
    public async Task Quick_scout_does_not_fabricate_detailed_points()
    {
        var store = Store(2026);
        store.Teams.Add(new() { Id = "a", Season = 2026, TeamNumber = 1, Name = "Robot" });
        await Service(store).SaveScoutReportAsync(Report());
        var rules = new GameRules2026();
        var analytics = new TeamAnalyticsService(store, rules, new ScoutScoreCalculator(rules, new ReliabilityCalculator()), new ConsistencyCalculator());
        var result = await analytics.GetAsync(2026, 1, "event");
        Assert.Equal(0, result!.MatchesScouted);
        Assert.Empty(result.Matches);
    }

    [Fact]
    public void Duplicate_answers_are_rejected()
    {
        var report = Report();
        report.CustomValues.Add(new() { FieldId = "standard-driver", NumberValue = 5 });
        Assert.Throws<DomainValidationException>(() => ScoutFormDefinition.CreateDefault(2026).EnsureValidValues(report));
    }

    [Fact]
    public async Task Autonomous_successes_cannot_exceed_attempts()
    {
        var report = Report();
        report.CustomValues = [new() { FieldId = "standard-auto-successes", NumberValue = 2 }, new() { FieldId = "standard-auto-attempts", NumberValue = 1 }];
        await Assert.ThrowsAsync<DomainValidationException>(() => Service(Store(2026)).SaveScoutReportAsync(report));
    }

    private static CompetitionService Service(FakeDataStore store) => new(store, new TeamValidator(), new MatchValidator(), new ScoutReportValidator());
    private static FakeDataStore Store(int season)
    {
        var store = new FakeDataStore();
        foreach (var id in new[] { "match-1", "match-2" }) store.Matches.Add(new() { Id = id, Season = season, EventId = "event", RedAlliance = ["a", "b", "c"], BlueAlliance = ["d", "e", "f"] });
        return store;
    }
    private static ScoutReport Report() => new()
    {
        EventId = "event", MatchId = "match-1", TeamId = "a", ScoutUserId = "scout", Alliance = AllianceColor.Red, Station = 1,
        HasDetailedPerformance = false, CustomValues = [new() { FieldId = "standard-driver", NumberValue = 3 }]
    };
}
