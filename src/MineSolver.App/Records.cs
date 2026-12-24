using MineSolver.Automation;
using MineSolver.Vision;

namespace MineSolver.App;

/// <summary>Números que o usuário confirmou na tela, guardados ao lado do aplicativo.</summary>
internal static class ConfirmedNumbers
{
    private static string PathOf => Path.Combine(AppContext.BaseDirectory, "numeros-confirmados.txt");

    public static int[] Load()
    {
        try { return [.. File.ReadAllLines(PathOf).Select(l => int.TryParse(l, out var n) ? n : -1).Where(n => n is >= 3 and <= 8).Distinct()]; }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { return []; }
    }

    public static void Save(IEnumerable<int> numbers) => File.WriteAllLines(PathOf, numbers.Order().Select(n => n.ToString()));
}

/// <summary>Capturas preservadas e registro da automação. Tudo local e com tamanho limitado: não é histórico de partidas.</summary>
internal static class Records
{
    private const int KeptCaptures = 30, KeptLogDays = 7;
    private const long MaxLogBytes = 2 * 1024 * 1024;
    private static readonly Lock Writing = new();

    /// <summary>Grava a captura. Só diz que gravou depois de gravar; uma falha volta como resultado, não como exceção.</summary>
    public static SaveResult Keep(Snapshot shot, Reading? reading, string? why)
        => ManagedFiles.SaveCapture(Path.Combine(AppContext.BaseDirectory, "capturas"), DateTime.Now, shot.SavePng, why ?? "salva pelo usuário",
            reading?.Counter?.ToString(), reading?.Board?.ToString() ?? reading?.Failure ?? "", KeptCaptures);

    /// <summary>O registro nunca interrompe a automação: uma falha de gravação é ignorada.</summary>
    public static void Log(string line)
    {
        lock (Writing) ManagedFiles.AppendLog(Path.Combine(AppContext.BaseDirectory, "registros"), DateTime.Now, line, KeptLogDays, MaxLogBytes);
    }
}
