using System.Runtime.InteropServices;
using OpenCvSharp;

namespace MineSolver.Vision;

/// <summary>
/// Reconhece o diálogo de vitória de uma partida comum, o único que oferece “Novo Jogo”. Exige o painel do diálogo, o título
/// “Parabéns!” e o botão nos lugares certos. Qualquer outra tela (desafio, derrota, propaganda, aviso) não é reconhecida.
/// </summary>
public static class DialogReader
{
    /// <summary>Tamanho do painel nas capturas de referência; o painel encontrado é levado a ele antes da comparação.</summary>
    private const int Width = 1048, Height = 590, Slack = 8;
    private const double MinMatch = 0.85;
    private static readonly Rect Title = new(390, 30, 270, 62), Button = new(112, 515, 256, 51);

    /// <returns>Centro do botão “Novo Jogo”, em pixels da imagem, ou null se não for claramente esse diálogo.</returns>
    public static (int X, int Y)? NewGameButton(byte[] bgra, int width, int height)
    {
        using var four = new Mat(height, width, MatType.CV_8UC4);
        for (var y = 0; y < height; y++) Marshal.Copy(bgra, y * width * 4, four.Ptr(y), width * 4);
        using var bgr = new Mat();
        Cv2.CvtColor(four, bgr, ColorConversionCodes.BGRA2BGR);
        return NewGameButton(bgr);
    }

    public static (int X, int Y)? NewGameButton(Mat bgr)
    {
        if (Panel(bgr) is not { } panel) return null;
        using var cut = new Mat(bgr, panel);
        using var norm = new Mat();
        Cv2.Resize(cut, norm, new Size(Width, Height), 0, 0, panel.Width > Width ? InterpolationFlags.Area : InterpolationFlags.Linear);
        if (Find(norm, Templates.WinTitle, Title) is null || Find(norm, Templates.WinNewGame, Button) is not { } at) return null;
        double sx = (double)panel.Width / Width, sy = (double)panel.Height / Height;
        return ((int)Math.Round(panel.X + (at.X + Button.Width / 2.0) * sx), (int)Math.Round(panel.Y + (at.Y + Button.Height / 2.0) * sy));
    }

    /// <summary>O painel cinza-azulado dos diálogos: grande, centrado e na proporção do de fim de partida.</summary>
    private static Rect? Panel(Mat bgr)
    {
        using var mask = new Mat();
        Cv2.InRange(bgr, new Scalar(190, 170, 162), new Scalar(218, 198, 190), mask);
        using Mat labels = new(), stats = new(), centers = new();
        var n = Cv2.ConnectedComponentsWithStats(mask, labels, stats, centers);
        Rect best = default;
        for (var i = 1; i < n; i++)
        {
            var r = new Rect(stats.At<int>(i, 0), stats.At<int>(i, 1), stats.At<int>(i, 2), stats.At<int>(i, 3));
            if (r.Width * r.Height > best.Width * best.Height) best = r;
        }
        return best.Width >= 0.4 * bgr.Width && (double)best.Width / best.Height is >= 1.65 and <= 1.9
            && Math.Abs(best.X + best.Width / 2.0 - bgr.Width / 2.0) < 0.06 * bgr.Width ? best : null;
    }

    private static Point? Find(Mat panel, Mat template, Rect expected)
    {
        var area = new Rect(expected.X - Slack, expected.Y - Slack, expected.Width + 2 * Slack, expected.Height + 2 * Slack) & new Rect(0, 0, panel.Width, panel.Height);
        using var search = new Mat(panel, area);
        using var result = new Mat();
        Cv2.MatchTemplate(search, template, result, TemplateMatchModes.CCoeffNormed);
        Cv2.MinMaxLoc(result, out _, out var max, out _, out var at);
        return max >= MinMatch ? new Point(area.X + at.X, area.Y + at.Y) : null;
    }
}
