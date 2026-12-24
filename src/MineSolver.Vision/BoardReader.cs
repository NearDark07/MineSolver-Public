using System.Diagnostics;
using System.Runtime.InteropServices;
using MineSolver.Core;
using OpenCvSharp;

namespace MineSolver.Vision;

/// <summary>Imagem da janela do jogo -> tabuleiro visual. Não conhece o solver nem a origem da imagem.</summary>
public static class BoardReader
{
    public static Reading Read(byte[] bgra, int width, int height)
    {
        using var m = FromBgra(bgra, width, height);
        return Read(m);
    }

    public static Reading Read(Mat bgr)
    {
        var clock = Stopwatch.StartNew();
        Reading Fail(string why, Grid? grid = null) => new(null, grid, [], null, "", why, [], clock.Elapsed);
        Grid grid;
        try { grid = GridLocator.Locate(bgr); }
        catch (GridLocator.NotFoundException e) { return Fail(e.Message); }

        // Com parte do tabuleiro escondida, um número da borda pareceria ter menos vizinhas e geraria uma falsa garantia.
        var cropped = GridLocator.CroppedSides(bgr, grid);
        if (cropped.Count > 0) return Fail($"O tabuleiro pode continuar fora da área visível ({string.Join(", ", cropped)}).", grid);

        bgr.GetArray(out Vec3b[] image);
        int width = bgr.Width, height = bgr.Height;
        var cells = new CellReading[grid.Rows * grid.Cols];
        for (var r = 0; r < grid.Rows; r++)
            for (var c = 0; c < grid.Cols; c++) cells[r * grid.Cols + c] = CellClassifier.Read(image, width, height, grid, r, c);

        static bool Unread(CellReading c) => c.Cell.Content == Content.Unknown && !c.Cell.IsBlocked;
        var known = cells.Count(c => !Unread(c));
        if (known < 0.6 * cells.Length) return Fail($"Só {known} de {cells.Length} casas foram reconhecidas; a leitura não é confiável.", grid);

        var (counter, note) = CounterReader.Read(bgr, grid);
        var warnings = new List<string>();
        if (cells.Count(Unread) is var u and > 0) warnings.Add($"{u} {(u == 1 ? "casa não reconhecida" : "casas não reconhecidas")}");
        if (counter is null) warnings.Add(note);
        var board = new VisualBoard(grid.Rows, grid.Cols, cells.Select(c => c.Cell).ToArray(), counter);
        var side = CounterReader.ReadSide(bgr, grid);
        var (mode, modeNote) = ModeReader.Read(bgr, grid, cells, side, counter);
        var reading = new Reading(board, grid, cells, counter, note, null, warnings, clock.Elapsed) { Side = side, Mode = mode, ModeNote = modeNote };
        if (reading.UnverifiedNumbers is { Length: > 0 } drawn) warnings.Add($"números ainda não validados com captura real: {string.Join(", ", drawn)}");
        return reading;
    }

    /// <summary>
    /// Relê uma casa só, com a grade já conhecida. (x0, y0) é onde a área lida pela grade começa dentro da imagem. Aceita também o número
    /// de uma casa que acabou de abrir, ainda sob o clarão do jogo; a leitura completa não aceita.
    /// </summary>
    public static CellReading ReadCell(byte[] bgra, int width, int height, int x0, int y0, Grid grid, int row, int col)
    {
        var (cx, cy, w, h) = grid.Cell(row, col);
        int left = (int)Math.Floor(cx), top = (int)Math.Floor(cy), wide = (int)Math.Ceiling(w) + 2, tall = (int)Math.Ceiling(h) + 2;
        if (left + x0 < 0 || top + y0 < 0 || left + x0 + wide > width || top + y0 + tall > height) return new CellReading(VisualCell.Unknown, 0, "casa fora da imagem");
        var patch = new Vec3b[wide * tall];
        for (var y = 0; y < tall; y++)
            for (int x = 0, i = ((top + y0 + y) * width + left + x0) * 4; x < wide; x++, i += 4) patch[y * wide + x] = new Vec3b(bgra[i], bgra[i + 1], bgra[i + 2]);
        var local = grid with { Left = grid.Left - left, Top = grid.Top - top };
        var cell = CellClassifier.Read(patch, wide, tall, local, row, col);
        return cell.Cell.Content == Content.Unknown && CellClassifier.ReadLit(patch, wide, tall, local, row, col) is { Cell.Content: Content.Open } lit ? lit : cell;
    }

    private static Mat FromBgra(byte[] bgra, int width, int height)
    {
        if (bgra.Length != width * height * 4) throw new ArgumentException("tamanho de imagem incompatível");
        using var a = new Mat(height, width, MatType.CV_8UC4);
        for (var y = 0; y < height; y++) Marshal.Copy(bgra, y * width * 4, a.Ptr(y), width * 4);
        var m = new Mat();
        Cv2.CvtColor(a, m, ColorConversionCodes.BGRA2BGR);
        return m;
    }
}
