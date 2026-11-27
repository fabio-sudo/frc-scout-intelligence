namespace FrcScout.Domain;

public static class StandardScoutFields
{
    public static List<ScoutFormField> Create() =>
    [
        Rating("locomotion", "Locomoção", "Velocidade e agilidade da base.", 3),
        Rating("driver", "Driver", "Controle, precisão e consciência de campo.", 5),
        Rating("cycle", "Cycle Time", "Qualidade do ciclo pegar → pontuar → voltar. Altíssimo = muito rápido.", 5),
        Rating("scoring", "Pontuação", "Capacidade de converter peças em pontos.", 5),
        Rating("efficiency", "Eficiência", "Sucessos em relação às tentativas.", 5),
        Rating("consistency", "Consistência", "Mantém o desempenho entre partidas? Compare com o histórico.", 5),
        Rating("autonomous", "Autônomo", "Execução e sucesso das rotinas autônomas.", 5),
        Rating("defense", "Defesa", "Capacidade de defender e escapar de defesa.", 4),
        Rating("endgame", "Endgame", "Execução e rapidez do objetivo final.", 5),
        Rating("penalties", "Penalidades", "Frequência de faltas cometidas. Altíssimo = muitas faltas (pior).", 4),
        Rating("reliability", "Confiabilidade", "Robô funciona sem quebrar, desconectar ou travar.", 5),
        Rating("cooperation", "Cooperação / Trabalho em equipe", "Coordenação com os outros robôs da aliança.", 4),
        Rating("attack", "Ataque", "Capacidade ofensiva e pressão durante a partida.", 4),
        Rating("speed", "Rapidez", "Velocidade útil para executar as ações do jogo.", 3),
        Detail("drivetrain", "Tipo de locomoção", ScoutFieldType.Text, "Swerve, Tank, Mecanum ou outro"),
        Detail("cycle-seconds", "Tempo médio de ciclo", ScoutFieldType.Counter, "s"),
        Detail("pieces", "Peças convertidas", ScoutFieldType.Counter, "peças"),
        Detail("attempts", "Tentativas de pontuar", ScoutFieldType.Counter, "tentativas"),
        Detail("points", "Pontos observados", ScoutFieldType.Counter, "pontos"),
        Detail("auto-routines", "Rotinas autônomas", ScoutFieldType.Text, "Rotinas disponíveis e resultado observado"),
        Detail("auto-attempts", "Tentativas de autônomo", ScoutFieldType.Counter, "tentativas"),
        Detail("auto-successes", "Sucessos no autônomo", ScoutFieldType.Counter, "sucessos"),
        Detail("endgame-success", "Concluiu o endgame?", ScoutFieldType.Toggle, ""),
        Detail("endgame-seconds", "Tempo do endgame", ScoutFieldType.Counter, "s"),
        Detail("fouls", "Faltas cometidas", ScoutFieldType.Counter, "faltas"),
        Detail("failures", "Falhas e travamentos", ScoutFieldType.Text, "Quebras, desconexões e travamentos observados")
    ];

    public static ScoutFormDefinition IncludeIn(ScoutFormDefinition form)
    {
        // Reserved identifiers keep the common scale comparable across seasons.
        var standard = Create();
        var ids = standard.Select(field => field.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        form.Fields = standard.Concat(form.Fields.Where(field => !ids.Contains(field.Id))).ToList();
        return form;
    }

    private static ScoutFormField Rating(string id, string label, string help, int importance) => new()
    {
        Id = $"standard-{id}", Label = label, Translation = help, Type = ScoutFieldType.Rating,
        Phase = ScoutPhase.Teleop, Importance = importance
    };

    private static ScoutFormField Detail(string id, string label, ScoutFieldType type, string unit) => new()
    {
        Id = $"standard-{id}", Label = label, Type = type, Phase = ScoutPhase.Notes,
        Unit = type == ScoutFieldType.Counter ? unit : "", Translation = type == ScoutFieldType.Text ? unit : "Opcional — registre somente se observado"
    };
}
