using MineSolver.Automation;
using MineSolver.Core;

namespace MineSolver.Automation.Tests;

/// <summary>Chute, em tabuleiros sorteados em que o solver para sem prova e o padrão aparece.</summary>
public class TreasureGuessTests
{
    private const int Rows = 9, Width = 12;

    private static FakeGame Build(int seed, int lives)
    {
        var r = new Random(seed);
        var chest = (1 + r.Next(Rows - 2)) * Width + 1 + r.Next(Width - 2);
        var around = Solver.Neighbors(Rows, Width, chest).ToHashSet();
        var first = chest / Width < Rows / 2 ? (Rows - 1) * Width : 0;
        var mines = new bool[Rows * Width];
        foreach (var i in around) mines[i] = true;
        var keep = Solver.Neighbors(Rows, Width, first).Append(first).Append(chest).Concat(around).ToHashSet();
        foreach (var i in Enumerable.Range(0, mines.Length).Where(i => !keep.Contains(i)).OrderBy(_ => r.Next()).Take(20)) mines[i] = true;
        var g = new FakeGame(Rows, Width, mines, -1) { Objective = 1, Lives = lives };
        g.Chests.Add(chest);
        g.Open(first);
        return g;
    }

    private static RunResult Play(FakeGame g, bool guess) => new AutoPlayer(g) { Mode = GameMode.Treasure, GuessTreasure = guess }.Run(false, default);

    /// <summary>Com o baú comprovado, a casa é aberta como qualquer jogada garantida: sem a opção de chute e sem perder vida.</summary>
    [Fact]
    public void AProvenChestIsOpenedWithoutGuessing()
    {
        var proven = 0;
        for (var seed = 0; seed < 60; seed++)
        {
            var g = Build(seed, 3);
            var r = Play(g, false);
            Assert.Equal(3, g.Lives);
            Assert.DoesNotContain("Chutes (", r.Message);
            Assert.DoesNotContain(g.Clicks, c => c.Press == Press.Right || g.Mines[c.Cell]);
            if (r.Reason != StopReason.Won) continue;
            Assert.Contains(g.Clicks, c => g.Chests.Contains(c.Cell));
            proven++;
        }
        Assert.True(proven >= 5, $"só {proven} vitórias");
    }

    /// <summary>Primeiro sorteio em que o chute é feito e a primeira tentativa acerta (ou erra).</summary>
    private static int Seed(bool hits) => Enumerable.Range(0, 20000).First(s =>
    {
        var g = Build(s, 3);
        var r = Play(g, true);
        return !g.Lost && r.Message.Contains("Chutes") && r.Message.Contains(hits ? "achou o baú" : "era mina") && (hits || g.Lives == 2);
    });

    private static readonly int Hit = Seed(true), Miss = Seed(false);

    [Fact]
    public void WithoutTheOptionItWaitsForTheUser()
    {
        var g = Build(Hit, 3);
        var r = Play(g, false);
        Assert.Equal(StopReason.NoGuaranteedMoves, r.Reason);
        Assert.DoesNotContain("Chutes", r.Message);
        Assert.Equal(3, g.Lives);
    }

    [Fact]
    public void TheGuessFindsTheChest()
    {
        var g = Build(Hit, 3);
        var r = Play(g, true);
        Assert.Equal(StopReason.Won, r.Reason);
        Assert.Contains("Chutes (sem garantia)", r.Message);
        Assert.Equal(3, g.Lives);
    }

    [Fact]
    public void NoGuessThatCouldEndTheGame()
    {
        var g = Build(Hit, 1);
        var r = Play(g, true);
        Assert.Equal(StopReason.NoGuaranteedMoves, r.Reason);
        Assert.DoesNotContain("Chutes (", r.Message);
        Assert.Contains("2 vidas", r.Message);
        Assert.Equal(1, g.Lives);
    }

    [Fact]
    public void AgainstTheClockItGuessesBeforeTheGuaranteedMoves()
    {
        RunResult Step(int seed, bool race) => new AutoPlayer(Build(seed, 3)) { Mode = GameMode.Treasure, GuessTreasure = !race, Race = race }.Run(true, default);
        // Um tabuleiro em que o padrão já aparece na primeira jogada e ainda há casa garantida para abrir.
        var seed = Enumerable.Range(0, 20000).First(s => Step(s, true).Message.Contains("Chutes") && !Step(s, false).Message.Contains("Chutes"));
        Assert.Contains("Chutes (sem garantia)", Step(seed, true).Message);
        Assert.DoesNotContain("Chutes", Step(seed, false).Message);
    }

    [Fact]
    public void AgainstTheClockStillNeverRisksTheLastLife()
    {
        var g = Build(Hit, 1);
        var r = new AutoPlayer(g) { Mode = GameMode.Treasure, Race = true }.Run(false, default);
        Assert.DoesNotContain("Chutes (", r.Message);
        Assert.Equal(1, g.Lives);
    }

    [Fact]
    public void AMissedGuessCostsALifeAndTheGameGoesOn()
    {
        var g = Build(Miss, 3);
        var r = Play(g, true);
        Assert.Equal(2, g.Lives);
        Assert.False(g.Lost);
        Assert.Contains("era mina", r.Message);
        Assert.NotEqual(StopReason.UnexpectedResult, r.Reason);
    }
}
