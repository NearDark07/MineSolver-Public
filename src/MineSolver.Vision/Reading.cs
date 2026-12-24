using MineSolver.Core;

namespace MineSolver.Vision;

/// <summary>Grade em pixels da imagem lida. Left/Top é o canto da casa (0,0); Pitch, a distância entre casas.</summary>
public sealed record Grid(int Rows, int Cols, double Left, double Top, double PitchX, double PitchY)
{
    public (double X, double Y, double W, double H) Cell(int r, int c) => (Left + c * PitchX, Top + r * PitchY, PitchX, PitchY);
    public double Right => Left + Cols * PitchX;
    public double Bottom => Top + Rows * PitchY;
}

/// <param name="Score">0 a 1: semelhança com o modelo (ou uniformidade do fundo, nas casas sem símbolo).</param>
/// <param name="Verified">false: número lido por desenho presumido, ainda sem captura real que o confirme.</param>
/// <param name="Note">Motivo da dúvida, ou vazio.</param>
public readonly record struct CellReading(VisualCell Cell, double Score, string Note = "", bool Verified = true);

/// <summary>Números da lateral nos desafios; o que não foi lido com segurança fica de fora.</summary>
/// <param name="Boxed">Número do quadro colorido: quanto falta para o objetivo do modo.</param>
/// <param name="Plain">Números brancos com ícone, de cima para baixo.</param>
/// <param name="BoxMode">Modo indicado pela cor do quadro, quando o número dele foi lido.</param>
public sealed record SideNumbers(int? Boxed, IReadOnlyList<int> Plain, GameMode? BoxMode = null)
{
    public static readonly SideNumbers None = new(null, []);
}

/// <summary>Resultado da leitura. Board é null quando a grade não pôde ser determinada com segurança.</summary>
public sealed record Reading(VisualBoard? Board, Grid? Grid, IReadOnlyList<CellReading> Cells, int? Counter, string CounterNote,
    string? Failure, IReadOnlyList<string> Warnings, TimeSpan Elapsed)
{
    public SideNumbers Side { get; init; } = SideNumbers.None;

    /// <summary>Modo reconhecido na tela, ou null se as provas não bastam (ver ModeNote).</summary>
    public GameMode? Mode { get; init; }
    public string ModeNote { get; init; } = "";

    /// <summary>Números presentes que ainda não foram conferidos com captura real.</summary>
    public int[] UnverifiedNumbers => [.. Cells.Where(c => !c.Verified).Select(c => c.Cell.Number).Distinct().Order()];
}
