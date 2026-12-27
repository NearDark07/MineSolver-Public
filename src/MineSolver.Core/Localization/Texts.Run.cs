namespace MineSolver.Core;

/// <summary>Automação, cliques, captura e motivos de interrupção.</summary>
public static partial class Texts
{
    public static string InterruptedByUser => T("Interrompido pelo usuário.", "Interrupted by the user.");
    public static string PausedByUser => T("Pausado pelo usuário.", "Paused by the user.");
    public static string EndedByUser => T("Automação encerrada pelo usuário.", "Automation ended by the user.");
    public static string StoppedByKey(string key) => T($"Interrompido pela tecla {key}.", $"Interrupted by the {key} key.");
    public static string AppClosed => T("Aplicativo fechado.", "Application closed.");
    public static string Interrupted => T("interrompido", "interrupted");
    public static string AlreadyRunning => T("A automação já está em andamento.", "Automation is already running.");
    public static string OtherInstanceRunning => T("Outra automação do MineSolver já está em andamento.", "Another MineSolver automation is already running.");
    public static string F8Taken => T("A tecla F8 está em uso por outro programa. Sem ela, a automação não é iniciada.", "The F8 key is in use by another program. Without it, automation does not start.");
    public static string UnexpectedError(string why) => T($"Falha inesperada: {why}", $"Unexpected failure: {why}");

    public static string GamesWon(int n) => T($"Partidas vencidas nesta execução: {n}.", $"Games won in this run: {n}.");
    public static string PendingClick(string cell) => T($"O clique em {cell} já havia sido enviado e não foi conferido.", $"The click on {cell} had already been sent and was not checked.");
    public static string Guesses(string list) => T($"Chutes (sem garantia): {list}.", $"Guesses (not guaranteed): {list}.");
    public static string GuessFoundChest => T("achou o baú", "found the chest");
    public static string GuessWasMine => T("era mina (perdeu 1 vida)", "was a mine (lost 1 life)");
    public static string GuessNoChest => T("não era o baú", "was not the chest");
    public static string GuessUnread => T("sem leitura", "not read");

    public static string DailyNotRepeatable => T("O Microsoft Minesweeper não oferece repetir um desafio diário: escolha o próximo no jogo.",
        "Microsoft Minesweeper does not offer to replay a daily challenge: pick the next one in the game.");
    public static string GameFinished => T("Partida concluída.", "Game completed.");
    public static string WaitingNewGameScreen => T("Modo contínuo: aguardando a tela de nova partida…", "Continuous mode: waiting for the new game screen…");
    public static string WaitingNewBoard => T("Modo contínuo: aguardando o tabuleiro novo…", "Continuous mode: waiting for the new board…");
    public static string NoNewGameScreen(int seconds) => T($"Não reconheci a tela de nova partida em {seconds} s (pode haver uma propaganda ou um aviso na frente). Nada foi clicado. Deixe o jogo à vista e clique em Continuar.",
        $"The new game screen was not recognized within {seconds} s (an ad or a notice may be in front). Nothing was clicked. Keep the game visible and click Continue.");
    public static string NoNewBoard(int seconds) => T($"Cliquei em “Novo Jogo”, mas o tabuleiro novo não apareceu em {seconds} s (pode haver uma propaganda na frente). Nada mais foi clicado. Quando o tabuleiro aparecer, clique em Continuar.",
        $"“New Game” was clicked, but the new board did not appear within {seconds} s (an ad may be in front). Nothing else was clicked. When the board appears, click Continue.");

    public static string Capturing => T("Capturando e lendo o tabuleiro…", "Capturing and reading the board…");
    public static string BoardMissing => T("Tabuleiro não encontrado.", "Board not found.");
    public static string Won => T("Partida concluída: todas as casas seguras foram abertas.", "Game completed: every safe cell was opened.");
    public static string WonLastCell => T("Partida concluída: era a última casa segura.", "Game completed: that was the last safe cell.");
    public static string ObjectiveMet => T("Objetivo do desafio cumprido.", "Challenge goal reached.");
    public static string ObjectiveAlreadyMet => T("Objetivo do desafio já cumprido.", "Challenge goal already reached.");
    public static string TreasureFound => T("Tesouro encontrado: desafio cumprido.", "Treasure found: challenge completed.");
    public static string TreasureOpened => T("Tesouro comprovado aberto: desafio cumprido.", "Proven treasure opened: challenge completed.");
    public static string AllTreasuresFound => T("Todos os tesouros já foram encontrados.", "All treasures have already been found.");
    public static string AlreadyFinished => T("A partida já está concluída.", "The game is already over.");
    public static string MoveConfirmed(string cell, string summary) => T($"Jogada {cell} confirmada. {summary}", $"Move {cell} confirmed. {summary}");
    public static string MoveBlocked => T("Uma jogada fora das regras do modo foi bloqueada antes do clique.", "A move outside the mode rules was blocked before the click.");
    public static string Guessing(string cell) => T($"Chutando {cell}…", $"Guessing {cell}…");
    public static string Flagging(string cell) => T($"Marcando {cell}…", $"Flagging {cell}…");
    public static string Detonating(string cell) => T($"Detonando {cell}…", $"Detonating {cell}…");
    public static string Opening(string cell) => T($"Abrindo {cell}…", $"Opening {cell}…");
    public static string BoardObscured => T("o tabuleiro ficou encoberto", "the board became covered");
    public static string BoardChangedOtherwise => T("o tabuleiro mudou por outro motivo", "the board changed for another reason");
    public static string Unreadable(string cell) => T($"{cell} ficou ilegível", $"{cell} became unreadable");
    public static string ChangedBeforeClick(string cell) => T($"{cell} mudou antes do clique", $"{cell} changed before the click");
    public static string NoReaction(string cell) => T($"{cell} não reagiu", $"{cell} did not react");
    public static string NotReadable(string cell) => T($"{cell} não ficou legível", $"{cell} did not become readable");
    public static string CascadeSlow(string cell) => T($"a revelação em {cell} demorou", $"the reveal at {cell} took too long");
    public static string ChangedWithoutPlaying => T("O tabuleiro mudou sem que a automação tivesse jogado.", "The board changed although the automation had not played.");

    public static string WrongModeRecognised(string found, string chosen) => T($"O tabuleiro foi reconhecido como {found}, mas o modo escolhido é {chosen}. Use “Automático” ou escolha {found}.",
        $"The board was recognized as {found}, but the selected mode is {chosen}. Use “Automatic” or select {found}.");
    public static string ModeNotRecognised(string note) => T($"Não reconheci o modo desta partida{(note == "" ? "" : $": {note}")}. Escolha o modo na lista e inicie de novo.",
        $"The mode of this game was not recognized{(note == "" ? "" : $": {note}")}. Select the mode from the list and start again.");
    public static string ChallengeAsNormal => T("Há um desenho no meio do tabuleiro: isto é um desafio. Escolha “Automático” ou o modo correspondente.",
        "There is a drawing in the middle of the board: this is a challenge. Select “Automatic” or the matching mode.");
    public static string AlreadyLost => T("Há mina detonada no tabuleiro: a partida já foi perdida.", "There is a detonated mine on the board: the game is already lost.");
    public static string UnknownCellsStop(int n) => T($"{n} {(n == 1 ? "casa não foi reconhecida" : "casas não foram reconhecidas")}. Confira o tabuleiro.",
        $"{n} {(n == 1 ? "cell was" : "cells were")} not recognized. Check the board.");
    public static string NewUnverified(string numbers) => T($"Surgiu um número ainda não validado: {numbers}. Confirme se a leitura está certa, ou continue sem usá-lo.",
        $"A number not yet validated appeared: {numbers}. Confirm that the reading is right, or continue without using it.");
    public static string OutOfTaps(int need, int taps) => T($"Faltam {need} minas e restam {taps} toques: não há mais como cumprir o desafio.", $"{need} mines left and {taps} taps remaining: the challenge can no longer be completed.");
    public static string ClosedBoard(bool optionOn) => T("Tabuleiro fechado. Abra a primeira casa no jogo e continue" + (optionOn ? "." : ", ou marque “Fazer a primeira jogada”."),
        "The board is untouched. Open the first cell in the game and continue" + (optionOn ? "." : ", or check “Make the first move”."));
    public static string NothingToDetonate => T("Nenhuma mina comprovada para detonar.", "No proven mine to detonate.");
    public static string NothingToFlag => T("Nenhuma mina comprovada para marcar.", "No proven mine to flag.");
    public static string GuessNeedsLives => T(" O padrão indica um chute, mas sem 2 vidas lidas ele não é feito: a partida poderia acabar.",
        " The pattern suggests a guess, but it is not made unless 2 lives are read: the game could end.");
    public static string AllowProbable => T(" Para arriscar pela probabilidade, marque “Permitir jogadas probabilísticas”.", " To risk moves by probability, check “Allow probabilistic moves”.");
    public static string AllowProbableTaps(int spare) => T($" Sobram {spare} toques além dos necessários: para usá-los em busca de informação, marque “Permitir jogadas probabilísticas”.",
        $" There are {spare} taps to spare: to use them to gain information, check “Allow probabilistic moves”.");
    public static string ProbableNeedsLives => T(" Uma jogada probabilística exige 2 vidas lidas na tela: a última nunca é arriscada.", " A probabilistic move requires 2 lives read on screen: the last one is never risked.");
    public static string ProbableNeedsTaps => T(" Sem ler os toques e as minas que faltam, nenhuma jogada probabilística é feita.", " Without reading the taps and the mines left, no probabilistic move is made.");
    public static string ProbableNeedsSpareTap => T(" Não há toque excedente: só minas comprovadas são detonadas.", " There is no spare tap: only proven mines are detonated.");
    public static string ProbableNeedsNumbers => T(" Há número não confirmado no tabuleiro; sem ele, as probabilidades não seriam confiáveis.", " There is an unconfirmed number on the board; without it, the probabilities would not be reliable.");
    public static string NoEstimate => T(" Não foi possível estimar as probabilidades dentro do limite de cálculo.", " The probabilities could not be estimated within the calculation limit.");
    public static string FlagsConflict => T(" As bandeiras já postas não combinam com os números: alguma está errada.", " The flags already placed do not match the numbers: at least one is wrong.");
    public static string Chance(double chance, bool exact) => T($"{(exact ? "" : "cerca de ")}{chance:P0} de mina", $"{(exact ? "" : "about ")}{chance:P0} mine chance");
    public static string PlayingLikely(string cell, double chance, bool exact) => T($"Jogada probabilística em {cell} ({Chance(chance, exact)})…", $"Probabilistic move at {cell} ({Chance(chance, exact)})…");
    public static string Exploring(string cell) => T($"Usando um toque que sobra em {cell}, casa segura…", $"Using a spare tap on {cell}, a safe cell…");
    public static string LikelyOpens(int n, int mines) => T($"Jogadas probabilísticas: {n}, das quais {mines} em mina.", $"Probabilistic moves: {n}, of which {mines} hit a mine.");
    public static string LikelyDetonations(int n, int safe) => T($"Detonações probabilísticas: {n}, das quais {safe} sem mina.", $"Probabilistic detonations: {n}, of which {safe} had no mine.");
    public static string LikelyFlags(int n) => T($"Bandeiras probabilísticas, sem garantia: {n}.", $"Probabilistic flags, not guaranteed: {n}.");
    public static string Explored(int n) => T($"Toques excedentes usados para obter informação: {n}.", $"Spare taps used to gain information: {n}.");
    public static string FlagsUnchecked(int n) => T($"Todas as bandeiras foram colocadas, {n} delas sem garantia. Confira no jogo se o desafio foi concluído.", $"All flags were placed, {n} of them not guaranteed. Check in the game whether the challenge was completed.");
    public static string LostByChance => T("A jogada probabilística abriu uma mina: a partida foi perdida.", "The probabilistic move opened a mine: the game was lost.");
    public static string MinesUnderQuestion => T("As minas comprovadas restantes estão em casas com “?”. Marque-as no jogo ou retire a marca.",
        "The remaining proven mines are on cells marked “?”. Flag them in the game or remove the mark.");
    public static string FlagOnSafeOnly => T("Não há outra jogada garantida. Há bandeira em casa segura; se quiser, remova-a no jogo e continue.",
        "There is no other guaranteed move. There is a flag on a safe cell; if you like, remove it in the game and continue.");
    public static string OpensUnderQuestion => T("As jogadas restantes estão em casas marcadas com “?”. Abra-as no jogo ou retire a marca.",
        "The remaining moves are on cells marked “?”. Open them in the game or remove the mark.");
    public static string TreasureChoose(int n) => T($"Nenhuma jogada garantida. {n} casas podem ter o tesouro: escolha no jogo e continue.", $"No guaranteed move. {n} cells may hold the treasure: choose one in the game and continue.");
    public static string UnusedNumbers(string numbers) => T($" Números não usados: {numbers}.", $" Numbers not used: {numbers}.");

    // ------------------------------------------------------------ conferência das jogadas

    public static string BoardUnreadableAfterMove(string? failure) => T($"Após a jogada, o tabuleiro deixou de ser legível. A partida pode ter terminado. {failure}",
        $"After the move, the board could no longer be read. The game may have ended. {failure}");
    public static string BoardResized => T("O tabuleiro mudou de tamanho após a jogada.", "The board changed size after the move.");
    public static string FlagNotPlaced(string cell) => T($"A casa {cell} deveria ter recebido uma bandeira.", $"Cell {cell} should have received a flag.");
    public static string ClickNoEffect(string cell) => T($"O clique em {cell} não teve efeito. Ele não será repetido.", $"The click on {cell} had no effect. It will not be repeated.");
    public static string ChangedUnrecognised(string cell) => T($"A casa {cell} mudou, mas o que apareceu nela não foi reconhecido. Confira no jogo.", $"Cell {cell} changed, but what appeared there was not recognized. Check the game.");
    public static string ShouldBeDetonated(string cell) => T($"A casa {cell} deveria mostrar uma mina detonada: alguma leitura anterior estava errada.", $"Cell {cell} should show a detonated mine: an earlier reading was wrong.");
    public static string NoNumberShown(string cell) => T($"A casa {cell} não mostrou um número após a jogada. A partida pode ter terminado.", $"Cell {cell} did not show a number after the move. The game may have ended.");
    public static string NoLongerRecognised(string cell) => T($"A casa {cell} deixou de ser reconhecida.", $"Cell {cell} is no longer recognized.");
    public static string OpenedProvenMine => T("Abriu uma casa que havia sido comprovada como mina: alguma leitura anterior estava errada.", "A cell proven to be a mine was opened: an earlier reading was wrong.");
    public static string OpenedWithoutEmpty(string cell) => T($"A casa {cell} abriu sem estar ao lado de uma casa vazia.", $"Cell {cell} opened without being next to an empty cell.");
    public static string UnrelatedChange(string cell) => T($"A casa {cell} mudou sem relação com as jogadas.", $"Cell {cell} changed for no reason related to the moves.");
    public static string CascadeIncomplete => T("A casa vazia não abriu todas as vizinhas.", "The empty cell did not open all its neighbors.");

    // ------------------------------------------------------------ cliques

    public static string SendRefused => T("O Windows recusou o envio do clique.", "Windows refused to send the click.");
    public static string Discarded(string why) => T($"Clique descartado antes de chegar ao jogo: {why}", $"Click discarded before reaching the game: {why}");
    public static string ReleaseUnconfirmed => T("O clique foi enviado, mas o Windows não confirmou a soltura do botão. Ele não será repetido. Confira o jogo antes de continuar.",
        "The click was sent, but Windows did not confirm the button release. It will not be repeated. Check the game before continuing.");
    public static string DeliveryUnconfirmed => T("Não foi possível confirmar a entrega do clique. Ele não será repetido. Confira o jogo antes de continuar.",
        "Delivery of the click could not be confirmed. It will not be repeated. Check the game before continuing.");
    public static string NotMinesweeperAnymore => T("A janela não pertence mais ao Microsoft Minesweeper.", "The window no longer belongs to Microsoft Minesweeper.");
    public static string WindowUnavailable => T("A janela do jogo ficou indisponível.", "The game window became unavailable.");
    public static string WindowMoved => T("A janela do jogo mudou de posição, tamanho ou escala.", "The game window changed position, size or scale.");
    public static string WindowMovedContinue => T("A janela do jogo mudou de posição, tamanho ou escala. Continue para usar a posição nova.", "The game window changed position, size or scale. Continue to use the new position.");
    public static string WindowResized => T("A janela do jogo mudou de tamanho.", "The game window changed size.");
    public static string FocusLost => T("O jogo perdeu o foco.", "The game lost focus.");
    public static string FocusRefused => T("O Windows não deu o foco ao jogo. Clique na barra de título do jogo e tente de novo.", "Windows did not give the game focus. Click the game's title bar and try again.");
    public static string CellCovered => T("Outra janela cobre a casa.", "Another window covers the cell.");
    public static string BoardCovered => T("Outra janela cobre parte do tabuleiro.", "Another window covers part of the board.");
    public static string YouClicked => T("Houve um clique seu na janela do jogo.", "You clicked inside the game window.");
    public static string PausedBack => T("Pausado: você voltou ao MineSolver.", "Paused: you returned to MineSolver.");
    public static string MouseBusy => T("O mouse está em uso.", "The mouse is in use.");
    public static string CursorRefused => T("O Windows recusou mover o cursor.", "Windows refused to move the cursor.");
    public static string GuardSilent => T("A proteção do mouse não respondeu; nenhum clique foi enviado.", "The mouse guard did not respond; no click was sent.");
    public static string GuardFailed => T("A proteção do mouse não pôde ser ativada; nenhum clique será enviado.", "The mouse guard could not be enabled; no click will be sent.");
    public static string MouseMoved => T("O mouse foi movido no instante da jogada.", "The mouse was moved at the moment of the move.");
    public static string ButtonHeld => T("Há um botão do mouse pressionado.", "A mouse button is being held down.");
    public static string UnrequestedClick => T("clique não solicitado", "unrequested click");
    public static string CursorDiverted(int x, int y) => T($"o cursor foi desviado para ({x},{y})", $"the cursor was diverted to ({x},{y})");

    // ------------------------------------------------------------ imagem e janela

    public static string GameClosed => T("A janela do jogo foi fechada.", "The game window was closed.");
    public static string ImageStale => T("A imagem do jogo deixou de ser atualizada, e não foi possível confirmar o que está na tela. Nada foi clicado depois disso.",
        "The game image stopped updating, and what is on screen could not be confirmed. Nothing was clicked after that.");
    public static string NoImage => T("O jogo não enviou nenhuma imagem.", "The game did not send any image.");
    public static string BoardNotStill => T("O tabuleiro não ficou parado.", "The board did not stay still.");
    public static string VictoryDialog => T("Diálogo de vitória.", "Victory dialog.");
    public static string CapturedAt(DateTime time) => T($"captura das {time:HH:mm:ss}", $"captured at {time:HH:mm:ss}");
    public static string GameNotFound => T("Microsoft Minesweeper não encontrado.", "Microsoft Minesweeper not found.");
    public static string SeveralGames(int n) => T($"{n} janelas do jogo encontradas; ambíguo.", $"{n} game windows found; ambiguous.");
    public static string OpenTheGame => T("Microsoft Minesweeper não encontrado. Abra o jogo.", "Microsoft Minesweeper not found. Open the game.");
    public static string MoreThanOneGame => T("Há mais de uma janela do jogo aberta. Deixe só uma.", "More than one game window is open. Keep only one.");
    public static string GameMinimized => T("O jogo está minimizado. Restaure a janela para capturar.", "The game is minimized. Restore the window to capture.");
    public static string GameSuspended => T("O jogo está suspenso ou em outra área de trabalho.", "The game is suspended or on another virtual desktop.");
    public static string GameDetected(int width, int height, uint scale) => T($"Jogo detectado: {width}x{height}, escala {scale}%.", $"Game detected: {width}x{height}, scale {scale}%.");
    public static string WindowChangedDuringCapture => T("A janela mudou durante a captura. Tente de novo.", "The window changed during the capture. Try again.");
    public static string EmptyItem(int width, int height) => T($"CreateForWindow aceitou o HWND, mas o item tem tamanho {width}x{height}", $"CreateForWindow accepted the HWND, but the item has size {width}x{height}");
    public static string CaptureUnavailable => T("Windows.Graphics.Capture indisponível.", "Windows.Graphics.Capture is unavailable.");
    public static string CreateForWindowFailed(int hr) => T($"CreateForWindow falhou (0x{hr:X8})", $"CreateForWindow failed (0x{hr:X8})");
    public static string OpenOneGame => T("Abra o Microsoft Minesweeper (uma só janela) e tente de novo.", "Open Microsoft Minesweeper (a single window) and try again.");
    public static string MonitorUnreadable => T("Não foi possível ler os dados do monitor.", "The monitor information could not be read.");
    public static string MonitorTooNarrow => T("O monitor é estreito demais para as duas janelas lado a lado.", "The monitor is too narrow for the two windows side by side.");
    public static string GameTooWide => T("O jogo não aceitou a largura necessária para caber ao lado do MineSolver.", "The game did not accept the width needed to fit beside MineSolver.");
}
