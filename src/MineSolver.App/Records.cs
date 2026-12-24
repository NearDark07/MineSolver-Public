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

    /// <summary>Deixa só os arquivos mais novos (o nome começa pela data).</summary>
    private static void Prune(string dir, string pattern, int keep)
    {
        foreach (var old in Directory.GetFiles(dir, pattern).OrderDescending(StringComparer.Ordinal).Skip(keep))
        {
            File.Delete(old);
            if (Path.GetExtension(old) == ".png") File.Delete(Path.ChangeExtension(old, ".txt"));
        }
    }

    public static string Keep(Snapshot shot, Reading? reading, string? why)
    {
        var dir = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "capturas")).FullName;
        var path = Path.Combine(dir, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}.png");
        shot.SavePng(path);
        File.WriteAllText(Path.ChangeExtension(path, ".txt"), string.Join(Environment.NewLine,
            [$"motivo={why ?? "salva pelo usuário"}", $"contador={reading?.Counter?.ToString() ?? "?"}", reading?.Board?.ToString() ?? reading?.Failure ?? ""]));
        try { Prune(dir, "*.png", KeptCaptures); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
        return path;
    }

    private static readonly Lock Writing = new();

    public static void Log(string line)
    {
        try
        {
            var dir = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "registros")).FullName;
            var path = Path.Combine(dir, $"{DateTime.Now:yyyyMMdd}.log");
            lock (Writing)
            {
                if (!File.Exists(path)) Prune(dir, "*.log", KeptLogDays - 1); // dia novo: descarta os antigos
                else if (new FileInfo(path).Length > MaxLogBytes) File.Move(path, Path.ChangeExtension(path, ".anterior.log"), true);
                File.AppendAllText(path, $"{DateTime.Now:HH:mm:ss.fff} {line}{Environment.NewLine}");
            }
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } // o registro nunca interrompe a automação
    }
}
