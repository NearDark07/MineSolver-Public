namespace MineSolver.Core;

/// <summary>O que se pode afirmar sobre duas leituras serem da mesma partida.</summary>
public static class Continuity
{
    /// <summary>
    /// Nada prova que mudou: o que já estava revelado continua igual. NÃO prova que é a mesma partida; um tabuleiro ainda fechado,
    /// por exemplo, não contradiz nenhum outro do mesmo tamanho.
    /// </summary>
    public static bool Possible(VisualBoard before, VisualBoard now)
        => before.Rows == now.Rows && before.Cols == now.Cols && Enumerable.Range(0, before.Cells.Count)
            .All(i => before.Cells[i].IsBlocked == now.Cells[i].IsBlocked
                && (before.Cells[i].Content is not (Content.Open or Content.Treasure or Content.Detonated) || before.Cells[i] == now.Cells[i]));

    /// <summary>Além de não haver contradição, algum número já revelado se repete no mesmo lugar.</summary>
    public static bool Supported(VisualBoard before, VisualBoard now)
        => Possible(before, now) && before.Cells.Any(c => c is { Content: Content.Open, Number: > 0 });
}

/// <summary>
/// Uma quantidade fixa durante a partida, vista em duas partes: o contador mostra o que falta, e o que já foi feito está no
/// tabuleiro. O contador pode atrasar, sempre para mais. Por isso o total é o valor visto quando nada havia sido feito.
/// Depois disso ele só vale se a leitura for comprovadamente da mesma partida (veio das próprias jogadas) ou se o que a tela
/// mostra agora, sozinho, der o mesmo total. Na dúvida, não há total.
/// </summary>
public sealed class StartingCount
{
    private VisualBoard? _last;
    private GameMode _mode;
    private int? _total, _answer;
    private bool _sure;

    /// <summary>O último valor devolvido foi recusado por não combinar com o que se sabia?</summary>
    public bool Conflict { get; private set; }

    public void Forget() => (_last, _total, _answer, _sure, Conflict) = (null, null, null, false, false);

    /// <summary>Uma leitura sem contador ou incompleta quebra a sequência de leituras da mesma partida.</summary>
    public void Break() => _sure = false;

    /// <param name="shown">O contador.</param>
    /// <param name="done">O que o tabuleiro mostra já feito.</param>
    /// <param name="continues">A leitura é a conferência das próprias jogadas, feitas a partir da leitura anterior.</param>
    /// <param name="mayStartDone">A partida pode começar com parte já feita: na primeira leitura dela, vale a soma.</param>
    public int? Read(VisualBoard b, GameMode mode, int shown, int done, bool continues, bool mayStartDone = false)
    {
        if (ReferenceEquals(b, _last) && mode == _mode) return _answer; // a mesma leitura, mostrada de novo
        var sum = shown + done;
        var before = mode == _mode ? _last : null;
        var untouched = b.Cells.All(c => c.IsBlocked || c.Content == Content.Closed);
        Conflict = false;
        if (continues && _sure && before is not null)
        {
            if (done == 0 ? sum != _total : sum < _total) Doubt(sum, done);
        }
        else if (!untouched && _total is { } total && before is not null && Continuity.Possible(before, b))
        {
            if (sum == total && (done == 0 || mayStartDone && !continues || Continuity.Supported(before, b))) _sure = true;
            else if (sum == total) Drop();
            else Doubt(sum, done);
        }
        else if (done == 0 || mayStartDone && !continues) (_total, _sure) = (sum, true);
        else Drop();
        (_last, _mode) = (b, mode);
        return _answer = _sure ? _total : null;
    }

    private void Drop() => (_total, _sure, Conflict) = (null, false, true);

    /// <summary>Outra partida ou contador atrasado: não há como saber. Guarda-se só o valor que uma nova leitura pode confirmar.</summary>
    private void Doubt(int sum, int done) => (_total, _sure, Conflict) = (done == 0 ? sum : sum > _total ? _total : null, false, true);
}
