using MineSolver.Core;
using MineSolver.Vision;

namespace MineSolver.Automation;

public enum StopReason
{
    /// <summary>Uma jogada pedida foi concluída.</summary>
    StepDone,
    User, Won, NoGuaranteedMoves,
    /// <summary>Uma jogada probabilística abriu uma mina e a partida acabou.</summary>
    Lost,
    Contradiction, UnknownCells, UnverifiedNumber, BoardUnavailable, Covered,
    WindowChanged, FocusLost, UserInterference, ClickRefused, UnexpectedResult, PossibleEnd, Error,
    /// <summary>O tabuleiro não combina com o modo escolhido.</summary>
    WrongMode,
    /// <summary>Desafio com limite de toques que já não basta.</summary>
    OutOfTaps,
    /// <summary>Modo automático: as provas na tela não bastaram para dizer o modo.</summary>
    UnknownMode,
    /// <summary>Modo contínuo: a tela de nova partida, ou o tabuleiro novo, não apareceu no prazo.</summary>
    NoNewGame,
    /// <summary>Não foi possível confirmar que a imagem usada ainda é a da tela.</summary>
    CaptureLost,
    /// <summary>Um clique foi enviado e não se sabe se chegou ou se o botão foi solto.</summary>
    ClickUncertain,
}

public enum Press { Left, Right }

/// <param name="Source">Dados do adaptador (imagem e posição da janela). O motor não os interpreta.</param>
/// <param name="Reads">Quantos reconhecimentos completos foram feitos para chegar a esta leitura.</param>
public sealed record Observation(Reading Reading, object? Source = null, int Reads = 1);

/// <summary>O que há na janela do jogo entre uma partida e outra. Propagandas, menus e avisos são Unknown.</summary>
public enum ScreenKind { Unknown, Board, NewGame }

/// <param name="Seen">A imagem vista, quando houve uma.</param>
/// <param name="Button">Centro do botão “Novo Jogo”, quando Kind é NewGame.</param>
public sealed record Screen(ScreenKind Kind, Observation? Seen = null, (int X, int Y)? Button = null);

/// <summary>Interrupção com motivo conhecido. Nunca significa que é seguro repetir a ação.</summary>
public sealed class GameStopException(StopReason reason, string message, Observation? seen = null) : Exception(message)
{
    public StopReason Reason { get; } = reason;
    public Observation? Seen { get; } = seen;
}

/// <summary>Ligação com o jogo. Qualquer condição de segurança violada vira GameStopException.</summary>
public interface IGameLink
{
    /// <summary>Garante o foco e devolve uma leitura nova, com o tabuleiro parado e lido duas vezes com o mesmo resultado.</summary>
    Observation Observe(CancellationToken ct);

    /// <summary>Envia UM clique na casa. Devolve false, sem enviar nada, se no último instante, numa imagem comprovadamente atual, ela não estava igual a basis.</summary>
    bool Click(Observation basis, int row, int col, Press press, CancellationToken ct);

    /// <summary>
    /// Leitura leve, no meio de um lote: parte de basis e relê só as casas cuja imagem mudou, sem localizar a grade nem ler
    /// contadores. Com until, espera até ele valer ou o prazo de reação acabar; quem chama confere o que recebeu.
    /// </summary>
    IReadOnlyList<VisualCell> Glance(Observation basis, Func<IReadOnlyList<VisualCell>, bool>? until, CancellationToken ct);

    /// <summary>
    /// Fim do lote: espera ready valer com o tabuleiro parado (ou o prazo acabar) e faz uma leitura completa. Com ending, a partida
    /// pode ter acabado e o jogo está desenhando por cima: basta ready.
    /// </summary>
    Observation WaitResult(Observation basis, Func<IReadOnlyList<VisualCell>, bool> ready, bool ending, CancellationToken ct);

    /// <summary>Uma olhada na tela inteira, sem clicar. Espera um pouco antes, para não girar em falso.</summary>
    Screen Look(CancellationToken ct);

    /// <summary>Clica UMA vez em “Novo Jogo”. Devolve false, sem enviar nada, se o botão não estava mais à vista no último instante.</summary>
    bool PressNewGame(Screen basis, CancellationToken ct);
}
