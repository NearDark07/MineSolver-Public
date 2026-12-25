using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MineSolver.App.Capture;
using MineSolver.Core;

namespace MineSolver.App;

/// <summary>Imagem da área do jogo, em BGRA, e de onde ela veio (no idioma atual).</summary>
internal sealed record Snapshot(byte[] Bgra, int Width, int Height, Func<string> Origin)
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
        return new Snapshot(px, b.PixelWidth, b.PixelHeight, () => Path.GetFileName(path));
    }

    public void SavePng(Stream to) => SavePng(ToBitmap(), to);

    public static void SavePng(BitmapSource bitmap, Stream to)
    {
        var e = new PngBitmapEncoder();
        e.Frames.Add(BitmapFrame.Create(bitmap));
        e.Save(to);
    }

    /// <summary>Verifica se o jogo está pronto para captura, sem capturar nem alterar a janela.</summary>
    public static (bool Ready, string Message) Detect()
    {
        var found = GameWindow.Detect().Found;
        if (found.Count == 0) return (false, Texts.OpenTheGame);
        if (found.Count > 1) return (false, Texts.MoreThanOneGame);
        var g = found[0];
        if (Native.IsIconic(g.Frame)) return (false, Texts.GameMinimized);
        if (g.Core == 0 || Native.Cloaked(g.Frame) != 0) return (false, Texts.GameSuspended);
        var c = Native.Rect(g.Core);
        return (true, Texts.GameDetected(c.Width, c.Height, Native.GetDpiForWindow(g.Frame) * 100 / 96));
    }

    /// <summary>Captura só a janela do jogo, mesmo coberta por outras. Não move, não ativa e não clica.</summary>
    public static Snapshot FromGame()
    {
        var (ready, message) = Detect();
        if (!ready) throw new InvalidOperationException(message);
        var g = GameWindow.Single();
        using var cap = new WindowCapture(g.Frame);
        var frame = cap.Next(TimeSpan.FromSeconds(2)) ?? throw new InvalidOperationException(Texts.NoImage);
        // O primeiro quadro pode ser antigo; se vierem outros logo em seguida, vale o mais novo.
        for (var i = 0; i < 3; i++) frame = cap.Next(TimeSpan.FromMilliseconds(80)) ?? frame;
        Native.RECT visible = Native.VisibleBounds(g.Frame), content = Native.Rect(g.Core);
        if (frame.Width != visible.Width || frame.Height != visible.Height) throw new InvalidOperationException(Texts.WindowChangedDuringCapture);
        var crop = frame.Crop(content.Left - visible.Left, content.Top - visible.Top, content.Width, content.Height);
        var at = DateTime.Now;
        return new Snapshot(crop.Bgra, crop.Width, crop.Height, () => Texts.CapturedAt(at));
    }
}
