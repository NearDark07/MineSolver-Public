using MineSolver.Automation;
using MineSolver.Core;
using Xunit.Abstractions;

namespace MineSolver.Automation.Tests;

/// <summary>Execução em lotes: uma captura e uma análise para vários cliques, sem perder nenhuma das proteções.</summary>
public class BatchTests(ITestOutputHelper output)
{
    private static (FakeGame Game, RunResult Result, List<BatchDone> Batches) Play(FakeGame g, GameMode mode = GameMode.Normal, int max = int.MaxValue, Action<AutoPlayer>? setup = null)
    {
        var list = new List<BatchDone>();
        var p = new AutoPlayer(g) { Mode = mode, MaxBatch = max };
        setup?.Invoke(p);
        p.Batched += list.Add;
        return (g, p.Run(false, default), list);
    }

    /// <summary>
    /// Os mesmos tabuleiros com uma jogada por análise e com lotes. O resultado tem de ser o mesmo; muda só o caminho.
    /// Os tempos por etapa são os medidos no jogo.
    /// </summary>
    [Theory]
    [InlineData(9, 9, 10, 200)]
    [InlineData(16, 16, 40, 60)]
    [InlineData(16, 30, 99, 25)]
    public void BatchesReachTheSameEndWithFarFewerReadings(int rows, int cols, int count, int games)
    {
        RunStats a = new(), b = new();
        void Add(RunStats to, RunStats x) { to.Reads += x.Reads; to.Analyses += x.Analyses; to.Batches += x.Batches; to.Clicks += x.Clicks; to.Skipped += x.Skipped; to.Dropped += x.Dropped; }
        for (var s = 0; s < games; s++)
        {
            var (g1, one, _) = Play(FakeGame.Random(s, rows, cols, count), max: 1);
            var (g2, many, _) = Play(FakeGame.Random(s, rows, cols, count));
            Assert.Equal(one.Reason, many.Reason);
            Assert.Equal(g1.State, g2.State);
            Assert.False(g2.Lost);
            Add(a, one.Stats); Add(b, many.Stats);
        }
        output.WriteLine($"{rows}x{cols}, {games} partidas, uma por vez: {a}");
        output.WriteLine($"{rows}x{cols}, {games} partidas, em lotes:    {b}");
        Assert.True(b.Reads * 2 < a.Reads && b.Analyses * 2 < a.Analyses);
        Assert.Equal(0, b.Dropped);
    }

    /// <summary>O contador de minas atrasa depois de marcar bandeiras: isso não pode mudar nenhuma conclusão nem parar a partida.</summary>
    [Fact]
    public void ALateMineCounterDoesNotChangeTheGame()
    {
        for (var s = 0; s < 400; s++)
        {
            var (g1, plain, _) = Play(FakeGame.Random(s, 9, 9, 10), setup: p => p.PlaceFlags = true);
            var late = FakeGame.Random(s, 9, 9, 10);
            late.LateCounter = true;
            var (g2, r, _) = Play(late, setup: p => p.PlaceFlags = true);
            Assert.False(g2.Lost);
            Assert.Equal(plain.Reason, r.Reason);
            Assert.Equal(g1.State, g2.State);
        }
    }

    /// <summary>A cascata aparece aos poucos: nenhum clique pode cair numa casa que ela ainda vai abrir.</summary>
    [Fact]
    public void CascadesInProgressNeverReceiveAClick()
    {
        var skipped = 0;
        for (var s = 0; s < 300; s++)
        {
            var g = FakeGame.Random(s, 16, 16, 30);
            g.SlowCascade = true;
            var (_, r, _) = Play(g);
            Assert.False(g.Lost);
            Assert.Equal(0, g.Wasted);
            Assert.Contains(r.Reason, new[] { StopReason.Won, StopReason.NoGuaranteedMoves });
            skipped += r.Stats.Skipped;
        }
        output.WriteLine($"ações dispensadas por já estarem abertas: {skipped}");
        Assert.True(skipped > 0);
    }

    /// <summary>Um desafio em que o primeiro lote já tem pelo menos cinco ações.</summary>
    private static FakeGame Wide(GameMode mode)
    {
        FakeGame Make(int s) { var g = FakeGame.Challenge(s, 10, 12, 18); g.Detonation = mode == GameMode.Detonation; return g; }
        return Make(Enumerable.Range(0, 2000).First(s => Play(Make(s), mode).Batches is [{ Planned: >= 5, Clicked: >= 5 }, ..]));
    }

    [Theory]
    [InlineData(GameMode.Flags)]
    [InlineData(GameMode.Detonation)]
    [InlineData(GameMode.Taps)]
    public void ABatchNeverGoesPastTheObjective(GameMode mode)
    {
        var g = Wide(mode);
        (g.Objective, g.CounterLag, g.CountTaps) = (4, 5, mode == GameMode.Taps);
        var (_, r, batches) = Play(g, mode);
        Assert.Equal(StopReason.Won, r.Reason);
        Assert.Equal(4, g.Clicks.Count);
        Assert.Equal(4, batches[0].Planned);
    }

    /// <summary>Depois de um “Continuar” o quadro ainda mostrava mais do que faltava.</summary>
    [Theory]
    [InlineData(GameMode.Flags)]
    [InlineData(GameMode.Detonation)]
    [InlineData(GameMode.Taps)]
    public void TheObjectiveIsKeptBetweenOneRunAndTheNext(GameMode mode)
    {
        var g = Wide(mode);
        (g.Objective, g.CounterLag, g.CountTaps) = (4, 5, mode == GameMode.Taps);
        var p = new AutoPlayer(g) { Mode = mode };
        Assert.Equal(StopReason.StepDone, p.Run(true, default).Reason);
        Assert.Equal(StopReason.StepDone, p.Run(true, default).Reason);
        Assert.Equal(StopReason.Won, p.Run(false, default).Reason);
        Assert.Equal(4, g.Clicks.Count);
    }

    [Fact]
    public void ABatchNeverUsesMoreTapsThanThereAre()
    {
        var g = Wide(GameMode.Detonation);
        g.Taps = 3; // sem quadro de objetivo lido, só o limite de toques vale
        Play(g, GameMode.Detonation);
        Assert.Equal(3, g.Clicks.Count);
    }

    /// <summary>Um aviso do jogo cobre o tabuleiro no meio do lote: clicar agora seria clicar no aviso.</summary>
    [Fact]
    public void NothingIsClickedOnceTheBoardIsCovered()
    {
        var g = Wide(GameMode.Classic);
        g.Distort = (x, c) => x.Clicks.Count >= 2 ? [.. c.Select(v => v.IsBlocked ? v : VisualCell.Unknown)] : c;
        var (_, r, _) = Play(g, GameMode.Classic);
        Assert.Equal(2, g.Clicks.Count);
        Assert.NotEqual(StopReason.Won, r.Reason);
    }

    [Fact]
    public void F8InTheMiddleOfABatchStopsBeforeTheNextClick()
    {
        var g = Wide(GameMode.Classic);
        using var cts = new CancellationTokenSource();
        var p = new AutoPlayer(g) { Mode = GameMode.Classic };
        p.Moved += _ => { if (g.Clicks.Count == 3) cts.Cancel(); };
        var r = p.Run(false, cts.Token);
        Assert.Equal(StopReason.User, r.Reason);
        Assert.Equal((3, 3), (g.Clicks.Count, r.Moves));
    }

    [Theory]
    [InlineData(StopReason.FocusLost)]
    [InlineData(StopReason.WindowChanged)]
    [InlineData(StopReason.UserInterference)]
    public void ARefusalInTheMiddleOfABatchStopsIt(StopReason reason)
    {
        var g = Wide(GameMode.Classic);
        g.BeforeClick = x => { if (x.Clicks.Count == 2) throw new GameStopException(reason, "teste"); };
        var (_, r, _) = Play(g, GameMode.Classic);
        Assert.Equal(reason, r.Reason);
        Assert.Equal((2, 2), (g.Clicks.Count, r.Moves));
    }

    /// <summary>Marcar e abrir cabem no mesmo lote; as bandeiras do programa vão só em minas.</summary>
    [Fact]
    public void FlagsAndOpeningsShareABatch()
    {
        var both = 0;
        for (var s = 0; s < 60; s++)
        {
            var g = FakeGame.Random(s, 16, 16, 40);
            var (_, r, batches) = Play(g, setup: p => p.PlaceFlags = true);
            Assert.False(g.Lost);
            Assert.Equal(0, g.Wasted);
            Assert.All(g.Clicks, c => Assert.Equal(c.Press == Press.Right, g.Mines[c.Cell]));
            if (batches.Count < g.Clicks.Count && g.Clicks.Select(c => c.Press).Distinct().Count() == 2) both++;
        }
        Assert.True(both > 30);
    }

    /// <summary>Casa em que a leitura leve e a completa discordam: o lote é conferido de novo antes de qualquer conclusão.</summary>
    [Fact]
    public void AMomentaryBadReadingIsCheckedTwice()
    {
        var g = Wide(GameMode.Classic);
        var bad = 1;
        g.Distort = (x, c) =>
        {
            if (x.Observations == 2 && bad-- > 0) c[Array.FindIndex(c, v => v is { Content: Content.Open })] = VisualCell.Unknown;
            return c;
        };
        var (_, r, _) = Play(g, GameMode.Classic);
        Assert.False(g.Lost);
        Assert.Contains(r.Reason, new[] { StopReason.Won, StopReason.NoGuaranteedMoves });
    }

    /// <summary>As faíscas de uma jogada passam por cima das casas vizinhas. O clique espera, sem sair duas vezes.</summary>
    [Fact]
    public void AClickRefusedAtTheLastInstantIsSentOnlyOnce()
    {
        var g = Wide(GameMode.Classic);
        g.AfterClick = x => x.Refuse = 2;
        var (_, r, _) = Play(g, GameMode.Classic);
        Assert.Equal(g.Clicks.Count, g.Clicks.DistinctBy(c => c.Cell).Count());
        Assert.Equal((g.Clicks.Count, 0), (r.Moves, r.Stats.Dropped));
        Assert.Contains(r.Reason, new[] { StopReason.Won, StopReason.NoGuaranteedMoves });
    }

    /// <summary>Na vitória da Detonação um brilho passa também por cima de casas já abertas. Uma leitura basta para concluir.</summary>
    [Fact]
    public void TheVictoryGlowDoesNotForceAnotherReading()
    {
        var g = Wide(GameMode.Detonation);
        g.Objective = 4;
        g.Distort = (x, c) => { if (x.Objective == 0) for (var i = 0; i < c.Length; i += 3) if (c[i].Content == Content.Open) c[i] = VisualCell.Unknown; return c; };
        var (_, r, _) = Play(g, GameMode.Detonation);
        Assert.Equal(StopReason.Won, r.Reason);
        Assert.Equal((4, 2), (g.Clicks.Count, g.Observations));
    }

    /// <summary>O desafio Clássico pode começar com casas vazias soltas. Elas não são cascatas pela metade.</summary>
    [Fact]
    public void AnIsolatedEmptyCellFromTheStartIsNotAPendingCascade()
    {
        VisualCell[] start = [VisualCell.Open(0), .. Enumerable.Repeat(VisualCell.Closed, 8)];
        var board = new VisualBoard(3, 3, start, null);
        Assert.True(MoveCheck.CascadesDone(board, start));
        VisualCell[] opening = [.. start[..8], VisualCell.Open(0)];
        Assert.False(MoveCheck.CascadesDone(board, opening));
    }
}
