using MineSolver.Automation;
using MineSolver.Core;
using Xunit.Abstractions;

namespace MineSolver.Automation.Tests;

/// <summary>Jogadas probabilísticas e toques excedentes, em jogo simulado.</summary>
public class ProbableMoveTests(ITestOutputHelper output)
{
    private static (AutoPlayer Player, List<MoveDone> Moves) Player(FakeGame g, GameMode mode, bool allow = true)
    {
        var p = new AutoPlayer(g) { Mode = mode, Probabilistic = allow };
        var moves = new List<MoveDone>();
        p.Moved += moves.Add;
        return (p, moves);
    }

    /// <summary>Antes de cada jogada sem garantia não havia nenhuma garantida, e depois dela veio uma análise nova.</summary>
    private static void OneAtATimeAndOnlyWithoutGuarantees(AutoPlayer p)
    {
        var useful = 0;
        var since = 1;
        p.Analyzed += (_, a) => (useful, since) = (a.Actions, 0);
        p.Moved += m =>
        {
            if (m.Aim == Aim.Sure) { since++; return; }
            Assert.Equal(0, useful);
            Assert.Equal(0, since++);
        };
    }

    [Fact]
    public void NormalFinishesMoreGamesAndSaysWhenItLoses()
    {
        int certain = 0, won = 0, lost = 0, risks = 0;
        for (var seed = 0; seed < 150; seed++)
        {
            var before = FakeGame.Random(seed, 9, 9, 14);
            if (Player(before, GameMode.Normal, false).Player.Run(false, default).Reason == StopReason.Won) certain++;
            Assert.False(before.Lost);

            var g = FakeGame.Random(seed, 9, 9, 14);
            g.RedMines = true;
            var (p, moves) = Player(g, GameMode.Normal);
            OneAtATimeAndOnlyWithoutGuarantees(p);
            var r = p.Run(false, default);
            Assert.Contains(r.Reason, new[] { StopReason.Won, StopReason.Lost });
            Assert.Equal(g.Lost, r.Reason == StopReason.Lost);
            Assert.All(moves.Where(m => m.Aim == Aim.Sure), m => Assert.False(g.Mines[m.Row * 9 + m.Col]));
            Assert.All(moves.Where(m => m.Aim != Aim.Sure), m => Assert.True(m.Exact && m.Chance is > 0 and < 1));
            if (r.Reason == StopReason.Won) won++; else lost++;
            risks += moves.Count(m => m.Aim == Aim.Likely);
        }
        output.WriteLine($"9x9 com 14 minas: {certain} vitórias só com garantias; {won} vitórias e {lost} derrotas com a opção ({risks} jogadas arriscadas)");
        Assert.True(won > certain && lost > 0);
    }

    /// <summary>Com a opção desligada nada muda: as mesmas partidas param sem arriscar.</summary>
    [Theory]
    [InlineData(GameMode.Normal)]
    [InlineData(GameMode.Classic)]
    [InlineData(GameMode.Flags)]
    [InlineData(GameMode.Detonation)]
    [InlineData(GameMode.Taps)]
    [InlineData(GameMode.Treasure)]
    public void WithoutTheOptionNothingIsRisked(GameMode mode)
    {
        for (var seed = 0; seed < 40; seed++)
        {
            var g = mode == GameMode.Normal ? FakeGame.Random(seed, 9, 9, 14) : FakeGame.Challenge(seed, 10, 12, 24);
            (g.Detonation, g.Taps) = (mode == GameMode.Detonation, 40);
            if (mode is GameMode.Flags or GameMode.Detonation) g.Objective = 24;
            var (p, moves) = Player(g, mode, false);
            var r = p.Run(false, default);
            Assert.All(moves, m => Assert.Equal(Aim.Sure, m.Aim));
            Assert.Contains(r.Reason, new[] { StopReason.Won, StopReason.NoGuaranteedMoves });
            if (r.Reason == StopReason.NoGuaranteedMoves) Assert.Contains("Permitir jogadas probabilísticas", r.Message);
        }
    }

    [Theory]
    [InlineData(GameMode.Classic)]
    [InlineData(GameMode.Taps)]
    [InlineData(GameMode.Treasure)]
    public void TheLastLifeIsNeverRisked(GameMode mode)
    {
        int spent = 0, kept = 0;
        for (var seed = 0; seed < 100; seed++)
        {
            var g = FakeGame.Challenge(seed, 10, 12, 24);
            g.Lives = 3;
            if (mode == GameMode.Taps) (g.Objective, g.CountTaps) = (60, true);
            var (p, moves) = Player(g, mode);
            OneAtATimeAndOnlyWithoutGuarantees(p);
            var livesAtRisk = new List<int>();
            g.BeforeClick = x => livesAtRisk.Add(x.Lives!.Value);
            var r = p.Run(false, default);
            Assert.False(g.Lost);
            Assert.True(g.Lives >= 1);
            Assert.All(moves.Zip(livesAtRisk).Where(x => x.First.Aim == Aim.Likely), x => Assert.True(x.Second >= 2));
            spent += 3 - g.Lives!.Value;
            if (r.Reason == StopReason.NoGuaranteedMoves) { Assert.Equal(1, g.Lives); Assert.Contains("a última nunca é arriscada", r.Message); kept++; }
        }
        output.WriteLine($"{mode}: {spent} vidas usadas, {kept} paradas para não arriscar a última");
        Assert.True(spent > 0 && kept > 0);
    }

    [Fact]
    public void WithoutLivesOnScreenAChallengeIsNotRisked()
    {
        for (var seed = 0; seed < 40; seed++)
        {
            var (p, moves) = Player(FakeGame.Challenge(seed, 10, 12, 24), GameMode.Classic);
            p.Run(false, default);
            Assert.All(moves, m => Assert.Equal(Aim.Sure, m.Aim));
        }
    }

    [Fact]
    public void FlagsOnlyFlagsAndLeavesTheVerdictToTheGame()
    {
        int right = 0, wrong = 0;
        for (var seed = 0; seed < 100; seed++)
        {
            var g = FakeGame.Challenge(seed, 10, 12, 24);
            g.Objective = 10; // como nos desafios, menos que o total de minas
            var (p, moves) = Player(g, GameMode.Flags);
            OneAtATimeAndOnlyWithoutGuarantees(p);
            var r = p.Run(false, default);
            Assert.All(g.Clicks, c => Assert.Equal(Press.Right, c.Press));
            Assert.Equal(g.Clicks.Count, g.Clicks.DistinctBy(c => c.Cell).Count());
            Assert.True(g.Clicks.Count <= 10);
            var unsure = moves.Any(m => m.Aim == Aim.Likely);
            if (g.Objective == 0) Assert.Equal(unsure ? StopReason.PossibleEnd : StopReason.Won, r.Reason);
            if (unsure && g.Objective == 0) { Assert.Contains("Confira no jogo", r.Message); if (g.Lost) wrong++; else right++; }
        }
        output.WriteLine($"Bandeiras: {right} desafios certos e {wrong} errados com alguma bandeira provável");
        Assert.True(right > 0 && wrong > 0);
    }

    /// <summary>As bandeiras já postas contam como certas: duas casas para uma mina só nunca recebem duas bandeiras.</summary>
    [Fact]
    public void FlagsStayCompatibleWithTheNumbers()
    {
        for (var seed = 0; seed < 60; seed++)
        {
            var g = FakeGame.Challenge(seed, 10, 12, 24);
            g.Objective = 24;
            Player(g, GameMode.Flags).Player.Run(false, default);
            for (var i = 0; i < g.State.Length; i++)
                if (g.State[i] == Content.Open) Assert.True(Solver.Neighbors(g.Rows, g.Cols, i).Count(j => g.State[j] == Content.Flag) <= g.Number(i));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(10)]
    public void DetonationSpendsOnlySpareTaps(int spare)
    {
        int explored = 0, likely = 0, won = 0, provenAtZero = 0;
        for (var seed = 0; seed < 100; seed++)
        {
            var g = FakeGame.Challenge(seed, 10, 12, 24);
            (g.Detonation, g.Objective, g.Taps) = (true, 24, 24 + spare);
            var (p, moves) = Player(g, GameMode.Detonation);
            OneAtATimeAndOnlyWithoutGuarantees(p);
            var margins = new List<int>();
            g.BeforeClick = x => margins.Add(x.Taps!.Value - x.Objective!.Value);
            var r = p.Run(false, default);
            foreach (var (m, margin) in moves.Zip(margins))
            {
                Assert.True(margin >= 0);
                if (m.Aim == Aim.Sure && margin == 0) provenAtZero++;
                if (m.Aim != Aim.Sure) Assert.True(margin > 0); // com margem zero só as comprovadas
                if (m.Aim != Aim.Explore) continue;
                Assert.False(g.Mines[m.Row * g.Cols + m.Col]);
                explored++;
            }
            likely += moves.Count(m => m.Aim == Aim.Likely);
            Assert.True(g.Taps >= g.Objective); // o desafio nunca fica impossível
            Assert.Contains(r.Reason, new[] { StopReason.Won, StopReason.NoGuaranteedMoves });
            if (r.Reason == StopReason.NoGuaranteedMoves) { Assert.Equal(g.Objective, g.Taps); Assert.Contains("Não há toque excedente", r.Message); }
            if (r.Reason == StopReason.Won) { won++; Assert.Equal(0, g.Objective); }
        }
        output.WriteLine($"margem {spare}: {won} de 100 cumpridos, {explored} casas abertas para informar, {likely} detonações prováveis");
        Assert.Equal(spare > 0, explored > 0);
        Assert.Equal(spare > 0, likely > 0);
        Assert.True(provenAtZero > 0);
    }

    /// <summary>Visto no jogo real: ao errar, um aviso pode cobrir o tabuleiro antes da conferência.</summary>
    [Fact]
    public void ADialogOverTheBoardDoesNotHideTheMistake()
    {
        var lost = 0;
        for (var seed = 0; seed < 60; seed++)
        {
            var n = FakeGame.Random(seed, 9, 9, 14);
            (n.RedMines, n.Dialog) = (true, x => x.Lost);
            var r = Player(n, GameMode.Normal).Player.Run(false, default);
            if (n.Lost) { Assert.Equal(StopReason.Lost, r.Reason); Assert.Contains("1 em mina", r.Message); lost++; }
        }
        Assert.True(lost > 0);
    }

    /// <summary>A validação antes do clique tem a mesma regra da escolha, sem depender dela.</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void TheCheckBeforeTheClickAlsoRequiresASpareTap(int spare, bool allowed)
    {
        const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        bool Check(AutoPlayer p, Observation o, Analysis a, Verdict verdict, Aim aim)
        {
            var move = new Move(Enumerable.Range(0, a.Board.Cells.Count).First(i => a.Board.Cells[i] is { IsBlocked: false, Content: Content.Closed } && a.Solution.Verdicts[i] == verdict), Press.Left, aim);
            var allow = typeof(AutoPlayer).GetMethod("Allowed", Hidden)!;
            var type = allow.GetParameters()[3].ParameterType;
            var make = type.GetConstructors().OrderByDescending(c => c.GetParameters().Length).First();
            var plan = make.Invoke([.. make.GetParameters().Select(x => x.Position == 0 ? new[] { move } : x.DefaultValue)]);
            typeof(AutoPlayer).GetField("_taps", Hidden)!.SetValue(p, o.Reading.Side.Boxed + spare);
            return (bool)allow.Invoke(p, [o.Reading, a, move, plan])!;
        }
        var g = FakeGame.Challenge(1, 10, 12, 24);
        (g.Detonation, g.Objective, g.Taps) = (true, 24, 40);
        var seen = g.Observe(default);
        var player = new AutoPlayer(g) { Mode = GameMode.Detonation, Probabilistic = true };
        var analysis = Analyzer.Analyze(seen.Reading.Board!, mode: GameMode.Detonation);
        Assert.Equal(allowed, Check(player, seen, analysis, Verdict.Undetermined, Aim.Likely));
        Assert.True(Check(player, seen, analysis, Verdict.Mine, Aim.Sure)); // a comprovada vale com margem zero
    }

    /// <summary>O caso relatado: sem mina comprovada, com casas seguras e três toques sobrando.</summary>
    [Fact]
    public void DetonationExploresInsteadOfStopping()
    {
        var game = Enumerable.Range(0, 500).Select(seed =>
        {
            var g = FakeGame.Challenge(seed, 10, 12, 24);
            (g.Detonation, g.Objective, g.Taps, g.CounterLag) = (true, 24, 27, 2);
            var r = Player(g, GameMode.Detonation, false).Player.Run(false, default);
            return (Game: g, Result: r);
        }).First(x => x.Result.Reason == StopReason.NoGuaranteedMoves && x.Result.Message.Contains("Sobram"));
        var (p, moves) = Player(game.Game, GameMode.Detonation);
        p.Run(false, default);
        Assert.Contains(moves, m => m.Aim != Aim.Sure);
    }

    [Fact]
    public void DetonationWithoutReadableTapsDoesNotRisk()
    {
        for (var seed = 0; seed < 40; seed++)
        {
            var g = FakeGame.Challenge(seed, 10, 12, 24);
            (g.Detonation, g.Objective) = (true, 24);
            var (p, moves) = Player(g, GameMode.Detonation);
            p.Run(false, default);
            Assert.All(moves, m => Assert.Equal(Aim.Sure, m.Aim));
        }
    }

    /// <summary>Todas as opções marcadas ao mesmo tempo: as que não servem ao modo não têm efeito.</summary>
    [Theory]
    [InlineData(GameMode.Normal)]
    [InlineData(GameMode.Flags)]
    [InlineData(GameMode.Detonation)]
    [InlineData(GameMode.Taps)]
    public void OptionsOfOtherModesHaveNoEffect(GameMode mode)
    {
        FakeGame Play(bool all, int seed)
        {
            var g = mode == GameMode.Normal ? FakeGame.Random(seed, 9, 9, 12) : FakeGame.Challenge(seed, 10, 12, 20);
            g.Detonation = mode == GameMode.Detonation;
            new AutoPlayer(g) { Mode = mode, GuessTreasure = all, Race = all, PlaceFlags = all && mode != GameMode.Normal }.Run(false, default);
            return g;
        }
        for (var seed = 0; seed < 30; seed++) Assert.Equal(Play(false, seed).Clicks, Play(true, seed).Clicks);
    }

    [Fact]
    public void StoppingDuringProbableMovesSendsNothingElse()
    {
        var stopped = 0;
        for (var seed = 0; seed < 60; seed++)
        {
            using var cts = new CancellationTokenSource();
            var g = FakeGame.Challenge(seed, 10, 12, 24);
            (g.Detonation, g.Objective, g.Taps) = (true, 24, 30);
            var (p, moves) = Player(g, GameMode.Detonation);
            p.Moved += m => { if (m.Aim != Aim.Sure) cts.Cancel(); };
            var r = p.Run(false, cts.Token);
            if (moves.All(m => m.Aim == Aim.Sure)) continue;
            Assert.Equal(StopReason.User, r.Reason);
            Assert.NotEqual(Aim.Sure, moves[^1].Aim);
            Assert.Equal(moves.Count, g.Clicks.Count);
            stopped++;
        }
        Assert.True(stopped > 10);
    }
}
