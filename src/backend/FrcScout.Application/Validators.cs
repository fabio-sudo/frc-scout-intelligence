using FluentValidation;
using FrcScout.Domain;

namespace FrcScout.Application;

public sealed class TeamValidator : AbstractValidator<Team>
{
    public TeamValidator()
    {
        RuleFor(x => x.TeamNumber).GreaterThan(0);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Season).InclusiveBetween(1992, 2200);
        RuleFor(x => x.Country).MaximumLength(80);
    }
}

public sealed class MatchValidator : AbstractValidator<MatchRecord>
{
    public MatchValidator()
    {
        RuleFor(x => x.EventId).NotEmpty();
        RuleFor(x => x.MatchNumber).GreaterThan(0);
        RuleFor(x => x.RedAlliance).Must(x => x.Count == 3).WithMessage("A aliança vermelha deve possuir exatamente 3 equipes.");
        RuleFor(x => x.BlueAlliance).Must(x => x.Count == 3).WithMessage("A aliança azul deve possuir exatamente 3 equipes.");
        RuleFor(x => x).Must(x => x.RedAlliance.Concat(x.BlueAlliance).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 6)
            .WithMessage("As 6 equipes da partida precisam ser diferentes.");
    }
}

public sealed class ScoutReportValidator : AbstractValidator<ScoutReport>
{
    public ScoutReportValidator()
    {
        RuleFor(x => x.EventId).NotEmpty();
        RuleFor(x => x.MatchId).NotEmpty();
        RuleFor(x => x.TeamId).NotEmpty();
        RuleFor(x => x.ScoutUserId).NotEmpty();
        RuleFor(x => x.Station).InclusiveBetween(1, 3);
        RuleFor(x => x.Auto.FuelAttempted).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Auto.FuelScored).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Teleop.FuelAttempted).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Teleop.FuelScored).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Auto).Must(x => x.FuelScored <= x.FuelAttempted).WithMessage("No autônomo, a quantidade marcada não pode superar a tentada.");
        RuleFor(x => x.Teleop).Must(x => x.FuelScored <= x.FuelAttempted).WithMessage("No TELEOP, a quantidade marcada não pode superar a tentada.");
        RuleFor(x => x.Defense.DefenseRating).InclusiveBetween(1, 5);
        RuleFor(x => x.Defense.ReceivedDefenseRating).InclusiveBetween(1, 5);
        RuleFor(x => x.Ratings.DriverSkill).InclusiveBetween(1, 5);
        RuleFor(x => x.Ratings.Mobility).InclusiveBetween(1, 5);
        RuleFor(x => x.Ratings.Maneuverability).InclusiveBetween(1, 5);
        RuleFor(x => x.Reliability.ReliabilityRating).InclusiveBetween(1, 5);
    }
}
