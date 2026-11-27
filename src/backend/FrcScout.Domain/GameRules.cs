namespace FrcScout.Domain;

public interface IGameRulesProvider
{
    int Season { get; }
    string GameName { get; }
    int AutoSeconds { get; }
    int TeleopSeconds { get; }
    int FuelPoints { get; }
    int TowerPoints(TowerLevel level, bool autonomous);
    decimal EstimatedContribution(ScoutReport report);
}

public sealed class GameRules2026 : IGameRulesProvider
{
    public int Season => 2026;
    public string GameName => "REBUILT presented by Haas";
    public int AutoSeconds => 20;
    public int TeleopSeconds => 140;
    public int FuelPoints => 1;

    public int TowerPoints(TowerLevel level, bool autonomous) =>
        autonomous
            ? level == TowerLevel.Level1 ? 15 : 0
            : level switch { TowerLevel.Level1 => 10, TowerLevel.Level2 => 20, TowerLevel.Level3 => 30, _ => 0 };

    public decimal EstimatedContribution(ScoutReport report)
    {
        var autoTower = report.Auto.TowerLevel1Success ? TowerPoints(TowerLevel.Level1, true) : 0;
        return report.Auto.FuelScored * FuelPoints
             + report.Teleop.FuelScored * FuelPoints
             + autoTower
             + TowerPoints(report.EndGame.AchievedLevel, false);
    }
}
