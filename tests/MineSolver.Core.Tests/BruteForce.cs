using System.Diagnostics;
using System.Numerics;
using MineSolver.Core;
using Xunit.Abstractions;

namespace MineSolver.Core.Tests;

public class BruteForce(ITestOutputHelper output)
{
    /// <summary>Testa todas as 2^n distribuições, sem usar nada do solver além da vizinhança.</summary>
    private static Verdict[]? Reference(Problem p)
    {
        var hidden = Enumerable.Range(0, p.Numbers.Length).Where(i => p.Numbers[i] is null).ToArray();
        var bit = hidden.Select((c, k) => (c, k)).ToDictionary(t => t.c, t => t.k);
        var rules = Enumerable.Range(0, p.Numbers.Length).Where(i => p.Numbers[i] is not null)
            .Select(i => (Mask: Solver.Neighbors(p.Rows, p.Cols, i).Where(bit.ContainsKey).Aggregate(0, (m, j) => m | 1 << bit[j]), N: p.Numbers[i]!.Value)).ToArray();
        int all = 0, any = 0;
        var valid = 0;
        for (var m = 0; m < 1 << hidden.Length; m++)
        {
            if (p.TotalMines is { } t && BitOperations.PopCount((uint)m) != t) continue;
            if (!rules.All(x => BitOperations.PopCount((uint)(m & x.Mask)) == x.N)) continue;
            if (valid++ == 0) all = m; else all &= m;
            any |= m;
        }
        if (valid == 0) return null;
        var v = new Verdict[p.Numbers.Length];
        for (var k = 0; k < hidden.Length; k++)
            v[hidden[k]] = (all >> k & 1) == 1 ? Verdict.Mine : (any >> k & 1) == 0 ? Verdict.Safe : Verdict.Undetermined;
        return v;
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void MatchesExhaustiveSearch(bool withTotal, bool corrupt)
    {
        var r = new Random(HashCode(withTotal, corrupt));
        int done = 0, contradictions = 0, decided = 0;
        var proofs = new Dictionary<Proof, int>();
        while (done < 4000)
        {
            var (numbers, mines, rows, cols) = Generator.Random(r, 5, 6);
            if (numbers.Count(x => x is null) > 14) continue;
            var total = withTotal ? mines.Count(m => m) : (int?)null;
            if (corrupt)
            {
                // Um número (ou o total) errado, como num erro de leitura: pode ou não gerar contradição.
                var open = Enumerable.Range(0, numbers.Length).Where(i => numbers[i] is not null).ToArray();
                if (open.Length == 0) continue;
                var k = open[r.Next(open.Length)];
                numbers[k] = Math.Clamp(numbers[k]!.Value + (r.Next(2) == 0 ? 1 : -1), 0, 8);
            }
            var p = new Problem(rows, cols, numbers, total);
            var expected = Reference(p);
            var got = Solver.Solve(p);
            done++;
            if (expected is null) { contradictions++; Assert.Equal(SolveStatus.Contradiction, got.Status); continue; }
            Assert.Equal(SolveStatus.Solved, got.Status);
            Assert.Equal(expected, got.Verdicts);
            decided += got.Safe + got.Mines;
            foreach (var x in got.Proofs) proofs[x] = proofs.GetValueOrDefault(x) + 1;
        }
        output.WriteLine($"total={withTotal} corrompido={corrupt}: {done} tabuleiros iguais à força bruta; {contradictions} contradições; {decided} casas decididas; "
            + string.Join(", ", proofs.Where(x => x.Key != Proof.None).Select(x => $"{x.Key}={x.Value}")));
        if (corrupt) Assert.True(contradictions > 100);
    }

    private static int HashCode(bool a, bool b) => (a ? 1 : 0) + (b ? 2 : 0) + 10;

    [Theory]
    [InlineData(9, 9, 10, 400)]
    [InlineData(16, 16, 40, 200)]
    [InlineData(16, 30, 99, 150)]
    [InlineData(24, 30, 180, 30)]
    public void FullGamesNeverDeduceWrong(int rows, int cols, int count, int games)
    {
        var r = new Random(77);
        var times = new List<double>();
        int won = 0, incomplete = 0, stuck = 0;
        for (var g = 0; g < games; g++)
        {
            var start = rows / 2 * cols + cols / 2;
            var mines = Generator.Mines(r, rows * cols, count, Solver.Neighbors(rows, cols, start).Append(start));
            var open = new bool[mines.Length];
            void Open(int s)
            {
                var q = new Stack<int>([s]);
                while (q.Count > 0)
                {
                    var i = q.Pop();
                    if (open[i]) continue;
                    open[i] = true;
                    if (!Solver.Neighbors(rows, cols, i).Any(j => mines[j])) foreach (var j in Solver.Neighbors(rows, cols, i)) q.Push(j);
                }
            }
            Open(start);
            while (true)
            {
                var cells = open.Select((o, i) => o ? VisualCell.Open(Solver.Neighbors(rows, cols, i).Count(j => mines[j])) : VisualCell.Closed).ToArray();
                var a = Analyzer.Analyze(new VisualBoard(rows, cols, cells, count));
                times.Add(a.Solution.Elapsed.TotalMilliseconds);
                Assert.NotEqual(SolveStatus.Contradiction, a.Solution.Status);
                if (a.Solution.Status == SolveStatus.Incomplete) incomplete++;
                for (var i = 0; i < mines.Length; i++)
                    if (a.Solution.Verdicts[i] != Verdict.Undetermined) Assert.Equal(mines[i] ? Verdict.Mine : Verdict.Safe, a.Solution.Verdicts[i]);
                if (a.Opens == 0)
                {
                    if (open.Count(o => o) == mines.Length - count) { won++; break; }
                    // Só no teste, com o gabarito na mão: abre uma casa segura para continuar exercitando o motor.
                    stuck++;
                    Open(Enumerable.Range(0, mines.Length).Where(i => !open[i] && !mines[i]).OrderBy(i => Solver.Neighbors(rows, cols, i).Any(j => open[j]) ? 0 : 1).ThenBy(_ => r.Next()).First());
                    continue;
                }
                foreach (var s in a.Suggestions.Where(s => s.Kind == ActionKind.Open)) Open(s.Row * cols + s.Col);
            }
        }
        times.Sort();
        output.WriteLine($"{rows}x{cols}/{count}: {games} partidas, {times.Count} análises, 0 deduções erradas; travas={stuck}; incompletas={incomplete}; "
            + $"mediana={times[times.Count / 2]:F2} ms, p95={times[(int)(times.Count * .95)]:F2} ms, p99={times[(int)(times.Count * .99)]:F2} ms, máx={times[^1]:F1} ms");
        Assert.Equal(games, won);
    }

    [Fact]
    public void HardFrontiersStayWithinTheLimit()
    {
        // Muitas casas abertas ao acaso criam fronteiras muito maiores que as de uma partida normal.
        var r = new Random(5);
        double max = 0;
        var incomplete = 0;
        for (var i = 0; i < 60; i++)
        {
            var (b, mines) = Generator.Board(r, 24, 30, 150, 0.05 + r.NextDouble() * 0.4);
            var w = Stopwatch.StartNew();
            var a = Analyzer.Analyze(b);
            max = Math.Max(max, w.Elapsed.TotalMilliseconds);
            if (a.Solution.Status == SolveStatus.Incomplete) incomplete++;
            Assert.NotEqual(SolveStatus.Contradiction, a.Solution.Status);
            for (var k = 0; k < mines.Length; k++)
                if (a.Solution.Verdicts[k] != Verdict.Undetermined) Assert.Equal(mines[k] ? Verdict.Mine : Verdict.Safe, a.Solution.Verdicts[k]);
        }
        output.WriteLine($"fronteiras difíceis 24x30: 60 tabuleiros, {incomplete} incompletos, máximo {max:F0} ms, 0 deduções erradas");
        Assert.True(max < 6000, $"{max:F0} ms");
    }
}

public class UntrustedNumbers
{
    [Fact]
    public void ConclusionsWithoutANumberAreASubsetOfTheFullOnes()
    {
        var r = new Random(12);
        for (var g = 0; g < 1500; g++)
        {
            var (numbers, mines, rows, cols) = Generator.Random(r, 6, 6);
            var board = new VisualBoard(rows, cols, numbers.Select(n => n is { } v ? VisualCell.Open(v) : VisualCell.Closed).ToArray(), mines.Count(m => m));
            var full = Analyzer.Analyze(board).Solution;
            var partial = Analyzer.Analyze(board, null, n => n <= 1).Solution;
            Assert.Equal(SolveStatus.Solved, partial.Status);
            for (var i = 0; i < mines.Length; i++)
                if (partial.Verdicts[i] != Verdict.Undetermined) Assert.Equal(full.Verdicts[i], partial.Verdicts[i]);
        }
    }
}
