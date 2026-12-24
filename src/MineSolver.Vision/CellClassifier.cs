using MineSolver.Core;
using OpenCvSharp;

namespace MineSolver.Vision;

/// <summary>Classifica uma casa por fundo, cor e forma. Se as evidências discordarem, o resultado é Unknown.</summary>
internal static class CellClassifier
{
    private const double MinVerified = 0.78, MinDrawn = 0.70, ShapeAlone = 0.80, ShapeMargin = 0.08;

    /// <param name="image">Pixels da imagem inteira, linha a linha.</param>
    public static CellReading Read(Vec3b[] image, int imageWidth, int imageHeight, Grid g, int row, int col)
    {
        var (cx, cy, w, h) = g.Cell(row, col);
        var area = new Rect((int)Math.Round(cx + 0.15 * w), (int)Math.Round(cy + 0.15 * h), (int)Math.Round(0.7 * w), (int)Math.Round(0.7 * h))
            & new Rect(0, 0, imageWidth, imageHeight);
        if (area.Width < 6 || area.Height < 6) return Unknown("casa fora da imagem");
        Vec3b At(int y, int x) => image[(area.Y + y) * imageWidth + area.X + x];

        int closed = 0, open = 0, plain = 0, mineRed = 0, mineBlack = 0, gold = 0, wood = 0, total = area.Width * area.Height;
        for (var y = 0; y < area.Height; y++)
            for (var x = 0; x < area.Width; x++)
            {
                var p = At(y, x);
                if (Near(p, GridLocator.ClosedFace, 3)) closed++;
                else if (Near(p, GridLocator.OpenFace, 2)) open++;
                if (IsSpecial(p)) plain++;
                if (p.Item2 > 215 && p.Item1 > 215 && p.Item0 < 90) gold++;
                else if (p.Item2 is > 90 and < 175 && p.Item1 is > 35 and < 115 && p.Item0 < 75 && p.Item2 - p.Item1 > 25) wood++;
                if (p.Item2 > 190 && p.Item1 < 40 && p.Item0 < 40) mineRed++;
                else if (p.Item2 < 70 && p.Item1 < 70 && p.Item0 < 70) mineBlack++;
            }
        // X: o desenho no meio dos desafios. Só cinzas do fundo e do próprio desenho, sem a face nem a borda de uma casa.
        if (plain >= 0.98 * total) return new CellReading(VisualCell.X, (double)plain / total);
        // Mina detonada: fundo vermelho com a mina preta, sem sobrar outra coisa.
        if (mineRed > 0.2 * total && mineBlack > 0.15 * total && mineRed + mineBlack > 0.75 * total)
            return new CellReading(VisualCell.Detonated, (double)(mineRed + mineBlack) / total);
        // Baú já aberto (Caça ao Tesouro): madeira e moedas; nenhum outro símbolo do tema tem essas duas cores juntas.
        if (gold > 0.04 * total && wood > 0.1 * total) return new CellReading(VisualCell.Chest, (double)(gold + wood) / total);
        var isClosed = closed > open;
        var baseShare = (double)Math.Max(closed, open) / total;
        if (baseShare < 0.3 || Math.Min(closed, open) > 0.1 * total) return Unknown($"fundo não reconhecido ({baseShare:P0})");
        var face = isClosed ? GridLocator.ClosedFace : GridLocator.OpenFace;

        var marks = new byte[total];
        var pixels = new List<Vec3b>();
        for (var y = 0; y < area.Height; y++)
            for (var x = 0; x < area.Width; x++)
            {
                var p = At(y, x);
                if (Math.Max(Math.Abs(p.Item0 - face), Math.Max(Math.Abs(p.Item1 - face), Math.Abs(p.Item2 - face))) <= 45) continue;
                marks[y * area.Width + x] = 255;
                pixels.Add(p);
            }
        var share = (double)pixels.Count / total;
        if (share < 0.01)
            return baseShare > 0.9 ? new CellReading(isClosed ? VisualCell.Closed : VisualCell.Open(0), baseShare) : Unknown($"fundo irregular ({baseShare:P0})");
        if (share < 0.05) return Unknown($"marca pequena demais ({share:P0})");

        using var ink = Mat.FromPixelData(area.Height, area.Width, MatType.CV_8UC1, marks);
        using var points = new Mat();
        Cv2.FindNonZero(ink, points);
        var box = Cv2.BoundingRect(points);
        using var cut = new Mat(ink, box);
        using var shape = Templates.Normalize(cut);
        var aspect = (double)box.Width / box.Height;
        // Todo símbolo do tema ocupa cerca de 60% da altura da casa; uma obstrução parcial não.
        if (box.Height < 0.42 * h) return Unknown("símbolo de tamanho inesperado");

        double Match(Shape t) => Math.Abs(aspect / t.Aspect - 1) > (t.Verified ? 0.2 : 0.3) ? 0 : Templates.Similarity(shape, t.Mask);

        if (isClosed)
        {
            double flag = Match(Templates.Flag), question = Match(Templates.Question);
            var red = pixels.Count(IsRed) / (double)pixels.Count;
            var black = pixels.Count(p => Math.Max(p.Item0, Math.Max(p.Item1, p.Item2)) < 70) / (double)pixels.Count;
            if (flag >= MinVerified && red > 0.2 && black > 0.2) return new CellReading(VisualCell.Flag, flag);
            if (question >= MinVerified && black > 0.6) return new CellReading(VisualCell.Question, question);
            return Unknown($"símbolo desconhecido em casa fechada (bandeira {flag:F2}, ? {question:F2})");
        }

        var color = NumberByColor(Dominant(pixels));
        var scores = Templates.Numbers.Select(Match).ToArray();
        var best = Array.IndexOf(scores, scores.Max()) + 1;
        // A cor do 8 ainda é presumida. Se a forma for clara, vale como número NÃO validado:
        // pausa a automação e não fundamenta nenhuma jogada até ser conferido.
        if (!Templates.Numbers[best - 1].Verified && (color is not { } sure || !Templates.Numbers[sure - 1].Verified)
            && scores[best - 1] >= ShapeAlone && scores.Where((_, i) => i != best - 1).Max() <= scores[best - 1] - ShapeMargin)
            return new CellReading(VisualCell.Open(best), scores[best - 1], "número ainda não validado com captura real", false);
        if (color is not { } n) return Unknown($"cor desconhecida (forma mais próxima: {best}, {scores[best - 1]:F2})");
        var t = Templates.Numbers[n - 1];
        var score = scores[n - 1];
        // O 1 e o 2 têm um mínimo maior. Em casas pequenas a nota deles cai com o arredondamento da escala: abaixo do mínimo,
        // só valem se nenhuma outra forma chegar perto.
        var alone = scores.Where((_, i) => i != n - 1).Max() <= score - ShapeMargin;
        if (score < (n <= 2 && !alone ? MinVerified : MinDrawn) || scores[best - 1] - score > 0.03)
            return Unknown($"a cor indica {n}, mas a forma não confirma ({score:F2}; mais próxima: {best}, {scores[best - 1]:F2})");
        return new CellReading(VisualCell.Open(n), score, t.Verified ? "" : "número ainda não validado com captura real", t.Verified);
    }

    /// <summary>
    /// Número de uma casa recém-aberta, ainda sob o clarão branco que o jogo desenha por meio segundo. O clarão soma o mesmo
    /// valor a todas as cores: descontado, valem as mesmas provas de cor e forma. Serve só para seguir um lote; casa vazia não é decidida aqui.
    /// </summary>
    public static CellReading ReadLit(Vec3b[] image, int imageWidth, int imageHeight, Grid g, int row, int col)
    {
        var (cx, cy, w, h) = g.Cell(row, col);
        var area = new Rect((int)Math.Round(cx + 0.15 * w), (int)Math.Round(cy + 0.15 * h), (int)Math.Round(0.7 * w), (int)Math.Round(0.7 * h))
            & new Rect(0, 0, imageWidth, imageHeight);
        if (area.Width < 6 || area.Height < 6) return Unknown("casa fora da imagem");
        var total = area.Width * area.Height;
        var grays = new int[256];
        Vec3b At(int i) => image[(area.Y + i / area.Width) * imageWidth + area.X + i % area.Width];
        for (var i = 0; i < total; i++)
        {
            var p = At(i);
            if (Math.Abs(p.Item0 - p.Item1) <= 3 && Math.Abs(p.Item1 - p.Item2) <= 3) grays[p.Item1]++;
        }
        var face = Array.IndexOf(grays, grays.Max());
        if (face <= GridLocator.OpenFace || grays[face] < 0.25 * total) return Unknown("sem clarão");

        var marks = new byte[total];
        var pixels = new List<Vec3b>();
        for (var i = 0; i < total; i++)
        {
            var p = At(i);
            if (Math.Max(Math.Abs(p.Item0 - face), Math.Max(Math.Abs(p.Item1 - face), Math.Abs(p.Item2 - face))) <= 60) continue;
            marks[i] = 255;
            pixels.Add(p);
        }
        if (pixels.Count < 0.05 * total) return Unknown("nenhum número sob o clarão");
        using var ink = Mat.FromPixelData(area.Height, area.Width, MatType.CV_8UC1, marks);
        using var points = new Mat();
        Cv2.FindNonZero(ink, points);
        var box = Cv2.BoundingRect(points);
        if (box.Height < 0.42 * h) return Unknown("símbolo de tamanho inesperado");
        using var cut = new Mat(ink, box);
        using var shape = Templates.Normalize(cut);
        var aspect = (double)box.Width / box.Height;
        var d = Dominant(pixels);
        var light = Math.Min(d.Item0, Math.Min(d.Item1, d.Item2));
        if (NumberByColor(new Vec3b((byte)(d.Item0 - light), (byte)(d.Item1 - light), (byte)(d.Item2 - light))) is not { } n || !Templates.Numbers[n - 1].Verified)
            return Unknown("cor desconhecida sob o clarão");
        var scores = Templates.Numbers.Select(t => Math.Abs(aspect / t.Aspect - 1) > (t.Verified ? 0.2 : 0.3) ? 0 : Templates.Similarity(shape, t.Mask)).ToArray();
        return scores[n - 1] >= MinDrawn && scores.Max() - scores[n - 1] <= 0.03 ? new CellReading(VisualCell.Open(n), scores[n - 1], "sob o clarão") : Unknown("forma não confirmada sob o clarão");
    }

    private static CellReading Unknown(string why) => new(VisualCell.Unknown, 0, why);

    private static bool Near(Vec3b p, int gray, int tolerance)
        => Math.Abs(p.Item0 - gray) <= tolerance && Math.Abs(p.Item1 - gray) <= tolerance && Math.Abs(p.Item2 - gray) <= tolerance;

    /// <summary>Cinza neutro entre o desenho (151) e o fundo (195); a face de uma casa aberta (198) já fica de fora.</summary>
    private static bool IsSpecial(Vec3b p) => p.Item0 is >= 145 and <= GridLocator.Background + 1
        && Math.Abs(p.Item0 - p.Item1) <= 3 && Math.Abs(p.Item1 - p.Item2) <= 3;

    private static bool IsRed(Vec3b p) => p.Item2 > 150 && p.Item2 - Math.Max(p.Item0, p.Item1) > 70;

    /// <summary>Cor mais comum do símbolo, ignorando as transições suavizadas das bordas.</summary>
    private static Vec3b Dominant(List<Vec3b> pixels)
    {
        var top = pixels.GroupBy(p => (p.Item0 >> 4, p.Item1 >> 4, p.Item2 >> 4)).MaxBy(g => g.Count())!;
        return new Vec3b((byte)top.Average(p => p.Item0), (byte)top.Average(p => p.Item1), (byte)top.Average(p => p.Item2));
    }

    /// <summary>Conferidos no jogo: 1 azul, 2 verde, 3 vermelho, 4 roxo, 5 vinho, 6 turquesa. Presumidos: 7 preto, 8 cinza.</summary>
    private static int? NumberByColor(Vec3b p)
    {
        int b = p.Item0, g = p.Item1, r = p.Item2, max = Math.Max(b, Math.Max(g, r)), min = Math.Min(b, Math.Min(g, r));
        if (max - min < 30) return max < 60 ? 7 : max is > 90 and < 165 ? 8 : null;
        if (max - min < 60) return null;
        if (b == max && g < 0.5 * b && r < 0.5 * b) return b > 175 ? 1 : null;
        if (g == min && g < 0.4 * max && Math.Min(b, r) > 0.7 * max) return 4;
        if (r == max && g < 0.5 * r && b < 0.5 * r) return r > 175 ? 3 : 5;
        if (g == max && b < 0.5 * g && r < 0.5 * g) return 2;
        if (r < 0.5 * max && Math.Min(b, g) > 0.7 * max) return 6;
        return null;
    }
}
