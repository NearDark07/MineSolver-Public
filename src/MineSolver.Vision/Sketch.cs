using System.Globalization;
using OpenCvSharp;

namespace MineSolver.Vision;

/// <summary>
/// Desenho vetorial mínimo. Comandos separados por ponto e vírgula, com coordenadas no tamanho pedido:
/// L espessura x y x y...  linha;  A espessura cx cy rx ry início fim  arco (graus);  P x y x y...  polígono;  E cx cy rx ry  elipse.
/// Um “-” antes do comando apaga em vez de pintar.
/// </summary>
internal static class Sketch
{
    public static Mat Draw(string commands, double width, double height, int scale)
    {
        var m = new Mat((int)Math.Round(height * scale), (int)Math.Round(width * scale), MatType.CV_8UC1, Scalar.All(0));
        foreach (var command in commands.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = command.Split(' ');
            var color = Scalar.All(parts[0][0] == '-' ? 0 : 255);
            var v = parts.Skip(1).Select(p => double.Parse(p, CultureInfo.InvariantCulture)).ToArray();
            int Px(double value) => (int)Math.Round(value * scale);
            Point At(int i) => new(Px(v[i]), Px(v[i + 1]));
            Size Axes(int i) => new(Px(Math.Max(0.1, v[i])), Px(Math.Max(0.1, v[i + 1])));
            switch (parts[0].TrimStart('-'))
            {
                case "L":
                    for (var i = 1; i + 3 < v.Length; i += 2) Cv2.Line(m, At(i), At(i + 2), color, Math.Max(1, Px(v[0])));
                    break;
                case "A": Cv2.Ellipse(m, At(1), Axes(3), 0, v[5], v[6], color, Math.Max(1, Px(v[0]))); break;
                case "P": Cv2.FillPoly(m, [Enumerable.Range(0, v.Length / 2).Select(i => At(2 * i)).ToArray()], color); break;
                case "E": Cv2.Ellipse(m, At(0), Axes(2), 0, 0, 360, color, -1); break;
                default: throw new FormatException($"comando desconhecido: {command}");
            }
        }
        return m;
    }
}
