using MineSolver.Core;
using MineSolver.Vision;
using OpenCvSharp;
using Xunit.Abstractions;

namespace MineSolver.Vision.Tests;

/// <summary>
/// Tabuleiros montados casa a casa, em várias dimensões e escalas, e as recusas da leitura. São imagens sintéticas: provam a
/// localização da grade, a classificação e a cautela diante do que não é reconhecido.
/// </summary>
public abstract class ComposedBoards(ITestOutputHelper output)
{
    private const int Side = Screen.Side;

    /// <summary>Uma casa de 64x64 para cada símbolo do tabuleiro.</summary>
    protected abstract IReadOnlyDictionary<char, Mat> Tiles { get; }

    private Mat Compose(string board, double pitch, int margin = 50)
    {
        var lines = board.Split('\n');
        using var big = new Mat(lines.Length * Side, lines[0].Length * Side, MatType.CV_8UC3);
        for (var r = 0; r < lines.Length; r++) for (var c = 0; c < lines[0].Length; c++)
        {
            using var roi = new Mat(big, new Rect(c * Side, r * Side, Side, Side));
            Tiles[lines[r][c]].CopyTo(roi);
        }
        using var small = new Mat();
        Cv2.Resize(big, small, new Size(lines[0].Length * pitch, lines.Length * pitch), 0, 0, InterpolationFlags.Area);
        var m = new Mat();
        Cv2.CopyMakeBorder(small, m, margin, margin, margin, margin, BorderTypes.Constant, Scalar.All(195));
        return m;
    }

    private static string Random(Random r, int rows, int cols, string symbols)
        => string.Join('\n', Enumerable.Range(0, rows).Select(_ => string.Concat(Enumerable.Range(0, cols).Select(_ => symbols[r.Next(symbols.Length)]))));

    [Theory]
    [InlineData(9, 9)]
    [InlineData(16, 16)]
    [InlineData(16, 30)]
    [InlineData(30, 16)]
    [InlineData(7, 12)]
    [InlineData(24, 30)]
    public void DimensionsAndScales(int rows, int cols)
    {
        var r = new Random(rows * 100 + cols);
        foreach (var pitch in new[] { 24.0, 28.5, 32, 37.3, 41, 48.7, 56, 64, 78 })
        {
            var want = Random(r, rows, cols, "####..1122F?");
            using var m = Compose(want, pitch);
            var got = BoardReader.Read(m);
            Assert.True(got.Board is not null, $"passo {pitch}: {got.Failure}");
            var text = got.Board!.ToString();
            Assert.Equal(want.Length, text.Length);
            var wrong = want.Zip(text).Count(p => p.First != p.Second && p.Second != 'U');
            var unknown = text.Count(ch => ch == 'U');
            output.WriteLine($"{rows}x{cols} passo {pitch}: erradas={wrong}, desconhecidas={unknown}, {got.Elapsed.TotalMilliseconds:F0} ms");
            Assert.Equal(0, wrong);
            if (pitch >= 28) Assert.Equal(0, unknown);
        }
    }

    [Fact]
    public void PresumedDigits3To8()
    {
        foreach (var pitch in new[] { 28.5, 37.3, 48.7, 64, 78 })
        {
            var want = Random(new Random(3), 16, 30, "#.12345678");
            using var m = Compose(want, pitch);
            var got = BoardReader.Read(m);
            Assert.True(got.Board is not null, $"passo {pitch}: {got.Failure}");
            var flat = want.Replace("\n", "");
            for (var i = 0; i < flat.Length; i++)
                if (got.Cells[i].Note is var note && (got.Board!.Cells[i].Content == Content.Unknown || flat[i] is >= '1' and <= '8' && got.Board.Cells[i].Number != flat[i] - '0'))
                    output.WriteLine($"passo {pitch}: esperado {flat[i]}, {note}");
            Assert.Equal(want, got.Board?.ToString());
            Assert.Contains(got.Warnings, w => w.Contains("não validados"));
        }
    }

    /// <summary>O 8 ainda é presumido: uma cor inesperada não pode travar a leitura nem virar número confiável.</summary>
    [Fact]
    public void UnexpectedColorOfAPresumedDigitIsReadAsUnverified()
    {
        foreach (var color in new[] { new Scalar(0, 120, 230), new Scalar(200, 60, 160), new Scalar(10, 10, 10), new Scalar(110, 110, 110), new Scalar(190, 160, 0) })
        {
            using var m = Compose("####..1122####.." + "\n" + string.Join('\n', Enumerable.Repeat("##..11##..22##..", 8)), 48);
            int x = 50 + 4 * 48, y = 50; // casa aberta vazia da primeira linha
            foreach (var (r, row) in Eight.Index())
                for (var c = 0; c < 7; c++)
                    if (row[c] == '#') Cv2.Rectangle(m, new Rect(x + 10 + c * 4, y + 10 + r * 4, 4, 4), color, -1);
            var got = BoardReader.Read(m);
            Assert.True(got.Board is not null, got.Failure);
            var cell = got.Cells[4];
            output.WriteLine($"8 em {color}: {cell.Cell.Content} {cell.Cell.Number} {cell.Score:F2} validado={cell.Verified} {cell.Note}");
            if (cell.Cell.Content == Content.Unknown) continue; // recusar também é seguro
            Assert.Equal(8, cell.Cell.Number);
            Assert.False(cell.Verified);
        }
    }

    private static readonly string[] Eight = [".#####.", "##...##", "##...##", ".#####.", "##...##", "##...##", ".#####."];

    [Fact]
    public void AdOverCellsBecomesUnknownNeverANumber()
    {
        var want = Random(new Random(8), 16, 30, "####..12");
        using var m = Compose(want, 48);
        // Anúncio com branco, texto preto e cores sobre a área das linhas 10-13, colunas 20-26.
        Cv2.Rectangle(m, new Rect(50 + 20 * 48 + 11, 50 + 10 * 48 + 17, 6 * 48, 3 * 48), new Scalar(255, 255, 255), -1);
        Cv2.PutText(m, "Anuncio 123", new Point(50 + 20 * 48 + 20, 50 + 12 * 48), HersheyFonts.HersheySimplex, 1.3, new Scalar(0, 0, 200), 3);
        var got = BoardReader.Read(m);
        Assert.NotNull(got.Board);
        var text = got.Board!.ToString();
        Assert.True(text.Count(c => c == 'U') >= 12);
        Assert.DoesNotContain(want.Zip(text), p => p.First != p.Second && p.Second != 'U');
    }

    [Fact]
    public void CroppedBoardIsRefused()
    {
        using var full = Compose(Random(new Random(1), 16, 16, "###..12"), 48);
        foreach (var cut in new[] { 50 + 16 * 48 - 20, 50 + 15 * 48, 50 + 14 * 48 + 24 })
        {
            using var right = new Mat(full, new Rect(0, 0, cut, full.Height)).Clone();
            Assert.Null(BoardReader.Read(right).Board);
            using var covered = full.Clone();
            Cv2.Rectangle(covered, new Rect(cut, 0, full.Width - cut, full.Height), new Scalar(35, 30, 30), -1); // painel lateral por cima
            Assert.Null(BoardReader.Read(covered).Board);
        }
    }

    [Fact]
    public void ImageWithoutBoardIsRefused()
    {
        using var noise = new Mat(600, 800, MatType.CV_8UC3);
        Cv2.Randu(noise, Scalar.All(0), Scalar.All(255));
        Assert.NotNull(BoardReader.Read(noise).Failure);
        using var flat = new Mat(600, 800, MatType.CV_8UC3, Scalar.All(220));
        Assert.NotNull(BoardReader.Read(flat).Failure);
    }

    [Fact]
    public void ShapeAndColorMustAgree()
    {
        // "2" pintado de azul (cor do 1), "1" de cabeça para baixo e casa com fundo vermelho (mina explodida).
        using var m = Compose("....\n.2..\n.1..\n....", 64);
        void Recolor(int r, int c, Action<Mat> change) { using var roi = new Mat(m, new Rect(50 + c * 64, 50 + r * 64, 64, 64)); change(roi); }
        Recolor(1, 1, x => { using var g = new Mat(); Cv2.InRange(x, new Scalar(0, 100, 0), new Scalar(60, 255, 60), g); x.SetTo(new Scalar(222, 2, 5), g); });
        Recolor(2, 1, x => Cv2.Flip(x, x, FlipMode.X));
        Recolor(2, 2, x => Cv2.Rectangle(x, new Rect(5, 5, 54, 54), new Scalar(0, 0, 255), -1));
        var got = BoardReader.Read(m).Board!;
        Assert.Equal("....\n.U..\n.UU.\n....", got.ToString());
    }
}
