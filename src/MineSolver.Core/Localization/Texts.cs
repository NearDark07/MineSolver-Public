namespace MineSolver.Core;

/// <summary>Idiomas da interface. O idioma do MineSolver não depende do idioma do jogo.</summary>
public enum Language { Portuguese, English }

/// <summary>
/// Todos os textos mostrados ao usuário, com os idiomas lado a lado. Um idioma novo é mais um parâmetro em <see cref="T"/>:
/// o compilador aponta cada texto que faltar. Os registros de diagnóstico não passam por aqui.
/// </summary>
public static partial class Texts
{
    public static Language Language { get; set; } = Language.Portuguese;

    /// <summary>Português para qualquer variante de "pt"; inglês para todos os demais idiomas.</summary>
    public static Language FromCulture(string name)
        => name.Equals("pt", StringComparison.OrdinalIgnoreCase) || name.StartsWith("pt-", StringComparison.OrdinalIgnoreCase) ? Language.Portuguese : Language.English;

    public static string Code(Language language) => language == Language.English ? "en-US" : "pt-BR";

    private static string T(string pt, string en) => Language == Language.English ? en : pt;

    private static string Count(int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";

    /// <summary>Posição de uma casa: linha e coluna, a partir de 1.</summary>
    public static string Cell(int row, int col) => T($"L{row} C{col}", $"R{row} C{col}");

    // ------------------------------------------------------------ modos

    public static string ModeAutomatic => T("Automático", "Automatic");
    public static string ModeNormal => "Normal";
    public static string ModeClassic => T("Clássico", "Classic");
    public static string ModeFlags => T("Bandeiras", "Flags");
    public static string ModeDetonation => T("Detonação", "Detonation");
    public static string ModeTaps => T("Toques", "Taps");
    public static string ModeTreasure => T("Caça ao Tesouro", "Treasure Hunt");
}
