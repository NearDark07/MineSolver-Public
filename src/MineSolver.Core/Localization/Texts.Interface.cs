namespace MineSolver.Core;

/// <summary>Janela do aplicativo.</summary>
public static partial class Texts
{
    public static string LanguageHint => T("Idioma do MineSolver", "MineSolver language");
    public static string Arrange => T("Organizar janelas", "Arrange windows");
    public static string ArrangeHint => T("Coloca o jogo à esquerda e o MineSolver à direita, uma única vez", "Puts the game on the left and MineSolver on the right, once");
    public static string CaptureAndAnalyze => T("Capturar e analisar (F5)", "Capture and analyze (F5)");
    public static string DarkTheme => T("Tema escuro", "Dark theme");
    public static string Mode => T("Modo", "Mode");
    public static string Start => T("Iniciar automático", "Start automatic");
    public static string Step => T("Executar uma jogada", "Make one move");
    public static string Pause => T("Pausar", "Pause");
    public static string Continue => T("Continuar", "Continue");
    public static string End => T("Encerrar", "End");
    public static string FirstMove => T("Fazer a primeira jogada", "Make the first move");
    public static string FirstMoveHint => T("Com o tabuleiro todo fechado, abre uma casa qualquer. Desmarcada, o primeiro toque é seu.", "On an untouched board, opens any cell. Unchecked, the first move is yours.");
    public static string Continuous => T("Modo contínuo", "Continuous mode");
    public static string ContinuousHint => T("Depois de vencer uma partida comum, clica em “Novo Jogo” e segue. Desafios diários não são repetidos.", "After winning a normal game, clicks “New Game” and carries on. Daily challenges are not replayed.");
    public static string PlaceFlags => T("Marcar minas com bandeira", "Flag mines");
    public static string GuessTreasure => T("Chutar o tesouro (pode perder vida)", "Guess the treasure (may cost a life)");
    public static string GuessTreasureHint => T("Sem jogada garantida, abre a candidata com 3 minas comprovadas em linha mais uma na quina. Só na Caça ao Tesouro, com 2 vidas ou mais.", "With no guaranteed move, opens the candidate with 3 proven mines in a line plus one at the corner. Only in Treasure Hunt, with 2 lives or more.");
    public static string Race => T("Contra o relógio (chuta assim que identificar)", "Against the clock (guess as soon as identified)");
    public static string RaceHint => T("Abre a candidata no padrão do tesouro assim que ela aparece, antes das jogadas garantidas. Inclui o chute, mesmo com a outra caixa desmarcada. Só na Caça ao Tesouro, com 2 vidas ou mais.", "Opens the candidate matching the treasure pattern as soon as it appears, before the guaranteed moves. Includes guessing, even with the other box unchecked. Only in Treasure Hunt, with 2 lives or more.");
    public static string PlaceFlagsHint => T("Vale nos modos Normal e Clássico. Em Bandeiras a marcação é o próprio objetivo; nos demais modos, esta opção não tem efeito.", "Applies to the Normal and Classic modes. In Flags, flagging is the goal itself; in the other modes, this option has no effect.");
    public static string AllowProbableMoves => T("Permitir jogadas probabilísticas", "Allow probabilistic moves");
    public static string AllowProbableMovesHint => T("Sem jogada garantida, faz a mais favorável pela probabilidade, uma por vez. Pode causar erros e derrotas. Nos desafios com corações, nunca arrisca a última vida; na Detonação, só age com toques de sobra e usa-os antes para obter informação.",
        "With no guaranteed move, makes the most favorable one by probability, one at a time. It can cause mistakes and defeats. In challenges with hearts, it never risks the last life; in Detonation, it only acts with spare taps, using them first to gain information.");
    public static string Keys => T("F1 inicia · F2/F8 interrompem", "F1 starts · F2/F8 stop");
    public static string KeysHint => T("F1: inicia ou continua, com o Microsoft Minesweeper em primeiro plano.\nF2 ou F8: interrompe na hora, em qualquer janela.\nF5: captura e analisa, com o MineSolver em primeiro plano.",
        "F1: starts or continues, with Microsoft Minesweeper in front.\nF2 or F8: stops immediately, from any window.\nF5: captures and analyzes, with MineSolver in front.");

    public static string Idle => T("Automação parada", "Automation stopped");
    public static string Running => T("Automação em andamento…", "Automation running…");
    public static string RunningOne => T("Executando uma jogada…", "Making one move…");
    public static string GameWon => T("Partida concluída", "Game completed");
    public static string GameLost => T("Partida perdida", "Game lost");
    public static string StepConfirmed => T("Jogada confirmada", "Move confirmed");
    public static string ChooseMode => T("Escolha o modo", "Select the mode");
    public static string StepNotFinished => T("Jogada não concluída", "Move not completed");
    public static string Paused => T("Automação pausada", "Automation paused");
    public static string EndedSummary => T("Encerrada pelo usuário.", "Ended by the user.");
    public static string MovesMade(int n) => T(Count(n, "jogada feita", "jogadas feitas"), Count(n, "move made", "moves made")) + ".";
    public static string CaptureKept => T("A captura foi preservada.", "The capture was kept.");
    public static string CaptureNotKept => T("Não foi possível gravar a captura desta tela.", "The capture of this screen could not be saved.");
    public static string Ready => T("Pronto.", "Ready.");
    public static string KnownMines(int known, int marked) => marked == 0
        ? T($"Minas comprovadas nesta partida, sem marcar no jogo: {known}.", $"Mines proven in this game, not flagged in the game: {known}.")
        : marked == known ? T($"Minas comprovadas nesta partida: {known}, todas marcadas no jogo.", $"Mines proven in this game: {known}, all flagged in the game.")
        : T($"Minas comprovadas nesta partida: {known} ({marked} marcadas no jogo).", $"Mines proven in this game: {known} ({marked} flagged in the game).");
    public static string IConfirmed(IReadOnlyList<int> numbers) => T($"Conferi no jogo: {(numbers.Count == 1 ? $"todo {numbers[0]} está correto" : $"os números {string.Join(", ", numbers)} estão corretos")}",
        $"Checked in the game: {(numbers.Count == 1 ? $"every {numbers[0]} is correct" : $"numbers {string.Join(", ", numbers)} are correct")}");
    public static string ConfirmedUntilClose(string why) => T($"Confirmado só até fechar o aplicativo: {why}", $"Confirmed only until the application is closed: {why}");
    public static string ConfirmedNotCaptured => T("Número confirmado. Não foi possível gravar a captura desta tela.", "Number confirmed. The capture of this screen could not be saved.");
    public static string Arranging => T("Organizando as janelas…", "Arranging the windows…");
    public static string Arranged => T("Janelas organizadas. Você pode movê-las à vontade; elas não serão reposicionadas sozinhas.", "Windows arranged. Move them as you like; they will not be repositioned on their own.");
    public static string CaptureSaved(string path) => T($"Captura salva em {path}", $"Capture saved to {path}");
    public static string CaptureNotSaved(string why) => T($"Não foi possível salvar a captura: {why}", $"The capture could not be saved: {why}");
    public static string ImageFilter => T("Imagens|*.png;*.bmp;*.jpg", "Images|*.png;*.bmp;*.jpg");
    public static string OpenCaptureTitle => T("Abrir captura do jogo", "Open a game capture");

    public static string HintNormal => T("Partida comum.", "Normal game.");
    public static string HintClassic => T("Abre só casas seguras; minas nunca são clicadas.", "Opens safe cells only; mines are never clicked.");
    public static string HintFlags => T("Só marca minas comprovadas; não revela casas.", "Only flags proven mines; reveals no cells.");
    public static string HintDetonation => T("Clica de propósito só em minas comprovadas.", "Deliberately clicks proven mines only.");
    public static string HintTaps => T("Abre só casas seguras; nunca marca bandeiras.", "Opens safe cells only; never places flags.");
    public static string HintTreasure => T("Abre casas seguras; o tesouro, só quando comprovado.", "Opens safe cells; the treasure only when proven.");
    public static string HintProbable => T("Garantidas primeiro; sem elas, arrisca pela probabilidade.", "Guaranteed moves first; without them, risks the most probable one.");
    public static string HintAutomatic => T("O modo é reconhecido na tela antes de jogar.", "The mode is recognized on screen before playing.");
    public static string Recognised(string mode, string hint) => T($"Reconhecido: {mode}. {hint}", $"Recognized: {mode}. {hint}");

    public static string Diagnostics => T("Diagnóstico e capturas", "Diagnostics and captures");
    public static string Detect => T("Detectar jogo", "Detect game");
    public static string Capture => T("Capturar", "Capture");
    public static string Analyze => T("Analisar", "Analyze");
    public static string OpenImage => T("Abrir imagem…", "Open image…");
    public static string SaveCapture => T("Salvar captura", "Save capture");
    public static string SideBySideView => T("Lado a lado", "Side by side");
    public static string OnlyReal => T("Só o real", "Real only");
    public static string OnlyRead => T("Só o interpretado", "Interpreted only");

    public static string Welcome => T("Abra uma partida no Microsoft Minesweeper, revele uma casa e clique em “Organizar janelas”.", "Open a game in Microsoft Minesweeper, reveal a cell and click “Arrange windows”.");
    public static string RealBoard => T("Tabuleiro real", "Real board");
    public static string RealBoardFrom(string origin) => T($"Tabuleiro real: {origin}", $"Real board: {origin}");
    public static string ReadBoard => T("Tabuleiro interpretado", "Interpreted board");
    public static string SafeCells => T("Seguras", "Safe");
    public static string Mines => T("Minas", "Mines");
    public static string Unrecognised => T("Não reconhecidas", "Unrecognized");
    public static string Conclusions => T("Conclusões", "Conclusions");
    public static string AwaitingAnalysis => T("aguardando análise", "awaiting analysis");
    public static string ImageReady(int width, int height) => T($"Imagem de {width}x{height} pronta para análise.", $"{width}x{height} image ready for analysis.");

    public static string UnknownModeBanner => T("modo não reconhecido", "mode not recognized");
    public static string UnreadBoardBanner => T("tabuleiro não interpretado", "board not interpreted");
    public static string UnknownModeSummary(string note) => T($"Não reconheci o modo desta partida: {note}. Escolha o modo na lista.", $"The mode of this game was not recognized: {note}. Select the mode from the list.");
    public static string WaitingForMode => T("Aguardando a escolha do modo.", "Waiting for a mode to be selected.");
    public static string CannotRead => T("Não foi possível interpretar esta imagem.", "This image could not be interpreted.");
    public static string BannerFlags(int n) => T(n == 1 ? "mina para marcar" : "minas para marcar", n == 1 ? "mine to flag" : "mines to flag");
    public static string BannerDetonate(int n) => T(n == 1 ? "mina para detonar" : "minas para detonar", n == 1 ? "mine to detonate" : "mines to detonate");
    public static string BannerSafe(int n) => T(n == 1 ? "jogada garantida" : "jogadas garantidas", n == 1 ? "guaranteed move" : "guaranteed moves");
    public static string BannerContradiction => T("contradição encontrada", "contradiction found");
    public static string BannerTreasure(int n) => T(n == 1 ? "tesouro comprovado" : "tesouros comprovados", n == 1 ? "proven treasure" : "proven treasures");
    public static string BannerCandidates => T("casas candidatas ao tesouro", "candidate treasure cells");
    public static string BannerWon => T("partida concluída", "game completed");

    private static string Or(int? value) => value?.ToString() ?? T("não lido", "not read");
    public static string SideDetonation(int? mines, int? taps) => T($"Faltam detonar: {Or(mines)}   Toques: {Or(taps)}\n", $"Left to detonate: {Or(mines)}   Taps: {Or(taps)}\n");
    public static string SideFlags(int? left) => T($"Bandeiras que faltam: {Or(left)}\n", $"Flags left: {Or(left)}\n");
    public static string SideTaps(int? left) => T($"Toques que faltam: {Or(left)}\n", $"Taps left: {Or(left)}\n");
    public static string SideTreasure(int? left, int candidates, int before, bool complete) => T(
        $"Tesouros que faltam: {Or(left)}\nCandidatas ao tesouro: {candidates} (sem a regra do tesouro: {before}){(complete ? "" : ", cálculo interrompido pelo tempo")}\n",
        $"Treasures left: {Or(left)}\nTreasure candidates: {candidates} (without the treasure rule: {before}){(complete ? "" : ", calculation stopped by the time limit")}\n");
    public static string BoardSize(int rows, int cols) => T($"Tabuleiro: {rows} linhas x {cols} colunas\n", $"Board: {rows} rows x {cols} columns\n");
    public static string DrawingCells(int n) => T($"Casas do desenho (X), sem jogada: {n}\n", $"Drawing cells (X), not playable: {n}\n");
    public static string Detonated(int n) => T($"Minas detonadas: {n}\n", $"Detonated mines: {n}\n");
    public static string Facts(int mines, int closed, int flags, int questions, int unknown, string total) => T(
        $"Minas comprovadas: {mines}\nFechadas: {closed}   Bandeiras: {flags}   “?”: {questions}\nNão reconhecidas: {unknown}\nTotal: {total}",
        $"Proven mines: {mines}\nClosed: {closed}   Flags: {flags}   “?”: {questions}\nUnrecognized: {unknown}\nTotal: {total}");
    public static string Timing(double read, double solve) => T($"Leitura em {read:F0} ms, solução em {solve:F1} ms.", $"Read in {read:F0} ms, solved in {solve:F1} ms.");
    public static string RowOpen => T("Abrir", "Open");
    public static string RowDetonate => T("Detonar", "Detonate");
    public static string RowFlag => T("Mina em", "Mine at");
    public static string RowWrongFlag => T("Bandeira errada em", "Wrong flag at");
    public static string PossibleTreasure(string cell, bool guess) => T($"Possível tesouro {cell}{(guess ? "  ·  padrão de chute" : "")}", $"Possible treasure {cell}{(guess ? "  ·  guess pattern" : "")}");

    public static string ProofBasic => T("regra direta", "direct rule");
    public static string ProofSets => T("comparação de números", "number comparison");
    public static string ProofEnumeration => T("todas as combinações", "all combinations");
    public static string ProofTotal => T("total de minas", "mine total");
    public static string ProofTreasure => T("regra do tesouro", "treasure rule");

    public static string SeenChest => T("baú encontrado", "chest found");
    public static string SeenDetonated => T("mina detonada", "detonated mine");
    public static string SeenEmpty => T("vazia", "empty");
    public static string SeenNumber(int n) => T($"número {n}", $"number {n}");
    public static string SeenClosed => T("fechada", "closed");
    public static string SeenFlag => T("bandeira", "flag");
    public static string SeenQuestion => T("interrogação", "question mark");
    public static string SeenUnknown => T("não reconhecida", "not recognized");
    public static string VerdictSafe(string why) => T($" Conclusão: segura ({why}).", $" Conclusion: safe ({why}).");
    public static string VerdictMine(string why) => T($" Conclusão: mina ({why}).", $" Conclusion: mine ({why}).");
    public static string VerdictOpen => T(" Conclusão: indeterminada.", " Conclusion: undetermined.");
    public static string CellDetails(int row, int col, string seen, double score, string verdict, string note) => T(
        $"Linha {row}, coluna {col}: {seen}, semelhança {score:P0}.{verdict}{(note == "" ? "" : $" Observação: {note}.")}",
        $"Row {row}, column {col}: {seen}, similarity {score:P0}.{verdict}{(note == "" ? "" : $" Note: {note}.")}");
}
