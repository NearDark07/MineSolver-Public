using MineSolver.Core;

namespace MineSolver.Automation;

/// <summary>Um clique do lote.</summary>
public readonly record struct Move(int Cell, Press Press);

/// <summary>Confere se o que mudou no tabuleiro é o que as jogadas deveriam causar.</summary>
public static class MoveCheck
{
    // ------------------------------------------------------------ durante o lote (leituras leves)

    /// <summary>Abrir esta casa pode revelar outras? Com uma mina comprovada ao lado ela mostra um número, e nada mais abre.</summary>
    public static bool MayCascade(Analysis a, int cell)
        => !Solver.Neighbors(a.Board.Rows, a.Board.Cols, cell).Any(i => a.Solution.Verdicts[i] == Verdict.Mine);

    /// <summary>
    /// Toda casa vazia aberta agora já abriu as vizinhas: nenhuma revelação está pela metade. Não vale para as que já estavam abertas:
    /// os desafios começam com casas vazias soltas, de vizinhas fechadas.
    /// </summary>
    public static bool CascadesDone(VisualBoard board, IReadOnlyList<VisualCell> now)
        => !Enumerable.Range(0, now.Count).Any(i => now[i] is { Content: Content.Open, Number: 0 } && board.Cells[i].Content != Content.Open
            && Solver.Neighbors(board.Rows, board.Cols, i).Any(j => !now[j].IsBlocked && now[j].Content is Content.Closed or Content.Unknown));

    /// <summary>Um aviso ou uma propaganda cobre boa parte do tabuleiro. Nenhum clique pode sair nessa hora: cairia nele.</summary>
    public static bool Obscured(VisualBoard board, IReadOnlyList<VisualCell> now)
        => 4 * Enumerable.Range(0, now.Count).Count(i => now[i].Content == Content.Unknown && board.Cells[i].Content != Content.Unknown) > now.Count;

    /// <summary>Alteração legível que as jogadas já feitas não explicam: o restante do lote deixa de valer.</summary>
    public static bool Unexplained(Analysis before, IReadOnlyList<VisualCell> now, IReadOnlyList<Move> done)
    {
        for (var i = 0; i < now.Count; i++)
        {
            if (now[i] == before.Board.Cells[i] || now[i].Content == Content.Unknown) continue; // ilegível: pode ser só animação
            var at = -1;
            for (var k = 0; k < done.Count && at < 0; k++) if (done[k].Cell == i) at = k;
            if (at < 0 ? !Revealed(before, i, now[i]) : now[i].Content != Expected(before.Mode, done[at].Press)) return true;
        }
        return false;
    }

    /// <summary>As jogadas feitas podem ter encerrado a partida, e então o jogo desenha coisas que a leitura não conhece.</summary>
    public static bool MayEnd(Analysis before, IReadOnlyList<Move> done, int? objective)
        => before.Mode.HasObjective() && objective is { } need && done.Count >= need || LastSafe(before, done) || ExhaustsTotal(before, done.Count)
            || before.Mode == GameMode.Treasure && objective is null or <= 1 && done.Any(m => before.Solution.Proofs[m.Cell] == Proof.Treasure);

    /// <summary>O efeito do lote já aparece inteiro e legível.</summary>
    public static bool Ready(Analysis before, IReadOnlyList<VisualCell> now, IReadOnlyList<Move> done, bool mayEnd)
    {
        foreach (var m in done)
            if (now[m.Cell] == before.Board.Cells[m.Cell] || now[m.Cell].Content == Content.Unknown && !(mayEnd && m.Press == Press.Right)) return false;
        if (mayEnd || done.Any(m => now[m.Cell].Content == Content.Treasure)) return true;
        return !now.Any(c => c.Content == Content.Unknown && !c.IsBlocked) && CascadesDone(before.Board, now);
    }

    private static Content Expected(GameMode mode, Press press) => press == Press.Right ? Content.Flag : mode.Detonates() ? Content.Detonated : Content.Open;

    /// <summary>Fora as casas jogadas, só restam cobertas as comprovadas como minas.</summary>
    private static bool LastSafe(Analysis before, IReadOnlyList<Move> done)
        => !before.Mode.Detonates() && done.Any(m => m.Press == Press.Left) && Enumerable.Range(0, before.Board.Cells.Count).All(i =>
            before.Board.Cells[i] is { IsBlocked: true } or { Content: Content.Open or Content.Detonated or Content.Treasure }
            || before.Solution.Verdicts[i] == Verdict.Mine || done.Any(m => m.Cell == i));

    private static bool ExhaustsTotal(Analysis before, int opened)
        => before.Mode.OpensSafeCells() && before.TotalMines is { } t && Hidden(before.Board) - opened == t;

    private static int Hidden(VisualBoard b)
        => b.Cells.Count(c => !c.IsBlocked && c.Content is not (Content.Open or Content.Detonated or Content.Treasure));

    // ------------------------------------------------------------ depois do lote (leitura completa)

    /// <param name="objective">Quanto faltava para o objetivo do desafio (ou baús) antes do lote, se lido.</param>
    /// <returns>null se o resultado é compatível; senão, motivo e explicação.</returns>
    public static (StopReason Reason, string Message)? Compare(Analysis before, Observation after, IReadOnlyList<Move> done, int? objective = null,
        bool guess = false)
    {
        var old = before.Board;
        var mode = before.Mode;
        string At(int i) => $"L{i / old.Cols + 1} C{i % old.Cols + 1}";
        var now = after.Reading.Board;
        var same = now is not null && now.Rows == old.Rows && now.Cols == old.Cols;
        // A última ação do objetivo encerra o desafio, e o jogo passa a cobrir as minas com desenhos que a leitura não conhece.
        if (mode.HasObjective() && objective is { } need && done.Count >= need && (now is null || same && Finishing(old, now, done, mode)))
            return (StopReason.Won, "Objetivo do desafio cumprido.");
        if (mode == GameMode.Treasure)
        {
            // Abrir o último baú vence na hora: o jogo pinta as minas e mostra o aviso, que a leitura não conhece.
            var last = objective is null or <= 1;
            if (same && done.Any(m => now!.Cells[m.Cell].Content == Content.Treasure))
            {
                if (last || after.Reading.Side.Boxed == 0) return (StopReason.Won, "Tesouro encontrado: desafio cumprido.");
                if (done.Count == 1) return null;
            }
            if (last && now is null && done.Any(m => before.Solution.Proofs[m.Cell] == Proof.Treasure))
                return (StopReason.Won, "Tesouro comprovado aberto: desafio cumprido.");
        }
        var lastSafe = LastSafe(before, done);
        if (now is null)
            return lastSafe || ExhaustsTotal(before, done.Count)
                ? (StopReason.Won, "Partida concluída: era a última casa segura.")
                : (StopReason.PossibleEnd, $"Após a jogada, o tabuleiro deixou de ser legível. A partida pode ter terminado. {after.Reading.Failure}");
        if (!same) return (StopReason.UnexpectedResult, "O tabuleiro mudou de tamanho após a jogada.");

        var clicked = new HashSet<int>();
        foreach (var (i, press) in done)
        {
            clicked.Add(i);
            var seen = now.Cells[i].Content;
            // Chute errado: a mina explode, custa uma vida e a partida continua.
            if (seen == Expected(mode, press) || guess && seen == Content.Detonated || seen == Content.Treasure && mode == GameMode.Treasure) continue;
            return press == Press.Right ? (StopReason.UnexpectedResult, $"A casa {At(i)} deveria ter recebido uma bandeira.")
                : seen == Content.Closed ? (StopReason.UnexpectedResult, $"O clique em {At(i)} não teve efeito. Ele não será repetido.")
                : seen == Content.Unknown ? (StopReason.UnknownCells, $"A casa {At(i)} mudou, mas o que apareceu nela não foi reconhecido. Confira no jogo.")
                : mode.Detonates() ? (StopReason.UnexpectedResult, $"A casa {At(i)} deveria mostrar uma mina detonada: alguma leitura anterior estava errada.")
                : (StopReason.UnexpectedResult, $"A casa {At(i)} não mostrou um número após a jogada. A partida pode ter terminado.");
        }

        // Ao vencer, o jogo cobre as minas com um desenho que a leitura não conhece, e um brilho passa pelas demais casas.
        if (lastSafe && Enumerable.Range(0, now.Cells.Count).All(i => clicked.Contains(i) || now.Cells[i] == old.Cells[i] || now.Cells[i].Content == Content.Unknown
                || before.Solution.Verdicts[i] == Verdict.Mine))
            return (StopReason.Won, "Partida concluída: todas as casas seguras foram abertas.");
        // Vitória: as casas clicadas abriram e só sobraram as minas. O jogo então mostra algumas delas sobre fundo verde, que a leitura
        // não reconhece. Em uma derrota, a própria casa clicada não mostraria um número.
        if (mode.OpensSafeCells() && !guess && before.TotalMines is { } mines && Hidden(now) == mines
            && Enumerable.Range(0, now.Cells.Count).All(i => old.Cells[i].Content != Content.Open || now.Cells[i] == old.Cells[i]))
            return (StopReason.Won, "Partida concluída: todas as casas seguras foram abertas.");

        // Nos desafios o jogo abre sozinho as vizinhas de um número cujas minas já estão todas marcadas ou detonadas.
        var opensAlone = guess || mode.Detonates() || mode != GameMode.Normal && done.Any(m => m.Press == Press.Right);
        for (var i = 0; i < now.Cells.Count; i++)
        {
            VisualCell a = old.Cells[i], b = now.Cells[i];
            if (a == b || clicked.Contains(i)) continue;
            if (b.Content == Content.Unknown) return (StopReason.UnknownCells, $"A casa {At(i)} deixou de ser reconhecida.");
            if (b.Content == Content.Open && a.Content != Content.Open)
            {
                if (before.Solution.Verdicts[i] == Verdict.Mine) return (StopReason.UnexpectedResult, "Abriu uma casa que havia sido comprovada como mina: alguma leitura anterior estava errada.");
                if (!opensAlone && !Solver.Neighbors(now.Rows, now.Cols, i).Any(j => now.Cells[j] is { Content: Content.Open, Number: 0 }))
                    return (StopReason.UnexpectedResult, $"A casa {At(i)} abriu sem estar ao lado de uma casa vazia.");
                continue;
            }
            // Ao vencer, o jogo pode marcar sozinho as minas que restam.
            if (a.Content is Content.Closed or Content.Question && b.Content == Content.Flag && !now.Cells.Any(c => c.Content == Content.Closed)) continue;
            return (StopReason.UnexpectedResult, $"A casa {At(i)} mudou sem relação com as jogadas.");
        }
        foreach (var i in clicked)
            if (now.Cells[i] is { Content: Content.Open, Number: 0 } && Solver.Neighbors(now.Rows, now.Cols, i).Any(j => now.Cells[j].Content == Content.Closed))
                return (StopReason.UnexpectedResult, "A casa vazia não abriu todas as vizinhas.");
        return null;
    }

    /// <summary>As casas clicadas responderam como deviam e só casas cobertas mudaram. Na vitória um brilho passa por cima de tudo: ilegível não conta como mudança.</summary>
    private static bool Finishing(VisualBoard old, VisualBoard now, IReadOnlyList<Move> done, GameMode mode)
        => done.All(m => now.Cells[m.Cell].Content == Expected(mode, m.Press) || m.Press == Press.Right && now.Cells[m.Cell].Content == Content.Unknown)
            && Enumerable.Range(0, now.Cells.Count).All(i => now.Cells[i] == old.Cells[i] || done.Any(m => m.Cell == i)
                || now.Cells[i].Content == Content.Unknown || old.Cells[i].Content != Content.Open && now.Cells[i].Content == Content.Open);

    /// <summary>Casa antes coberta que abriu, sem ter sido comprovada como mina.</summary>
    private static bool Revealed(Analysis before, int i, VisualCell now)
        => before.Board.Cells[i].Content is Content.Closed or Content.Question && now.Content == Content.Open && before.Solution.Verdicts[i] != Verdict.Mine;
}
