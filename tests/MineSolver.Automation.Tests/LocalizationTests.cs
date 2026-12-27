using MineSolver.Automation;
using MineSolver.Core;

namespace MineSolver.Automation.Tests;

/// <summary>O idioma é um só para o processo: os testes que o trocam não correm junto com os demais.</summary>
[CollectionDefinition("idioma", DisableParallelization = true)]
public sealed class LanguageCollection;

[Collection("idioma")]
public sealed class LocalizationTests : IDisposable
{
    public void Dispose() => Texts.Language = Language.Portuguese;

    /// <summary>A parada troca o motivo dentro da mensagem já montada; precisa funcionar também em inglês.</summary>
    [Fact]
    public void StopSourceReplacesTheReasonInEnglish()
    {
        Texts.Language = Language.English;
        var stopped = new RunResult(StopReason.User, $"{Texts.InterruptedByUser} {Texts.PendingClick("R1 C2")}", 0, null, false);
        Assert.Equal($"Interrupted by the F8 key. {Texts.PendingClick("R1 C2")}", stopped.WithSource(Texts.StoppedByKey("F8")).Message);
    }
}
