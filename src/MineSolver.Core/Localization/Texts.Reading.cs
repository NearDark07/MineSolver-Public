namespace MineSolver.Core;

/// <summary>Leitura da tela e análise lógica.</summary>
public static partial class Texts
{
    // ------------------------------------------------------------ análise

    public static string Contradiction(string why) => T($"Contradição: {why}", $"Contradiction: {why}");
    public static string NoClosedCells => T("Não há casas fechadas.", "There are no closed cells.");
    public static string MinesToFlag(int n) => T(Count(n, "mina comprovada para marcar", "minas comprovadas para marcar"), Count(n, "proven mine to flag", "proven mines to flag")) + ".";
    public static string MinesToDetonate(int n) => T(Count(n, "mina comprovada para detonar", "minas comprovadas para detonar"), Count(n, "proven mine to detonate", "proven mines to detonate")) + ".";
    public static string SafeMoves(int n) => T(Count(n, "jogada garantida", "jogadas garantidas"), Count(n, "guaranteed move", "guaranteed moves")) + ".";
    public static string FlagOnSafeCell => T("Há bandeira em casa comprovadamente segura.", "There is a flag on a cell proven safe.");
    public static string NoSafeMove => T("Nenhuma jogada garantida. O MineSolver não adivinha.", "No guaranteed move. MineSolver does not guess.");
    public static string TreasureProven(string cells) => T($"Tesouro comprovado em {cells}. ", $"Treasure proven at {cells}. ");
    public static string CandidatesNoneProven(int n) => T($"{n} casas candidatas ao tesouro e nenhuma comprovada. O MineSolver não adivinha.", $"{n} candidate treasure cells, none proven. MineSolver does not guess.");

    public static string SolverLimit(int incomplete, int regions) => T($"Limite de cálculo atingido em {incomplete} de {regions} regiões. Só as deduções comprovadas foram mantidas.",
        $"Calculation limit reached in {incomplete} of {regions} regions. Only proven deductions were kept.");
    public static string SolverDone => T("Análise completa.", "Analysis complete.");
    public static string NumberNeedsMore(int number, int cells) => T($"O número {number} exige mais minas do que as {cells} casas possíveis ao redor.",
        $"Number {number} requires more mines than the {cells} possible cells around it.");
    public static string SafeAndMine => T("Os números exigem que a mesma casa seja segura e mina.", "The numbers require the same cell to be both safe and a mine.");
    public static string IncompatibleNumbers => T("Há números incompatíveis entre si.", "Some numbers are incompatible with each other.");
    public static string NoDistribution => T("Nenhuma distribuição de minas satisfaz estes números.", "No mine layout satisfies these numbers.");
    public static string IncompatibleTotal(int total) => T($"Os números não são compatíveis com o total de {total} minas.", $"The numbers are not compatible with a total of {total} mines.");

    // ------------------------------------------------------------ total de minas

    public static string TotalDetonation => T("a Detonação não mostra o total de minas; não usado", "Detonation does not show the mine total; not used");
    public static string TotalBlocked => T("há posições X; total de minas não usado", "there are X positions; mine total not used");
    public static string TotalNoCounter => T("contador não reconhecido; total de minas não usado", "counter not recognized; mine total not used");
    public static string TotalUnknownCells(int n) => T($"{n} casas não reconhecidas; total de minas não usado", $"{n} unrecognized cells; mine total not used");
    public static string TotalMismatch => T("o contador não combina com o visto antes; total de minas não usado", "the counter does not match what was seen before; mine total not used");
    public static string TotalNotSeenBefore => T("já há bandeiras ou minas detonadas e o total não foi visto antes delas nesta partida; não usado",
        "there are already flags or detonated mines and the total was not seen before them in this game; not used");
    public static string TotalMines(int total) => T($"{total} minas", $"{total} mines");
    public static string TotalFromCounter(int counter, int flags) => T($" ({counter} no contador + {Count(flags, "bandeira", "bandeiras")})", $" ({counter} on the counter + {Count(flags, "flag", "flags")})");
    public static string CounterLate => T(" (o contador ainda está atrasado)", " (the counter is still lagging)");

    // ------------------------------------------------------------ tabuleiro

    public static string Cropped(string sides) => T($"O tabuleiro pode continuar fora da área visível ({sides}).", $"The board may extend beyond the visible area ({sides}).");
    public static string SideLeft => T("esquerda", "left");
    public static string SideRight => T("direita", "right");
    public static string SideTop => T("cima", "top");
    public static string SideBottom => T("baixo", "bottom");
    public static string TooFewRead(int known, int total) => T($"Só {known} de {total} casas foram reconhecidas; a leitura não é confiável.", $"Only {known} of {total} cells were recognized; the reading is not reliable.");
    public static string UnreadWarning(int n) => T(Count(n, "casa não reconhecida", "casas não reconhecidas"), Count(n, "unrecognized cell", "unrecognized cells"));
    public static string UnverifiedWarning(string numbers) => T($"números ainda não validados com captura real: {numbers}", $"numbers not yet validated against a real capture: {numbers}");

    public static string BoardNotFound => T("Tabuleiro não encontrado. O jogo pode estar em um menu, com propaganda, pausado ou com outro tema.",
        "Board not found. The game may be in a menu, showing an ad, paused or using another theme.");
    public static string NoRegularCells => T("Nenhum conjunto regular de casas foi encontrado.", "No regular set of cells was found.");
    public static string BoardTooSmall => T("Tabuleiro com menos de duas linhas ou colunas visíveis.", "Fewer than two rows or columns of the board are visible.");
    public static string NotSquareGrid => T("As casas encontradas não formam uma grade quadrada.", "The cells found do not form a square grid.");
    public static string UnreliableGrid(int found, int total) => T($"Só {found} de {total} casas têm aparência conhecida; a grade não é confiável.", $"Only {found} of {total} cells look familiar; the grid is not reliable.");
    public static string NoRowFound => T("Nenhuma fileira de casas foi encontrada.", "No row of cells was found.");

    // ------------------------------------------------------------ casas

    public static string CellOutside => T("casa fora da imagem", "cell outside the image");
    public static string UnknownBackground(double share) => T($"fundo não reconhecido ({share:P0})", $"background not recognized ({share:P0})");
    public static string UnevenBackground(double share) => T($"fundo irregular ({share:P0})", $"uneven background ({share:P0})");
    public static string MarkTooSmall(double share) => T($"marca pequena demais ({share:P0})", $"mark too small ({share:P0})");
    public static string SymbolSize => T("símbolo de tamanho inesperado", "symbol of unexpected size");
    public static string UnknownClosedSymbol(double flag, double question) => T($"símbolo desconhecido em casa fechada (bandeira {flag:F2}, ? {question:F2})", $"unknown symbol on a closed cell (flag {flag:F2}, ? {question:F2})");
    public static string NumberUnverified => T("número ainda não validado com captura real", "number not yet validated against a real capture");
    public static string UnknownColor(int shape, double score) => T($"cor desconhecida (forma mais próxima: {shape}, {score:F2})", $"unknown color (closest shape: {shape}, {score:F2})");
    public static string ShapeDisagrees(int color, double score, int shape, double best) => T($"a cor indica {color}, mas a forma não confirma ({score:F2}; mais próxima: {shape}, {best:F2})",
        $"the color suggests {color}, but the shape does not confirm it ({score:F2}; closest: {shape}, {best:F2})");
    public static string NoGlare => T("sem clarão", "no glare");
    public static string NoNumberUnderGlare => T("nenhum número sob o clarão", "no number under the glare");
    public static string UnknownColorUnderGlare => T("cor desconhecida sob o clarão", "unknown color under the glare");
    public static string UnderGlare => T("sob o clarão", "under the glare");
    public static string ShapeUnderGlare => T("forma não confirmada sob o clarão", "shape not confirmed under the glare");

    // ------------------------------------------------------------ contador e modo

    public static string CounterPanelHidden => T("painel do contador não visível", "counter panel not visible");
    public static string MineIconMissing => T("ícone de mina não encontrado", "mine icon not found");
    public static string MineIconMany => T("mais de um ícone de mina", "more than one mine icon");
    public static string CounterValue(int value) => T($"contador lido: {value}", $"counter read: {value}");
    public static string CounterBadSymbol => T("símbolo inesperado no contador (sinal de menos?)", "unexpected symbol in the counter (minus sign?)");
    public static string CounterDigit(int a, double sa, int b, double sb) => T($"dígito incerto ({a}: {sa:F2}, {b}: {sb:F2})", $"uncertain digit ({a}: {sa:F2}, {b}: {sb:F2})");
    public static string CounterTooLong => T("dígitos demais no contador", "too many digits in the counter");
    public static string CounterNoDigits => T("contador sem dígitos", "counter without digits");

    public static string BoxWithoutDrawing(string mode) => T($"há o quadro de {mode} na lateral, mas não há o desenho no meio do tabuleiro", $"the side panel shows the {mode} box, but there is no drawing in the middle of the board");
    public static string NoDrawingNoCounter => T("sem desenho no meio, mas o contador de minas não foi lido", "no drawing in the middle, but the mine counter was not read");
    public static string DrawingIncomplete => T("o desenho no meio do tabuleiro está incompleto", "the drawing in the middle of the board is incomplete");
    public static string DrawingNotSeen => T("o desenho no meio do tabuleiro não foi visto", "the drawing in the middle of the board was not seen");
    public static string DrawingUnknown(double score) => T($"o desenho no meio do tabuleiro não foi reconhecido ({score:F2})", $"the drawing in the middle of the board was not recognized ({score:F2})");
    public static string DrawingWithoutBox(string mode) => T($"o desenho indica {mode}, mas o quadro da lateral não foi lido", $"the drawing indicates {mode}, but the side box was not read");
    public static string DrawingDisagrees(string mode, string box) => T($"o desenho indica {mode} e o quadro da lateral, {box}", $"the drawing indicates {mode} and the side box indicates {box}");
}
