using System.Diagnostics;
using System.Runtime.InteropServices;
using MineSolver.App.Capture;
using MineSolver.Automation;

namespace MineSolver.App.Game;

/// <summary>Coloca o jogo à esquerda e o MineSolver à direita, uma única vez por pedido. Não acompanha as janelas depois.</summary>
internal static class WindowArranger
{
    /// <returns>Área que o MineSolver deve ocupar, já com o jogo posicionado.</returns>
    public static Box PlaceGame(IntPtr ownWindow)
    {
        var g = GameWindow.Detect().Found is [var one] ? one : throw new InvalidOperationException("Abra o Microsoft Minesweeper (uma só janela) e tente de novo.");
        var monitor = Win32.MonitorFromWindow(g.Frame, 2);
        var info = new Win32.MONITORINFO { Size = Marshal.SizeOf<Win32.MONITORINFO>() };
        if (!Win32.GetMonitorInfoW(monitor, ref info) || Win32.GetDpiForMonitor(monitor, 0, out var dpi, out _) != 0) throw new InvalidOperationException("Não foi possível ler os dados do monitor.");
        var area = new Box(info.Work.Left, info.Work.Top, info.Work.Width, info.Work.Height);
        var scale = dpi / 96.0;
        if (SideBySide.Compute(area, scale) is not var (game, _)) throw new InvalidOperationException("O monitor é estreito demais para as duas janelas lado a lado.");

        if (Native.IsIconic(g.Frame) || Native.IsZoomed(g.Frame))
        {
            Native.ShowWindow(g.Frame, Native.SW_RESTORE);
            Until(() => !Native.IsIconic(g.Frame) && !Native.IsZoomed(g.Frame), 1500);
            if (Native.IsZoomed(g.Frame)) { Native.ShowWindow(g.Frame, Native.SW_RESTORE); Until(() => !Native.IsZoomed(g.Frame), 1500); } // estava minimizada a partir de maximizada
        }
        Place(g.Frame, game);
        // Logo atrás do MineSolver na ordem das janelas: nenhuma terceira janela fica por cima do jogo. Não altera o foco.
        Native.SetWindowPos(g.Frame, ownWindow, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        var v = Native.VisibleBounds(g.Frame);
        return SideBySide.PanelBeside(area, new Box(v.Left, v.Top, v.Width, v.Height), scale)
            ?? throw new InvalidOperationException("O jogo não aceitou a largura necessária para caber ao lado do MineSolver.");
    }

    /// <summary>Posição inicial do MineSolver: inteira no monitor principal. Chamada uma vez, antes de a janela aparecer.</summary>
    public static void OpenOnPrimary(IntPtr window, double width, double height)
    {
        var monitor = Win32.MonitorFromPoint(default, 1); // MONITOR_DEFAULTTOPRIMARY
        var info = new Win32.MONITORINFO { Size = Marshal.SizeOf<Win32.MONITORINFO>() };
        if (!Win32.GetMonitorInfoW(monitor, ref info) || Win32.GetDpiForMonitor(monitor, 0, out var dpi, out _) != 0) return;
        var b = SideBySide.Centered(new Box(info.Work.Left, info.Work.Top, info.Work.Width, info.Work.Height), dpi / 96.0, width, height);
        // Duas vezes: ao trocar de escala, o Windows redimensiona a janela no primeiro movimento.
        for (var i = 0; i < 2; i++) Native.SetWindowPos(window, 0, b.X, b.Y, b.Width, b.Height, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
    }

    /// <summary>Posiciona os limites VISÍVEIS da janela. No máximo dois pedidos: o segundo corrige a troca de escala entre monitores.</summary>
    public static void Place(IntPtr h, Box target)
    {
        for (var i = 0; i < 2; i++)
        {
            Native.RECT outer = Native.Rect(h), v = Native.VisibleBounds(h);
            if (Matches(v, target)) return;
            Native.SetWindowPos(h, 0, target.X - (v.Left - outer.Left), target.Y - (v.Top - outer.Top),
                target.Width + (v.Left - outer.Left) + (outer.Right - v.Right), target.Height + (v.Top - outer.Top) + (outer.Bottom - v.Bottom),
                Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
            Until(() => Matches(Native.VisibleBounds(h), target), i == 0 ? 900 : 400);
        }
    }

    private static bool Matches(Native.RECT v, Box t) => Math.Abs(v.Left - t.X) <= 1 && Math.Abs(v.Top - t.Y) <= 1 && Math.Abs(v.Width - t.Width) <= 1 && Math.Abs(v.Height - t.Height) <= 1;

    private static void Until(Func<bool> done, int ms) { var w = Stopwatch.StartNew(); while (!done() && w.ElapsedMilliseconds < ms) Thread.Sleep(20); }
}
