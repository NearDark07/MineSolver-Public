using MineSolver.Automation;
using MineSolver.Core;
using Xunit.Abstractions;

namespace MineSolver.Automation.Tests;

/// <summary>
/// O que se sabe de uma partida não pode passar para outra. O usuário troca de desafio entre um comando e outro, e um tabuleiro
/// de mesmas dimensões pode não contradizer em nada o anterior.
/// </summary>
public class ContinuityTests(ITestOutputHelper output)
{
    private const int Rows = 7, Cols = 7;

    public enum Command { Step, Continue }

    /// <summary>Desafio inteiramente fechado. No Tesouro há um baú, cercado de minas; extra são as minas além dessas (ou todas).</summary>
    private static FakeGame Closed(int seed, int extra, GameMode mode)
    {
        var r = new Random(seed);
        var mines = new bool[Rows * Cols];
        var chest = mode == GameMode.Treasure ? (1 + r.Next(Rows - 2)) * Cols + 1 + r.Next(Cols - 2) : -1;
        if (chest >= 0) foreach (var i in Solver.Neighbors(Rows, Cols, chest)) mines[i] = true;
        foreach (var i in Enumerable.Range(0, mines.Length).Where(i => i != chest && !mines[i]).OrderBy(_ => r.Next()).Take(extra).ToArray()) mines[i] = true;
        var g = new FakeGame(Rows, Cols, mines, -1);
        if (chest < 0) return g;
        g.Chests.Add(chest);
        (g.Lives, g.Objective) = (3, 1);
        return g;
    }

    /// <summary>O usuário joga um pouco à mão: abre casas seguras e deixa marcas (bandeiras ou, no Tesouro, minas detonadas).</summary>
    private static void PlayByHand(FakeGame g, int seed, GameMode mode, int opened, int marks)
    {
        var r = new Random(seed);
        foreach (var i in Enumerable.Range(0, g.Mines.Length).OrderBy(_ => r.Next()).Where(i => !g.Mines[i] && !g.Chests.Contains(i)).Take(opened)) g.Open(i);
        foreach (var i in Enumerable.Range(0, g.Mines.Length).Where(i => g.Mines[i] && g.State[i] == Content.Closed).OrderBy(_ => r.Next()).Take(marks))
            if (mode == GameMode.Treasure) g.Open(i); else g.State[i] = Content.Flag;
    }

    /// <summary>
    /// Um desafio fechado é analisado; o usuário passa para outro, de mesmo tamanho e com mais minas, joga um
    /// pouco e pede uma jogada. Com o total do primeiro, minas de verdade seriam dadas como seguras.
    /// </summary>
    [Theory]
    [InlineData(GameMode.Classic, Command.Step)]
    [InlineData(GameMode.Classic, Command.Continue)]
    [InlineData(GameMode.Treasure, Command.Step)]
    [InlineData(GameMode.Treasure, Command.Continue)]
    [InlineData(GameMode.Taps, Command.Step)]
    [InlineData(GameMode.Taps, Command.Continue)]
    public void TheTotalOfAClosedBoardNeverReachesAnotherGame(GameMode mode, Command command)
    {
        int hits = 0, clicks = 0;
        for (var seed = 0; seed < 400; seed++)
        {
            var p = new AutoPlayer(new Swap(Closed(seed, mode == GameMode.Treasure ? 0 : 4, mode), out var swap)) { Mode = mode };
            p.Analyze(swap.Game.Observe(default).Reading); // F5 no primeiro desafio
            swap.Game = Closed(seed + 1000, mode == GameMode.Treasure ? 4 : 10, mode);
            PlayByHand(swap.Game, seed, mode, 3 + seed % 6, 1 + seed % 2);
            var before = swap.Game.Clicks.Count;
            var a = p.Analyze(swap.Game.Observe(default).Reading); // F5 no segundo
            for (var i = 0; i < a.Board.Cells.Count; i++)
                if (a.Solution.Verdicts[i] == Verdict.Safe && swap.Game.Mines[i]) hits++;
            p.Run(command == Command.Step, default);
            hits += swap.Game.Clicks.Skip(before).Count(c => swap.Game.Mines[c.Cell]);
            clicks += swap.Game.Clicks.Count - before;
        }
        output.WriteLine($"{mode}, {command}: {clicks} cliques, {hits} conclusões ou cliques errados");
        Assert.Equal(0, hits);
        Assert.True(clicks > 0);
    }

    /// <summary>
    /// O modo reconhecido não passa para um tabuleiro em que o reconhecimento falhou: jogar um Clássico com as regras da Detonação
    /// seria clicar em minas de propósito.
    /// </summary>
    [Fact]
    public void ARecognisedModeIsNotInheritedByAnotherBoard()
    {
        var first = Closed(1, 4, GameMode.Classic);
        first.Recognised = GameMode.Detonation;
        var p = new AutoPlayer(new Swap(first, out var swap)) { AutoMode = true };
        p.Run(false, default);
        Assert.Equal(GameMode.Detonation, p.Mode);
        swap.Game = Closed(2, 10, GameMode.Classic);
        PlayByHand(swap.Game, 2, GameMode.Classic, 6, 0);
        var r = p.Run(false, default);
        Assert.Equal(StopReason.UnknownMode, r.Reason);
        Assert.Empty(swap.Game.Clicks);
    }

    /// <summary>Uma partida legítima, jogada em vários comandos, continua com o total depois de haver minas detonadas.</summary>
    [Fact]
    public void TheSameGameInSeveralCommandsKeepsItsTotal()
    {
        var kept = 0;
        for (var seed = 0; seed < 100; seed++)
        {
            var g = Closed(seed, 4, GameMode.Treasure);
            var p = new AutoPlayer(g) { Mode = GameMode.Treasure };
            PlayByHand(g, seed, GameMode.Treasure, 5, 0);
            p.Run(true, default);
            var mine = Array.FindIndex(g.Mines, m => m);
            g.Open(mine); // o usuário perde uma vida entre um comando e outro
            var a = p.Analyze(g.Observe(default).Reading);
            Assert.Contains(a.TotalMines, new int?[] { null, g.Mines.Count(m => m) - 1 });
            if (a.TotalMines is not null) kept++;
        }
        Assert.True(kept > 90, $"só {kept}");
    }

    /// <summary>Um total que a conferência das próprias jogadas acompanha sobrevive a uma primeira casa que custou uma vida.</summary>
    [Fact]
    public void TheTotalSurvivesAFirstCellThatWasAMine()
    {
        var g = Closed(1, 4, GameMode.Treasure);
        var mine = Array.FindIndex(g.Mines, m => m);
        int? last = null;
        var p = new AutoPlayer(g) { Mode = GameMode.Treasure, OpenFirst = true, Pick = _ => mine };
        p.Analyzed += (_, a) => last = a.TotalMines;
        p.Run(true, default);
        Assert.Equal(Content.Detonated, g.State[mine]);
        Assert.Equal(g.Mines.Count(m => m) - 1, last); // a análise recebe as que ainda estão escondidas
    }

    /// <summary>Baús: com um já aberto e sem saber quantos havia, a quantidade que falta não é inventada.</summary>
    [Fact]
    public void TheChestsOfAnotherGameAreNotCounted()
    {
        var first = Closed(3, 0, GameMode.Treasure);
        first.Objective = 3;
        var p = new AutoPlayer(new Swap(first, out var swap)) { Mode = GameMode.Treasure };
        p.Analyze(swap.Game.Observe(default).Reading);
        swap.Game = Closed(4, 0, GameMode.Treasure);
        var other = swap.Game;
        other.Objective = 2;
        other.Open(other.Chests.Single()); // resta um
        Assert.Null(p.Analyze(other.Observe(default).Reading).Treasure!.Remaining);
        other.Objective = 0;
        Assert.Equal(0, p.Analyze(other.Observe(default).Reading).Treasure!.Remaining);
    }

    /// <summary>Repassa tudo ao jogo atual; trocar Game é o usuário abrir outro desafio.</summary>
    private sealed class Swap : IGameLink
    {
        public FakeGame Game;
        public Swap(FakeGame first, out Swap self) { Game = first; self = this; }
        public Observation Observe(CancellationToken ct) => Game.Observe(ct);
        public bool Click(Observation basis, int row, int col, Press press, CancellationToken ct) => Game.Click(basis, row, col, press, ct);
        public IReadOnlyList<VisualCell> Glance(Observation basis, Func<IReadOnlyList<VisualCell>, bool>? until, CancellationToken ct) => Game.Glance(basis, until, ct);
        public Observation WaitResult(Observation basis, Func<IReadOnlyList<VisualCell>, bool> ready, bool ending, CancellationToken ct) => Game.WaitResult(basis, ready, ending, ct);
        public Screen Look(CancellationToken ct) => Game.Look(ct);
        public bool PressNewGame(Screen basis, CancellationToken ct) => Game.PressNewGame(basis, ct);
    }
}
