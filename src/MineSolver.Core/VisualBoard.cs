namespace MineSolver.Core;

/// <summary>O que foi reconhecido na casa. Unknown = reconhecimento falhou ou incerto (não é o mesmo que X).</summary>
/// Detonated = mina já explodida, visível no tabuleiro: é uma mina conhecida.
/// Treasure = baú já encontrado: casa sem mina e sem número, cercada de minas (regra do modo).
public enum Content : byte { Unknown, Closed, Flag, Question, Open, Detonated, Treasure }

/// <summary>
/// A posição aceita jogadas? Blocked representa X: o desenho no meio dos desafios. Não é casa, não recebe clique e
/// não contém mina.
/// </summary>
public enum Playability : byte { Playable, Blocked }

/// <summary>Estado VISUAL de uma casa: só o que se vê, sem conclusão matemática.</summary>
/// <param name="Number">0 a 8 quando Content é Open; nos demais casos, 0 sem significado.</param>
public readonly record struct VisualCell(Content Content, int Number = 0, Playability Playability = Playability.Playable)
{
    public static VisualCell Open(int number) => new(Content.Open, number);
    public static readonly VisualCell Closed = new(Content.Closed), Flag = new(Content.Flag),
        Question = new(Content.Question), Unknown = new(Content.Unknown), Detonated = new(Content.Detonated), Chest = new(Content.Treasure), X = new(Content.Unknown, 0, Playability.Blocked);

    public bool IsBlocked => Playability == Playability.Blocked;
}

/// <summary>Tabuleiro como foi visto.</summary>
/// <param name="MineCounter">Valor do contador do jogo (minas menos bandeiras), ou null se não for confiável.</param>
public sealed class VisualBoard(int rows, int cols, VisualCell[] cells, int? mineCounter = null)
{
    public int Rows { get; } = rows > 0 ? rows : throw new ArgumentOutOfRangeException(nameof(rows));
    public int Cols { get; } = cols > 0 ? cols : throw new ArgumentOutOfRangeException(nameof(cols));
    public int? MineCounter { get; } = mineCounter;
    public IReadOnlyList<VisualCell> Cells { get; } = cells.Length == rows * cols ? cells : throw new ArgumentException("quantidade de casas incompatível");
    public VisualCell this[int r, int c] => Cells[r * Cols + c];
    public int Count(Content content) => Cells.Count(x => x.Content == content && !x.IsBlocked);

    /// <summary>Notação: # fechada, F bandeira, ? interrogação, . ou 0 vazia, 1-8, * mina detonada, T baú aberto, U desconhecida, X não jogável.</summary>
    public static VisualBoard Parse(string text, int? mineCounter = null)
    {
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Any(l => l.Length != lines[0].Length)) throw new FormatException("linhas de tamanhos diferentes");
        return new VisualBoard(lines.Length, lines[0].Length, lines.SelectMany(l => l).Select(ch => ch switch
        {
            '#' => VisualCell.Closed, 'F' => VisualCell.Flag, '?' => VisualCell.Question,
            'U' => VisualCell.Unknown, 'X' => VisualCell.X, '*' => VisualCell.Detonated, 'T' => VisualCell.Chest, '.' => VisualCell.Open(0),
            >= '0' and <= '8' => VisualCell.Open(ch - '0'),
            _ => throw new FormatException($"símbolo inválido: {ch}"),
        }).ToArray(), mineCounter);
    }

    public override string ToString() => string.Join('\n', Enumerable.Range(0, Rows).Select(r => string.Concat(Enumerable.Range(0, Cols).Select(c =>
    {
        var x = this[r, c];
        return x.IsBlocked ? 'X' : x.Content switch
        {
            Content.Closed => '#', Content.Flag => 'F', Content.Question => '?', Content.Detonated => '*', Content.Treasure => 'T', Content.Open => x.Number == 0 ? '.' : (char)('0' + x.Number), _ => 'U',
        };
    }))));
}
