using System.Windows;
using System.Windows.Media;
using MineSolver.Core;

namespace MineSolver.App;

/// <summary>Símbolos próprios dos desafios, desenhados em um quadro de 100 x 100 e ampliados para a região.</summary>
internal static class ModeSymbols
{
    private static readonly Dictionary<GameMode, Geometry> Shapes = new()
    {
        // Bandeira triangular com mastro de ponta redonda e base em dois degraus.
        [GameMode.Flags] = Make("M 27,14 A 5,5 0 1 1 37,14 L 37,20 L 82,37 L 37,55 L 37,78 L 27,78 Z M 17,78 L 53,78 L 53,85 L 17,85 Z M 9,85 L 61,85 L 61,93 L 9,93 Z"),
        // Bomba redonda com pavio curvo, faísca e um brilho vazado.
        [GameMode.Detonation] = Make("M 42,34 A 29,29 0 1 0 42.1,34 Z M 37,42 A 22,22 0 0 0 21,58 L 27,60 A 16,16 0 0 1 39,48 Z M 47,24 L 60,31 L 56,39 L 43,32 Z "
            + "M 55,26 C 60,14 70,12 77,19 L 73,24 C 68,19 63,21 60,29 Z M 82,6 L 85,15 L 94,12 L 89,20 L 97,25 L 88,27 L 89,36 L 82,30 L 75,36 L 76,27 L 74,22 L 78,16 Z"),
        // Taça com alças, haste, base e uma estrela vazada.
        [GameMode.Classic] = Make("M 29,10 L 71,10 L 71,17 L 90,17 C 90,38 80,49 67,51 C 63,57 59,60 55,62 L 55,74 L 45,74 L 45,62 C 41,60 37,57 33,51 C 20,49 10,38 10,17 L 29,17 Z "
            + "M 17,24 C 18,34 22,40 29,43 L 29,24 Z M 83,24 C 82,34 78,40 71,43 L 71,24 Z M 50,18 L 53.5,27 L 63,27.5 L 55.5,33.5 L 58,43 L 50,37.5 L 42,43 L 44.5,33.5 L 37,27.5 L 46.5,27 Z "
            + "M 34,74 L 66,74 L 66,82 L 34,82 Z M 26,82 L 74,82 L 74,91 L 26,91 Z"),
        // Dedo indicador tocando, com dois arcos de toque.
        [GameMode.Taps] = Make("M 38,34 A 7,7 0 0 1 52,34 L 52,56 L 71,60 C 79,62 82,66 81,73 L 78,94 L 43,94 L 24,71 C 20,65 27,59 33,63 L 38,68 Z "
            + "M 28,36 A 18,18 0 1 1 62,36 L 56.5,34 A 12,12 0 1 0 33.5,34 Z M 17,40 A 29.5,29.5 0 1 1 73,40 L 67.5,38 A 23.5,23.5 0 1 0 22.5,38 Z"),
        // Baú de tampa curva, com faixas verticais e fecho.
        [GameMode.Treasure] = Make("M 10,45 C 10,24 20,16 32,16 L 68,16 C 80,16 90,24 90,45 L 60,45 L 60,39 L 40,39 L 40,45 Z M 10,51 L 40,51 L 40,61 L 60,61 L 60,51 L 90,51 L 90,86 L 10,86 Z "
            + "M 46,45 L 54,45 L 54,55 L 46,55 Z M 22,57 L 28,57 L 28,80 L 22,80 Z M 72,57 L 78,57 L 78,80 L 72,80 Z"),
    };

    private static Geometry Make(string path)
    {
        var g = Geometry.Parse("F0 " + path); // F0: partes internas ficam vazadas
        g.Freeze();
        return g;
    }

    public static bool Has(GameMode? mode) => mode is { } m && Shapes.ContainsKey(m);

    /// <summary>Desenha o símbolo inteiro e sem distorção no centro da área.</summary>
    public static void Draw(DrawingContext dc, GameMode mode, Rect area, Brush ink)
    {
        var shape = Shapes[mode];
        var b = shape.Bounds;
        var k = 0.76 * Math.Min(area.Width / b.Width, area.Height / b.Height);
        dc.PushTransform(new MatrixTransform(k, 0, 0, k, area.X + area.Width / 2 - k * (b.X + b.Width / 2), area.Y + area.Height / 2 - k * (b.Y + b.Height / 2)));
        dc.DrawGeometry(ink, null, shape);
        dc.Pop();
    }
}
