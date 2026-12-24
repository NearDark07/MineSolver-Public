using MineSolver.Core;

namespace MineSolver.Core.Tests;

/// <summary>Quando o total de minas visto antes ainda pode ser usado, e quando não.</summary>
public class ContinuityTests
{
    private readonly MineTotal _totals = new();

    private int? Total(string board, int? counter, GameMode mode = GameMode.Classic, bool continues = false)
        => _totals.Read(VisualBoard.Parse(board, counter), mode, continues).Total;

    [Fact]
    public void AClosedBoardProvesNothingAboutTheNextOne()
    {
        Assert.Equal(10, Total("####\n####", 10));
        Assert.Equal(15, Total("####\n####", 15)); // o contador de um tabuleiro intocado vale por si
        Assert.Null(Total("F1##\n####", 13));      // pode ser outro desafio: 13 + 1 não confirma os 15
        Assert.Null(Total("F1##\n####", 13, continues: true)); // e a sequência seguinte não ressuscita o valor antigo
    }

    [Fact]
    public void TheSameSumOnAClosedBoardIsNotEvidence()
    {
        Assert.Equal(10, Total("####\n####", 10));
        Assert.Null(Total("F1##\n####", 9));
        Assert.Null(Total("F1F#\n####", 9, continues: true));
    }

    [Fact]
    public void OwnMovesKeepTheTotal()
    {
        Assert.Equal(3, Total("####\n####", 3));
        Assert.Equal(3, Total("#1##\n####", 3, continues: true));
        Assert.Equal(3, Total("F1##\n####", 3, continues: true)); // contador atrasado
        Assert.Equal(3, Total("F1#*\n####", 1, continues: true));
        Assert.Null(Total("F1#*\n####", 0, continues: true));     // menos do que o total: algo não combina
        Assert.Null(Total("F1#*\n####", 1, continues: true));     // e não volta a valer sozinho
    }

    /// <summary>Pausar e continuar na mesma partida: a tela confirma o total, sozinha.</summary>
    [Fact]
    public void ResumingTheSameGameKeepsATotalTheScreenConfirms()
    {
        Assert.Equal(3, Total("#1##\n####", 3));
        Assert.Equal(3, Total("F1##\n####", 2));
        Assert.Equal(3, Total("F1#*\n####", 1));
        Assert.Null(Total("F1F*\n####", 1));      // ainda atrasado: na dúvida, nada
        Assert.Equal(3, Total("F1F*\n####", 0));  // assentou
    }

    [Fact]
    public void AnotherTotalOnACompatibleBoardIsRefused()
    {
        Assert.Equal(3, Total("#1##\n####", 3));
        Assert.Null(Total("F1##\n####", 6));
        Assert.Null(Total("F12#\n####", 6));
        Assert.Equal(3, new MineTotal().Read(VisualBoard.Parse("#1##", 3), GameMode.Classic).Total);
    }

    /// <summary>Sem marcas, um valor novo é aceito quando visto duas vezes.</summary>
    [Fact]
    public void ACleanBoardThatDisagreesNeedsASecondLook()
    {
        Assert.Equal(3, Total("#1##\n####", 3));
        Assert.Null(Total("#1##\n###1", 5));
        Assert.Equal(5, Total("#1##\n###1", 5));
    }

    [Theory]
    [InlineData(GameMode.Treasure)]
    [InlineData(GameMode.Taps)]
    [InlineData(GameMode.Flags)]
    public void AnotherModeInheritsNothing(GameMode mode)
    {
        Assert.Equal(3, Total("#1##\n####", 3));
        Assert.Equal(mode == GameMode.Flags ? 8 : null, Total("F1##\n####", 7, mode)); // Bandeiras pode começar com bandeiras
    }

    /// <summary>Bandeiras com marcas do começo: F5 e depois Iniciar mostram o mesmo; se a conta muda, não se usa.</summary>
    [Fact]
    public void FlagsAlreadyThereCountOnlyOnTheFirstReading()
    {
        Assert.Equal(6, Total("F1##\n####", 5, GameMode.Flags));
        Assert.Equal(6, Total("F1##\n####", 5, GameMode.Flags));
        Assert.Null(Total("F1F#\n####", 5, GameMode.Flags));
        Assert.Equal(6, Total("F1F#\n####", 4, GameMode.Flags));
    }

    [Fact]
    public void AMissingCounterBreaksTheSequence()
    {
        Assert.Equal(3, Total("####\n####", 3));
        Assert.Null(Total("F1##\n####", null));                  // outro comando, contador ilegível
        Assert.Null(Total("F1##\n1###", 8, continues: true));    // o total antigo não pode voltar por aqui
    }

    [Fact]
    public void TheDrawingIsPartOfTheBoard()
    {
        Assert.False(Continuity.Possible(VisualBoard.Parse("##X#"), VisualBoard.Parse("####")));
        Assert.False(Continuity.Possible(VisualBoard.Parse("####"), VisualBoard.Parse("##X#")));
        Assert.True(Continuity.Possible(VisualBoard.Parse("##X#"), VisualBoard.Parse("1FX#")));
    }

    /// <summary>
    /// Sequências sorteadas: partidas trocadas sem aviso, comandos e jogadas próprias misturados, e contador atrasado logo após as
    /// jogadas próprias. O total devolvido ou é o verdadeiro, ou não existe.
    /// </summary>
    [Theory]
    [InlineData(GameMode.Normal)]
    [InlineData(GameMode.Classic)]
    [InlineData(GameMode.Treasure)]
    [InlineData(GameMode.Flags)]
    public void TheTotalIsTheTrueOneOrNone(GameMode mode)
    {
        int known = 0, unknown = 0, resumed = 0;
        for (var seed = 0; seed < 4000; seed++)
        {
            var r = new Random(seed);
            var totals = new MineTotal();
            bool[] mines = [];
            Content[] state = [];
            var continues = false;
            const int Rows = 4, Cols = 4;
            for (var step = 0; step < 14; step++)
            {
                if (step == 0 || r.Next(6) == 0)
                {
                    mines = [.. Enumerable.Range(0, Rows * Cols).Select(_ => r.Next(4) == 0)];
                    state = new Content[mines.Length];
                    Array.Fill(state, Content.Closed);
                    continues = false;
                }
                var marks = 0;
                foreach (var i in Enumerable.Range(0, mines.Length).Where(i => state[i] == Content.Closed).OrderBy(_ => r.Next()).Take(r.Next(3)))
                {
                    state[i] = !mines[i] ? Content.Open : mode == GameMode.Treasure ? Content.Detonated : Content.Flag;
                    if (mines[i]) marks++;
                }
                var done = state.Count(s => s is Content.Flag or Content.Detonated);
                var counter = mines.Count(m => m) - done + (continues ? r.Next(marks + 1) : 0);
                var board = new VisualBoard(Rows, Cols, [.. state.Select((s, i) => s == Content.Open
                    ? VisualCell.Open(Solver.Neighbors(Rows, Cols, i).Count(j => mines[j])) : new VisualCell(s))], r.Next(12) == 0 ? null : counter);
                var total = totals.Read(board, mode, continues).Total;
                if (total is null) unknown++;
                else
                {
                    Assert.Equal(mines.Count(m => m), total);
                    known++;
                    if (done > 0 && !continues) resumed++;
                }
                continues = r.Next(3) > 0;
            }
        }
        Assert.True(known > unknown && resumed > 1000, $"{known} conhecidos, {unknown} desconhecidos, {resumed} retomados");
    }
}
