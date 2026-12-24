using MineSolver.Automation;
using MineSolver.Core;
using Xunit.Abstractions;

namespace MineSolver.Automation.Tests;

public class AutoPlayerTests(ITestOutputHelper output)
{
    private static FakeGame Easy(int seed = 3) => FakeGame.Random(seed, 9, 9, 10);

    private static int SeedWith(Func<FakeGame, bool> ok) => Enumerable.Range(0, 2000).First(s => ok(Easy(s)));

    private static readonly int Playable = SeedWith(g => new AutoPlayer(g).Run(false, default).Moves >= 4);

    [Theory]
    [InlineData(9, 9, 10, 300)]
    [InlineData(16, 16, 40, 60)]
    [InlineData(16, 30, 99, 25)]
    public void PlaysWholeGamesWithoutEverHittingAMine(int rows, int cols, int count, int games)
    {
        var reasons = new Dictionary<StopReason, int>();
        var moves = 0;
        for (var s = 0; s < games; s++)
        {
            var g = FakeGame.Random(s, rows, cols, count);
            var r = new AutoPlayer(g).Run(false, default);
            Assert.False(g.Lost);
            Assert.Equal(r.Moves, g.Clicks.Count);
            Assert.Equal(0, g.Wasted);
            Assert.All(g.Clicks, c => Assert.Equal(Press.Left, c.Press)); // sem bandeiras por padrão
            Assert.Contains(r.Reason, new[] { StopReason.Won, StopReason.NoGuaranteedMoves });
            if (r.Reason == StopReason.Won) Assert.Equal(count, g.State.Count(x => x != Content.Open));
            reasons[r.Reason] = reasons.GetValueOrDefault(r.Reason) + 1;
            moves += r.Moves;
        }
        output.WriteLine($"{rows}x{cols}: {games} partidas, {moves} jogadas, 0 minas atingidas; " + string.Join(", ", reasons.Select(x => $"{x.Key}={x.Value}")));
    }

    /// <summary>Tela de vitória: algumas minas aparecem reveladas e a leitura não as reconhece.</summary>
    [Fact]
    public void VictoryWithRevealedMinesIsRecognized()
    {
        var won = 0;
        for (var s = 0; s < 200; s++)
        {
            var g = Easy(s);
            g.RevealMinesAtEnd = true;
            var r = new AutoPlayer(g).Run(false, default);
            Assert.False(g.Lost);
            var complete = Enumerable.Range(0, 81).All(i => g.Mines[i] || g.State[i] == Content.Open);
            if (complete && g.Clicks.Count > 0) { Assert.Equal(StopReason.Won, r.Reason); Assert.Equal(g.Clicks.Count, r.Moves); won++; }
            else Assert.NotEqual(StopReason.Won, r.Reason);
        }
        Assert.True(won > 100);
    }

    /// <summary>Se uma leitura errada levasse a uma mina, isso nunca poderia ser confundido com vitória.</summary>
    [Fact]
    public void HittingAMineIsNeverReportedAsVictory()
    {
        var hit = 0;
        for (var s = 0; s < 300; s++)
        {
            var g = Easy(s);
            g.RevealMinesAtEnd = true;
            g.Distort = (_, c) => c.Select(v => v is { Content: Content.Open, Number: 2 } ? VisualCell.Open(1) : v).ToArray(); // todo 2 lido como 1
            var r = new AutoPlayer(g).Run(false, default);
            if (!g.Lost) continue;
            hit++;
            Assert.NotEqual(StopReason.Won, r.Reason);
            Assert.Equal(1, g.Clicks.Count(c => g.Mines[c.Cell])); // parou na primeira
        }
        Assert.True(hit > 0);
    }

    [Fact]
    public void SingleStepClicksExactlyOnce()
    {
        var g = Easy(Playable);
        var r = new AutoPlayer(g).Run(true, default);
        Assert.Equal(StopReason.StepDone, r.Reason);
        Assert.Single(g.Clicks);
    }

    [Fact]
    public void StopRequestPreventsAnyFurtherClick()
    {
        foreach (var where in new[] { "observar", "clicar", "depois" })
        {
            var g = Easy(Playable);
            using var cts = new CancellationTokenSource();
            var allowed = 0;
            if (where == "observar") g.BeforeGlance = x => { if (x.Glances == 4) { allowed = x.Clicks.Count; cts.Cancel(); } };
            if (where == "clicar") g.BeforeClick = x => { if (x.Clicks.Count == 1) { allowed = 1; cts.Cancel(); } };
            if (where == "depois") g.AfterClick = x => { allowed = x.Clicks.Count; cts.Cancel(); };
            var r = new AutoPlayer(g).Run(false, cts.Token);
            Assert.Equal(StopReason.User, r.Reason);
            Assert.Equal(allowed, g.Clicks.Count);
            // Um clique entregue antes da parada e não conferido precisa ser informado.
            var shown = r.WithSource("Interrompido pela tecla F8.").Message;
            Assert.StartsWith("Interrompido pela tecla F8.", shown);
            Assert.Equal(where == "depois", shown.Contains("já havia sido enviado"));
            Assert.Equal(where == "depois" ? g.Clicks.Count - 1 : g.Clicks.Count, r.Moves);
        }
    }

    [Fact]
    public void ContinueStartsFromANewCapture()
    {
        var g = Easy(Playable);
        var p = new AutoPlayer(g);
        p.Run(true, default);
        var seen = g.Observations;
        // O usuário abre uma casa segura enquanto está pausado: isso não é interferência no próximo início.
        g.Open(Enumerable.Range(0, 81).First(i => g.State[i] == Content.Closed && !g.Mines[i]));
        var r = p.Run(false, default);
        Assert.True(g.Observations > seen);
        Assert.NotEqual(StopReason.UserInterference, r.Reason);
        Assert.False(g.Lost);
    }

    private static RunResult Broken(Action<FakeGame> setup, out FakeGame g)
    {
        g = Easy(Playable);
        setup(g);
        var r = new AutoPlayer(g).Run(false, default);
        Assert.False(g.Lost);
        return r;
    }

    [Fact]
    public void ClickWithoutEffectStopsAndIsNotRepeated()
    {
        var r = Broken(x => x.IgnoreClicks = true, out var g);
        Assert.Equal(StopReason.UnexpectedResult, r.Reason);
        Assert.Single(g.Clicks);
        Assert.True(r.Keep);
    }

    [Fact]
    public void UnknownCellStopsBeforeClicking()
    {
        var r = Broken(x => x.Distort = (_, c) => { c[0] = VisualCell.Unknown; return c; }, out var g);
        Assert.Equal(StopReason.UnknownCells, r.Reason);
        Assert.Empty(g.Clicks);
        Assert.True(r.Keep);
    }

    [Fact]
    public void ContradictionStopsBeforeClicking()
    {
        var r = Broken(x => x.Distort = (_, c) => { var i = Array.FindIndex(c, v => v is { Content: Content.Open, Number: 0 }); c[i] = VisualCell.Open(8); return c; }, out var g);
        Assert.Equal(StopReason.Contradiction, r.Reason);
        Assert.Empty(g.Clicks);
    }

    [Fact]
    public void ManualChangeDuringRunStops()
    {
        // Entre um clique e o seguinte do mesmo lote, alguém marca uma casa que não foi jogada.
        var r = Broken(x => x.AfterClick = y => { if (y.Clicks.Count == 1) y.State[Array.FindLastIndex(y.State, s => s == Content.Closed)] = Content.Flag; }, out var g);
        Assert.Equal(StopReason.UserInterference, r.Reason);
        Assert.Single(g.Clicks);
    }

    [Fact]
    public void BoardThatDisappearsAfterAClickStops()
    {
        var r = Broken(x => x.HideAfterClick = true, out var g);
        Assert.Equal(StopReason.PossibleEnd, r.Reason);
        Assert.Single(g.Clicks);
    }

    [Theory]
    [InlineData(StopReason.FocusLost)]
    [InlineData(StopReason.WindowChanged)]
    [InlineData(StopReason.Covered)]
    [InlineData(StopReason.ClickRefused)]
    [InlineData(StopReason.CaptureLost)]
    public void LinkRefusalsStopWithTheirReason(StopReason reason)
    {
        var r = Broken(x => x.BeforeClick = _ => throw new GameStopException(reason, "teste"), out var g);
        Assert.Equal(reason, r.Reason);
        Assert.Empty(g.Clicks);
    }

    [Fact]
    public void UnverifiedNumberStopsOnceAndNeverSupportsAMove()
    {
        var independent = 0;
        for (var s = 0; s < 200; s++)
        {
            var g = Easy(s);
            g.Verified = [0, 1, 2];
            // Leitura errada de propósito: todo 3 aparece como 4. Se fosse usada, levaria a minas ou contradições.
            g.Distort = (_, c) => c.Select(v => v is { Content: Content.Open, Number: 3 } ? VisualCell.Open(4) : v).ToArray();
            var p = new AutoPlayer(g);
            var r = p.Run(false, default);
            if (r.Reason != StopReason.UnverifiedNumber) continue;
            var before = g.Clicks.Count;
            for (var k = 0; k < 6 && r.Reason == StopReason.UnverifiedNumber; k++) r = p.Run(false, default); // "Continuar" sem confirmar
            independent += g.Clicks.Count - before;
            Assert.False(g.Lost);
            Assert.NotEqual(StopReason.Contradiction, r.Reason);
        }
        output.WriteLine($"jogadas independentes do número não validado: {independent}");
        Assert.True(independent > 50);
    }

    [Fact]
    public void ConfirmedNumberIsUsed()
    {
        var seed = SeedWith(x => { x.Verified = [0, 1, 2]; return new AutoPlayer(x).Run(false, default) is { Reason: StopReason.UnverifiedNumber }; });
        var g = Easy(seed);
        g.Verified = [0, 1, 2];
        var p = new AutoPlayer(g);
        var r = p.Run(false, default);
        while (r.Reason == StopReason.UnverifiedNumber) { foreach (var n in r.Seen!.Reading.UnverifiedNumbers) p.Confirmed.Add(n); r = p.Run(false, default); }
        Assert.Contains(r.Reason, new[] { StopReason.Won, StopReason.NoGuaranteedMoves });
        Assert.False(g.Lost);
    }

    [Fact]
    public void UserMarksAreNeverTouched()
    {
        for (var s = 0; s < 100; s++)
        {
            var g = Easy(s);
            var closed = Enumerable.Range(0, 81).Where(i => g.State[i] == Content.Closed).ToArray();
            int flag = closed[s % closed.Length], question = closed[(s * 7 + 3) % closed.Length];
            g.State[flag] = Content.Flag;
            if (question != flag) g.State[question] = Content.Question;
            new AutoPlayer(g).Run(false, default);
            Assert.False(g.Lost);
            Assert.DoesNotContain(g.Clicks, c => c.Cell == flag || c.Cell == question);
        }
    }

    [Fact]
    public void OptionalFlagsOnlyMarkProvenMines()
    {
        for (var s = 0; s < 60; s++)
        {
            var g = Easy(s);
            var r = new AutoPlayer(g) { PlaceFlags = true }.Run(false, default);
            Assert.False(g.Lost);
            Assert.All(g.Clicks.Where(c => c.Press == Press.Right), c => { Assert.True(g.Mines[c.Cell]); Assert.Equal(Content.Flag, g.State[c.Cell]); });
            Assert.Contains(r.Reason, new[] { StopReason.Won, StopReason.NoGuaranteedMoves });
        }
    }

    [Fact]
    public void ClosedBoardWaitsForTheUser()
    {
        var g = Easy();
        Array.Fill(g.State, Content.Closed);
        var r = new AutoPlayer(g).Run(false, default);
        Assert.Equal(StopReason.NoGuaranteedMoves, r.Reason);
        Assert.Empty(g.Clicks);
    }

    [Fact]
    public void KnownMinesAreKeptInternally()
    {
        var g = Easy(Playable);
        var p = new AutoPlayer(g);
        p.Run(false, default);
        Assert.NotEmpty(p.KnownMines);
        Assert.All(p.KnownMines, i => Assert.True(g.Mines[i]));
    }
}

public class SideBySideTests
{
    [Theory]
    [InlineData(0, 0, 1600, 900, 1.0)]
    [InlineData(-2500, 100, 2500, 1400, 1.5)]
    [InlineData(0, 0, 4000, 2000, 2.0)]
    public void FillsTheWorkAreaWithoutOverlap(int x, int y, int w, int h, double scale)
    {
        var area = new Box(x, y, w, h);
        var (game, panel) = SideBySide.Compute(area, scale)!.Value;
        Assert.Equal(area.X, game.X);
        Assert.Equal(game.Right, panel.X);
        Assert.Equal(area.Right, panel.Right);
        Assert.Equal(area.Height, game.Height);
        Assert.Equal(area.Height, panel.Height);
        Assert.True(game.Width > panel.Width);
    }

    [Theory]
    [InlineData(0, 0, 1600, 900, 1.0)]
    [InlineData(0, 0, 2000, 1000, 1.5)]
    [InlineData(0, 0, 4000, 2000, 2.0)]
    [InlineData(-2500, 40, 1200, 700, 1.5)]
    public void InitialWindowFitsInsideTheWorkArea(int x, int y, int w, int h, double scale)
    {
        var area = new Box(x, y, w, h);
        var b = SideBySide.Centered(area, scale, 1440, 820);
        Assert.True(b.X >= area.X && b.Y >= area.Y && b.Right <= area.Right && b.Bottom <= area.Bottom);
        Assert.Equal(Math.Min((int)Math.Round(1440 * scale), w), b.Width);
    }

    [Fact]
    public void SmallMonitorIsRefused() => Assert.Null(SideBySide.Compute(new Box(0, 0, 1024, 728), 1.0));

    [Fact]
    public void PanelUsesWhatTheGameLeft()
    {
        var area = new Box(0, 0, 1600, 900);
        Assert.Equal(new Box(1100, 0, 500, 900), SideBySide.PanelBeside(area, new Box(0, 0, 1100, 900), 1));
        Assert.Null(SideBySide.PanelBeside(area, new Box(0, 0, 1400, 900), 1));
    }
}
