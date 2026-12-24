using MineSolver.Core;

namespace MineSolver.Core.Tests;

public class TreasureTests
{
    private static Analysis Run(string board, int? counter = null, int? chests = 1)
        => Analyzer.Analyze(VisualBoard.Parse(board, counter), mode: GameMode.Treasure, chests: chests);

    [Fact]
    public void ACellTouchingAnOpenCellIsNeverACandidate()
    {
        var a = Run("####\n####\n####\n1###");
        foreach (var next in new[] { 8, 9, 13 }) Assert.DoesNotContain(next, a.Treasure!.Candidates);
        Assert.Contains(6, a.Treasure!.Candidates); // casa de dentro, longe do número
    }

    [Fact]
    public void AChestIsNeverOnTheEdge()
    {
        var a = Run("#####\n#####\n#####\n#####", chests: 1);
        Assert.All(a.Treasure!.Candidates, i => Assert.True(i is 6 or 7 or 8 or 11 or 12 or 13));
        Assert.Equal(6, a.Treasure.Candidates.Count);
    }

    /// <summary>L2 C2 cercado de minas; a coluna da direita e a linha de baixo estão abertas.</summary>
    private const string Surrounded = "###2\n###3\n###2\n2321";

    [Fact]
    public void TheOnlyPossiblePlaceIsConfirmedAndItsNeighboursAreMines()
    {
        var a = Run(Surrounded);
        Assert.Equal([5], a.Treasure!.Confirmed);
        Assert.Equal(Verdict.Safe, a.Verdict(1, 1));
        Assert.Equal(Verdict.Mine, a.Verdict(0, 0));
        Assert.Contains(a.Suggestions, s => s is { Kind: ActionKind.Open, Row: 1, Col: 1, Proof: Proof.Treasure });
    }

    [Fact]
    public void NothingIsConfirmedUnlessAChestIsKnownToBeLeft()
    {
        Assert.Empty(Run(Surrounded, chests: 0).Treasure!.Confirmed);
        Assert.Empty(Run(Surrounded, chests: null).Treasure!.Confirmed);
    }

    /// <summary>Contra a força bruta: nunca confirma onde não há baú, nunca descarta um baú verdadeiro.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void AgreesWithBruteForce(int chests)
    {
        var r = new Random(31 + chests);
        int tested = 0, confirmedTotal = 0;
        for (var g = 0; g < 4000 && tested < 600; g++)
        {
            int rows = r.Next(3, 6), cols = r.Next(3, 7), n = rows * cols;
            bool Inside(int i) => i / cols > 0 && i / cols < rows - 1 && i % cols > 0 && i % cols < cols - 1;
            // Sorteia um tabuleiro que respeite a regra: baús sem mina, com todas as vizinhas minadas.
            var spots = Enumerable.Range(0, n).Where(Inside).OrderBy(_ => r.Next()).Take(chests).ToArray();
            if (spots.Length < chests) continue;
            var around = spots.SelectMany(c => Solver.Neighbors(rows, cols, c)).ToHashSet();
            if (spots.Any(around.Contains)) continue;
            var mines = Enumerable.Range(0, n).Select(i => around.Contains(i) || !spots.Contains(i) && r.NextDouble() < 0.3).ToArray();
            var open = Enumerable.Range(0, n).Select(i => !mines[i] && !spots.Contains(i) && r.NextDouble() < 0.6).ToArray();
            var cells = open.Select((o, i) => o ? VisualCell.Open(Solver.Neighbors(rows, cols, i).Count(j => mines[j])) : VisualCell.Closed).ToArray();
            var closed = Enumerable.Range(0, n).Where(i => !open[i]).ToArray();
            if (closed.Length > 16) continue;
            var total = mines.Count(m => m);
            var a = Analyzer.Analyze(new VisualBoard(rows, cols, cells, total), mode: GameMode.Treasure, chests: chests);

            // Todas as distribuições compatíveis e, nelas, todos os conjuntos de baús possíveis.
            var possible = new HashSet<int>();
            HashSet<int>? always = null;
            for (var mask = 0; mask < 1 << closed.Length; mask++)
            {
                var m = new bool[n];
                for (var k = 0; k < closed.Length; k++) m[closed[k]] = (mask >> k & 1) != 0;
                if (m.Count(x => x) != total) continue;
                if (Enumerable.Range(0, n).Any(i => open[i] && Solver.Neighbors(rows, cols, i).Count(j => m[j]) != cells[i].Number)) continue;
                var fit = closed.Where(c => Inside(c) && !m[c] && Solver.Neighbors(rows, cols, c).All(j => m[j])).ToArray();
                if (fit.Length < chests) continue;
                foreach (var c in fit) possible.Add(c);
                // Com mais casas cercadas que baús, qualquer subconjunto pode ser o dos baús.
                var sure = fit.Length == chests ? fit : [];
                if (always is null) always = [.. sure];
                else always.IntersectWith(sure);
            }
            tested++;
            Assert.Subset(a.Treasure!.Candidates.ToHashSet(), possible);
            if (a.Treasure.Confirmed.Count > 0) Assert.Subset(always!, a.Treasure.Confirmed.ToHashSet());
            if (chests == 1) Assert.Equal(possible.Order(), a.Treasure.Candidates.Order());
            confirmedTotal += a.Treasure.Confirmed.Count;
        }
        Assert.True(tested >= 100 && confirmedTotal > 0, $"{tested} testados, {confirmedTotal} confirmados");
    }
}
