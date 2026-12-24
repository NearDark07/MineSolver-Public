using MineSolver.Core;
using OpenCvSharp;

namespace MineSolver.Vision;

/// <summary>
/// Números do painel à direita do tabuleiro: o contador de minas e, nos desafios, o quadro colorido do objetivo.
/// Em qualquer dúvida o número não é informado.
/// </summary>
internal static class CounterReader
{
    /// <summary>Contador branco ao lado do ícone de mina.</summary>
    public static (int? Value, string Note) Read(Mat bgr, Grid grid)
    {
        var x0 = Math.Min(bgr.Width, (int)Math.Ceiling(grid.Right));
        if (bgr.Width - x0 < 40) return (null, "painel do contador não visível");
        using var side = new Mat(bgr, new Rect(x0, 0, bgr.Width - x0, bgr.Height));
        using var ink = new Ink(side, false);

        var icons = ink.Parts.Where(p => p.Box.Height >= 10 && ink.Score(p, Templates.Mine, 0.15) >= 0.85).ToList();
        if (icons.Count != 1) return (null, icons.Count == 0 ? "ícone de mina não encontrado" : "mais de um ícone de mina");
        var (value, why) = ink.NumberBeside(icons[0].Box);
        return value is { } v ? (v, $"contador lido: {v}") : (null, why);
    }

    /// <summary>
    /// Nos desafios: o número do quadro colorido (o que falta para cumprir o objetivo) e os brancos com ícone
    /// (na Detonação, o único é o de toques restantes).
    /// </summary>
    public static SideNumbers ReadSide(Mat bgr, Grid grid)
    {
        var x0 = Math.Min(bgr.Width, (int)Math.Ceiling(grid.Right));
        if (bgr.Width - x0 < 40) return SideNumbers.None;
        // Só a metade de cima: embaixo ficam os anúncios.
        using var side = new Mat(bgr, new Rect(x0, 0, bgr.Width - x0, (int)(bgr.Height * 0.6)));

        List<(int Value, Rect Icon)> Rows(bool colored)
        {
            using var ink = new Ink(side, colored);
            var found = new List<(int Value, Rect Icon)>();
            foreach (var icon in Stacked([.. ink.Parts.Where(p => p.Box.Width >= 12 && !ink.LooksLikeDigit(p)).Select(p => p.Box)])
                .Where(b => b.Height is >= 14 and <= 60))
                if (ink.NumberBeside(icon).Value is { } v) found.Add((v, icon));
            // Um dígito que o modelo não conhece (o “8”) pode passar por ícone do dígito seguinte: em cada linha vale o da esquerda.
            return [.. found.Where(f => !found.Any(o => o.Icon.X < f.Icon.X && o.Icon.Y < f.Icon.Bottom && f.Icon.Y < o.Icon.Bottom))
                .OrderBy(f => f.Icon.Y)];
        }

        var boxed = Rows(true);
        int[] plain = [.. Rows(false).Select(f => f.Value)];
        return boxed is [var one] ? new SideNumbers(one.Value, plain, BoxColour(side, one.Icon)) : new SideNumbers(null, plain);
    }

    /// <summary>
    /// Cor do ícone do quadro (matiz do OpenCV, 0 a 179): Toques vermelho, Tesouro laranja,
    /// Bandeiras verde, Clássico azul, Detonação roxo.
    /// </summary>
    private static GameMode? BoxColour(Mat side, Rect icon)
    {
        using var roi = new Mat(side, icon);
        using var hsv = new Mat();
        Cv2.CvtColor(roi, hsv, ColorConversionCodes.BGR2HSV);
        var hues = new List<int>();
        int rows = hsv.Rows, cols = hsv.Cols;
        for (var y = 0; y < rows; y++)
            for (var x = 0; x < cols; x++)
            {
                var p = hsv.At<Vec3b>(y, x);
                if (p.Item1 > 110 && p.Item2 > 140) hues.Add(p.Item0);
            }
        if (hues.Count < 8) return null;
        hues.Sort();
        return hues[hues.Count / 2] switch
        {
            <= 8 or >= 172 => GameMode.Taps, >= 12 and <= 24 => GameMode.Treasure, >= 34 and <= 70 => GameMode.Flags,
            >= 88 and <= 112 => GameMode.Classic, >= 128 and <= 160 => GameMode.Detonation, _ => null,
        };
    }

    /// <summary>Junta pedaços empilhados do mesmo ícone: o baú vem separado em tampa e corpo por uma fresta.</summary>
    private static List<Rect> Stacked(List<Rect> boxes)
    {
        boxes.Sort((a, b) => a.Y.CompareTo(b.Y));
        var result = new List<Rect>();
        foreach (var box in boxes)
        {
            // Conforme a escala, a tampa e o corpo ficam separados por uma fresta ou se sobrepõem em um ou dois pixels.
            var i = result.FindIndex(a => box.Y - a.Bottom is >= -3 and <= 5
                && Math.Min(a.Right, box.Right) - Math.Max(a.Left, box.Left) >= 0.8 * Math.Min(a.Width, box.Width));
            if (i < 0) result.Add(box);
            else result[i] = result[i] | box;
        }
        return result;
    }

    private readonly record struct Part(int Id, Rect Box);

    /// <summary>Componentes claros (brancos ou coloridos) sobre o fundo escuro do painel.</summary>
    private sealed class Ink : IDisposable
    {
        private readonly Mat _gray = new(), _mask = new(), _labels = new();
        public List<Part> Parts { get; } = [];
        private readonly bool _colored;

        public Ink(Mat side, bool colored)
        {
            _colored = colored;
            using var red = side.ExtractChannel(2);
            using var green = side.ExtractChannel(1);
            using var blue = side.ExtractChannel(0);
            using var low = new Mat();
            Cv2.Min(red, green, low);
            Cv2.Min(low, blue, low);
            if (colored)
            {
                Cv2.Max(red, green, _gray);
                Cv2.Max(_gray, blue, _gray);
                using var spread = new Mat();
                Cv2.Subtract(_gray, low, spread);
                using var bright = new Mat();
                using var vivid = new Mat();
                Cv2.Threshold(_gray, bright, 139, 255, ThresholdTypes.Binary);
                Cv2.Threshold(spread, vivid, 69, 255, ThresholdTypes.Binary);
                Cv2.BitwiseAnd(bright, vivid, _mask);
            }
            else
            {
                low.CopyTo(_gray); // canal mais escuro: branco só onde os três são claros
                Cv2.InRange(side, Scalar.All(150), Scalar.All(255), _mask);
            }
            using Mat stats = new(), centers = new();
            var n = Cv2.ConnectedComponentsWithStats(_mask, _labels, stats, centers);
            for (var i = 1; i < n; i++)
            {
                var r = new Rect(stats.At<int>(i, 0), stats.At<int>(i, 1), stats.At<int>(i, 2), stats.At<int>(i, 3));
                if (stats.At<int>(i, 4) >= 5 && r.Width <= 120 && r.Height <= 120) Parts.Add(new Part(i, r));
            }
        }

        public void Dispose() { _gray.Dispose(); _mask.Dispose(); _labels.Dispose(); }

        public double Score(Part p, Shape t, double tolerance)
        {
            if (Math.Abs((double)p.Box.Width / p.Box.Height / t.Aspect - 1) > tolerance) return 0;
            using var roi = new Mat(_gray, p.Box);
            using var norm = Templates.Normalize(roi);
            return Templates.Similarity(norm, t.Mask);
        }

        public bool LooksLikeDigit(Part p) => Templates.CounterDigits.Any(t => Score(p, t, 0.2) >= 0.78);

        /// <summary>Lê os dígitos imediatamente à direita do ícone.</summary>
        public (int? Value, string Why) NumberBeside(Rect icon)
        {
            double mid = icon.Y + icon.Height / 2.0, end = icon.Right;
            var value = 0;
            var digits = 0;
            foreach (var p in Parts.Where(p => p.Box.X >= icon.Right && p.Box.Height >= 0.3 * icon.Height
                && Math.Abs(p.Box.Y + p.Box.Height / 2.0 - mid) < 0.35 * icon.Height).OrderBy(p => p.Box.X))
            {
                if (p.Box.X - end > 0.6 * icon.Height) break; // o que estiver longe não faz parte do número
                end = p.Box.Right;
                if (p.Box.Height < 0.6 * icon.Height || p.Box.Height > 1.15 * icon.Height) return (null, "símbolo inesperado no contador (sinal de menos?)");
                var scores = Templates.CounterDigits.Select(t => (Digit: t.Name[0] - '0', S: Score(p, t, 0.2))).OrderByDescending(t => t.S).ToArray();
                int digit;
                if (Holes(p) == 2) digit = 8;
                else if (scores[0].S >= 0.78 && scores[0].S - scores[1].S >= 0.05) digit = scores[0].Digit;
                // O “1” do quadro colorido sai mais fino e pontua pouco; vale se nada mais chegar perto.
                else if (_colored && scores[0].S >= 0.65 && scores[0].S - scores[1].S >= 0.2) digit = scores[0].Digit;
                else return (null, $"dígito incerto ({scores[0].Digit}: {scores[0].S:F2}, {scores[1].Digit}: {scores[1].S:F2})");
                value = value * 10 + digit;
                if (++digits > 3) return (null, "dígitos demais no contador");
            }
            return digits == 0 ? (null, "contador sem dígitos") : (value, "");
        }

        private int Holes(Part p)
        {
            using var roi = new Mat(_labels, p.Box);
            using var ink = new Mat();
            Cv2.InRange(roi, new Scalar(p.Id), new Scalar(p.Id), ink);
            using var big = new Mat();
            Cv2.CopyMakeBorder(ink, big, 1, 1, 1, 1, BorderTypes.Constant, Scalar.All(0));
            Cv2.FindContours(big, out var contours, out var tree, RetrievalModes.CComp, ContourApproximationModes.ApproxNone);
            // A suavização das bordas cria furinhos (o "6" chegou a ser lido como "8"): só conta furo com porte de furo de "8".
            return Enumerable.Range(0, contours.Length).Count(i => tree[i].Parent >= 0
                && Cv2.BoundingRect(contours[i]) is var hole && hole.Width >= 0.25 * p.Box.Width && hole.Height >= 0.2 * p.Box.Height);
        }
    }
}
