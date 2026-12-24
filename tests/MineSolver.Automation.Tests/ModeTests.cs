using MineSolver.Automation;
using MineSolver.Core;
using Xunit.Abstractions;

namespace MineSolver.Automation.Tests;

/// <summary>Políticas de execução dos modos, em jogo simulado. Nada aqui interage com o jogo real.</summary>
public class ModeTests(ITestOutputHelper output)
{
    private const int Games = 150;

    private static IEnumerable<(FakeGame Game, RunResult Result)> Play(GameMode mode, bool flags = true)
    {
        for (var seed = 0; seed < Games; seed++)
        {
            var g = FakeGame.Challenge(seed, 10, 12, 18);
            g.Detonation = mode == GameMode.Detonation;
            yield return (g, new AutoPlayer(g) { Mode = mode, PlaceFlags = flags }.Run(false, default));
        }
    }

    private static void NeverTouchesTheDrawing(FakeGame g) => Assert.DoesNotContain(g.Clicks, c => g.Blocked.Contains(c.Cell));

    [Theory]
    [InlineData(GameMode.Classic)]
    [InlineData(GameMode.Treasure)]
    [InlineData(GameMode.Taps)]
    public void OpeningModesNeverHitAMine(GameMode mode)
    {
        int moves = 0, won = 0;
        foreach (var (g, r) in Play(mode, flags: false))
        {
            Assert.False(g.Lost);
            NeverTouchesTheDrawing(g);
            Assert.All(g.Clicks, c => { Assert.Equal(Press.Left, c.Press); Assert.False(g.Mines[c.Cell]); });
            Assert.Contains(r.Reason, new[] { StopReason.Won, StopReason.NoGuaranteedMoves });
            moves += r.Moves;
            if (r.Reason == StopReason.Won) won++;
        }
        output.WriteLine($"{mode}: {Games} partidas, {moves} jogadas, {won} concluídas, 0 minas");
        Assert.True(moves > Games && won > 0);
    }

    /// <summary>Mesmo com "marcar minas" ligado na tela, Toques e Caça ao Tesouro não marcam.</summary>
    [Theory]
    [InlineData(GameMode.Taps)]
    [InlineData(GameMode.Treasure)]
    public void SomeModesNeverPlaceFlags(GameMode mode)
    {
        foreach (var (g, _) in Play(mode, flags: true)) Assert.DoesNotContain(g.Clicks, c => c.Press == Press.Right);
    }

    [Fact]
    public void ClassicMarksMinesOnlyWhenAsked()
    {
        Assert.All(Play(GameMode.Classic, flags: false), x => Assert.DoesNotContain(x.Game.Clicks, c => c.Press == Press.Right));
        var marked = 0;
        foreach (var (g, _) in Play(GameMode.Classic, flags: true))
        {
            Assert.All(g.Clicks.Where(c => c.Press == Press.Right), c => Assert.True(g.Mines[c.Cell]));
            marked += g.Clicks.Count(c => c.Press == Press.Right);
        }
        Assert.True(marked > 0);
    }

    [Fact]
    public void FlagsModeNeverRevealsACell()
    {
        var flags = 0;
        foreach (var (g, r) in Play(GameMode.Flags, flags: false)) // no desafio a marcação não é opcional
        {
            NeverTouchesTheDrawing(g);
            Assert.All(g.Clicks, c => { Assert.Equal(Press.Right, c.Press); Assert.True(g.Mines[c.Cell]); });
            Assert.Equal(g.Clicks.Count, g.Clicks.DistinctBy(c => c.Cell).Count()); // nunca passa de bandeira para "?"
            Assert.Equal(StopReason.NoGuaranteedMoves, r.Reason);
            flags += g.Clicks.Count;
        }
        output.WriteLine($"Bandeiras: {flags} bandeiras, todas em minas; nenhuma casa revelada");
        Assert.True(flags > Games);
    }

    [Fact]
    public void DetonationClicksOnlyProvenMines()
    {
        var blown = 0;
        foreach (var (g, _) in Play(GameMode.Detonation, flags: true))
        {
            NeverTouchesTheDrawing(g);
            Assert.False(g.Lost);
            Assert.All(g.Clicks, c => { Assert.Equal(Press.Left, c.Press); Assert.True(g.Mines[c.Cell]); });
            blown += g.Clicks.Count;
        }
        output.WriteLine($"Detonação: {blown} cliques, todos em minas");
        Assert.True(blown > Games);
    }

    /// <summary>Um tabuleiro em que a Detonação tem pelo menos três minas comprováveis.</summary>
    private static readonly int Explosive = Enumerable.Range(0, Games).First(s =>
    {
        var g = FakeGame.Challenge(s, 10, 12, 18);
        g.Detonation = true;
        return new AutoPlayer(g) { Mode = GameMode.Detonation }.Run(false, default).Moves >= 3;
    });

    [Fact]
    public void DetonationStopsWhenTheObjectiveIsMet()
    {
        var g = FakeGame.Challenge(Explosive, 10, 12, 18);
        (g.Detonation, g.Objective, g.Taps) = (true, 2, 5);
        var r = new AutoPlayer(g) { Mode = GameMode.Detonation }.Run(false, default);
        Assert.Equal(StopReason.Won, r.Reason);
        Assert.Equal(2, g.Clicks.Count);
    }

    [Fact]
    public void DetonationDoesNotClickWhenTapsNoLongerSuffice()
    {
        var g = FakeGame.Challenge(Explosive, 10, 12, 18);
        (g.Detonation, g.Objective, g.Taps) = (true, 5, 4);
        var r = new AutoPlayer(g) { Mode = GameMode.Detonation }.Run(false, default);
        Assert.Equal(StopReason.OutOfTaps, r.Reason);
        Assert.Empty(g.Clicks);
    }

    /// <summary>Um baú em L2 C2, cercado pelas oito únicas minas.</summary>
    [Fact]
    public void AProvenTreasureIsOpenedAndEndsTheChallenge()
    {
        var mines = new bool[36];
        foreach (var i in Solver.Neighbors(6, 6, 7)) mines[i] = true;
        var g = new FakeGame(6, 6, mines, 35) { Objective = 1 };
        g.Chests.Add(7);
        var r = new AutoPlayer(g) { Mode = GameMode.Treasure }.Run(false, default);
        Assert.Equal(StopReason.Won, r.Reason);
        Assert.Equal((7, Press.Left), g.Clicks[^1]);
        Assert.False(g.Lost);
    }

    /// <summary>O quadro pode mostrar 5 quando as 10 bandeiras já estão postas.</summary>
    [Theory]
    [InlineData(GameMode.Flags)]
    [InlineData(GameMode.Detonation)]
    public void ALaggingObjectiveCounterStillEndsAtTheObjective(GameMode mode)
    {
        // Um tabuleiro em que há jogada para além do objetivo: parar em 3 não é falta do que fazer.
        var seed = Enumerable.Range(1, 500).First(s =>
        {
            var x = FakeGame.Challenge(s, 10, 12, 18);
            x.Detonation = mode == GameMode.Detonation;
            return new AutoPlayer(x) { Mode = mode }.Run(false, default).Moves >= 4;
        });
        var g = FakeGame.Challenge(seed, 10, 12, 18);
        (g.Detonation, g.Objective, g.CounterLag) = (mode == GameMode.Detonation, 3, 5);
        var r = new AutoPlayer(g) { Mode = mode }.Run(false, default);
        Assert.Equal(StopReason.Won, r.Reason);
        Assert.Equal(3, g.Clicks.Count);
    }

    /// <summary>O quadro atrasado não pode fazer parecer que faltam toques.</summary>
    [Fact]
    public void ALaggingCounterDoesNotLookLikeMissingTaps()
    {
        var g = FakeGame.Challenge(Explosive, 10, 12, 18);
        (g.Detonation, g.Objective, g.Taps, g.CounterLag) = (true, 3, 3, 2);
        var r = new AutoPlayer(g) { Mode = GameMode.Detonation }.Run(false, default);
        Assert.Equal(StopReason.Won, r.Reason);
        Assert.Equal(3, g.Clicks.Count);
    }

    /// <summary>Clássico: na vitória o jogo cobre as minas com um desenho que a leitura não conhece.</summary>
    [Fact]
    public void WinningAChallengeIsRecognizedWhileTheGameRevealsTheMines()
    {
        var seed = Enumerable.Range(1, 500).First(s => new AutoPlayer(FakeGame.Challenge(s, 10, 12, 12)) { Mode = GameMode.Classic }.Run(false, default).Reason == StopReason.Won);
        var g = FakeGame.Challenge(seed, 10, 12, 12);
        g.RevealMinesAtEnd = true;
        var r = new AutoPlayer(g) { Mode = GameMode.Classic }.Run(false, default);
        Assert.Equal(StopReason.Won, r.Reason);
        Assert.False(g.Lost);
    }

    /// <summary>Toques: o desafio termina ao zerar o quadro, e o jogo então cobre todas as minas.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TapsEndWhenTheBoxReachesZero(bool reveals)
    {
        var seed = Enumerable.Range(1, 500).First(s => new AutoPlayer(FakeGame.Challenge(s, 10, 12, 12)) { Mode = GameMode.Taps }.Run(false, default).Moves >= 4);
        var g = FakeGame.Challenge(seed, 10, 12, 12);
        (g.CountTaps, g.Objective, g.RevealMinesAtEnd) = (true, 3, reveals);
        var r = new AutoPlayer(g) { Mode = GameMode.Taps }.Run(false, default);
        Assert.Equal(StopReason.Won, r.Reason);
        Assert.Equal(3, g.Clicks.Count);
        Assert.All(g.Clicks, c => Assert.Equal(Press.Left, c.Press));
    }

    /// <summary>Se a leitura estiver errada e a casa não explodir, nada mais é clicado.</summary>
    [Fact]
    public void WrongDetonationStopsAtOnce()
    {
        var g = FakeGame.Challenge(Explosive, 10, 12, 18);
        g.Detonation = true;
        g.BeforeClick = x => Array.Fill(x.Mines, false); // o que era mina deixa de ser: o clique só abre uma casa
        var r = new AutoPlayer(g) { Mode = GameMode.Detonation }.Run(false, default);
        Assert.Equal(StopReason.UnexpectedResult, r.Reason);
        Assert.Single(g.Clicks);
    }

    [Fact]
    public void NormalModeRefusesChallengeBoards()
    {
        var g = FakeGame.Challenge(1, 10, 12, 18);
        var r = new AutoPlayer(g).Run(false, default);
        Assert.Equal(StopReason.WrongMode, r.Reason);
        Assert.Empty(g.Clicks);
    }

    [Theory]
    [InlineData(GameMode.Normal)]
    [InlineData(GameMode.Classic)]
    [InlineData(GameMode.Flags)]
    [InlineData(GameMode.Detonation)]
    [InlineData(GameMode.Taps)]
    [InlineData(GameMode.Treasure)]
    public void UnknownCellsAuthorizeNothing(GameMode mode)
    {
        var g = FakeGame.Random(3, 9, 9, 10);
        g.Distort = (_, c) => { c[0] = VisualCell.Unknown; return c; };
        var r = new AutoPlayer(g) { Mode = mode, PlaceFlags = true }.Run(false, default);
        Assert.Equal(StopReason.UnknownCells, r.Reason);
        Assert.Empty(g.Clicks);
    }
}
