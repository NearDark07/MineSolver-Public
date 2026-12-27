namespace MineSolver.Automation;

public enum StartAction { Ignore, Start, Continue }

/// <summary>O que o F1 faz. Fica aqui, fora da tela, para poder ser testado.</summary>
public static class StartKey
{
    /// <param name="gameInFront">O Microsoft Minesweeper é a janela em primeiro plano no instante da tecla.</param>
    /// <param name="busy">Há automação em andamento, ou o aplicativo ainda está concluindo outro comando.</param>
    /// <param name="paused">Há uma execução interrompida que o botão Continuar retomaria.</param>
    public static StartAction Decide(bool gameInFront, bool busy, bool paused)
        => !gameInFront || busy ? StartAction.Ignore : paused ? StartAction.Continue : StartAction.Start;
}
