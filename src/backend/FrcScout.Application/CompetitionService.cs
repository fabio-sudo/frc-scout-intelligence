using FluentValidation;
using FrcScout.Domain;

namespace FrcScout.Application;

public sealed class CompetitionService(
    IScoutDataStore store,
    IValidator<Team> teamValidator,
    IValidator<MatchRecord> matchValidator,
    IValidator<ScoutReport> scoutReportValidator)
{
    public async Task<Team> SaveTeamAsync(Team team, CancellationToken ct = default)
    {
        await teamValidator.ValidateAndThrowAsync(team, ct);
        team.EnsureValid();
        var duplicate = await store.FindTeamByNumberAsync(team.Season, team.TeamNumber, ct);
        if (duplicate is not null && !duplicate.Id.Equals(team.Id, StringComparison.OrdinalIgnoreCase))
            throw new DomainValidationException($"A equipe #{team.TeamNumber} já existe na temporada {team.Season}.");
        team.UpdatedAt = DateTimeOffset.UtcNow;
        return await store.UpsertTeamAsync(team, ct);
    }

    public async Task<bool> DeleteTeamAsync(string id, int season, CancellationToken ct = default)
    {
        var team = await store.GetTeamAsync(id, season, ct);
        if (team is null) return false;

        foreach (var frcEvent in await store.GetEventsAsync(season, ct))
        {
            var matches = await store.GetMatchesAsync(frcEvent.Id, ct);
            if (matches.Any(match => match.RedAlliance.Concat(match.BlueAlliance).Contains(id, StringComparer.OrdinalIgnoreCase)))
                throw new DomainValidationException($"A equipe #{team.TeamNumber} está vinculada a partidas. Remova as partidas vinculadas antes de excluir a equipe.");
            var pitReports = await store.GetPitReportsAsync(frcEvent.Id, ct);
            if (pitReports.Any(report => report.TeamId.Equals(id, StringComparison.OrdinalIgnoreCase)))
                throw new DomainValidationException($"A equipe #{team.TeamNumber} possui avaliação de pit. Remova os registros vinculados antes de excluir a equipe.");
        }

        var indicators = await store.GetTeamIndicatorsAsync(season, ct);
        foreach (var profile in indicators.Where(profile => profile.TeamNumber == team.TeamNumber || profile.TeamId.Equals(id, StringComparison.OrdinalIgnoreCase)))
            await store.DeleteTeamIndicatorsAsync(profile.Id, season, ct);
        await store.DeleteTeamAsync(id, season, ct);
        return true;
    }

    public async Task<MatchRecord> SaveMatchAsync(MatchRecord match, CancellationToken ct = default)
    {
        await matchValidator.ValidateAndThrowAsync(match, ct);
        match.EnsureValid();
        if (await store.GetEventAsync(match.EventId, match.Season, ct) is null)
            throw new DomainValidationException("O evento informado não existe nesta temporada.");
        var scheduled = await store.GetMatchesAsync(match.EventId, ct);
        if (scheduled.Any(item => item.MatchType == match.MatchType && item.MatchNumber == match.MatchNumber && !item.Id.Equals(match.Id, StringComparison.OrdinalIgnoreCase)))
            throw new DomainValidationException($"A partida {match.MatchNumber} já existe neste evento.");
        var teamIds = (await store.GetTeamsAsync(match.Season, ct)).Select(team => team.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (match.RedAlliance.Concat(match.BlueAlliance).Any(teamId => !teamIds.Contains(teamId)))
            throw new DomainValidationException("Todas as equipes da partida precisam pertencer à temporada do evento.");
        match.UpdatedAt = DateTimeOffset.UtcNow;
        return await store.UpsertMatchAsync(match, ct);
    }

    public async Task<ScoutReport> SaveScoutReportAsync(ScoutReport report, CancellationToken ct = default)
    {
        await scoutReportValidator.ValidateAndThrowAsync(report, ct);
        report.EnsureValid();
        var match = await store.GetMatchAsync(report.MatchId, report.EventId, ct)
            ?? throw new DomainValidationException("Partida não encontrada.");
        if (!match.RedAlliance.Concat(match.BlueAlliance).Contains(report.TeamId, StringComparer.OrdinalIgnoreCase))
            throw new DomainValidationException("O scout não pode registrar uma equipe que não pertence à partida.");
        var expectedAlliance = match.RedAlliance.Contains(report.TeamId, StringComparer.OrdinalIgnoreCase) ? AllianceColor.Red : AllianceColor.Blue;
        var expectedTeams = expectedAlliance == AllianceColor.Red ? match.RedAlliance : match.BlueAlliance;
        var expectedStation = expectedTeams.FindIndex(id => id.Equals(report.TeamId, StringComparison.OrdinalIgnoreCase)) + 1;
        if (report.Alliance != expectedAlliance || report.Station != expectedStation)
            throw new DomainValidationException("A aliança ou estação informada não corresponde à escalação da partida.");
        var form = StandardScoutFields.IncludeIn(await store.GetScoutFormAsync(match.Season, ct) ?? ScoutFormDefinition.CreateDefault(match.Season));
        if (!form.IsPublished)
        {
            // A draft disables only the season additions, never the common scout.
            form.Fields = StandardScoutFields.Create();
        }
        form.EnsureValidValues(report);
        foreach (var value in report.CustomValues)
        {
            var field = form.Fields.FirstOrDefault(field => field.Id == value.FieldId);
            if (field is null) continue; // Preserve historical fields when editing a report.
            value.Label = field.Label;
            value.Unit = field.Unit;
            value.FieldType = field.Type;
        }
        var pieces = report.CustomValues.FirstOrDefault(value => value.FieldId == "standard-pieces")?.NumberValue;
        var attempts = report.CustomValues.FirstOrDefault(value => value.FieldId == "standard-attempts")?.NumberValue;
        if (pieces.HasValue && attempts.HasValue && pieces > attempts)
            throw new DomainValidationException("Peças convertidas não podem superar as tentativas.");
        var autoSuccesses = report.CustomValues.FirstOrDefault(value => value.FieldId == "standard-auto-successes")?.NumberValue;
        var autoAttempts = report.CustomValues.FirstOrDefault(value => value.FieldId == "standard-auto-attempts")?.NumberValue;
        if (autoSuccesses.HasValue && autoAttempts.HasValue && autoSuccesses > autoAttempts)
            throw new DomainValidationException("Sucessos no autônomo não podem superar as tentativas.");
        report.Id = ScoutReport.DeterministicId(report.EventId, report.MatchId, report.TeamId, report.ScoutUserId);
        report.UpdatedAt = DateTimeOffset.UtcNow;
        return await store.UpsertScoutReportAsync(report, ct);
    }
}
