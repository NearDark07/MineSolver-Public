using System.Diagnostics;
using System.Numerics;

namespace MineSolver.Core;

/// <summary>Chance de cada casa ter mina. Não é garantia de nada: só orienta a escolha quando não há jogada comprovada.</summary>
/// <param name="Mine">Por casa: 0 a 1, ou NaN se ela não foi estimada (casa aberta, ou região complexa demais).</param>
/// <param name="Exact">
/// Contagem de todas as configurações possíveis, com o total de minas. Falso quando algo precisou ser suposto: sem o total,
/// a densidade de minas é deduzida dos próprios números.
/// </param>
/// <param name="Density">Densidade suposta, quando não há total.</param>
public sealed record Odds(double[] Mine, bool Exact, double? Density = null);

public static partial class Solver
{
    private static readonly SolverLimits EstimateLimits = new(1_000_000, 1000);

    /// <summary>
    /// Conta as configurações compatíveis com os números (e com o total) para saber em quantas delas cada casa tem mina.
    /// Usa as mesmas regiões do motor de garantias e respeita as conclusões já provadas.
    /// </summary>
    /// <param name="found">Minas já detonadas, que o problema não contém: só ajudam a supor a densidade.</param>
    /// <returns>null se as hipóteses de p forem impossíveis.</returns>
    public static Odds? Estimate(Problem p, IReadOnlyList<Verdict> known, int found = 0, SolverLimits? limits = null)
    {
        limits ??= EstimateLimits;
        var clock = Stopwatch.StartNew();
        var n = p.Numbers.Length;
        var verdicts = new Verdict[n];
        for (var i = 0; i < n; i++) if (p.Numbers[i] is null) verdicts[i] = known[i];
        List<Region> regions;
        try
        {
            var original = Constraints(p);
            if (p.ForcedMines.Count + p.ForcedSafe.Count > 0) Deduce(original, verdicts, new Proof[n]);
            regions = Regions(original, verdicts);
        }
        catch (ContradictionException) { return null; }

        var chance = new double[n];
        for (var i = 0; i < n; i++)
            chance[i] = p.Numbers[i] is not null ? double.NaN : verdicts[i] switch { Verdict.Mine => 1, Verdict.Safe => 0, _ => double.NaN };

        var bordering = regions.SelectMany(r => r.Groups).SelectMany(g => g.Cells).ToHashSet();
        var interior = Enumerable.Range(0, n).Where(i => p.Numbers[i] is null && verdicts[i] == Verdict.Undetermined && !bordering.Contains(i)).ToArray();

        var counted = new List<Counted>();
        foreach (var region in regions.OrderBy(r => r.Groups.Count))
        {
            var steps = 0;
            var counting = true;
            try
            {
                var c = new Counted(region, () =>
                {
                    // Contada a região, a volta (Fill) custa no máximo o mesmo: não faz sentido desistir no meio dela.
                    if (counting && (++steps > limits.MaxTransitions || (steps & 1023) == 1 && clock.ElapsedMilliseconds > limits.MaxMilliseconds)) throw new LimitException();
                });
                counting = false;
                if (c.Ways.All(w => w == 0)) return null;
                counted.Add(c);
            }
            catch (LimitException) { }
        }

        var whole = counted.Count == regions.Count;
        var left = p.TotalMines - verdicts.Count(v => v == Verdict.Mine);
        // Sem uma das regiões, o total não diz mais quanto cabe às outras.
        double? density = whole && left is not null ? null : Density(p, verdicts, counted, found);
        if (density is { } d)
        {
            foreach (var c in counted) c.Fill(chance, Weights(c.Ways, d));
            foreach (var i in interior) chance[i] = d;
            return new Odds(chance, false, d);
        }

        var sets = counted.Select(c => c.Ways).Append(Choose(interior.Length, left!.Value)).ToArray();
        var before = new double[sets.Length + 1][];
        var after = new double[sets.Length + 1][];
        before[0] = after[^1] = [1];
        for (var i = 0; i < sets.Length; i++) before[i + 1] = Combine(before[i], sets[i], left.Value);
        for (var i = sets.Length - 1; i >= 0; i--) after[i] = Combine(after[i + 1], sets[i], left.Value);
        if (left < 0 || before[^1].Length <= left || before[^1][left.Value] == 0) return null;
        for (var i = 0; i < sets.Length; i++)
        {
            var others = Combine(before[i], after[i + 1], left.Value);
            // Peso de a região ter t minas: de quantos modos o resto do tabuleiro completa o total.
            var weights = sets[i].Select((_, t) => left - t is var u and >= 0 && u < others.Length ? others[u.Value] : 0).ToArray();
            if (i < counted.Count) { counted[i].Fill(chance, weights); continue; }
            double all = 0, mines = 0;
            for (var t = 0; t < sets[i].Length; t++) { all += sets[i][t] * weights[t]; mines += sets[i][t] * weights[t] * t; }
            foreach (var x in interior) chance[x] = mines / all / interior.Length;
        }
        return new Odds(chance, true);
    }

    /// <summary>
    /// A densidade que melhor explica os números à vista: a proporção de minas nas casas que eles tocam, refeita até se estabilizar.
    /// </summary>
    private static double Density(Problem p, Verdict[] verdicts, List<Counted> regions, int found)
    {
        var d = 0.2;
        double mines = found + verdicts.Count(v => v == Verdict.Mine);
        double cells = found + verdicts.Where((v, i) => v != Verdict.Undetermined && p.Numbers[i] is null).Count() + regions.Sum(r => r.Cells);
        if (cells == 0) return d;
        for (var round = 0; round < 40; round++)
        {
            var expected = mines;
            foreach (var r in regions)
            {
                var w = Weights(r.Ways, d);
                double all = 0, sum = 0;
                for (var t = 0; t < w.Length; t++) { all += w[t] * r.Ways[t]; sum += w[t] * r.Ways[t] * t; }
                expected += sum / all;
            }
            d = Math.Clamp(expected / cells, 0.02, 0.8);
        }
        return d;
    }

    /// <summary>Peso relativo de cada quantidade de minas quando toda casa tem a mesma chance d de ter uma.</summary>
    private static double[] Weights(double[] ways, double d)
    {
        var first = Array.FindIndex(ways, w => w > 0);
        return [.. ways.Select((_, t) => t < first ? 0 : Math.Pow(d / (1 - d), t - first))];
    }

    /// <summary>Quantidade de modos de pôr k minas em n casas, para k até most, em escala relativa.</summary>
    private static double[] Choose(int n, int most)
    {
        var log = new double[Math.Max(0, Math.Min(n, most)) + 1];
        for (var k = 1; k < log.Length; k++) log[k] = log[k - 1] + Math.Log((n - k + 1.0) / k);
        var max = log.Max();
        return [.. log.Select(x => Math.Exp(x - max))];
    }

    /// <summary>Modos de somar minas de dois conjuntos independentes, em escala relativa (o que importa é a proporção).</summary>
    private static double[] Combine(double[] a, double[] b, int most)
    {
        var r = new double[Math.Max(0, Math.Min(a.Length + b.Length - 2, most)) + 1];
        for (var i = 0; i < a.Length; i++)
            if (a[i] != 0) for (var j = 0; j < b.Length && i + j < r.Length; j++) r[i + j] += a[i] * b[j];
        return Scaled(r);
    }

    private static double[] Scaled(double[] a)
    {
        var max = a.Max();
        return max > 0 ? [.. a.Select(x => x / max)] : a;
    }

    /// <summary>As configurações de uma região, contadas por quantidade de minas.</summary>
    private sealed class Counted
    {
        private readonly Region _region;
        private readonly Walk _walk;
        private readonly List<Dictionary<sbyte[], double[]>> _reach = [];
        private readonly double[][] _choose;

        public int Cells => _region.CellCount;
        /// <summary>De quantos modos (em escala relativa) a região pode ter t minas.</summary>
        public double[] Ways { get; }

        public Counted(Region region, Action tick)
        {
            _region = region;
            _walk = new Walk(region, tick);
            _walk.Forward();
            // Casas do mesmo grupo são equivalentes: v minas entre k casas podem ser postas de C(k, v) modos.
            _choose = [.. region.Groups.Select(g => Binomials(g.Cells.Length))];
            var layer = new Dictionary<sbyte[], double[]>(new StateComparer());
            foreach (var s in _walk.Layers[0].Keys) layer[s] = Start(Cells);
            _reach.Add(layer);
            for (var i = 0; i < region.Groups.Count; i++)
            {
                var next = new Dictionary<sbyte[], double[]>(new StateComparer());
                foreach (var (state, ways) in layer)
                    for (var v = 0; v < _choose[i].Length; v++)
                    {
                        if (_walk.Step(i, state, v) is not { } s) continue;
                        if (!next.TryGetValue(s, out var sum)) next[s] = sum = new double[Cells + 1];
                        for (var t = 0; t + v <= Cells; t++) sum[t + v] += ways[t] * _choose[i][v];
                    }
                _reach.Add(layer = next);
            }
            var total = new double[Cells + 1];
            foreach (var ways in layer.Values) for (var t = 0; t <= Cells; t++) total[t] += ways[t];
            Ways = Scaled(total);
        }

        private static double[] Start(int cells) { var a = new double[cells + 1]; a[0] = 1; return a; }

        private static double[] Binomials(int n)
        {
            var c = new double[n + 1];
            c[0] = 1;
            for (var k = 1; k <= n; k++) c[k] = c[k - 1] * (n - k + 1) / k;
            return c;
        }

        /// <param name="weights">Peso de cada quantidade de minas da região inteira.</param>
        public void Fill(double[] chance, double[] weights)
        {
            // rest[estado][t]: peso de tudo o que ainda pode vir depois, se já houver t minas.
            var rest = _reach[^1].Keys.ToDictionary(s => s, _ => weights, new StateComparer());
            for (var i = _region.Groups.Count - 1; i >= 0; i--)
            {
                var size = _region.Groups[i].Cells.Length;
                var here = new Dictionary<sbyte[], double[]>(new StateComparer());
                double all = 0, mines = 0;
                foreach (var (state, ways) in _reach[i])
                {
                    var sum = new double[Cells + 1];
                    for (var v = 0; v < _choose[i].Length; v++)
                    {
                        if (_walk.Step(i, state, v) is not { } s || !rest.TryGetValue(s, out var later)) continue;
                        for (var t = 0; t + v <= Cells; t++)
                        {
                            var w = _choose[i][v] * later[t + v];
                            sum[t] += w;
                            all += ways[t] * w;
                            mines += ways[t] * w * v;
                        }
                    }
                    here[state] = sum;
                }
                foreach (var x in _region.Groups[i].Cells) chance[x] = mines / all / size;
                rest = here;
            }
        }
    }
}

/// <summary>Escolha entre jogadas sem garantia. Só compara as casas que recebe; quais são permitidas é decisão de cada modo.</summary>
public static class Choice
{
    /// <summary>Diferenças menores que esta são arredondamento, não preferência.</summary>
    private const double Same = 1e-9;

    /// <summary>A casa com menor chance de mina; no empate, a que mais promete abrir o tabuleiro.</summary>
    /// <param name="prefer">Preferência do modo entre as empatadas, antes daquele critério.</param>
    public static int? Safest(VisualBoard b, Odds odds, IEnumerable<int> cells, Func<int[], int[]>? prefer = null)
        => Best(cells, odds, i => -odds.Mine[i], i => (EmptyChance(b, odds, i), News(b, odds, i)), prefer);

    /// <summary>A casa com maior chance de mina; no empate, a que mais esclarece as vizinhas.</summary>
    public static int? Likeliest(VisualBoard b, Odds odds, IEnumerable<int> cells) => Best(cells, odds, i => odds.Mine[i], i => (News(b, odds, i), 0));

    /// <summary>Entre casas comprovadamente seguras, a que mais informa sobre as vizinhas indefinidas. null se nenhuma informa nada.</summary>
    public static int? MostInformative(VisualBoard b, Odds odds, IEnumerable<int> safe) => Best(safe.Where(i => News(b, odds, i) > Same), odds, i => News(b, odds, i), i => (EmptyChance(b, odds, i), 0));

    private static int? Best(IEnumerable<int> cells, Odds odds, Func<int, double> value, Func<int, (double, double)> tie, Func<int[], int[]>? prefer = null)
    {
        var list = cells.Where(i => !double.IsNaN(odds.Mine[i])).Select(i => (Cell: i, Value: value(i))).ToArray();
        if (list.Length == 0) return null;
        var top = list.Max(x => x.Value);
        int[] tied = [.. list.Where(x => x.Value >= top - Same).Select(x => x.Cell)];
        return (prefer?.Invoke(tied) ?? tied).OrderByDescending(tie).ThenBy(i => i).First();
    }

    /// <summary>Quanto o número da casa é incerto: a soma das incertezas das vizinhas. Zero quando ele já é conhecido de antemão.</summary>
    private static double News(VisualBoard b, Odds odds, int i) => Around(b, odds, i).Sum(m => m * (1 - m));

    /// <summary>Chance aproximada de não haver mina em volta, o que abriria as vizinhas de uma vez.</summary>
    private static double EmptyChance(VisualBoard b, Odds odds, int i)
        => Solver.Neighbors(b.Rows, b.Cols, i).Any(j => b.Cells[j].Content == Content.Detonated) ? 0 : Around(b, odds, i).Aggregate(1.0, (a, m) => a * (1 - m));

    private static IEnumerable<double> Around(VisualBoard b, Odds odds, int i) => Solver.Neighbors(b.Rows, b.Cols, i).Select(j => odds.Mine[j]).Where(m => !double.IsNaN(m));
}
