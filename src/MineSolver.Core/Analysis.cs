namespace MineSolver.Core;

/// <summary>AÇÃO sugerida ao jogador. Só é apresentada; nada aqui executa jogadas.</summary>
public enum ActionKind { Open, PlaceFlag, RemoveFlag, Detonate }

public sealed record Suggestion(ActionKind Kind, int Row, int Col, Proof Proof);

/// <summary>Resultado completo, com as três camadas separadas: visual, matemática e ação.</summary>
public sealed record Analysis(VisualBoard Board, Solution Solution, int? TotalMines, string TotalNote,
    IReadOnlyList<Suggestion> Suggestions, string Summary)
{
    public int Opens => Suggestions.Count(s => s.Kind == ActionKind.Open);
    public GameMode Mode { get; init; }
    /// <summary>Só na Caça ao Tesouro.</summary>
    public TreasureHunt? Treasure { get; init; }
    /// <summary>Jogadas garantidas que o modo atual quer fazer.</summary>
    public int Actions => Suggestions.Count(s => s.Kind == Mode.MainAction());
    public Verdict Verdict(int r, int c) => Solution.Verdicts[r * Board.Cols + c];
}

/// <summary>Traduz o que foi visto para o problema matemático e o resultado para sugestões.</summary>
public static class Analyzer
{
    /// <param name="trusted">Números que podem fundamentar conclusões; null = todos. Os demais contam só como casa aberta.</param>
    /// <param name="totals">Memória do total de minas da partida atual nos desafios; sem ela, só vale o que este tabuleiro mostra.</param>
    /// <param name="chests">Baús que faltam, na Caça ao Tesouro.</param>
    public static Analysis Analyze(VisualBoard b, SolverLimits? limits = null, Func<int, bool>? trusted = null, GameMode mode = GameMode.Normal,
        MineTotal? totals = null, int? chests = null)
    {
        var (total, note) = mode == GameMode.Normal ? Total(b) : (totals ?? new MineTotal()).Read(b, mode);
        // O motor recebe só as minas ainda escondidas.
        if (mode != GameMode.Normal) total -= b.Count(Content.Detonated);
        // Bandeira e "?" valem o mesmo que fechada: não provam nada. Desconhecida entra como "talvez mina", a hipótese
        // mais ampla, então nenhuma conclusão depende de adivinhar o que é. X não tem mina nem número. Mina detonada é
        // mina certa: sai da conta dos números vizinhos.
        var numbers = new int?[b.Cells.Count];
        for (var i = 0; i < numbers.Length; i++)
        {
            var c = b.Cells[i];
            if (c.IsBlocked || c.Content is Content.Detonated or Content.Treasure) numbers[i] = Problem.OpenWithoutNumber;
            else if (c.Content == Content.Open)
            {
                var rest = c.Number - Solver.Neighbors(b.Rows, b.Cols, i).Count(j => b.Cells[j].Content == Content.Detonated);
                // -1 significa "sem número"; um resto negativo é contradição e precisa chegar ao motor como tal.
                numbers[i] = trusted is null || trusted(c.Number) ? rest < 0 ? -2 : rest : Problem.OpenWithoutNumber;
            }
        }
        // Um baú já achado está cercado de minas (regra do modo).
        var around = Enumerable.Range(0, numbers.Length).Where(i => b.Cells[i].Content == Content.Treasure)
            .SelectMany(i => Solver.Neighbors(b.Rows, b.Cols, i)).Where(j => numbers[j] is null).Distinct().ToArray();
        var problem = new Problem(b.Rows, b.Cols, numbers, total) { ForcedMines = around };
        var s = Solver.Solve(problem, limits);
        if (s.Status != SolveStatus.Contradiction)
            for (var i = 0; i < numbers.Length; i++)
                if (b.Cells[i].Content == Content.Detonated) s.Verdicts[i] = Core.Verdict.Mine;

        var hunt = mode == GameMode.Treasure && s.Status != SolveStatus.Contradiction
            ? TreasureFinder.Find(b, problem, s, chests, limits) : null;
        foreach (var i in hunt?.Confirmed ?? [])
        {
            s.Verdicts[i] = Core.Verdict.Safe;
            s.Proofs[i] = Proof.Treasure;
            foreach (var j in Solver.Neighbors(b.Rows, b.Cols, i))
                if (numbers[j] is null && s.Verdicts[j] == Core.Verdict.Undetermined) (s.Verdicts[j], s.Proofs[j]) = (Core.Verdict.Mine, Proof.Treasure);
        }
        if (hunt is { Confirmed.Count: 0, Remaining: > 0 } && b.Count(Content.Unknown) == 0)
            hunt = hunt with { Guess = TreasureFinder.PatternGuess(b, s, hunt.Candidates) };

        var list = new List<Suggestion>();
        for (var i = 0; i < b.Cells.Count; i++)
        {
            var cell = b.Cells[i];
            if (cell.IsBlocked || cell.Content is Content.Open or Content.Unknown or Content.Detonated or Content.Treasure) continue; // não se sugere jogada em casa não reconhecida
            ActionKind? kind = (s.Verdicts[i], cell.Content) switch
            {
                (Core.Verdict.Safe, Content.Flag) => ActionKind.RemoveFlag,
                (Core.Verdict.Safe, _) => mode.OpensSafeCells() ? ActionKind.Open : null,
                (Core.Verdict.Mine, Content.Closed or Content.Question) => mode.Detonates() ? ActionKind.Detonate
                    : mode.MayFlag() ? ActionKind.PlaceFlag : null,
                _ => null,
            };
            if (kind is { } k) list.Add(new Suggestion(k, i / b.Cols, i % b.Cols, s.Proofs[i]));
        }

        var closed = b.Cells.Count(c => !c.IsBlocked && c.Content is Content.Closed or Content.Flag or Content.Question);
        var opens = list.Count(x => x.Kind == mode.MainAction());
        var wrongFlags = list.Count(x => x.Kind == ActionKind.RemoveFlag);
        var summary = s.Status == SolveStatus.Contradiction ? "Contradição: " + s.Message
            : closed == 0 ? "Não há casas fechadas."
            : opens > 0 ? mode switch
            {
                GameMode.Flags => $"{opens} {(opens == 1 ? "mina comprovada para marcar" : "minas comprovadas para marcar")}.",
                GameMode.Detonation => $"{opens} {(opens == 1 ? "mina comprovada para detonar" : "minas comprovadas para detonar")}.",
                _ => $"{opens} {(opens == 1 ? "jogada garantida" : "jogadas garantidas")}.",
            }
            : wrongFlags > 0 ? "Há bandeira em casa comprovadamente segura."
            : "Nenhuma jogada garantida. O MineSolver não adivinha.";
        if (hunt is { Confirmed.Count: > 0 })
            summary = $"Tesouro comprovado em {string.Join(", ", hunt.Confirmed.Select(i => $"L{i / b.Cols + 1} C{i % b.Cols + 1}"))}. " + summary;
        else if (hunt is { Candidates.Count: > 0 } && opens == 0 && closed > 0)
            summary = $"{hunt.Candidates.Count} casas candidatas ao tesouro e nenhuma comprovada. O MineSolver não adivinha.";
        if (s.Status == SolveStatus.Incomplete) summary += " " + s.Message;
        return new Analysis(b, s, total, note, list, summary) { Mode = mode, Treasure = hunt };
    }

    private static (int?, string) Total(VisualBoard b)
    {
        if (b.MineCounter is not { } counter) return (null, "contador não reconhecido; total de minas não usado");
        if (b.Cells.Any(c => c.IsBlocked)) return (null, "há posições X; total de minas não usado");
        // Uma casa não reconhecida pode ser uma bandeira, o que mudaria a conta.
        if (b.Count(Content.Unknown) is var u and > 0) return (null, $"{u} casas não reconhecidas; total de minas não usado");
        var flags = b.Count(Content.Flag);
        return (counter + flags, $"{counter + flags} minas ({counter} no contador + {flags} {(flags == 1 ? "bandeira" : "bandeiras")})");
    }
}
