namespace MineSolver.Core;

/// <summary>
/// Total de minas da partida atual. O contador mostra o total menos as bandeiras e as minas detonadas, e pode atrasar logo após
/// um clique. No Normal e em Bandeiras a primeira leitura pode já ter bandeiras: ali vale a soma que ela mostra. É estado temporário: nada é gravado.
/// </summary>
public sealed class MineTotal
{
    private readonly StartingCount _count = new();

    public void Forget() => _count.Forget();

    /// <param name="continues">A leitura é a conferência das próprias jogadas. Sem isso, um total anterior só vale se a tela o confirmar.</param>
    /// <returns>Total de minas do tabuleiro, incluindo as já detonadas, ou null se não for confiável.</returns>
    public (int? Total, string Note) Read(VisualBoard b, GameMode mode, bool continues = false)
    {
        (int?, string) No(string why)
        {
            if (!continues) _count.Break();
            return (null, why);
        }
        if (mode == GameMode.Detonation) return No("a Detonação não mostra o total de minas; não usado");
        if (mode == GameMode.Normal && b.Cells.Any(c => c.IsBlocked)) return No("há posições X; total de minas não usado");
        if (b.MineCounter is not { } counter) return No("contador não reconhecido; total de minas não usado");
        if (b.Count(Content.Unknown) is var u and > 0) return No($"{u} casas não reconhecidas; total de minas não usado");
        var marked = b.Count(Content.Flag) + b.Count(Content.Detonated);
        if (_count.Read(b, mode, counter, marked, continues, mayStartDone: mode is GameMode.Normal or GameMode.Flags) is not { } total)
            return (null, marked == 0 ? "o contador não combina com o visto antes; total de minas não usado"
                : "já há bandeiras ou minas detonadas e o total não foi visto antes delas nesta partida; não usado");
        var flags = b.Count(Content.Flag);
        return (total, $"{total} minas" + (mode == GameMode.Normal ? $" ({counter} no contador + {flags} {(flags == 1 ? "bandeira" : "bandeiras")})" : "") + (counter + marked > total ? " (o contador ainda está atrasado)" : ""));
    }
}
