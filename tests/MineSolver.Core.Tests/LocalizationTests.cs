using System.Reflection;
using System.Text.RegularExpressions;
using MineSolver.Core;

namespace MineSolver.Core.Tests;

/// <summary>O idioma é um só para o processo: os testes que o trocam não correm junto com os demais.</summary>
[CollectionDefinition("idioma", DisableParallelization = true)]
public sealed class LanguageCollection;

[Collection("idioma")]
public sealed class LocalizationTests : IDisposable
{
    public void Dispose() => Texts.Language = Language.Portuguese;

    [Theory]
    [InlineData("pt-BR", Language.Portuguese)]
    [InlineData("pt-PT", Language.Portuguese)]
    [InlineData("PT", Language.Portuguese)]
    [InlineData("en-US", Language.English)]
    [InlineData("en-GB", Language.English)]
    [InlineData("es-ES", Language.English)]
    [InlineData("ja-JP", Language.English)]
    [InlineData("", Language.English)]
    public void WindowsPreferenceFallsBackToEnglish(string culture, Language expected) => Assert.Equal(expected, Texts.FromCulture(culture));

    /// <summary>Chama cada texto do catálogo nos dois idiomas, com argumentos quaisquer.</summary>
    private static IEnumerable<(string Name, string Text)> Catalog(Language language)
    {
        Texts.Language = language;
        static object? Sample(Type t) => t == typeof(int) || t == typeof(int?) ? 2 : t == typeof(uint) ? 100u : t == typeof(double) ? 0.5
            : t == typeof(bool) ? true : t == typeof(string) ? "x" : t == typeof(DateTime) ? new DateTime(2026, 1, 2, 3, 4, 5)
            : t == typeof(IReadOnlyList<int>) ? new[] { 1, 2 } : throw new NotSupportedException(t.Name);
        foreach (var m in typeof(Texts).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly).OrderBy(m => m.Name))
        {
            if (m.ReturnType != typeof(string) || m.Name == nameof(Texts.Code)) continue;
            yield return (m.Name, (string)m.Invoke(null, [.. m.GetParameters().Select(p => Sample(p.ParameterType))])!);
        }
    }

    [Fact]
    public void EveryTextExistsInBothLanguages()
    {
        var pt = Catalog(Language.Portuguese).ToArray();
        var en = Catalog(Language.English).ToArray();
        Assert.True(pt.Length > 200, $"catálogo pequeno: {pt.Length}");
        Assert.All(pt.Concat(en), t => Assert.False(string.IsNullOrWhiteSpace(t.Text), t.Name));
        // Nenhum texto em inglês pode ter sobrado em português.
        var leftover = new Regex(@"[áàâãéêíóôõúç]|\b(não|jogo|casa|mina|tabuleiro|clique)\b", RegexOptions.IgnoreCase);
        Assert.All(en, t => Assert.False(leftover.IsMatch(t.Text), $"{t.Name}: {t.Text}"));
    }

    [Fact]
    public void AnalysisFollowsTheLanguage()
    {
        var board = VisualBoard.Parse("1#\n11");
        Texts.Language = Language.English;
        Assert.Equal("1 proven mine to flag.", Analyzer.Analyze(board, mode: GameMode.Flags).Summary);
        Assert.Equal("No guaranteed move. MineSolver does not guess.", Analyzer.Analyze(board).Summary);
        Assert.Equal("Treasure Hunt", GameMode.Treasure.Label());
        Assert.Equal("R2 C3", Texts.Cell(2, 3));
        Texts.Language = Language.Portuguese;
        Assert.Equal("1 mina comprovada para marcar.", Analyzer.Analyze(board, mode: GameMode.Flags).Summary);
    }
}
