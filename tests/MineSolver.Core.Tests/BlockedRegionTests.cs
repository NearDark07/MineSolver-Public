using MineSolver.Core;

namespace MineSolver.Core.Tests;

/// <summary>Agrupamento das posições X para o símbolo do modo: qualquer formato e tamanho.</summary>
public class BlockedRegionTests
{
    private static IReadOnlyList<BlockedRegion> Find(string board) => BlockedRegions.Find(VisualBoard.Parse(board));

    [Theory]
    [InlineData("######\n#XXXX#\n#XXXX#\n#XXXX#\n#XXXX#\n######", 1, 1, 4, 4)]
    [InlineData("#######\n#XXXXX#\n#XXXXX#\n#XXXXX#\n#######", 1, 1, 3, 5)]
    [InlineData("XX\nXX\nXX", 0, 0, 3, 2)]
    [InlineData("###\n#X#\n###", 1, 1, 1, 1)]
    public void ARectangleIsUsedWhole(string board, int row, int col, int rows, int cols)
    {
        var r = Assert.Single(Find(board));
        Assert.Equal((row, col, rows, cols), (r.Row, r.Col, r.Rows, r.Cols));
        Assert.Equal(rows * cols, r.Cells.Count);
    }

    /// <summary>Em um L, o símbolo fica no maior quadrado, e não no meio do contorno (que cairia fora da região).</summary>
    [Fact]
    public void AnIrregularRegionKeepsTheSymbolInside()
    {
        var b = VisualBoard.Parse("XX######\nXX######\nXX######\nXXXXX###\nXXXXX###\nXXXXX###");
        var r = Assert.Single(BlockedRegions.Find(b));
        Assert.Equal((3, 5), (r.Rows, r.Cols));
        for (var y = r.Row; y < r.Row + r.Rows; y++) for (var x = r.Col; x < r.Col + r.Cols; x++) Assert.True(b[y, x].IsBlocked);
        Assert.Equal(21, r.Cells.Count);
    }

    [Fact]
    public void SeparateRegionsAreSeparate()
    {
        var found = Find("XX#XXX\nXX#XXX\n###XXX\nX#####");
        Assert.Equal([4, 9, 1], found.Select(r => r.Cells.Count));
    }

    [Fact]
    public void ABoardWithoutBlockedCellsHasNoRegion() => Assert.Empty(Find("###\n#1#\n#U#"));
}
