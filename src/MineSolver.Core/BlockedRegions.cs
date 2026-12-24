namespace MineSolver.Core;

/// <summary>Uma região contínua de posições não jogáveis e o maior retângulo que cabe nela.</summary>
/// <param name="Cells">Posições da região (linha * colunas + coluna).</param>
public sealed record BlockedRegion(IReadOnlySet<int> Cells, int Row, int Col, int Rows, int Cols);

/// <summary>Agrupa as posições X para a apresentação. Não supõe formato nem tamanho, e não participa da solução.</summary>
public static class BlockedRegions
{
    public static IReadOnlyList<BlockedRegion> Find(VisualBoard b)
    {
        var found = new List<BlockedRegion>();
        var seen = new bool[b.Cells.Count];
        for (var start = 0; start < seen.Length; start++)
        {
            if (seen[start] || !b.Cells[start].IsBlocked) continue;
            var cells = new HashSet<int> { start };
            var queue = new Queue<int>([start]);
            seen[start] = true;
            while (queue.TryDequeue(out var i))
            {
                int r = i / b.Cols, c = i % b.Cols;
                foreach (var (y, x) in new[] { (r - 1, c), (r + 1, c), (r, c - 1), (r, c + 1) })
                {
                    if (y < 0 || y >= b.Rows || x < 0 || x >= b.Cols || seen[y * b.Cols + x] || !b[y, x].IsBlocked) continue;
                    seen[y * b.Cols + x] = true;
                    cells.Add(y * b.Cols + x);
                    queue.Enqueue(y * b.Cols + x);
                }
            }
            found.Add(Fit(cells, b.Cols));
        }
        return found;
    }

    /// <summary>Retângulo em que o maior quadrado cabe; no empate, o de maior área.</summary>
    private static BlockedRegion Fit(HashSet<int> cells, int cols)
    {
        (int Side, int Area, int R, int C, int H, int W) best = default;
        foreach (var i in cells.Order())
        {
            int r = i / cols, c = i % cols, width = int.MaxValue;
            for (var h = 1; cells.Contains((r + h - 1) * cols + c); h++)
            {
                var w = 0;
                while (w < width && c + w < cols && cells.Contains((r + h - 1) * cols + c + w)) w++;
                width = w;
                if ((Math.Min(h, w), h * w).CompareTo((best.Side, best.Area)) > 0) best = (Math.Min(h, w), h * w, r, c, h, w);
            }
        }
        return new BlockedRegion(cells, best.R, best.C, best.H, best.W);
    }
}
