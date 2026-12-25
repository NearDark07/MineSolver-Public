using MineSolver.Core;
using OpenCvSharp;

namespace MineSolver.Vision;

/// <summary>
/// Reconhece o modo da partida por duas provas independentes: o desenho no meio do tabuleiro e a cor do quadro da lateral.
/// Só informa um desafio quando as duas concordam; o modo Normal é o que não tem nenhuma delas. Na dúvida, não informa.
/// </summary>
internal static class ModeReader
{
    private const double MinSymbol = 0.80, SymbolMargin = 0.08;

    private static readonly (GameMode Mode, Shape Shape)[] Symbols =
    [
        (GameMode.Classic, Templates.Trophy), (GameMode.Flags, Templates.Pennant), (GameMode.Detonation, Templates.Gear),
        (GameMode.Taps, Templates.Hand), (GameMode.Treasure, Templates.Chest),
    ];

    public static (GameMode? Mode, string Note) Read(Mat bgr, Grid g, IReadOnlyList<CellReading> cells, SideNumbers side, int? counter)
    {
        var blocked = Enumerable.Range(0, cells.Count).Where(i => cells[i].Cell.IsBlocked).ToArray();
        if (blocked.Length == 0)
        {
            if (side.BoxMode is { } box) return (null, Texts.BoxWithoutDrawing(box.Label()));
            return counter is null ? (null, Texts.NoDrawingNoCounter) : (GameMode.Normal, "");
        }
        if (Block(g, blocked) is not { } block) return (null, Texts.DrawingIncomplete);

        using var ink = SymbolInk(bgr, block);
        if (ink is null) return (null, Texts.DrawingNotSeen);
        using var shape = Templates.Normalize(ink);
        var aspect = (double)ink.Width / ink.Height;
        var scores = Symbols.Select(s => (s.Mode, Score: Math.Abs(aspect / s.Shape.Aspect - 1) > 0.15 ? 0 : Templates.Similarity(shape, s.Shape.Mask)))
            .OrderByDescending(s => s.Score).ToArray();
        if (scores[0].Score < MinSymbol || scores[0].Score - scores[1].Score < SymbolMargin)
            return (null, Texts.DrawingUnknown(scores[0].Score));
        var found = scores[0].Mode;
        if (side.BoxMode is not { } colour) return (null, Texts.DrawingWithoutBox(found.Label()));
        return colour == found ? (found, "") : (null, Texts.DrawingDisagrees(found.Label(), colour.Label()));
    }

    /// <summary>O X dos desafios é um quadrado de 4x4 casas.</summary>
    private static Rect? Block(Grid g, int[] blocked)
    {
        int r0 = blocked.Min(i => i / g.Cols), r1 = blocked.Max(i => i / g.Cols), c0 = blocked.Min(i => i % g.Cols), c1 = blocked.Max(i => i % g.Cols);
        if (blocked.Length != 16 || r1 - r0 != 3 || c1 - c0 != 3) return null;
        var (x, y, _, _) = g.Cell(r0, c0);
        return new Rect((int)Math.Round(x), (int)Math.Round(y), (int)Math.Round(4 * g.PitchX), (int)Math.Round(4 * g.PitchY));
    }

    /// <summary>Recorte do desenho (cinza mais escuro que o fundo) dentro do bloco, como máscara.</summary>
    internal static Mat? SymbolInk(Mat bgr, Rect block)
    {
        // A margem fica de fora: a borda das casas vizinhas tem cinzas parecidos com o do desenho.
        var inner = new Rect(block.X + block.Width / 16, block.Y + block.Height / 16, block.Width * 7 / 8, block.Height * 7 / 8)
            & new Rect(0, 0, bgr.Width, bgr.Height);
        using var area = new Mat(bgr, inner);
        using var mask = new Mat();
        Cv2.InRange(area, Scalar.All(140), Scalar.All(175), mask);
        using var points = new Mat();
        Cv2.FindNonZero(mask, points);
        if (points.Rows < 0.02 * inner.Width * inner.Height) return null;
        var box = Cv2.BoundingRect(points);
        return new Mat(mask, box).Clone();
    }
}
