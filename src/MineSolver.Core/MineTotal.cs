namespace MineSolver.Core;

/// <summary>
/// Total de minas da partida atual nos desafios. O contador branco mostra as minas ainda escondidas: o total menos as
/// bandeiras e as minas detonadas, e ele pode atrasar. Por isso o total é o valor visto quando
/// não havia nenhuma das duas no tabuleiro. Bandeiras pode começar já com bandeiras postas: ali vale a soma da primeira leitura
/// da partida. É estado temporário: nada é gravado.
/// </summary>
public sealed class MineTotal
{
    private VisualBoard? _last;
    private int? _total;

    public void Forget() => (_last, _total) = (null, null);

    /// <returns>Total de minas do tabuleiro, incluindo as já detonadas, ou null se não for confiável.</returns>
    public (int? Total, string Note) Read(VisualBoard b, GameMode mode)
    {
        if (mode == GameMode.Detonation) return (null, "a Detonação não mostra o total de minas; não usado");
        if (b.MineCounter is not { } counter) return (null, "contador não reconhecido; total de minas não usado");
        if (b.Count(Content.Unknown) is var u and > 0) return (null, $"{u} casas não reconhecidas; total de minas não usado");
        var first = _last is not { } last || !SameGame(last, b);
        if (first) _total = null;
        _last = b;
        var marked = b.Count(Content.Flag) + b.Count(Content.Detonated);
        if (marked == 0 || first && mode == GameMode.Flags) _total = counter + marked;
        // Um contador atrasado só mostra mais do que deveria; menos que o total visto indica outra coisa.
        if (_total is not { } total || counter + marked < total)
            return (null, "já há bandeiras ou minas detonadas e o total não foi visto antes delas; não usado");
        return (total, $"{total} minas" + (counter + marked > total ? " (o contador ainda está atrasado)" : ""));
    }

    /// <summary>Na mesma partida, o que já estava aberto continua igual.</summary>
    public static bool SameGame(VisualBoard before, VisualBoard now)
        => before.Rows == now.Rows && before.Cols == now.Cols && Enumerable.Range(0, before.Cells.Count)
            .All(i => before.Cells[i].Content is not (Content.Open or Content.Treasure or Content.Detonated) && !before.Cells[i].IsBlocked
                || before.Cells[i] == now.Cells[i]);
}
