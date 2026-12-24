using MineSolver.Core;

namespace MineSolver.Core.Tests;

public class ModeTests
{
    private static Analysis Run(string board, GameMode mode, int? counter = null) => Analyzer.Analyze(VisualBoard.Parse(board, counter), mode: mode);

    /// <summary>X não tem mina: o número ao lado conta só as casas jogáveis. Também não é um zero (não zera as vizinhas).</summary>
    [Fact]
    public void BlockedPositionsHoldNoMineAndAreNotZeros()
    {
        var a = Run("1X\n#X", GameMode.Classic);
        Assert.Equal(Verdict.Mine, a.Verdict(1, 0));
        var b = Run("#1\n#X", GameMode.Classic); // se X fosse um zero, as duas fechadas seriam seguras
        Assert.Equal(0, b.Solution.Safe);
    }

    /// <summary>Mina detonada é mina certa e sai da conta dos vizinhos.</summary>
    [Fact]
    public void DetonatedMinesCountForTheNeighbours()
    {
        var a = Run("*1#", GameMode.Detonation);
        Assert.Equal(Verdict.Mine, a.Verdict(0, 0));
        Assert.Equal(Verdict.Safe, a.Verdict(0, 2));
        Assert.DoesNotContain(a.Suggestions, s => s.Col == 0); // não se sugere nada em mina já detonada
        Assert.Equal(SolveStatus.Contradiction, Run("*1*", GameMode.Detonation).Solution.Status);
    }

    [Theory]
    [InlineData(GameMode.Normal, "Open,PlaceFlag")]
    [InlineData(GameMode.Classic, "Open,PlaceFlag")]
    [InlineData(GameMode.Flags, "PlaceFlag")]
    [InlineData(GameMode.Detonation, "Detonate")]
    [InlineData(GameMode.Taps, "Open")]
    [InlineData(GameMode.Treasure, "Open")]
    public void EachModeSuggestsOnlyItsOwnActions(GameMode mode, string kinds)
    {
        var a = Run("#1.\n11.\n...", mode); // um canto: mina certa
        var safe = Run("*1#", mode); // casa segura certa
        var all = a.Suggestions.Concat(safe.Suggestions).Select(s => s.Kind).Distinct().Order();
        Assert.Equal(kinds, string.Join(',', all));
    }

    /// <summary>A Detonação não mostra o total: o quadro dela é o objetivo.</summary>
    [Fact]
    public void EveryModeButDetonationUsesTheCounterOfACleanBoard()
    {
        foreach (var mode in Enum.GetValues<GameMode>())
            Assert.Equal(mode == GameMode.Detonation ? null : 1, Run("#1#", mode, 1).TotalMines);
    }

    /// <summary>Com bandeira ou mina detonada o contador mostra só o que falta: vale o total visto antes delas.</summary>
    [Fact]
    public void TheTotalIsTheOneSeenBeforeAnyFlagOrDetonation()
    {
        var totals = new MineTotal();
        // Cada passo é a conferência de jogadas feitas a partir do anterior.
        Analysis Step(string board, int counter) => Analyzer.Analyze(VisualBoard.Parse(board, counter), mode: GameMode.Treasure, totals: totals, continues: true);
        Assert.Equal(3, Step("#1####", 3).TotalMines);
        Assert.Equal(3, Step("F1####", 2).TotalMines);
        Assert.Equal(3, Step("F1####", 3).TotalMines); // contador atrasado
        Assert.Equal(2, Step("F1#*##", 1).TotalMines); // das 3, uma já explodiu
        Assert.Equal(SolveStatus.Solved, Step("F1#*##", 1).Solution.Status);
    }

    [Fact]
    public void TheTotalIsNotGuessedFromABoardThatAlreadyHasFlags()
    {
        Assert.Null(Run("F1####", GameMode.Treasure, 2).TotalMines);
        var totals = new MineTotal();
        Analyzer.Analyze(VisualBoard.Parse("#1##", 2), mode: GameMode.Treasure, totals: totals);
        // Outra partida (a casa que estava aberta mudou) não herda o total.
        Assert.Null(Analyzer.Analyze(VisualBoard.Parse("F#2#", 5), mode: GameMode.Treasure, totals: totals).TotalMines);
    }

    /// <summary>Bandeiras pode começar com bandeiras postas: o contador já as desconta.</summary>
    [Fact]
    public void FlagsBoardsThatStartWithFlagsAddThemToTheCounter()
    {
        var totals = new MineTotal();
        var first = true;
        Analysis Step(string board, int counter)
        {
            var a = Analyzer.Analyze(VisualBoard.Parse(board, counter), mode: GameMode.Flags, totals: totals, continues: !first);
            first = false;
            return a;
        }
        Assert.Equal(3, Step("F1####", 2).TotalMines);
        Assert.Equal(3, Step("F1F###", 2).TotalMines); // contador atrasado
        Assert.Null(Step("F1F###", 0).TotalMines); // menos do que o total visto: não é usado
    }

    [Fact]
    public void UntrustedNumberNextToADetonatedMineProvesNothing()
    {
        var a = Analyzer.Analyze(VisualBoard.Parse("*7#"), trusted: n => n != 7, mode: GameMode.Detonation);
        Assert.Equal(Verdict.Undetermined, a.Verdict(0, 2));
    }
}
