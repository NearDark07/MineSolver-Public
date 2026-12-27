using MineSolver.Core;

namespace MineSolver.Automation;

/// <summary>
/// O que se sabe da casa ao jogar. Sure: a conclusão está provada e a jogada é a do modo. Explore: na Detonação, abrir uma casa
/// comprovadamente segura para obter informação. Likely: escolha pela probabilidade, que pode dar em mina ou em casa segura.
/// </summary>
public enum Aim { Sure, Explore, Likely }

/// <summary>Um clique do lote.</summary>
public readonly record struct Move(int Cell, Press Press, Aim Aim = Aim.Sure);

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
            if (at < 0 ? !Revealed(before, i, now[i]) : !Fits(before.Mode, done[at], now[i].Content)) return true;
        }
        return false;
    }

    /// <summary>As jogadas feitas podem ter encerrado a partida, e então o jogo desenha coisas que a leitura não conhece.</summary>
    public static bool MayEnd(Analysis before, IReadOnlyList<Move> done, int? objective)
        => Reaches(before.Mode, done, objective) || LastSafe(before, done) || ExhaustsTotal(before, done.Count)
            || before.Mode == GameMode.Treasure && objective is null or <= 1 && done.Any(m => before.Solution.Proofs[m.Cell] == Proof.Treasure);

    /// <summary>O efeito do lote já aparece inteiro e legível.</summary>
    public static bool Ready(Analysis before, IReadOnlyList<VisualCell> now, IReadOnlyList<Move> done, bool mayEnd)
    {
        foreach (var m in done)
            if (now[m.Cell] == before.Board.Cells[m.Cell] || now[m.Cell].Content == Content.Unknown && !(mayEnd && m.Press == Press.Right)) return false;
        if (mayEnd || Losing(before.Mode, now, done) || done.Any(m => now[m.Cell].Content == Content.Treasure)) return true;
        return !now.Any(c => c.Content == Content.Unknown && !c.IsBlocked) && CascadesDone(before.Board, now);
    }

    private static Content Expected(GameMode mode, Move m)
        => m.Press == Press.Right ? Content.Flag : mode.Detonates() && m.Aim != Aim.Explore ? Content.Detonated : Content.Open;

    /// <summary>A casa respondeu como a jogada previa. Uma jogada provável prevê as duas respostas.</summary>
    private static bool Fits(GameMode mode, Move m, Content seen)
        => seen == Expected(mode, m) || m is { Aim: Aim.Likely, Press: Press.Left } && seen is (Content.Open or Content.Detonated);

    /// <summary>As jogadas podem ter completado o objetivo do desafio. Explorar não conta para ele.</summary>
    private static bool Reaches(GameMode mode, IReadOnlyList<Move> done, int? objective)
        => mode.HasObjective() && objective is { } need && done.Count(m => m.Aim != Aim.Explore) >= need;

    /// <summary>Partida comum: uma jogada provável abriu uma mina, e não há vida para gastar.</summary>
    private static bool Losing(GameMode mode, IReadOnlyList<VisualCell> now, IReadOnlyList<Move> done)
        => mode == GameMode.Normal && done.Any(m => m.Aim == Aim.Likely && now[m.Cell].Content == Content.Detonated);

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
        string At(int i) => Texts.Cell(i / old.Cols + 1, i % old.Cols + 1);
        var now = after.Reading.Board;
        var same = now is not null && now.Rows == old.Rows && now.Cols == old.Cols;
        // A última ação do objetivo encerra o desafio, e o jogo passa a cobrir as minas com desenhos que a leitura não conhece.
        // Depois de uma jogada provável, um tabuleiro ilegível não diz se ela acertou.
        var likely = done.Any(m => m.Aim == Aim.Likely);
        if (Reaches(mode, done, objective) && (now is null ? !likely : same && Finishing(old, now, done, mode)))
            return (StopReason.Won, Texts.ObjectiveMet);
        if (mode == GameMode.Treasure)
        {
            // Abrir o último baú vence na hora: o jogo pinta as minas e mostra o aviso, que a leitura não conhece.
            var last = objective is null or <= 1;
            if (same && done.Any(m => now!.Cells[m.Cell].Content == Content.Treasure))
            {
                if (last || after.Reading.Side.Boxed == 0) return (StopReason.Won, Texts.TreasureFound);
                if (done.Count == 1) return null;
            }
            if (last && now is null && done.Any(m => before.Solution.Proofs[m.Cell] == Proof.Treasure))
                return (StopReason.Won, Texts.TreasureOpened);
        }
        var lastSafe = LastSafe(before, done);
        if (now is null)
            return !likely && (lastSafe || ExhaustsTotal(before, done.Count))
                ? (StopReason.Won, Texts.WonLastCell)
                : (StopReason.PossibleEnd, Texts.BoardUnreadableAfterMove(after.Reading.Failure));
        if (!same) return (StopReason.UnexpectedResult, Texts.BoardResized);

        if (Losing(mode, now.Cells, done)) return (StopReason.Lost, Texts.LostByChance);

        var clicked = new HashSet<int>();
        foreach (var m in done)
        {
            var (i, press) = (m.Cell, m.Press);
            clicked.Add(i);
            var seen = now.Cells[i].Content;
            // Chute errado: a mina explode, custa uma vida e a partida continua.
            if (Fits(mode, m, seen) || guess && seen == Content.Detonated || seen == Content.Treasure && mode == GameMode.Treasure) continue;
            return press == Press.Right ? (StopReason.UnexpectedResult, Texts.FlagNotPlaced(At(i)))
                : seen == Content.Closed ? (StopReason.UnexpectedResult, Texts.ClickNoEffect(At(i)))
                : seen == Content.Unknown ? (StopReason.UnknownCells, Texts.ChangedUnrecognised(At(i)))
                : mode.Detonates() && m.Aim != Aim.Explore ? (StopReason.UnexpectedResult, Texts.ShouldBeDetonated(At(i)))
                : (StopReason.UnexpectedResult, Texts.NoNumberShown(At(i)));
        }

        // Ao vencer, o jogo cobre as minas com um desenho que a leitura não conhece, e um brilho passa pelas demais casas.
        if (lastSafe && Enumerable.Range(0, now.Cells.Count).All(i => clicked.Contains(i) || now.Cells[i] == old.Cells[i] || now.Cells[i].Content == Content.Unknown
                || before.Solution.Verdicts[i] == Verdict.Mine))
            return (StopReason.Won, Texts.Won);
        // Vitória: as casas clicadas abriram e só sobraram as minas. O jogo então mostra algumas delas sobre fundo verde, que a leitura
        // não reconhece. Em uma derrota, a própria casa clicada não mostraria um número.
        if (mode.OpensSafeCells() && !guess && before.TotalMines is { } mines && Hidden(now) == mines
            && Enumerable.Range(0, now.Cells.Count).All(i => old.Cells[i].Content != Content.Open || now.Cells[i] == old.Cells[i]))
            return (StopReason.Won, Texts.Won);

        // Nos desafios o jogo abre sozinho as vizinhas de um número cujas minas já estão todas marcadas ou detonadas.
        var opensAlone = guess || mode.Detonates() || mode != GameMode.Normal && (likely || done.Any(m => m.Press == Press.Right));
        for (var i = 0; i < now.Cells.Count; i++)
        {
            VisualCell a = old.Cells[i], b = now.Cells[i];
            if (a == b || clicked.Contains(i)) continue;
            if (b.Content == Content.Unknown) return (StopReason.UnknownCells, Texts.NoLongerRecognised(At(i)));
            if (b.Content == Content.Open && a.Content != Content.Open)
            {
                if (before.Solution.Verdicts[i] == Verdict.Mine) return (StopReason.UnexpectedResult, Texts.OpenedProvenMine);
                if (!opensAlone && !Solver.Neighbors(now.Rows, now.Cols, i).Any(j => now.Cells[j] is { Content: Content.Open, Number: 0 }))
                    return (StopReason.UnexpectedResult, Texts.OpenedWithoutEmpty(At(i)));
                continue;
            }
            // Ao vencer, o jogo pode marcar sozinho as minas que restam.
            if (a.Content is Content.Closed or Content.Question && b.Content == Content.Flag && !now.Cells.Any(c => c.Content == Content.Closed)) continue;
            return (StopReason.UnexpectedResult, Texts.UnrelatedChange(At(i)));
        }
        foreach (var i in clicked)
            if (now.Cells[i] is { Content: Content.Open, Number: 0 } && Solver.Neighbors(now.Rows, now.Cols, i).Any(j => now.Cells[j].Content == Content.Closed))
                return (StopReason.UnexpectedResult, Texts.CascadeIncomplete);
        return null;
    }

    /// <summary>As casas clicadas responderam como deviam e só casas cobertas mudaram. Na vitória um brilho passa por cima de tudo: ilegível não conta como mudança.</summary>
    private static bool Finishing(VisualBoard old, VisualBoard now, IReadOnlyList<Move> done, GameMode mode)
        => done.All(m => now.Cells[m.Cell].Content == Expected(mode, m) || m.Press == Press.Right && now.Cells[m.Cell].Content == Content.Unknown)
            && Enumerable.Range(0, now.Cells.Count).All(i => now.Cells[i] == old.Cells[i] || done.Any(m => m.Cell == i)
                || now.Cells[i].Content == Content.Unknown || old.Cells[i].Content != Content.Open && now.Cells[i].Content == Content.Open);

    /// <summary>Casa antes coberta que abriu, sem ter sido comprovada como mina.</summary>
    private static bool Revealed(Analysis before, int i, VisualCell now)
        => before.Board.Cells[i].Content is Content.Closed or Content.Question && now.Content == Content.Open && before.Solution.Verdicts[i] != Verdict.Mine;
}
