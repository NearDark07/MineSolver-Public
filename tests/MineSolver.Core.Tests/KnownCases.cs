using MineSolver.Core;

namespace MineSolver.Core.Tests;

/// <summary>Casos escritos à mão. Esperado: s segura, m mina, - indeterminada, espaço reservado '.' para casa aberta.</summary>
public class KnownCases
{
    private static string Map(Analysis a) => string.Join('\n', Enumerable.Range(0, a.Board.Rows).Select(r => string.Concat(
        Enumerable.Range(0, a.Board.Cols).Select(c => a.Board[r, c].Content == Content.Open ? '.' : a.Verdict(r, c) switch
        { Verdict.Safe => 's', Verdict.Mine => 'm', _ => '-' }))));

    private static Analysis Run(string board, int? counter = null) => Analyzer.Analyze(VisualBoard.Parse(board, counter));

    [Theory]
    [InlineData("1#", ".m")]                       // única casa possível
    [InlineData("111\n1##\n1##", "...\n.ms\n.s-")] // o 1 do canto só encosta em (1,1); isso libera as vizinhas
    [InlineData("0#\n##", ".s\nss")]
    [InlineData("###\n121\n000", "msm\n...\n...")] // padrão 1-2-1
    [InlineData("####\n1221\n0000", "smms\n....\n....")] // padrão 1-2-2-1
    [InlineData("1#\n1#", ".-\n.-")]               // 50/50
    public void Patterns(string board, string expected) => Assert.Equal(expected, Map(Run(board)));

    [Fact]
    public void FullyClosedHasNoGuaranteedMove()
    {
        foreach (var (r, c, m) in new[] { (9, 9, 10), (16, 16, 40), (16, 30, 99) })
        {
            var b = new VisualBoard(r, c, Enumerable.Repeat(VisualCell.Closed, r * c).ToArray(), m);
            var a = Analyzer.Analyze(b);
            Assert.Equal(SolveStatus.Solved, a.Solution.Status);
            Assert.Empty(a.Suggestions);
            Assert.Contains("Nenhuma jogada garantida", a.Summary);
        }
    }

    [Fact]
    public void FiftyFiftyIsNotGuessed()
    {
        var a = Run("1#\n1#");
        Assert.Equal(0, a.Solution.Safe + a.Solution.Mines);
        Assert.Empty(a.Suggestions);
    }

    [Fact]
    public void TotalResolvesWhatNumbersCannot()
    {
        // Há exatamente uma mina na coluna 1; o total diz o que sobra para as colunas sem números.
        var free = "1###\n1###";
        var none = Run(free, 1);
        Assert.Equal(".-ss\n.-ss", Map(none));
        Assert.Equal(Proof.MineTotal, none.Solution.Proofs[2]);
        Assert.Equal(".-mm\n.-mm", Map(Run(free, 5)));
        Assert.Equal(".---\n.---", Map(Run(free, 3)));
        Assert.Equal(".---\n.---", Map(Run(free)));
    }

    [Theory]
    [InlineData("3#")]                  // mais minas do que casas
    [InlineData("1#0")]                 // exige e proíbe a mesma casa
    [InlineData("###\n181\n###")]       // 8 incompatível com os 1
    public void Contradictions(string board)
    {
        var a = Run(board);
        Assert.Equal(SolveStatus.Contradiction, a.Solution.Status);
        Assert.Equal(0, a.Solution.Safe + a.Solution.Mines);
        Assert.Empty(a.Suggestions);
        Assert.NotEmpty(a.Solution.Conflict);
    }

    [Fact]
    public void ImpossibleTotalIsContradiction()
    {
        Assert.Equal(SolveStatus.Contradiction, Run("1###", 4).Solution.Status);
        Assert.Equal(SolveStatus.Contradiction, Run("1###", 0).Solution.Status);
    }

    [Fact]
    public void WrongFlagIsNotProof()
    {
        // A bandeira está na casa segura do 1-2-1. O motor deve ignorá-la e apontar o erro.
        var a = Run("#F#\n121\n000");
        Assert.Equal("msm\n...\n...", Map(a));
        Assert.Contains(a.Suggestions, s => s is { Kind: ActionKind.RemoveFlag, Row: 0, Col: 1 });
        Assert.Equal(0, a.Opens); // não manda abrir por cima da bandeira
    }

    [Fact]
    public void FlagsAndQuestionsChangeNoConclusion()
    {
        var r = new Random(4);
        for (var i = 0; i < 300; i++)
        {
            var (numbers, _, rows, cols) = Generator.Random(r, 5, 5);
            var plain = numbers.Select(x => x is { } v ? VisualCell.Open(v) : VisualCell.Closed).ToArray();
            var marked = plain.Select(x => x.Content == Content.Open ? x : r.Next(3) switch { 0 => VisualCell.Flag, 1 => VisualCell.Question, _ => x }).ToArray();
            Assert.Equal(Analyzer.Analyze(new VisualBoard(rows, cols, plain)).Solution.Verdicts, Analyzer.Analyze(new VisualBoard(rows, cols, marked)).Solution.Verdicts);
        }
    }

    [Theory]
    [InlineData('U')]
    [InlineData('X')]
    public void UnknownAndBlockedAreNeverSuggestedNorAssumedSafe(char symbol)
    {
        var a = Run($"1#\n{symbol}#", 1);
        Assert.Null(a.TotalMines);
        Assert.Equal(0, a.Solution.Safe + a.Solution.Mines);
        var forced = Run($"0{symbol}");
        Assert.Empty(forced.Suggestions);
    }

    [Fact]
    public void TotalIsCounterPlusFlags() => Assert.Equal(3, Run("F#\nF#", 1).TotalMines);

    [Fact]
    public void LimitKeepsOnlyProvenDeductions()
    {
        var full = Analyzer.Analyze(Generator.Board(new Random(2), 16, 30, 99, 0.45).Board);
        var cut = Analyzer.Analyze(Generator.Board(new Random(2), 16, 30, 99, 0.45).Board, new SolverLimits(MaxTransitions: 1));
        Assert.Equal(SolveStatus.Incomplete, cut.Solution.Status);
        Assert.Contains("Limite de cálculo", cut.Summary);
        Assert.True(cut.Solution.IncompleteRegions > 0);
        for (var i = 0; i < cut.Solution.Verdicts.Length; i++)
            if (cut.Solution.Verdicts[i] != Verdict.Undetermined) Assert.Equal(full.Solution.Verdicts[i], cut.Solution.Verdicts[i]);
    }
}
