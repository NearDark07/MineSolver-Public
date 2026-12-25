using MineSolver.Core;
using MineSolver.Vision;
using OpenCvSharp;
using Xunit.Abstractions;

namespace MineSolver.Vision.Tests;

/// <summary>Telas sintéticas completas: modo, números da lateral, diálogo de vitória e a ligação com o solver.</summary>
public class SyntheticScreens
{
    private const string Middle = "########\n#1..2###\n##XXXX##\n##XXXX##\n##XXXX##\n##XXXX##\n###3..1#\n########";
    private const string Plain = "########\n#1..2###\n##......\n##......\n##......\n##......\n###3..1#\n########";

    private static Reading Read(Screen s)
    {
        using var m = s.Draw();
        var r = BoardReader.Read(m);
        Assert.True(r.Board is not null, r.Failure);
        return r;
    }

    public static TheoryData<GameMode, double> ChallengesAndScales()
    {
        var data = new TheoryData<GameMode, double>();
        foreach (var mode in Enum.GetValues<GameMode>().Where(m => m != GameMode.Normal))
            foreach (var pitch in new[] { 27.5, 40, 52.3, 68 }) data.Add(mode, pitch);
        return data;
    }

    [Theory]
    [MemberData(nameof(ChallengesAndScales))]
    public void AChallengeIsReadWithItsMode(GameMode mode, double pitch)
    {
        var r = Read(Screen.Challenge(mode, Middle, 14) with { Pitch = pitch, Counter = 26, Plain = [3] });
        Assert.Equal(Middle, r.Board!.ToString());
        Assert.True(r.Mode == mode, $"{r.Mode}: {r.ModeNote}");
        Assert.Equal(26, r.Counter);
        Assert.Equal(14, r.Side.Boxed);
        Assert.Equal([26, 3], r.Side.Plain);
    }

    [Theory]
    [InlineData(27.5)]
    [InlineData(40)]
    [InlineData(68)]
    public void ABoardWithoutDrawingAndBoxIsNormal(double pitch)
    {
        var r = Read(new Screen(Plain) { Pitch = pitch, Counter = 40 });
        Assert.Equal(GameMode.Normal, r.Mode);
        Assert.Equal(40, r.Counter);
        Assert.Null(r.Side.Boxed);
    }

    /// <summary>O modo só é informado quando o desenho e a cor do quadro concordam.</summary>
    [Fact]
    public void DisagreeingOrMissingEvidenceLeavesTheModeUnknown()
    {
        Screen[] doubtful =
        [
            new(Middle) { Emblem = GameMode.Flags, Box = (GameMode.Classic, 5) }, // o desenho diz uma coisa e o quadro, outra
            new(Middle) { Emblem = GameMode.Flags },                             // sem o quadro
            new(Middle) { Box = (GameMode.Flags, 5) },                           // sem o desenho
            new(Plain) { Box = (GameMode.Flags, 5) },                            // quadro sem o bloco no meio
            new(Plain) { Counter = null },                                       // nada confirma o Normal
        ];
        Assert.All(doubtful, s =>
        {
            var r = Read(s);
            Assert.Null(r.Mode);
            Assert.NotEmpty(r.ModeNote);
        });
    }

    [Fact]
    public void EveryDigitOfTheSidePanelIsRead()
    {
        foreach (var n in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 26, 37, 48, 59, 80, 99, 100, 140, 235, 678 })
        {
            var r = Read(Screen.Challenge(GameMode.Classic, Middle, n) with { Counter = n });
            Assert.True(r.Counter == n, $"{n}: {r.CounterNote}");
            Assert.Equal(n, r.Side.Boxed);
        }
    }

    [Fact]
    public void AMissingCounterIsReportedAndNotInvented()
    {
        var r = Read(new Screen(Plain) { Counter = null });
        Assert.Null(r.Counter);
        Assert.NotEmpty(r.Warnings);
    }

    [Theory]
    [InlineData(27.5)]
    [InlineData(40)]
    [InlineData(68)]
    public void DetonatedMinesAndTheChestAreRead(double pitch)
    {
        var r = Read(new Screen("######\n#*21##\n#2T1##\n#**1##\n######") { Pitch = pitch });
        Assert.Equal([7, 19, 20], Where(r.Board!, c => c.Content == Content.Detonated));
        Assert.Equal([14], Where(r.Board!, c => c.Content == Content.Treasure));
    }

    private static int[] Where(VisualBoard b, Func<VisualCell, bool> which) => [.. Enumerable.Range(0, b.Cells.Count).Where(i => which(b.Cells[i]))];

    /// <summary>Uma casa recém-aberta fica clara por um instante: a leitura do lote a entende, a completa não a aceita.</summary>
    [Fact]
    public void ANumberUnderTheOpeningGlowIsReadOnlyCellByCell()
    {
        using var m = new Screen("####\n#2.#\n#.1#\n####") { Pitch = 48 }.Draw();
        var grid = BoardReader.Read(m).Grid!;
        var (x, y, w, h) = grid.Cell(1, 1);
        using (var cell = new Mat(m, new Rect((int)x + 2, (int)y + 2, (int)w - 4, (int)h - 4))) Cv2.Add(cell, Scalar.All(40), cell);
        Assert.Equal(Content.Unknown, BoardReader.Read(m).Board![1, 1].Content);

        using var four = new Mat();
        Cv2.CvtColor(m, four, ColorConversionCodes.BGR2BGRA);
        four.GetArray(out Vec4b[] pixels);
        var bgra = pixels.SelectMany(p => new[] { p.Item0, p.Item1, p.Item2, p.Item3 }).ToArray();
        Assert.Equal(VisualCell.Open(2), BoardReader.ReadCell(bgra, m.Width, m.Height, 0, 0, grid, 1, 1).Cell);
    }

    // ------------------------------------------------------------ diálogo de vitória

    [Theory]
    [InlineData(0.75, false)]
    [InlineData(1, false)]
    [InlineData(1.4, false)]
    [InlineData(0.75, true)]
    [InlineData(1, true)]
    [InlineData(1.4, true)]
    public void TheNewGameButtonIsFound(double scale, bool english)
    {
        using var m = Screen.Dialog(scale, english: english);
        var at = DialogReader.NewGameButton(m);
        Assert.NotNull(at);
        Assert.InRange(at.Value.X, 466 * scale - 8, 466 * scale + 8);
        Assert.InRange(at.Value.Y, 760.5 * scale - 8, 760.5 * scale + 8);
    }

    /// <summary>No tabuleiro 9x9 a última casa pode ficar atrás do botão, que aparece realçado.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheHighlightedButtonIsStillFound(bool english)
    {
        using var m = Screen.Dialog(english: english, hovered: true);
        Assert.NotNull(DialogReader.NewGameButton(m));
    }

    [Fact]
    public void OnlyTheCompleteDialogOffersANewGame()
    {
        using var noTitle = Screen.Dialog(title: false);
        using var noButton = Screen.Dialog(button: false);
        using var covered = Screen.Dialog();
        Cv2.Rectangle(covered, new Rect(400, 735, 120, 50), new Scalar(40, 90, 200), -1);
        using var game = new Screen(Plain).Draw();
        using var englishNoButton = Screen.Dialog(button: false, english: true);
        using var mixed = Screen.Dialog(english: true, englishButton: false);
        using var mixedBack = Screen.Dialog(englishButton: true);
        using var advert = new Mat(1000, 1500, MatType.CV_8UC3);
        Cv2.Randu(advert, Scalar.All(0), Scalar.All(255));
        Cv2.Rectangle(advert, new Rect(400, 700, 300, 90), new Scalar(20, 140, 230), -1);
        foreach (var m in new[] { noTitle, noButton, covered, game, advert, englishNoButton, mixed, mixedBack }) Assert.Null(DialogReader.NewGameButton(m));
    }

    [Fact]
    public void TheDialogIsNotReadAsAGame()
    {
        using var m = Screen.Dialog();
        Assert.Null(BoardReader.Read(m).Board);
    }

    // ------------------------------------------------------------ da imagem à conclusão

    /// <summary>Tabuleiros sorteados: o que sai da imagem é o que foi desenhado, e as conclusões estão certas.</summary>
    [Fact]
    public void DrawnGamesAreReadAndSolved()
    {
        var proven = 0;
        for (var seed = 0; seed < 12; seed++)
        {
            var random = new Random(seed);
            int rows = random.Next(8, 14), cols = random.Next(9, 18), n = rows * cols;
            var mines = Enumerable.Range(0, n).Select(_ => random.NextDouble() < 0.14).ToArray();
            var open = Enumerable.Range(0, n).Select(i => !mines[i] && random.NextDouble() < 0.55).ToArray();
            string Text() => string.Join('\n', Enumerable.Range(0, rows).Select(r => string.Concat(Enumerable.Range(r * cols, cols).Select(i =>
                !open[i] ? '#' : Solver.Neighbors(rows, cols, i).Count(j => mines[j]) is var k and > 0 ? (char)('0' + k) : '.'))));
            Analysis Analyze()
            {
                var r = Read(new Screen(Text()) { Pitch = 30 + seed * 3, Counter = mines.Count(m => m) });
                Assert.Equal(Text(), r.Board!.ToString());
                Assert.Equal(mines.Count(m => m), r.Counter);
                return Analyzer.Analyze(r.Board);
            }

            var before = Analyze();
            for (var i = 0; i < n; i++)
                if (before.Solution.Verdicts[i] is var v && !open[i] && v != Verdict.Undetermined) { Assert.Equal(mines[i] ? Verdict.Mine : Verdict.Safe, v); proven++; }

            // Depois de abrir o que é seguro, nada do que estava provado muda.
            for (var i = 0; i < n; i++) if (before.Solution.Verdicts[i] == Verdict.Safe) open[i] = true;
            var after = Analyze();
            for (var i = 0; i < n; i++)
                if (!open[i] && before.Solution.Verdicts[i] != Verdict.Undetermined) Assert.Equal(before.Solution.Verdicts[i], after.Solution.Verdicts[i]);
        }
        Assert.True(proven > 100, $"só {proven} conclusões");
    }

    [Fact]
    public void AnUntouchedBoardHasNoGuaranteedMove()
    {
        var r = Read(new Screen(string.Join('\n', Enumerable.Repeat("#########", 9))));
        Assert.Equal(GameMode.Normal, r.Mode);
        Assert.Empty(Analyzer.Analyze(r.Board!).Suggestions);
    }
}

/// <summary>Tabuleiros com as casas desenhadas por código.</summary>
public class DrawnBoards(ITestOutputHelper output) : ComposedBoards(output)
{
    protected override IReadOnlyDictionary<char, Mat> Tiles => Screen.Tiles;
}
