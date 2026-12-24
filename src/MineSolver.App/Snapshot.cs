using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MineSolver.App.Capture;

namespace MineSolver.App;

/// <summary>Imagem da área do jogo, em BGRA, e de onde ela veio.</summary>
internal sealed record Snapshot(byte[] Bgra, int Width, int Height, string Origin)
{
    public BitmapSource ToBitmap()
    {
        var b = BitmapSource.Create(Width, Height, 96, 96, PixelFormats.Bgr32, null, Bgra, Width * 4);
        b.Freeze();
        return b;
    }

    public static Snapshot FromFile(string path)
    {
        using var s = File.OpenRead(path);
        var frame = BitmapDecoder.Create(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        var b = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
        var px = new byte[b.PixelWidth * b.PixelHeight * 4];
        b.CopyPixels(px, b.PixelWidth * 4, 0);
        return new Snapshot(px, b.PixelWidth, b.PixelHeight, Path.GetFileName(path));
    }

    public void SavePng(string path) => SavePng(ToBitmap(), path);

    public static void SavePng(BitmapSource bitmap, string path)
    {
        var e = new PngBitmapEncoder();
        e.Frames.Add(BitmapFrame.Create(bitmap));
        using var s = File.Create(path);
        e.Save(s);
    }

    /// <summary>Verifica se o jogo está pronto para captura, sem capturar nem alterar a janela.</summary>
    public static (bool Ready, string Message) Detect()
    {
        var found = GameWindow.Detect().Found;
        if (found.Count == 0) return (false, "Microsoft Minesweeper não encontrado. Abra o jogo.");
        if (found.Count > 1) return (false, "Há mais de uma janela do jogo aberta. Deixe só uma.");
        var g = found[0];
        if (Native.IsIconic(g.Frame)) return (false, "O jogo está minimizado. Restaure a janela para capturar.");
        if (g.Core == 0 || Native.Cloaked(g.Frame) != 0) return (false, "O jogo está suspenso ou em outra área de trabalho.");
        var c = Native.Rect(g.Core);
        return (true, $"Jogo detectado: {c.Width}x{c.Height}, escala {Native.GetDpiForWindow(g.Frame) * 100 / 96}%.");
    }

    /// <summary>Captura só a janela do jogo, mesmo coberta por outras. Não move, não ativa e não clica.</summary>
    public static Snapshot FromGame()
    {
        var (ready, message) = Detect();
        if (!ready) throw new InvalidOperationException(message);
        var g = GameWindow.Single();
        using var cap = new WindowCapture(g.Frame);
        var frame = cap.Next(TimeSpan.FromSeconds(2)) ?? throw new InvalidOperationException("O jogo não enviou nenhuma imagem.");
        // O primeiro quadro pode ser antigo; se vierem outros logo em seguida, vale o mais novo.
        for (var i = 0; i < 3; i++) frame = cap.Next(TimeSpan.FromMilliseconds(80)) ?? frame;
        Native.RECT visible = Native.VisibleBounds(g.Frame), content = Native.Rect(g.Core);
        if (frame.Width != visible.Width || frame.Height != visible.Height) throw new InvalidOperationException("A janela mudou durante a captura. Tente de novo.");
        var crop = frame.Crop(content.Left - visible.Left, content.Top - visible.Top, content.Width, content.Height);
        return new Snapshot(crop.Bgra, crop.Width, crop.Height, $"captura das {DateTime.Now:HH:mm:ss}");
    }
}
