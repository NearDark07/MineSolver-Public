namespace MineSolver.Automation;

public readonly record struct Box(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
}

/// <summary>Divide a área útil do monitor: jogo à esquerda, MineSolver à direita. Só calcula; não move nada.</summary>
public static class SideBySide
{
    public const double PanelWidth = 460, MinGameWidth = 760; // em unidades independentes de escala

    /// <param name="scale">Escala do monitor (1,25 = 125%). As medidas de area são pixels físicos.</param>
    public static (Box Game, Box Panel)? Compute(Box area, double scale)
    {
        int panel = (int)Math.Round(PanelWidth * scale), game = area.Width - panel;
        if (game < MinGameWidth * scale) return null;
        return (new Box(area.X, area.Y, game, area.Height), new Box(area.X + game, area.Y, panel, area.Height));
    }

    /// <summary>Posição inicial: centralizada e inteira dentro da área útil, respeitando a escala. Pixels físicos.</summary>
    public static Box Centered(Box area, double scale, double width, double height)
    {
        int w = Math.Min((int)Math.Round(width * scale), area.Width), h = Math.Min((int)Math.Round(height * scale), area.Height);
        return new Box(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
    }

    /// <summary>Se o jogo impôs outra largura, o painel ocupa o que de fato sobrou.</summary>
    public static Box? PanelBeside(Box area, Box game, double scale)
    {
        var free = area.Right - game.Right;
        return free < PanelWidth * scale * 0.9 ? null : new Box(game.Right, area.Y, free, area.Height);
    }
}
