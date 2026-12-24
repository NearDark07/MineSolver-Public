using MineSolver.Core;

namespace MineSolver.Core.Tests;

internal static class Generator
{
    /// <summary>Tabuleiro pequeno com minas e casas abertas ao acaso (nem sempre alcançável numa partida, mas consistente).</summary>
    public static (int?[] Numbers, bool[] Mines, int Rows, int Cols) Random(Random r, int maxRows, int maxCols)
    {
        int rows = r.Next(1, maxRows + 1), cols = r.Next(2, maxCols + 1), n = rows * cols;
        double density = 0.1 + r.NextDouble() * 0.45, open = 0.2 + r.NextDouble() * 0.6;
        var mines = Enumerable.Range(0, n).Select(_ => r.NextDouble() < density).ToArray();
        var numbers = Enumerable.Range(0, n).Select(i => !mines[i] && r.NextDouble() < open
            ? Solver.Neighbors(rows, cols, i).Count(j => mines[j]) : (int?)null).ToArray();
        return (numbers, mines, rows, cols);
    }

    public static bool[] Mines(Random r, int n, int count, IEnumerable<int> except)
    {
        var skip = except.ToHashSet();
        var mines = new bool[n];
        foreach (var i in Enumerable.Range(0, n).Where(i => !skip.Contains(i)).OrderBy(_ => r.Next()).Take(count)) mines[i] = true;
        return mines;
    }

    public static (VisualBoard Board, bool[] Mines) Board(Random r, int rows, int cols, int count, double open)
    {
        var mines = Mines(r, rows * cols, count, []);
        var cells = mines.Select((m, i) => !m && r.NextDouble() < open ? VisualCell.Open(Solver.Neighbors(rows, cols, i).Count(j => mines[j])) : VisualCell.Closed).ToArray();
        return (new VisualBoard(rows, cols, cells, count), mines);
    }
}
