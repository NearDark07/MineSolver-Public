using OpenCvSharp;

namespace MineSolver.Vision;

/// <summary>Máscara de símbolo normalizada. Verified = forma já confirmada no jogo.</summary>
internal sealed record Shape(string Name, Mat Mask, double Aspect, bool Verified);

/// <summary>
/// Formas de referência da leitura. Todas são desenhos próprios, feitos por código com linhas, arcos e polígonos (ver Sketch) ou em
/// uma grade de pontos. O projeto não contém imagens do jogo.
/// </summary>
internal static class Templates
{
    private const int W = 28, H = 32;

    public static readonly Shape Mine = FromSketch("mine", 40, 40,
        "E 20.1 20 14.7 14.6; L 5 20.2 20.5 38.6 20; L 5 21 20.6 2.3 20; L 5.2 22.8 20 20 38; L 5.4 22.5 21.2 20 2; "
        + "L 5.3 22.2 19.3 32.4 32.2; L 5.2 21.5 21.4 7.7 32.4; L 5.4 18.6 22.9 32.5 7.6; L 5.2 19.7 19.8 8 7.6");

    /// <summary>Dígitos do contador. Não há modelo do "8"; ele é reconhecido por ser o único com dois furos.</summary>
    public static readonly Shape[] CounterDigits =
    [
        FromSketch("0", 19.87, 28,
            "A 5.7 9.8 13.9 7.4 12.5 9.1 365.6"),
        FromSketch("1", 18.06, 28,
            "L 5.8 3.6 7.6 10.7 2 10.6 26.9; P 2.3 23.6 18.9 23.4 18.9 29 2.4 29.5"),
        FromSketch("2", 18, 25,
            "A 5 9.2 7.3 6 5.6 199.2 404.9; L 4.5 13.8 11.1 10.2 15.4 3.2 22.1; P 1.2 21.2 16 19.9 22.9 24.8 -2.8 25.4"),
        FromSketch("3", 17, 25,
            "A 4.9 8.2 7 5.5 5.5 196.8 426.9; A 4.9 8.1 17.6 6.3 5.6 301 518.4; L 4 8.2 12 8.1 12.2"),
        FromSketch("4", 19, 25,
            "P 10.7 0.8 16.9 -5.2 16.9 25.5 12.1 27.7 11.9 6.5 5.6 15 18.9 16.4 22 18.5 -3.1 19.6 0 15.4"),
        FromSketch("5", 17, 25,
            "P 3.2 -0.2 16 -2.7 15.6 4.6 6.8 4.9 6.5 9.7 1.6 9.5; A 4.6 7 16.7 7.6 6.4 241.4 487.8"),
        FromSketch("6", 18, 25,
            "A 4.8 9.1 17 6.7 6.3 -2.6 353.4; L 4.9 13 0.1 5.2 9.5 3.3 14.9"),
        FromSketch("7", 18, 25,
            "P -3.3 -0.1 19.2 -0.3 18 3.7 8 24.8 1.9 25.5 12.2 4.7 1.2 4.5"),
        FromSketch("9", 18, 25,
            "A 4.7 9.1 7.8 6.3 6.2 -7.1 366.6; L 4.9 5.4 25.1 12.2 16.5 17.5 7.4"),
    ];

    public static readonly Shape Flag = FromSketch("flag", 30, 39,
        "P 19.9 -0.9 19.3 20.9 1 14.5 1.1 7.5; P 15 -1.3 19.6 -0.5 20 34 15 31; P 5.1 29 25 28.9 24.5 36.9 5 33.8; "
        + "P 0 34 30.6 34 31 39.3 0.3 40");

    public static readonly Shape Question = Drawn("question", true, ".#####.", "#######", "##...##", "....##.", "..###..", ".......", "..###..");

    /// <summary>Números das casas, em grade de 7 linhas. De 1 a 7 já foram confirmados no jogo; o 8 é presumido.</summary>
    public static readonly Shape[] Numbers =
    [
        Drawn("1", true, "..##..", ".###..", "..##..", "..##..", "..##..", "..##..", "######"),
        Drawn("2", true, ".#####.", "##...##", "....###", "..####.", ".####..", "###....", "#######"),
        Drawn("3", true, ".######", "....##.", "...##..", "..####.", ".....##", "##...##", ".#####."),
        Drawn("4", true, "...###.", "..####.", ".##.##.", "##..##.", "#######", "....##.", "....##."),
        Drawn("5", true, "######.", "##.....", "######.", ".....##", ".....##", "##...##", ".#####."),
        Drawn("6", true, "..####.", ".##....", "##.....", "######.", "##...##", "##...##", ".#####."),
        Drawn("7", true, "#######", "##...##", "....##.", "...##..", "..##...", "..##...", "..##..."),
        Drawn("8", false, ".#####.", "##...##", "##...##", ".#####.", "##...##", "##...##", ".#####."),
    ];

    // Símbolos do meio dos desafios.
    public static readonly Shape Trophy = FromSketch("trofeu", 78, 80,
        "P 9.8 1.5 66.9 0 64.1 8 62.5 30 57.2 45.6 44.8 57.2 38.2 66 51.6 67 52.6 75.1 56.3 79.2 57.8 80 20 83.5 23.7 72 23.7 74.1 27.1 66.8 38 67 33 57.9 19.4 44 14 30 15.1 7.7; "
        + "A 5.1 17.5 12.5 15.5 24.8 48.1 166.5; A 5.1 59 12 16.1 28.5 11 95.8; L 5.1 -0.3 14.6 17.2 14.2; L 4.9 60 14.3 80.5 14.5; "
        + "L 6.3 5.6 31.1 25.6 48.5; L 4.4 72.9 29.9 50.4 51.9");

    public static readonly Shape Pennant = FromSketch("bandeira", 64, 74,
        "P -3.7 -4.5 9.1 1.5 9 74.3 0.3 73.5; P 9 3.6 25.2 11 41.8 14 64.6 13.4 50.5 31 35.3 40 20.4 43.7 9.2 43.9");

    public static readonly Shape Gear = FromSketch("engrenagem", 40, 40,
        "E 19.9 20 14.6 14.6; L 5.2 18.7 21.1 37.5 20; L 5.4 19.9 19.6 2.3 20; L 5.3 19.9 20 19.8 37.7; L 5 18.4 20 20 2.2; "
        + "L 5 21.1 20.4 32.4 32.6; L 5.4 17.1 21.7 7.6 32.4; L 5.1 18.1 19.5 32.4 7.6; L 5.2 21.1 21 7.5 7.6");

    public static readonly Shape Hand = FromSketch("mao", 38.46, 42,
        "L 7.2 15.8 3.2 15.8 22.1; P 11.9 18 38.9 18 38.1 33.3 35 38.5 28.3 42 21.7 42 13.7 38 2.3 21.4 2.7 15 6.7 15.5 12.3 22; "
        + "E 20.7 16.9 5.9 4.1; E 28.8 18 3.2 3.3; E 34.1 20 4.1 4.1");

    public static readonly Shape Chest = FromSketch("bau", 78, 73,
        "P -0.4 31.9 5.1 8.4 16.2 -1.1 64.9 -0.5 74.1 11.2 77.5 31.9; "
        + "P 3 35.8 75.3 35.8 75 66.1 83.7 66.8 75.4 73 1.6 73 -2.1 66.5 2.8 66; "
        + "-P 28.4 25.3 48.3 25.3 48.9 38.2 45.1 46 32.9 45.8 28.6 36.6; E 39 33.1 3.1 4.3; L 1.6 39.6 30.3 39.4 40.4");

    /// <summary>Título “Parabéns!” do diálogo de vitória: letras escuras sobre o painel liso.</summary>
    public static readonly Mat WinTitle = Text(270, 62, new Vec3b(55, 51, 47), _ => new Vec3b(200, 185, 176),
        "P -4 8 4.5 8 4.5 48 -4 48; A 8.5 8.2 20.7 12.5 9.9 -61.4 62.7; L 6.7 0.8 11.4 10.2 11.4; L 7 1.6 30.7 10.7 30.7; "
        + "L 8.9 51.7 27.7 51.7 34.1; P 47.7 37.4 55.9 32.2 56.5 48.1 48 48; A 6 43.3 31.2 11.7 9.8 227.6 322.3; "
        + "A 7 42.1 39.7 8.2 6.2 31 279.9; P 66 19.4 74.8 19.6 74.8 47.9 66 48; A 7 83.1 28.4 10.2 5.8 185.1 263.7; "
        + "L 6.3 109.9 23.8 109.5 44.6; P 106.3 31.1 115 30.9 115 48 106.9 48; A 6.1 101.7 31.3 11.1 9.8 227.2 347.3; "
        + "A 6.2 101 39.4 8.8 6.2 23.9 280.6; P 124.8 5.6 133.6 5.5 133.5 48 124.8 48; A 7.9 139.9 33.6 11 12 -3.1 353.6; "
        + "A 7 175.5 34.1 10.8 11.9 53.9 335.6; P 165 30.5 188.9 31 188.9 35.6 161.7 36.6; P 170.3 14.6 177 5.9 185.1 5.9 175.8 15; "
        + "P 196.4 19.4 205.6 19.6 205.3 47.9 196.7 48; A 6.4 213.9 28.9 8.9 6.9 223.7 314; L 8.9 219.6 26.9 219.9 43; "
        + "P 215.8 40.4 224.4 44.5 224.2 48 215.5 47.9; A 6.6 243.9 27.2 8.8 5.7 80.2 311; A 6.2 241.4 40.8 9.3 5.3 -69.4 138; "
        + "P 262.8 8 274 8 272 35.5 263.8 35.4; E 267.8 44.3 5.6 4.4");

    /// <summary>Degradê laranja do botão, com a borda de baixo escurecida.</summary>
    private static Vec3b Orange(int y) => y switch
    {
        50 => new Vec3b(24, 100, 159),
        49 => new Vec3b(37, 142, 205),
        _ => new Vec3b((byte)(16 + 33 * y / 48), (byte)(115 + 62 * y / 48), (byte)(212 + 35 * y / 48)),
    };

    /// <summary>Botão “Novo Jogo”: letras claras sobre o degradê laranja.</summary>
    public static readonly Mat WinNewGame = Text(256, 51, new Vec3b(255, 255, 255), Orange,
        "P 58 16.5 61.5 16.4 62 35.3 58 35.2; P 71.3 16.3 75.2 16.1 75.2 35.2 71.3 35.2; P 57.9 15.7 62.6 16.2 74.9 34.9 70.7 35; "
        + "A 3.2 86.8 28.6 5.6 5.7 -1.2 357.8; P 96 21.8 100.5 21.7 103.3 32.5 106.4 21.6 110.9 21.7 105.5 35.4 101 35.3; "
        + "A 3.5 120 28.4 5.6 5.6 -6.3 350.1; L 4 145.7 17.6 145.5 30.9; A 3.3 141.2 29.2 4 4.7 19.7 121.3; "
        + "A 3.4 159 28.6 5.6 5.8 3.7 362.6; A 3.5 176.6 28.5 5.6 5.5 13.7 346.2; L 3.7 181.4 23.3 181.4 36.7; "
        + "A 3 175 35.4 5.9 5 -9.5 126.5; A 3.2 194.5 28.5 5.6 5.8 -0.8 356.8");

    /// <summary>Título “Congratulations!” do mesmo diálogo com o jogo em inglês.</summary>
    public static readonly Mat WinTitleEnglish = Text(500, 66, new Vec3b(55, 51, 47), _ => new Vec3b(200, 185, 176),
        "A 8.5 27 26 16.75 17.2 65 293; A 8 59.75 31.75 11.5 11.75 -10 355; P 83.75 17.5 92.5 17.5 92.25 46 83.75 46; " +
        "A 7 99 28.5 10.8 8.25 165 325; P 102.25 20.75 111.25 25.25 111.25 46 102.75 46; " +
        "A 7.25 133.75 31.75 11 11.75 4 325; P 140.5 17.5 149 17.5 148.75 49 139.75 53; A 6.5 132 49 12 7.5 -2 129; " +
        "P 159 17.5 167.75 17.5 167.75 46 159 46; A 6 173 29.25 7.5 8 190 290; A 6.5 194.25 37.25 8.75 6.25 0 360; " +
        "P 199.5 23 208.25 26.25 208.25 45.75 200 46; A 6 194.75 27.5 10.75 8 226 341; " +
        "P 220 11 228.75 8.75 228.75 41 220 40; L 6.5 217.75 20.5 232.5 20.5; A 7.75 233 39.25 9 4 100 165; " +
        "P 242.25 17.5 250.75 17.5 251.25 42.5 242.25 37.25; A 6.5 254 36 9.5 7.5 32 149; " +
        "P 261.25 17.5 269.75 17.5 269.75 46 261.25 46; P 280 3.5 288.75 3.5 288.75 46 280 46; " +
        "A 6 307.75 37.5 8 6.25 10 370; P 310.25 28 322.5 24.25 322.75 46.25 314.5 45.5; " +
        "A 5.75 308.75 27.25 11.25 7.5 234 334; P 334.5 11 343 8.75 343 38.25 334.5 37.75; L 6.5 332.5 20.5 347 20.5; " +
        "A 8.5 347.25 38.25 9 5 102 167; E 361.5 8 5 4.5; P 357 17.5 365.75 17.5 365.75 46 357.25 46; " +
        "A 8 389.75 31.75 11.5 11.75 0 360; P 413.75 17.5 422.5 17.5 422.25 45.75 413.75 46.25; " +
        "A 7 428.75 28.75 10.05 8.75 188 338; P 432.25 20.5 441.5 27.5 441.5 46 432.75 46; " +
        "A 6.5 461.25 25.5 9 5.75 92 306; A 6.5 458.25 37.75 9.5 6 268 493; P 479.75 6.25 489 5.75 487.75 33.25 481 33.75; " +
        "E 484.5 42.25 5 4.5");

    /// <summary>Botão “New Game”.</summary>
    public static readonly Mat WinNewGameEnglish = Text(256, 51, new Vec3b(255, 255, 255), Orange,
        "P 58.5 16 62.25 16 62.25 35.25 58.5 35.25; P 72 16 75.75 16.25 75.75 35.25 71.5 33.5; " +
        "P 58.75 16 63 16.25 75.25 35 71.5 35.5; A 2.7 86.75 28.4 5.4 5.85 50 330; L 3 81.5 28.5 91.75 28; " +
        "P 95.25 21.75 98.3 21.25 101.6 31.25 103.5 22.25 107.55 21.25 110.2 31.75 112.6 21.5 116.3 21.5 111.9 35.5 107.65 35 105.15 26 102.65 35.75 97.4 34; " +
        "A 4.1 136.75 25.75 8.25 8.25 49 300; L 4.1 137.25 26 141.75 26.25; L 3.6 142.25 28.5 140.75 29.5; " +
        "A 3.05 152.75 31 4.5 2.95 14 360; P 154.5 22.75 159.05 25.75 159.05 35 155.25 35.5; A 2.3 152.8 26 5 3.5 223 373; " +
        "P 163.25 21.75 167.45 21.75 167.45 35.25 163.25 35.25; A 2.4 172 26 6.3 2.75 203 321; " +
        "P 171.8 21 176.25 22.75 176.25 35.25 172.3 35.25; A 3.9 180.95 26.5 2.05 3.5 243 374; " +
        "P 181 27.75 184.95 24.75 184.95 35.25 181 35.25; A 2.7 195.5 28.4 5.15 5.85 51 358; L 2.75 191.25 28.75 199.5 28");

    /// <summary>Recorta o símbolo e o leva ao tamanho comum. Aceita tons de cinza: a suavização das bordas ajuda em escalas pequenas.</summary>
    public static Mat Normalize(Mat ink)
    {
        var n = new Mat();
        var down = ink.Width >= W && ink.Height >= H;
        Cv2.Resize(ink, n, new Size(W, H), 0, 0, down ? InterpolationFlags.Area : InterpolationFlags.Linear);
        Cv2.Threshold(n, n, 127, 255, ThresholdTypes.Binary);
        return n;
    }

    /// <summary>Interseção sobre união entre máscaras normalizadas.</summary>
    public static double Similarity(Mat a, Mat b)
    {
        using var and = new Mat();
        using var or = new Mat();
        Cv2.BitwiseAnd(a, b, and);
        Cv2.BitwiseOr(a, b, or);
        return Cv2.CountNonZero(or) is var n and > 0 ? (double)Cv2.CountNonZero(and) / n : 0;
    }

    private static Shape FromSketch(string name, double width, double height, string sketch)
    {
        using var m = Sketch.Draw(sketch, width, height, 8);
        return new Shape(name, Normalize(m), width / height, true);
    }

    private static Mat Text(int width, int height, Vec3b ink, Func<int, Vec3b> background, string sketch)
    {
        using var big = Sketch.Draw(sketch, width, height, 4);
        using var cover = new Mat();
        Cv2.Resize(big, cover, new Size(width, height), 0, 0, InterpolationFlags.Area);
        var m = new Mat(height, width, MatType.CV_8UC3);
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var k = cover.At<byte>(y, x) / 255.0;
                var under = background(y);
                byte Mix(byte a, byte b) => (byte)Math.Round(a * (1 - k) + b * k);
                m.Set(y, x, new Vec3b(Mix(under.Item0, ink.Item0), Mix(under.Item1, ink.Item1), Mix(under.Item2, ink.Item2)));
            }
        return m;
    }

    private static Shape Drawn(string name, bool verified, params string[] rows)
    {
        using var m = new Mat(rows.Length, rows[0].Length, MatType.CV_8UC1);
        for (var y = 0; y < rows.Length; y++) for (var x = 0; x < rows[0].Length; x++) m.Set(y, x, (byte)(rows[y][x] == '#' ? 255 : 0));
        using var big = new Mat();
        Cv2.Resize(m, big, new Size(m.Cols * 8, m.Rows * 8), 0, 0, InterpolationFlags.Nearest);
        return new Shape(name, Normalize(big), (double)m.Cols / m.Rows, verified);
    }
}
