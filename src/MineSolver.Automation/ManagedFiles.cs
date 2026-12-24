using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace MineSolver.Automation;

/// <param name="Path">Arquivo gravado por inteiro, ou null.</param>
/// <param name="Error">Por que não foi gravado, ou null.</param>
public sealed record SaveResult(string? Path, string? Error)
{
    public bool Saved => Path is not null;
}

/// <summary>
/// Capturas e registros do aplicativo, com tamanho limitado. Só é apagado o arquivo que tem o nome E o conteúdo que o aplicativo
/// grava; qualquer outro que esteja na pasta, inclusive com nome parecido, fica como está. Na dúvida, nada é apagado.
/// </summary>
public static partial class ManagedFiles
{
    [GeneratedRegex(@"\A([0-9]{8}-[0-9]{6}-[0-9]{3})\.png\z", RegexOptions.CultureInvariant)] private static partial Regex CaptureName();
    [GeneratedRegex(@"\A([0-9]{8})(\.anterior)?\.log\z", RegexOptions.CultureInvariant)] private static partial Regex LogName();
    [GeneratedRegex(@"\A[0-9]{2}:[0-9]{2}:[0-9]{2}\.[0-9]{3} ", RegexOptions.CultureInvariant)] private static partial Regex LogLine();

    private const string Stamp = "yyyyMMdd-HHmmss-fff", Day = "yyyyMMdd";

    private static bool IsDate(string text, string format) => DateTime.TryParseExact(text, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    /// <summary>Existe e não é link nem redirecionamento.</summary>
    private static bool IsPlain(FileSystemInfo f) => f.Exists && !f.Attributes.HasFlag(FileAttributes.ReparsePoint) && f.LinkTarget is null;

    private static string[] FirstLines(string path, int count)
    {
        var start = new char[4096];
        using var r = new StreamReader(path);
        return [.. new string(start, 0, r.ReadBlock(start)).Split('\n').Take(count)];
    }

    /// <summary>Captura do aplicativo: nome com data válida e, ao lado, o texto que ele grava, com o resumo SHA-256 desta mesma imagem.</summary>
    public static bool IsCapture(FileInfo png)
    {
        if (CaptureName().Match(png.Name) is not { Success: true } m || !IsDate(m.Groups[1].Value, Stamp) || !IsPlain(png)) return false;
        var notes = new FileInfo(Path.ChangeExtension(png.FullName, ".txt"));
        return IsPlain(notes) && FirstLines(notes.FullName, 3) is [var why, var counter, var image] && why.StartsWith("motivo=", StringComparison.Ordinal)
            && counter.StartsWith("contador=", StringComparison.Ordinal) && image.TrimEnd('\r') == Fingerprint(png.FullName);
    }

    private static string Fingerprint(string path)
    {
        using var s = File.OpenRead(path);
        return "imagem=" + Convert.ToHexStringLower(SHA256.HashData(s));
    }

    /// <summary>Registro do aplicativo: nome com data válida e primeira linha com o horário que ele escreve.</summary>
    public static bool IsLog(FileInfo log)
        => LogName().Match(log.Name) is { Success: true } m && IsDate(m.Groups[1].Value, Day) && IsPlain(log)
            && FirstLines(log.FullName, 1) is [var line] && LogLine().IsMatch(line);

    /// <summary>Mantém as capturas mais novas (o nome começa pela data). Devolve quantas foram apagadas.</summary>
    public static int PruneCaptures(string dir, int keep) => Prune(dir, keep, IsCapture, Delete);

    private static void Delete(FileInfo capture) { capture.Delete(); File.Delete(Path.ChangeExtension(capture.FullName, ".txt")); }

    public static int PruneLogs(string dir, int keep) => Prune(dir, keep, IsLog, f => f.Delete());

    private static int Prune(string dir, int keep, Func<FileInfo, bool> ours, Action<FileInfo> delete)
    {
        var deleted = 0;
        try
        {
            var folder = new DirectoryInfo(dir);
            // Uma pasta que aponta para outro lugar não é mais a pasta do aplicativo.
            if (!IsPlain(folder)) return 0;
            foreach (var old in folder.GetFiles("*", SearchOption.TopDirectoryOnly).Where(f => Try(() => ours(f)))
                .OrderByDescending(f => f.Name, StringComparer.Ordinal).Skip(Math.Max(0, keep)))
                if (Try(() => { delete(old); return true; })) deleted++;
        }
        catch (Exception x) when (IsDisk(x)) { }
        return deleted;
    }

    private static bool Try(Func<bool> f) { try { return f(); } catch (Exception x) when (IsDisk(x)) { return false; } }

    /// <summary>Falhas de disco, de permissão ou do codificador de imagem ao gravar.</summary>
    public static bool IsDisk(Exception x) => x is IOException or UnauthorizedAccessException or System.Security.SecurityException or ExternalException or NotSupportedException;

    /// <summary>
    /// Grava uma captura e o texto que a acompanha. Só há sucesso com os dois completos; numa falha, o que este pedido começou a
    /// gravar é desfeito.
    /// </summary>
    public static SaveResult SaveCapture(string dir, DateTime now, Action<Stream> image, string why, string? counter, string board, int keep)
    {
        string? png = null, txt = null;
        try
        {
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, now.ToString(Stamp, CultureInfo.InvariantCulture) + ".png");
            var notes = Path.ChangeExtension(path, ".txt");
            using (var s = new FileStream(path, FileMode.CreateNew)) { png = path; image(s); s.Flush(true); }
            using (var s = new FileStream(notes, FileMode.CreateNew)) { txt = notes; using var w = new StreamWriter(s); w.Write(string.Join(Environment.NewLine, [$"motivo={OneLine(why)}", $"contador={counter ?? "?"}", Fingerprint(path), board])); }
            Prune(dir, keep - 1, f => f.FullName != Path.GetFullPath(path) && IsCapture(f), Delete); // a recém-gravada sempre fica
            return new SaveResult(path, null);
        }
        catch (Exception x) // também as do codificador de imagem, que variam
        {
            foreach (var partial in new[] { png, txt }) if (partial is not null) Try(() => { File.Delete(partial); return true; });
            return new SaveResult(null, x.Message);
        }
    }

    private static string OneLine(string s) => s.ReplaceLineEndings(" ");

    /// <summary>Acrescenta uma linha ao registro do dia. Uma falha nunca chega a quem chama.</summary>
    public static bool AppendLog(string dir, DateTime now, string line, int keepFiles, long maxBytes) => Try(() =>
    {
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, now.ToString(Day, CultureInfo.InvariantCulture) + ".log");
        var file = new FileInfo(path);
        if (!file.Exists) PruneLogs(dir, keepFiles - 1); // dia novo: descarta os antigos
        else if (file.Length > maxBytes && IsLog(file))
        {
            var previous = new FileInfo(Path.ChangeExtension(path, ".anterior.log"));
            if (!previous.Exists || IsLog(previous)) file.MoveTo(previous.FullName, true);
        }
        File.AppendAllText(path, $"{now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)} {OneLine(line)}{Environment.NewLine}");
        return true;
    });
}
