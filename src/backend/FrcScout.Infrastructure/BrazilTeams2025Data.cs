using FrcScout.Domain;

namespace FrcScout.Infrastructure;

internal sealed record BrazilTeam2025Row(
    int Number,
    string Name,
    string City,
    string State,
    int RookieYear,
    decimal TotalEpa,
    decimal AutoEpa,
    decimal TeleopEpa,
    decimal EndgameEpa,
    decimal CoralEpa,
    decimal AlgaeEpa,
    decimal WinRate,
    int Matches,
    int BrazilRank,
    decimal BrazilPercentile);

internal static class BrazilTeams2025Data
{
    public const string Source = "FIRST Event Web + Statbotics 2025. EPA e campanha são estatísticos reais; KPIs qualitativos são valores iniciais de teste.";

    public static Team ToTeam(BrazilTeam2025Row row) => new()
    {
        Id = $"team-2025-{row.Number}",
        Season = 2025,
        TeamNumber = row.Number,
        Name = row.Name,
        Nickname = row.Name,
        City = row.City,
        State = row.State,
        Country = "Brasil",
        RookieYear = row.RookieYear,
        Notes = "Equipe brasileira participante da temporada FRC 2025."
    };

    public static TeamSeasonIndicators ToIndicators(BrazilTeam2025Row row)
    {
        var attack = Clamp(35m + row.BrazilPercentile * 65m);
        var defense = 45m + (row.Number * 17 % 46);
        var autonomous = Clamp(25m + Math.Max(0, row.AutoEpa) / 15.67m * 75m);
        var endgame = Clamp(25m + Math.Max(0, row.EndgameEpa) / 10.78m * 75m);
        var reliability = Clamp(40m + row.WinRate * 60m);
        var driver = Clamp(45m + row.BrazilPercentile * 40m + (row.Number % 13));
        var mobility = 48m + (row.Number * 11 % 43);
        var consistency = Clamp(45m + row.WinRate * 40m + row.BrazilPercentile * 15m);
        var role = defense >= attack + 8m
            ? RobotRole.Defender
            : endgame >= 78m && attack < 70m
                ? RobotRole.Support
                : attack >= 72m
                    ? RobotRole.Shooter
                    : RobotRole.Hybrid;

        return new TeamSeasonIndicators
        {
            Id = $"indicators-2025-{row.Number}",
            Season = 2025,
            TeamId = $"team-2025-{row.Number}",
            TeamNumber = row.Number,
            TotalEpa = row.TotalEpa,
            AutoEpa = row.AutoEpa,
            TeleopEpa = row.TeleopEpa,
            EndgameEpa = row.EndgameEpa,
            CoralEpa = row.CoralEpa,
            AlgaeEpa = row.AlgaeEpa,
            WinRate = row.WinRate,
            MatchesPlayed = row.Matches,
            BrazilRank = row.BrazilRank,
            BrazilPercentile = row.BrazilPercentile,
            Attack = attack,
            Defense = defense,
            Autonomous = autonomous,
            Endgame = endgame,
            Reliability = reliability,
            DriverSkill = driver,
            Mobility = mobility,
            Consistency = consistency,
            PreferredRole = role,
            IsDemoData = true,
            DataSource = Source,
            Notes = "Indicadores qualitativos iniciais gerados para teste; edite com as observações do seu scouting."
        };
    }

    private static decimal Clamp(decimal value) => Math.Round(Math.Clamp(value, 0m, 100m), 1);

    public static readonly BrazilTeam2025Row[] Rows =
    [
        new(1156, "Under Control", "Novo Hamburgo", "RS", 2003, 69.45m, 15.67m, 43m, 10.78m, 46.77m, 8.67m, .7273m, 44, 1, .9855m),
        new(1772, "The Brazilian Trail Blazers", "Gravataí", "RS", 2006, 10.86m, 4.14m, 3.88m, 2.84m, 4.82m, .01m, .15m, 20, 59, .1449m),
        new(1860, "Alphabots", "São José dos Campos", "SP", 2006, 34.79m, 5.83m, 25.29m, 3.67m, 28.85m, -.76m, .6757m, 37, 10, .8551m),
        new(5800, "Magic Island Robotics", "Florianópolis", "SC", 2016, 23.18m, 5.71m, 16.07m, 1.41m, 15.51m, 3.45m, .5m, 24, 23, .6667m),
        new(6404, "Brazilian Storm", "São José dos Campos", "SP", 2017, 10.94m, 3.07m, 6.17m, 1.7m, 5.23m, .75m, .35m, 20, 57, .1739m),
        new(6902, "STRIKE", "Foz do Iguaçu", "PR", 2018, 12.12m, 1.71m, 8.35m, 2.07m, 3.02m, 4.36m, .15m, 10, 52, .2464m),
        new(7033, "Manna Roosters 7033", "Curitiba", "PR", 2018, 29.84m, 6.72m, 16.73m, 6.4m, 20.65m, .07m, .5185m, 27, 12, .8261m),
        new(7459, "Taubatexas Robotics", "Taubaté", "SP", 2019, 14.39m, 4.49m, 5.61m, 4.28m, 6.33m, .59m, .45m, 20, 44, .3623m),
        new(7563, "SESI SENAI MEGAZORD", "Jundiaí", "SP", 2019, 57.42m, 12.54m, 36.08m, 8.79m, 44.57m, .86m, .7561m, 41, 2, .971m),
        new(7565, "SESI SENAI ROBONÁTICOS", "São Paulo", "SP", 2019, 50.84m, 6.96m, 36.47m, 7.41m, 32.98m, 7.65m, .5278m, 36, 3, .9565m),
        new(7567, "SESI SENAI OCTOPUS", "Bauru", "SP", 2019, 40.41m, 13.67m, 26.83m, -.09m, 39.96m, -2.41m, .6341m, 41, 5, .9275m),
        new(8066, "WOLF ARMY ROBOTICS", "Lorena", "SP", 2020, 5.43m, 3.75m, 1.75m, -.06m, 4.51m, -1.51m, .5m, 8, 68, .0145m),
        new(8276, "ETECHNOLOGY#8276", "São José dos Campos", "SP", 2020, 16.75m, 5.24m, 9.83m, 1.67m, 13.42m, -1.22m, .3m, 20, 36, .4783m),
        new(8882, "Infinity BR", "Goiânia", "GO", 2022, 28.35m, 3.64m, 22.42m, 2.29m, 22.87m, .07m, .44m, 25, 14, .7971m),
        new(9045, "North Lions SESI/SENAI", "Recife", "PE", 2023, 8.11m, 1.84m, 4.84m, 1.43m, 4.56m, .79m, .25m, 8, 64, .0725m),
        new(9046, "SESI SENAI BBTECH", "Maceió", "AL", 2023, 14.43m, 3.74m, 8.29m, 2.4m, 8.46m, .74m, .375m, 8, 43, .3768m),
        new(9047, "TECHMAKER ROBOTICS", "Blumenau", "SC", 2023, 23.37m, 3.63m, 19.07m, .67m, 19.5m, .38m, .7m, 10, 22, .6812m),
        new(9048, "SESI/SENAI P0t1BOT (Potibot)", "Natal", "RN", 2023, 8.65m, 2.77m, 4.32m, 1.56m, 3.55m, 1.08m, .125m, 8, 63, .087m),
        new(9049, "SESI SENAI STEAMPUNK MONKEY FRC", "Curitiba", "PR", 2023, 10.63m, 2.83m, 8.05m, -.25m, 3.24m, 4.96m, .375m, 8, 61, .1159m),
        new(9050, "Tucanus", "Nova Friburgo", "RJ", 2023, 22.21m, 3.64m, 15.65m, 2.92m, 15.47m, .83m, .6364m, 11, 25, .6377m),
        new(9066, "Cavalo Vendado", "Erechim", "RS", 2023, 13.37m, 3.22m, 8.52m, 1.63m, 6.71m, 2.91m, .25m, 8, 46, .3333m),
        new(9085, "SESI SENAI MEGA HARPY", "Indaiatuba", "SP", 2023, 36.91m, 7.75m, 24.27m, 4.9m, 29.69m, -.18m, .4211m, 38, 7, .8986m),
        new(9110, "SESI SENAI Atomiic", "São João del-Rei", "MG", 2023, 22.17m, 6.46m, 13.59m, 2.12m, 13.84m, 2.94m, .5357m, 28, 26, .6232m),
        new(9162, "ALL MIGHT", "Fortaleza", "CE", 2023, 16.08m, 4.58m, 10.33m, 1.17m, 8.29m, 4.05m, .75m, 8, 38, .4493m),
        new(9163, "HYDRA", "Salvador", "BA", 2023, 15.53m, 3.71m, 9.21m, 2.61m, 7.63m, 2.35m, .5m, 8, 39, .4348m),
        new(9164, "Tech Vikings", "Naviraí", "MS", 2023, 14.29m, 5.36m, 7m, 1.94m, 7.41m, 1.87m, .125m, 8, 45, .3478m),
        new(9166, "TecRobot", "São Leopoldo", "RS", 2023, 15.21m, 3.12m, 9.16m, 2.93m, 9.59m, .02m, .625m, 8, 42, .3913m),
        new(9168, "AGROBOT", "Rondonópolis", "MT", 2023, 21.67m, 4.43m, 15.68m, 1.55m, 14.83m, 2.29m, .5882m, 17, 27, .6087m),
        new(9169, "AGROTECH", "Várzea Grande", "MT", 2023, 22.8m, 4.22m, 10.98m, 7.59m, 13.18m, -.88m, .3333m, 27, 24, .6522m),
        new(9175, "BrainMachine-FRC", "Catalão", "GO", 2023, 15.29m, 2.38m, 10.38m, 2.54m, 10.26m, .01m, .44m, 25, 41, .4058m),
        new(9178, "Cyber One", "Serra", "ES", 2023, 19.61m, 4.68m, 13.35m, 1.58m, 10.78m, 4.31m, .625m, 8, 29, .5797m),
        new(9195, "ProdiXy", "Manaus", "AM", 2023, 12.8m, 2.51m, 8.92m, 1.37m, 7.67m, .78m, .4444m, 9, 50, .2754m),
        new(9199, "SESI SENAI SHARKS", "Taubaté", "SP", 2023, 46.58m, 10.96m, 27.66m, 7.96m, 34.07m, 1.56m, .6667m, 42, 4, .942m),
        new(9200, "SESI SENAI STARDUST", "Limeira", "SP", 2023, 23.44m, 3.1m, 14.77m, 5.57m, 14.11m, 1.02m, .4348m, 23, 21, .6957m),
        new(9218, "Alpha", "Rio de Janeiro", "RJ", 2023, 10.72m, 3.01m, 5.63m, 2.08m, 5.77m, .47m, .375m, 8, 60, .1304m),
        new(9219, "Nine Tails", "Resende", "RJ", 2023, 19.07m, 3.96m, 14.88m, .23m, 16.18m, -.41m, .44m, 25, 32, .5362m),
        new(9302, "PARATECH FRC", "Belém", "PA", 2023, 12.59m, 3.38m, 8.51m, .69m, 8.86m, .41m, .25m, 8, 51, .2609m),
        new(9305, "MonT", "Montenegro", "RS", 2023, 10.86m, 3.26m, 5.39m, 2.2m, 6.28m, -.22m, .2m, 10, 58, .1594m),
        new(9458, "SESI SENAI JACTECH", "Jacareí", "SP", 2024, 25.06m, 4.49m, 19.32m, 1.26m, 20.71m, .23m, .4815m, 27, 17, .7536m),
        new(9459, "SESI SENAI RPRT HAWKS", "São José do Rio Preto", "SP", 2024, 36.77m, 9.04m, 24.64m, 3.09m, 30.15m, .51m, .5946m, 37, 8, .8841m),
        new(9460, "SESI SENAI STEEL BULLS", "Sertãozinho", "SP", 2024, 24.56m, 5.27m, 17.47m, 1.83m, 21.98m, -2.12m, .6087m, 23, 19, .7246m),
        new(9461, "SESI SENAI MecaChronos", "São Paulo", "SP", 2024, 20.15m, 3.42m, 14.4m, 2.33m, 6.83m, 8.1m, .5652m, 23, 28, .5942m),
        new(9484, "Robot's District", "Taguatinga", "DF", 2024, 40.37m, 7.57m, 27.99m, 4.81m, 30.11m, 2.68m, .5526m, 38, 6, .913m),
        new(9485, "HYOBOTS", "Linhares", "ES", 2024, 25.29m, 2.52m, 21.61m, 1.17m, 20.36m, .56m, .5833m, 12, 16, .7681m),
        new(9486, "ALPHASTORM FRC", "Aparecida de Goiânia", "GO", 2024, 13.35m, 4.03m, 6.92m, 2.4m, 8.7m, .19m, .5m, 8, 47, .3188m),
        new(9487, "KRYPTON FRC", "Goiânia", "GO", 2024, 27.72m, 3.73m, 23.71m, .28m, 24.79m, .02m, .6364m, 11, 15, .7826m),
        new(9602, "CANINTECH", "Sinop", "MT", 2024, 13.14m, 4.94m, 7.34m, .85m, 8.64m, .72m, .375m, 16, 48, .3043m),
        new(9603, "MTECH", "Cuiabá", "MT", 2024, 17.4m, 4.65m, 10.84m, 1.91m, 10.99m, 2.28m, .5m, 8, 35, .4928m),
        new(9604, "TUIUTECH", "Cuiabá", "MT", 2024, 15.38m, 3.7m, 10.64m, 1.03m, 10.95m, .92m, .5m, 8, 40, .4203m),
        new(9611, "SESI SENAI SC CyberRain", "Joinville", "SC", 2024, 11.89m, 3.13m, 6.54m, 2.21m, 6.8m, .03m, .2m, 10, 53, .2319m),
        new(9614, "ROBOSSAUROS", "Sousa", "PB", 2024, 8.95m, 2.92m, 4.08m, 1.94m, 4.11m, .97m, .25m, 8, 62, .1014m),
        new(9617, "Metal Knight", "Sobral", "CE", 2024, 18.83m, 3.83m, 13.57m, 1.43m, 12.96m, 1.64m, .5m, 8, 34, .5072m),
        new(9657, "SESI SENAI BATROBOT", "São Gonçalo do Amarante", "RN", 2024, 11.37m, 3.07m, 6.29m, 2.01m, 4.41m, 2.05m, .625m, 8, 54, .2174m),
        new(9675, "COLOSSUS", "São Luís", "MA", 2024, 2.98m, 2.47m, .32m, .19m, 1.49m, -.77m, .25m, 8, 69, 0m),
        new(10019, "SESI SENAI MINERSKILLS", "Belo Horizonte", "MG", 2025, 24.94m, 4.53m, 19.04m, 1.38m, 19.79m, .62m, .5m, 12, 18, .7391m),
        new(10140, "Lord's Valley Robotics Team", "Jaraguá do Sul", "SC", 2025, 6.48m, 3.12m, 1.21m, 2.15m, .09m, 1.62m, .25m, 8, 67, .029m),
        new(10190, "SESI SENAI SC CARESI", "São José", "SC", 2025, 19.22m, 3.82m, 13.84m, 1.56m, 14.6m, -.03m, .5m, 8, 31, .5507m),
        new(10200, "West Pionners", "Luzerna", "SC", 2025, 16.15m, 3.82m, 10.85m, 1.47m, 8.3m, 3.68m, .375m, 8, 37, .4638m),
        new(10263, "Temari Robotics", "Gravataí", "RS", 2025, 24.29m, 5.28m, 15.98m, 3.03m, 14.27m, 4.43m, .5m, 14, 20, .7101m),
        new(10291, "MUTUM-X", "Nova Mutum", "MT", 2025, 35.55m, 5.61m, 23.88m, 6.06m, 24.74m, 1.88m, .4286m, 28, 9, .8696m),
        new(10295, "FOREST GUARDIANS", "Alta Floresta", "MT", 2025, 28.54m, 4.25m, 14.71m, 9.57m, 8.53m, 7.79m, .2857m, 14, 13, .8116m),
        new(10296, "BIOBOTS", "Barra do Bugres", "MT", 2025, 11.18m, 3.58m, 4.34m, 3.25m, 3.02m, 2.31m, .4167m, 12, 55, .2029m),
        new(10297, "PANTANALBOTS", "Cáceres", "MT", 2025, 6.63m, 2.23m, 5.73m, -1.33m, 3.91m, 1.38m, .25m, 12, 66, .0435m),
        new(10298, "LUVER CONTROL", "Lucas do Rio Verde", "MT", 2025, 13.13m, 5.14m, 5.5m, 2.49m, 7.57m, .3m, .1667m, 12, 49, .2899m),
        new(10299, "HARVBOT", "Sorriso", "MT", 2025, 7.17m, 3.42m, 4.09m, -.34m, 5.76m, -.82m, .3333m, 12, 65, .058m),
        new(10343, "Tera Robotics", "Três Lagoas", "MS", 2025, 19.6m, 3.08m, 13.57m, 2.95m, 8.93m, 4.81m, .625m, 8, 30, .5652m),
        new(10345, "Sirius", "Goiânia", "GO", 2025, 11.09m, 3.15m, 7.27m, .67m, 8.12m, -.99m, .5m, 8, 56, .1884m),
        new(10356, "FRCapi", "Campo Grande", "MS", 2025, 18.87m, 4.23m, 12.32m, 2.31m, 14.4m, -.11m, .5m, 8, 33, .5217m),
        new(10466, "Federal Force", "Taguatinga", "DF", 2025, 30.4m, 6.71m, 16.53m, 7.16m, 18.6m, 1.78m, .381m, 21, 11, .8406m)
    ];
}
