using System.Diagnostics;
using System.Numerics;
using MineSolver.Core;
using Xunit.Abstractions;

namespace MineSolver.Core.Tests;

public class ProbabilityTests(ITestOutputHelper output)
{
    /// <summary>Chance de cada casa por força bruta, sem usar nada do motor além da vizinhança. Cada mina pesa odds.</summary>
    private static double[]? Reference(Problem p, double odds)
    {
        var hidden = Enumerable.Range(0, p.Numbers.Length).Where(i => p.Numbers[i] is null).ToArray();
        var bit = hidden.Select((c, k) => (c, k)).ToDictionary(t => t.c, t => t.k);
        var rules = Enumerable.Range(0, p.Numbers.Length).Where(i => p.Numbers[i] is not null)
            .Select(i => (Mask: Solver.Neighbors(p.Rows, p.Cols, i).Where(bit.ContainsKey).Aggregate(0, (m, j) => m | 1 << bit[j]), N: p.Numbers[i]!.Value)).ToArray();
        var forced = p.ForcedMines.Aggregate(0, (m, i) => m | 1 << bit[i]);
        double all = 0;
        var mines = new double[hidden.Length];
        for (var m = 0; m < 1 << hidden.Length; m++)
        {
            var count = BitOperations.PopCount((uint)m);
            if (p.TotalMines is { } t && count != t || (m & forced) != forced || !rules.All(x => BitOperations.PopCount((uint)(m & x.Mask)) == x.N)) continue;
            var w = p.TotalMines is null ? Math.Pow(odds, count) : 1;
            all += w;
            for (var k = 0; k < hidden.Length; k++) if ((m >> k & 1) == 1) mines[k] += w;
        }
        if (all == 0) return null;
        var r = Enumerable.Repeat(double.NaN, p.Numbers.Length).ToArray();
        for (var k = 0; k < hidden.Length; k++) r[hidden[k]] = mines[k] / all;
        return r;
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void MatchesExhaustiveCounting(bool withTotal, bool withForced)
    {
        var r = new Random(31);
        int done = 0, impossible = 0, open = 0;
        while (done < 2500)
        {
            var (numbers, mines, rows, cols) = Generator.Random(r, 5, 6);
            var hidden = Enumerable.Range(0, numbers.Length).Where(i => numbers[i] is null).ToArray();
            if (hidden.Length is 0 or > 13) continue;
            var p = new Problem(rows, cols, numbers, withTotal ? mines.Count(m => m) : null) { ForcedMines = withForced ? [hidden[r.Next(hidden.Length)]] : [] };
            var known = Solver.Solve(p with { ForcedMines = [] }).Verdicts;
            var got = Solver.Estimate(p, known);
            var expected = Reference(p, got?.Density is { } d ? d / (1 - d) : 1);
            done++;
            if (expected is null) { impossible++; Assert.Null(got); continue; }
            Assert.NotNull(got);
            Assert.Equal(withTotal, got.Exact);
            for (var i = 0; i < expected.Length; i++)
            {
                if (double.IsNaN(expected[i])) { Assert.True(double.IsNaN(got.Mine[i])); continue; }
                Assert.Equal(expected[i], got.Mine[i], 9);
                if (expected[i] is > 0 and < 1) open++;
            }
        }
        output.WriteLine($"total={withTotal} hipótese={withForced}: {done} tabuleiros iguais à força bruta, {open} casas com chance entre 0 e 1, {impossible} impossíveis");
        Assert.True(open > 1000);
        if (withForced) Assert.True(impossible > 0);
    }

    [Fact]
    public void TheMineTotalChangesTheChances()
    {
        double At(int total) => Solver.Estimate(Analyzer.Analyze(VisualBoard.Parse("#####\n#1#1#\n#####", total)).Problem!, new Verdict[15])!.Mine[7];
        Assert.Equal(1.0 / 3, At(1), 9); // só as três casas do meio atendem aos dois números com uma mina
        Assert.Equal(0, At(2), 9); // com duas, é uma de cada lado
    }

    [Fact]
    public void TiesPreferTheCellThatMayOpenTheBoard()
    {
        // Tudo fechado e sem números: a mesma chance em todas. O canto tem menos vizinhas e abre mais fácil.
        var b = new VisualBoard(9, 9, [.. Enumerable.Repeat(VisualCell.Closed, 81)], 10);
        var a = Analyzer.Analyze(b);
        var odds = Solver.Estimate(a.Problem!, a.Solution.Verdicts)!;
        Assert.All(odds.Mine, m => Assert.Equal(10.0 / 81, m, 9));
        Assert.Contains(Choice.Safest(b, odds, Enumerable.Range(0, 81))!.Value, new[] { 0, 8, 72, 80 });
    }

    [Fact]
    public void ASafeCellWithNothingToTellIsNotWorthExploring()
    {
        // A mina fica na coluna 1 (o “1” só toca as fechadas dela); a casa segura à direita não tem vizinha indefinida.
        var b = VisualBoard.Parse("#1.#\n#1.#\n#1.#", null);
        var odds = new Odds([.. Enumerable.Range(0, 12).Select(i => i % 4 == 0 ? 0.33 : i % 4 == 3 ? 0 : double.NaN)], false);
        Assert.Null(Choice.MostInformative(b, odds, [3, 7, 11]));
        Assert.Equal(4, Choice.MostInformative(b, odds, [0, 4, 8, 3]));
    }

    [Fact]
    public void HardFrontiersStayWithinTheLimit()
    {
        var r = new Random(5);
        double max = 0;
        int partial = 0;
        for (var i = 0; i < 40; i++)
        {
            var (b, _) = Generator.Board(r, 24, 30, 150, 0.05 + r.NextDouble() * 0.4);
            var a = Analyzer.Analyze(b);
            var w = Stopwatch.StartNew();
            var odds = Solver.Estimate(a.Problem!, a.Solution.Verdicts);
            max = Math.Max(max, w.Elapsed.TotalMilliseconds);
            Assert.NotNull(odds);
            Assert.All(odds.Mine, m => Assert.True(double.IsNaN(m) || m is >= 0 and <= 1 + 1e-9, $"{m}"));
            if (!odds.Exact) { partial++; continue; }
            // As chances somam exatamente o total de minas.
            Assert.Equal(150, odds.Mine.Where(m => !double.IsNaN(m)).Sum(), 4);
        }
        output.WriteLine($"24x30/150: 40 tabuleiros, {partial} aproximados, máximo {max:F0} ms");
        Assert.True(max < 4000, $"{max:F0} ms");
    }
}
