using System.Globalization;
using System.IO;
using MineSolver.Core;

namespace MineSolver.App;

/// <summary>
/// Idioma da interface. Sem escolha guardada vale o do Windows, com inglês para os não suportados. A escolha manual fica ao lado
/// do aplicativo, como a do tema. O idioma do jogo não interfere.
/// </summary>
internal static class LanguageChoice
{
    private static string Preference => Path.Combine(AppContext.BaseDirectory, "idioma.txt");

    /// <summary>A escolha guardada ou, sem ela, o idioma de exibição do Windows. Chamar antes de <see cref="Use"/>.</summary>
    public static Language Initial()
    {
        try { if (File.Exists(Preference)) return Texts.FromCulture(File.ReadAllText(Preference).Trim()); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return Texts.FromCulture(CultureInfo.CurrentUICulture.Name);
    }

    /// <summary>Passa a usar o idioma, inclusive no formato dos números e das horas.</summary>
    public static void Use(Language language)
    {
        Texts.Language = language;
        var culture = CultureInfo.GetCultureInfo(Texts.Code(language));
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = culture;
    }

    public static void Save(Language language)
    {
        try { File.WriteAllText(Preference, Texts.Code(language)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // vale só até fechar
    }
}
