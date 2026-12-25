using MineSolver.Core;
using MineSolver.Vision;
using OpenCvSharp;

namespace MineSolver.Vision.Tests;

/// <summary>
/// Tela sintética: desenhada por código, com a mesma disposição que a leitura procura (tabuleiro à esquerda, painel escuro à direita).
/// Os símbolos partem das formas de referência do próprio leitor, em outros tamanhos e suavizados. Por isso estes testes provam a
/// localização, as escalas, as cores e as recusas, mas não a semelhança com o jogo.
/// </summary>
internal sealed record Screen(string Board)
{
    public const int Side = 64;
    private static readonly Scalar Panel = new(35, 30, 30), White = new(255, 255, 255);
    private static readonly Dictionary<GameMode, Scalar> Colours = new()
    {
        [GameMode.Taps] = new(50, 50, 235), [GameMode.Treasure] = new(20, 140, 230), [GameMode.Flags] = new(40, 200, 90),
        [GameMode.Classic] = new(235, 160, 30), [GameMode.Detonation] = new(220, 60, 180),
    };

    public double Pitch { get; init; } = 40;
    /// <summary>Contador de minas, ou null para não desenhá-lo.</summary>
    public int? Counter { get; init; } = 10;
    /// <summary>Desenho no meio do tabuleiro, sobre as casas X.</summary>
    public GameMode? Emblem { get; init; }
    /// <summary>Quadro do objetivo: o modo define a cor.</summary>
    public (GameMode Mode, int Value)? Box { get; init; }
    /// <summary>Outros números brancos, com um ícone qualquer.</summary>
    public int[] Plain { get; init; } = [];

    /// <summary>Tela de um desafio, com o desenho e o quadro do mesmo modo.</summary>
    public static Screen Challenge(GameMode mode, string board, int left = 5) => new(board) { Emblem = mode, Box = (mode, left) };

    public Mat Draw()
    {
        var lines = Board.Split('\n');
        int margin = (int)(1.2 * Pitch), width = (int)Math.Round(lines[0].Length * Pitch), height = (int)Math.Round(lines.Length * Pitch);
        var screen = new Mat(Math.Max(760, height + 2 * margin), width + 2 * margin + 320, MatType.CV_8UC3, Scalar.All(195));
        using (var big = new Mat(lines.Length * Side, lines[0].Length * Side, MatType.CV_8UC3))
        {
            for (var r = 0; r < lines.Length; r++)
                for (var c = 0; c < lines[0].Length; c++) Paste(Tiles[lines[r][c]], big, c * Side, r * Side);
            using var small = new Mat();
            Cv2.Resize(big, small, new Size(width, height), 0, 0, InterpolationFlags.Area);
            Paste(small, screen, margin, margin);
        }
        if (Emblem is { } mode)
        {
            var at = Board.Replace("\n", "").Select((ch, i) => (ch, i)).Where(p => p.ch == 'X').Select(p => p.i).ToArray();
            int cols = lines[0].Length, r0 = at.Min(i => i / cols), r1 = at.Max(i => i / cols), c0 = at.Min(i => i % cols), c1 = at.Max(i => i % cols);
            var shape = Symbol(mode);
            double h = 0.6 * (r1 - r0 + 1) * Pitch, w = h * shape.Aspect;
            Stamp(screen, shape, margin + (c0 + c1 + 1) / 2.0 * Pitch - w / 2, margin + (r0 + r1 + 1) / 2.0 * Pitch - h / 2, h, Scalar.All(151));
        }

        var x = width + 2 * margin;
        Cv2.Rectangle(screen, new Rect(x, 0, screen.Width - x, screen.Height), Panel, -1);
        x += 70;
        if (Counter is { } mines) { Stamp(screen, Templates.Mine, x, 150, 34, White); Number(screen, mines, x + 44, 153, White); }
        if (Box is var (colour, value))
        {
            Stamp(screen, Symbol(colour), x, 215, 34, Colours[colour]);
            Number(screen, value, x + (int)(34 * Symbol(colour).Aspect) + 12, 218, Colours[colour]);
        }
        for (var i = 0; i < Plain.Length; i++)
        {
            Cv2.Ellipse(screen, new Point(x + 17, 297 + 60 * i), new Size(17, 17), 0, 0, 360, White, -1);
            Number(screen, Plain[i], x + 46, 283 + 60 * i, White);
        }
        return screen;
    }

    /// <summary>Diálogo de vitória com o botão “Novo Jogo” (ou “New Game”), sobre um fundo escuro.</summary>
    public static Mat Dialog(double scale = 1, bool title = true, bool button = true, bool english = false, bool? englishButton = null, bool hovered = false)
    {
        using var m = new Mat(1000, 1500, MatType.CV_8UC3, new Scalar(38, 33, 33));
        const int left = 226, top = 220;
        Cv2.Rectangle(m, new Rect(left, top, 1048, 590), new Scalar(200, 185, 176), -1);
        Cv2.Rectangle(m, new Rect(left + 30, top + 120, 988, 360), new Scalar(84, 77, 70), -1);
        if (title) Paste(english ? Templates.WinTitleEnglish : Templates.WinTitle, m, left + (english ? 275 : 390), top + (english ? 32 : 30));
        if (button) Paste(englishButton ?? english ? Templates.WinNewGameEnglish : Templates.WinNewGame, m, left + 112, top + 515);
        // O realce do cursor: contorno branco em volta do botão, que cobre a borda escura de baixo.
        if (hovered) Cv2.Rectangle(m, new Rect(left + 100, top + 511, 284, 55), Scalar.All(255), 4);
        var sized = new Mat();
        Cv2.Resize(m, sized, new Size(), scale, scale, scale < 1 ? InterpolationFlags.Area : InterpolationFlags.Cubic);
        return sized;
    }

    /// <summary>Uma casa de cada tipo. '*' é a mina detonada e 'T', o baú encontrado.</summary>
    public static IReadOnlyDictionary<char, Mat> Tiles { get; } = MakeTiles();

    private static Dictionary<char, Mat> MakeTiles()
    {
        var closed = new Mat(Side, Side, MatType.CV_8UC3, White);
        Cv2.FillPoly(closed, [new Point[] { new(Side, 0), new(Side, Side), new(0, Side) }], Scalar.All(128));
        Cv2.Rectangle(closed, new Rect(6, 6, Side - 12, Side - 12), Scalar.All(GridLocator.ClosedFace), -1);
        var open = new Mat(Side, Side, MatType.CV_8UC3, Scalar.All(128));
        Cv2.Rectangle(open, new Rect(2, 2, Side - 4, Side - 4), Scalar.All(GridLocator.OpenFace), -1);
        var t = new Dictionary<char, Mat> { ['#'] = closed, ['.'] = open, ['X'] = new(Side, Side, MatType.CV_8UC3, Scalar.All(GridLocator.Background)) };

        Scalar[] colours = [new(222, 2, 5), new(20, 128, 20), new(2, 6, 225), new(145, 30, 125), new(0, 0, 125), new(130, 130, 0), new(5, 5, 5), new(128, 128, 128)];
        for (var n = 1; n <= 8; n++) t[(char)('0' + n)] = With(open, Templates.Numbers[n - 1], colours[n - 1]);
        t['?'] = With(closed, Templates.Question, new(10, 10, 10));
        t['F'] = With(closed, Templates.Flag, new(10, 10, 10));
        // O pano da bandeira é vermelho; o mastro e a base, pretos.
        for (var y = 0; y < Side / 2 - 2; y++)
            for (var x = 0; x < 34; x++)
                if (t['F'].At<Vec3b>(y, x) is { Item0: < 90 }) t['F'].Set(y, x, new Vec3b(20, 20, 225));
        t['*'] = With(new Mat(Side, Side, MatType.CV_8UC3, new Scalar(10, 10, 235)), Templates.Mine, new(5, 5, 5));
        t['T'] = open.Clone();
        Cv2.Ellipse(t['T'], new Point(32, 34), new Size(17, 14), 0, 0, 360, new Scalar(30, 70, 130), -1);
        Cv2.Ellipse(t['T'], new Point(32, 30), new Size(9, 5), 0, 0, 360, new Scalar(30, 235, 250), -1);
        return t;
    }

    private static Mat With(Mat tile, Shape shape, Scalar colour)
    {
        var m = tile.Clone();
        const double h = 38;
        Stamp(m, shape, (Side - h * shape.Aspect) / 2, (Side - h) / 2, h, colour);
        return m;
    }

    private static Shape Symbol(GameMode mode) => mode switch
    {
        GameMode.Classic => Templates.Trophy, GameMode.Flags => Templates.Pennant, GameMode.Detonation => Templates.Gear,
        GameMode.Taps => Templates.Hand, _ => Templates.Chest,
    };

    private static void Paste(Mat what, Mat onto, int x, int y)
    {
        using var roi = new Mat(onto, new Rect(x, y, what.Width, what.Height));
        what.CopyTo(roi);
    }

    /// <summary>Pinta a forma na altura pedida, com a borda suavizada.</summary>
    private static void Stamp(Mat onto, Shape shape, double x, double y, double height, Scalar colour)
    {
        using var cover = new Mat();
        Cv2.Resize(shape.Mask, cover, new Size(Math.Round(height * shape.Aspect), Math.Round(height)), 0, 0, InterpolationFlags.Linear);
        Blend(onto, cover, (int)Math.Round(x), (int)Math.Round(y), colour);
    }

    private static void Blend(Mat onto, Mat cover, int x, int y, Scalar colour)
    {
        int rows = cover.Rows, cols = cover.Cols;
        for (var r = 0; r < rows; r++)
            for (var c = 0; c < cols; c++)
            {
                var k = cover.At<byte>(r, c) / 255.0;
                var p = onto.At<Vec3b>(y + r, x + c);
                byte Mix(byte under, double ink) => (byte)Math.Round(under * (1 - k) + ink * k);
                onto.Set(y + r, x + c, new Vec3b(Mix(p.Item0, colour.Val0), Mix(p.Item1, colour.Val1), Mix(p.Item2, colour.Val2)));
            }
    }

    private static void Number(Mat onto, int value, int x, int y, Scalar colour)
    {
        const int h = 28;
        foreach (var d in value.ToString())
        {
            if (Templates.CounterDigits.FirstOrDefault(t => t.Name[0] == d) is { } shape)
            {
                Stamp(onto, shape, x, y, h, colour);
                x += (int)Math.Round(h * shape.Aspect) + 4;
                continue;
            }
            // O leitor não tem modelo do 8: reconhece-o pelos dois furos.
            using var eight = new Mat(h, 19, MatType.CV_8UC1, Scalar.All(0));
            Cv2.Ellipse(eight, new Point(9, 7), new Size(6, 5), 0, 0, 360, Scalar.All(255), 4);
            Cv2.Ellipse(eight, new Point(9, 19), new Size(7, 6), 0, 0, 360, Scalar.All(255), 4);
            Blend(onto, eight, x, y, colour);
            x += 23;
        }
    }
}
