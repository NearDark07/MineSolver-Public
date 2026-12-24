using System.Runtime.InteropServices;
using MineSolver.Automation;

namespace MineSolver.Automation.Tests;

/// <summary>Retenção e gravação, em pasta temporária. Os arquivos "particulares" são inventados aqui.</summary>
public sealed class ManagedFilesTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("minesolver-teste-").FullName;
    private string Captures => Path.Combine(_root, "capturas");
    private string Logs => Path.Combine(_root, "registros");
    private static readonly DateTime Start = new(2026, 1, 2, 3, 4, 5);

    public void Dispose() => Directory.Delete(_root, true);

    private static void Image(Stream s) => s.Write([1, 2, 3]);
    private SaveResult Save(int minute, int keep = 1000) => ManagedFiles.SaveCapture(Captures, Start.AddMinutes(minute), Image, "teste", "7", "#1#", keep);
    private string Put(string dir, string name, string text = "conteúdo particular")
    {
        Directory.CreateDirectory(dir);
        var p = Path.Combine(dir, name);
        File.WriteAllText(p, text);
        return p;
    }

    [Fact]
    public void OnlyTheNewestOwnCapturesStay()
    {
        for (var i = 0; i < 12; i++) Assert.True(Save(i, 5).Saved);
        var left = Directory.GetFiles(Captures).Select(Path.GetFileName).Order().ToArray();
        Assert.Equal(10, left.Length); // cinco imagens e os textos delas
        Assert.Contains("20260102-031105-000.png", left);
        Assert.Contains("20260102-031505-000.txt", left);
        Assert.DoesNotContain("20260102-031005-000.png", left);
    }

    /// <summary>Relógio atrasado: a captura recém-gravada parece a mais antiga, mas não pode ser apagada pela própria limpeza.</summary>
    [Fact]
    public void TheCaptureJustSavedAlwaysStays()
    {
        for (var i = 1; i <= 5; i++) Save(i, 5);
        var r = Save(0, 5);
        Assert.True(r.Saved && File.Exists(r.Path));
        Assert.Equal(5, Directory.GetFiles(Captures, "*.png").Length);
    }

    /// <summary>Uma imagem do usuário salva por cima de uma captura, com o mesmo nome, não é mais do aplicativo.</summary>
    [Fact]
    public void AnImageReplacedByTheUserIsNotDeleted()
    {
        var path = Save(0).Path!;
        File.WriteAllText(path, "outra imagem");
        ManagedFiles.PruneCaptures(Captures, 0);
        Assert.True(File.Exists(path) && File.Exists(Path.ChangeExtension(path, ".txt")));
    }

    [Fact]
    public void PrivateFilesInTheCapturesFolderAreNeverDeleted()
    {
        string[] mine =
        [
            Put(Captures, "ferias.png"), Put(Captures, "ferias.txt"), Put(Captures, "anotacoes.txt"), Put(Captures, "20250101.png"),
            Put(Captures, "20250101-101010-123 (1).png"), Put(Captures, "IMG_20250101-101010-123.png"), Put(Captures, "20250101-101010-123.png.bak"),
            Put(Captures, "20250101-101010-12.png"), Put(Captures, "20250101_101010_123.png"), Put(Captures, "20250101-101010-123.PNG"),
            Put(Captures, "20259901-101010-123.png"),                                                             // data impossível
            Put(Captures, "20250102-101010-123.png"),                                                             // nome igual, sem o texto do aplicativo
            Put(Captures, "20250103-101010-123.png"), Put(Captures, "20250103-101010-123.txt", "minha legenda"),  // com um texto que não é dele
            Put(Path.Combine(Captures, "minhas"), "20250104-101010-123.png"), Put(Path.Combine(Captures, "minhas"), "20250104-101010-123.txt", "motivo=x\ncontador=1\n"),
        ];
        for (var i = 0; i < 8; i++) Save(i, 2);
        ManagedFiles.PruneCaptures(Captures, 0);
        Assert.All(mine, p => Assert.True(File.Exists(p), p));
        Assert.Equal(mine.Length, Directory.GetFiles(Captures, "*", SearchOption.AllDirectories).Length);
    }

    [Fact]
    public void PrivateFilesInTheLogFolderAreNeverDeleted()
    {
        string[] mine =
        [
            Put(Logs, "diario.log"), Put(Logs, "servidor-20250101.log"), Put(Logs, "20250101.log", "log de outro programa"), Put(Logs, "20250102.log", ""),
            Put(Logs, "20251399.log", "10:00:00.000 x"), Put(Logs, "20250103.txt", "10:00:00.000 x"), Put(Logs, "20250104.copia.log", "10:00:00.000 x"),
        ];
        for (var d = 0; d < 12; d++) Assert.True(ManagedFiles.AppendLog(Logs, Start.AddDays(d), "linha", 7, 1000));
        Assert.All(mine, p => Assert.True(File.Exists(p), p));
        Assert.Equal(mine.Length + 7, Directory.GetFiles(Logs).Length);
    }

    [Fact]
    public void AFullLogIsRotatedOnlyOverAnOwnFile()
    {
        for (var i = 0; i < 60; i++) ManagedFiles.AppendLog(Logs, Start, "linha comprida o bastante", 7, 500);
        Assert.True(File.Exists(Path.Combine(Logs, "20260102.anterior.log")));
        var other = Put(Logs, "20260103.anterior.log");
        for (var i = 0; i < 60; i++) ManagedFiles.AppendLog(Logs, Start.AddDays(1), "linha comprida o bastante", 7, 500);
        Assert.Equal("conteúdo particular", File.ReadAllText(other));
    }

    /// <summary>Se a pasta do aplicativo virou um atalho para outra, nada é apagado do outro lado.</summary>
    [Fact]
    public void ARedirectedFolderIsLeftAlone()
    {
        var outside = Path.Combine(_root, "fora");
        for (var i = 0; i < 5; i++) ManagedFiles.SaveCapture(outside, Start.AddMinutes(i), Image, "x", null, "", 1000);
        Junction(Captures, outside);
        Assert.Equal(5, Directory.GetFiles(Captures, "*.png").Length); // o redirecionamento funciona
        Assert.Equal(0, ManagedFiles.PruneCaptures(Captures, 0));
        Assert.Equal(10, Directory.GetFiles(outside).Length);
        Directory.Delete(Captures); // remove só o redirecionamento
    }

    private static void Junction(string link, string target)
    {
        using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, target]) { RedirectStandardOutput = true, CreateNoWindow = true })!;
        p.WaitForExit();
        Assert.Equal(0, p.ExitCode);
    }

    [Fact]
    public void ASaveIsReportedOnlyWhenBothFilesAreThere()
    {
        var ok = Save(0);
        Assert.True(ok.Saved);
        Assert.Null(ok.Error);
        Assert.True(File.Exists(ok.Path) && File.Exists(Path.ChangeExtension(ok.Path, ".txt")));
        Assert.True(ManagedFiles.IsCapture(new FileInfo(ok.Path!)));
    }

    public static TheoryData<Exception> Failures => [new IOException("disco cheio"), new UnauthorizedAccessException("sem permissão"), new ExternalException("codificador"), new ArgumentException("imagem inválida")];

    [Theory]
    [MemberData(nameof(Failures))]
    public void AFailedSaveIsReportedAndLeavesNothingBehind(Exception failure)
    {
        var r = ManagedFiles.SaveCapture(Captures, Start, s => { s.Write([1]); throw failure; }, "x", null, "", 5);
        Assert.False(r.Saved);
        Assert.Equal(failure.Message, r.Error);
        Assert.Empty(Directory.GetFiles(Captures));
    }

    [Fact]
    public void AnImpossibleFolderIsAFailureAndNotAnException()
    {
        Put(_root, "capturas"); // um arquivo ocupa o nome da pasta
        Put(_root, "registros");
        Assert.False(Save(0).Saved);
        Assert.False(ManagedFiles.AppendLog(Logs, Start, "x", 7, 1000));
    }

    /// <summary>Uma captura nunca é gravada por cima de um arquivo que já existia, e a falha não o apaga.</summary>
    [Fact]
    public void AnExistingFileIsNotOverwritten()
    {
        var other = Put(Captures, "20260102-030405-000.png");
        Assert.False(Save(0).Saved);
        Assert.Equal("conteúdo particular", File.ReadAllText(other));
        var notes = Put(Captures, "20260102-030505-000.txt");
        Assert.False(Save(1).Saved);
        Assert.Equal("conteúdo particular", File.ReadAllText(notes));
        Assert.False(File.Exists(Path.ChangeExtension(notes, ".png")));
    }

    [Fact]
    public void AReadOnlyLogDoesNotReachTheCaller()
    {
        ManagedFiles.AppendLog(Logs, Start, "x", 7, 1000);
        var log = Directory.GetFiles(Logs).Single();
        File.SetAttributes(log, FileAttributes.ReadOnly);
        try { Assert.False(ManagedFiles.AppendLog(Logs, Start, "y", 7, 1000)); }
        finally { File.SetAttributes(log, FileAttributes.Normal); }
    }
}
