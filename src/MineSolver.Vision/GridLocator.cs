using OpenCvSharp;

namespace MineSolver.Vision;

/// <summary>Localiza a grade só pela geometria e pelas cores do tema, sem saber de antemão linhas nem colunas.</summary>
internal static class GridLocator
{
    // Cores exatas do tema atual, em cinza neutro.
    public const int ClosedFace = 220, OpenFace = 198, Background = 195;

    private readonly record struct Blob(double X, double Y, double Size);

    public sealed class NotFoundException(string message) : Exception(message);

    public static Grid Locate(Mat bgr)
    {
        var blobs = Faces(bgr, ClosedFace - 2, ClosedFace + 2);
        blobs.AddRange(Faces(bgr, OpenFace - 1, OpenFace + 2));
        if (blobs.Count < 4) throw new NotFoundException("Tabuleiro não encontrado. O jogo pode estar em um menu, com propaganda, pausado ou com outro tema.");

        var pitch = Pitch(blobs);
        blobs.RemoveAll(b => b.Size < 0.68 * pitch || b.Size > 0.97 * pitch);
        var lattice = Largest(blobs, pitch);
        if (lattice.Count < 4) throw new NotFoundException("Nenhum conjunto regular de casas foi encontrado.");

        // Ajuste por mínimos quadrados: tolera casas sem reconhecer e arredondamentos de escala.
        var (x0, px) = Fit(lattice.Select(k => ((double)k.Col, k.Blob.X)));
        var (y0, py) = Fit(lattice.Select(k => ((double)k.Row, k.Blob.Y)));
        if (double.IsNaN(px) || double.IsNaN(py)) throw new NotFoundException("Tabuleiro com menos de duas linhas ou colunas visíveis.");
        if (Math.Abs(px - py) > 0.04 * px) throw new NotFoundException("As casas encontradas não formam uma grade quadrada.");

        // Casas ilhadas (cercadas por casas cobertas) entram se estiverem exatamente na mesma malha.
        var all = new HashSet<(int R, int C)>();
        foreach (var b in blobs)
        {
            double c = (b.X - x0) / px, r = (b.Y - y0) / py;
            if (Math.Abs(c - Math.Round(c)) < 0.1 && Math.Abs(r - Math.Round(r)) < 0.1) all.Add(((int)Math.Round(r), (int)Math.Round(c)));
        }
        int r0 = all.Min(t => t.R), r1 = all.Max(t => t.R), c0 = all.Min(t => t.C), c1 = all.Max(t => t.C);
        var grid = new Grid(r1 - r0 + 1, c1 - c0 + 1, x0 + (c0 - 0.5) * px, y0 + (r0 - 0.5) * py, px, py);
        // Basta para ajustar a malha; BoardReader ainda exige que a maioria das casas seja reconhecida uma a uma.
        if (all.Count < 0.25 * grid.Rows * grid.Cols)
            throw new NotFoundException($"Só {all.Count} de {grid.Rows * grid.Cols} casas têm aparência conhecida; a grade não é confiável.");
        return grid;
    }

    /// <summary>Lados em que o tabuleiro pode continuar para fora da área visível.</summary>
    public static List<string> CroppedSides(Mat bgr, Grid g)
    {
        var sides = new List<string>();
        void Check(string name, double x, double y, double w, double h)
        {
            var r = new Rect((int)Math.Round(x), (int)Math.Round(y), Math.Max(2, (int)Math.Round(w)), Math.Max(2, (int)Math.Round(h)));
            if (r.X < 0 || r.Y < 0 || r.Right > bgr.Width || r.Bottom > bgr.Height) { sides.Add(name); return; }
            // Fora do tabuleiro só há o fundo liso (ou sua sombra). Uma casa cortada mostraria 198, 220, 255 ou a borda 128.
            using var strip = new Mat(bgr, r);
            var ok = 0;
            int rows = strip.Rows, cols = strip.Cols;
            for (var yy = 0; yy < rows; yy++)
                for (var xx = 0; xx < cols; xx++)
                {
                    var p = strip.At<Vec3b>(yy, xx);
                    if (Math.Abs(p.Item0 - p.Item1) <= 2 && Math.Abs(p.Item1 - p.Item2) <= 2 && p.Item0 is >= 70 and <= Background + 1 and not (> 122 and < 154)) ok++;
                }
            if (ok < 0.6 * rows * cols) sides.Add(name);
        }
        double p = g.PitchX, d = 0.12 * p, t = 0.16 * p;
        Check("esquerda", g.Left - d - t, g.Top, t, g.Bottom - g.Top);
        Check("direita", g.Right + d, g.Top, t, g.Bottom - g.Top);
        Check("cima", g.Left, g.Top - d - t, g.Right - g.Left, t);
        Check("baixo", g.Left, g.Bottom + d, g.Right - g.Left, t);
        return sides;
    }

    /// <summary>Miolos quadrados de cor lisa; o símbolo no meio não impede, pois não encosta na borda.</summary>
    private static List<Blob> Faces(Mat bgr, int low, int high)
    {
        using var mask = new Mat();
        Cv2.InRange(bgr, Scalar.All(low), Scalar.All(high), mask);
        using var kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(3, 3));
        Cv2.MorphologyEx(mask, mask, MorphTypes.Open, kernel); // remove as linhas de suavização entre as casas
        using Mat labels = new(), stats = new(), centers = new();
        var n = Cv2.ConnectedComponentsWithStats(mask, labels, stats, centers, PixelConnectivity.Connectivity4);
        var found = new List<Blob>();
        for (var i = 1; i < n; i++)
        {
            int x = stats.At<int>(i, 0), y = stats.At<int>(i, 1), w = stats.At<int>(i, 2), h = stats.At<int>(i, 3), a = stats.At<int>(i, 4);
            if (w < 8 || h < 8 || w > 260 || Math.Abs(w - h) > Math.Max(2, 0.1 * w) || a < 0.45 * w * h) continue;
            found.Add(new Blob(x + w / 2.0, y + h / 2.0, (w + h) / 2.0));
        }
        return found;
    }

    private static double Pitch(List<Blob> blobs)
    {
        var gaps = new List<double>();
        foreach (var a in blobs)
        {
            var best = double.MaxValue;
            foreach (var b in blobs)
                if (Math.Abs(a.Y - b.Y) < 0.2 * a.Size && b.X - a.X > 0.9 * a.Size) best = Math.Min(best, b.X - a.X);
            if (best < 1.6 * a.Size) gaps.Add(best);
        }
        if (gaps.Count < 2) throw new NotFoundException("Nenhuma fileira de casas foi encontrada.");
        gaps.Sort();
        return gaps[gaps.Count / 2];
    }

    private static List<(int Row, int Col, Blob Blob)> Largest(List<Blob> blobs, double pitch)
    {
        var left = new HashSet<int>(Enumerable.Range(0, blobs.Count));
        List<(int, int, Blob)> best = [];
        while (left.Count > best.Count)
        {
            var start = left.First();
            left.Remove(start);
            var part = new List<(int Row, int Col, Blob Blob)> { (0, 0, blobs[start]) };
            for (var i = 0; i < part.Count; i++)
            {
                var (r, c, a) = part[i];
                foreach (var j in left.ToArray())
                {
                    double dx = (blobs[j].X - a.X) / pitch, dy = (blobs[j].Y - a.Y) / pitch;
                    int ix = (int)Math.Round(dx), iy = (int)Math.Round(dy);
                    if (Math.Abs(ix) + Math.Abs(iy) is < 1 or > 2 || Math.Abs(dx - ix) > 0.12 || Math.Abs(dy - iy) > 0.12) continue;
                    left.Remove(j);
                    part.Add((r + iy, c + ix, blobs[j]));
                }
            }
            if (part.Count > best.Count) best = part;
        }
        return best;
    }

    private static (double Start, double Step) Fit(IEnumerable<(double I, double V)> points)
    {
        var p = points.ToArray();
        double mi = p.Average(t => t.I), mv = p.Average(t => t.V);
        var step = p.Sum(t => (t.I - mi) * (t.V - mv)) / p.Sum(t => (t.I - mi) * (t.I - mi));
        return (mv - step * mi, step);
    }
}
