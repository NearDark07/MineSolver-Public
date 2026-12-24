namespace MineSolver.App.Capture;

/// <summary>Localiza a janela do jogo pela identidade do pacote. O título nunca é critério de aceitação.</summary>
internal sealed partial record GameWindow(IntPtr Frame, IntPtr Core, uint GamePid, string Evidence)
{
    public const string Family = "Microsoft.MicrosoftMinesweeper_8wekyb3d8bbwe";
    private const string FrameClass = "ApplicationFrameWindow";
    private const string CoreClass = "Windows.UI.Core.CoreWindow";

    public sealed record Rejected(IntPtr Hwnd, string Class, string Process, string Reason);
    public sealed record Result(List<GameWindow> Found, List<Rejected> SimilarTitles, int TotalWindows);

    public static Result Detect()
    {
        var found = new List<GameWindow>();
        var similar = new List<Rejected>();
        var total = 0;

        Native.EnumWindows((h, _) =>
        {
            total++;
            var cls = Native.Class(h);
            string reason;

            if (cls != FrameClass) reason = $"classe {cls} não é {FrameClass}";
            else
            {
                var core = FindCore(h);
                var pid = core == IntPtr.Zero ? 0 : Native.Pid(core);
                var family = pid == 0 ? null : Native.PackageFamily(pid);
                var aumid = Native.Aumid(h);
                var byCore = family == Family;
                var byAumid = aumid?.StartsWith(Family + "!", StringComparison.OrdinalIgnoreCase) == true;

                // Se as duas evidências existirem, precisam concordar.
                if ((byCore || byAumid) && (family is null || byCore) && (aumid is null || byAumid))
                {
                    found.Add(new GameWindow(h, core, pid,
                        $"pacote pelo processo: {(byCore ? "sim" : "indisponível")}; pacote pelo AUMID: {(byAumid ? "sim" : "indisponível")}"));
                    return true;
                }
                reason = "o pacote não é o do Microsoft Minesweeper";
            }

            // Só registra janelas com título parecido, para não expor títulos de outros aplicativos.
            if (Native.IsWindowVisible(h) && Native.Text(h).Contains("minesweeper", StringComparison.OrdinalIgnoreCase))
                similar.Add(new Rejected(h, cls, ProcessName(Native.Pid(h)), reason));
            return true;
        }, IntPtr.Zero);

        return new Result(found, similar, total);
    }

    public static GameWindow Single()
    {
        var r = Detect();
        return r.Found.Count switch
        {
            1 => r.Found[0],
            0 => throw new InvalidOperationException("Microsoft Minesweeper não encontrado."),
            _ => throw new InvalidOperationException($"{r.Found.Count} janelas do jogo encontradas; ambíguo."),
        };
    }

    private static IntPtr FindCore(IntPtr frame)
    {
        var core = IntPtr.Zero;
        Native.EnumChildWindows(frame, (h, _) =>
        {
            if (Native.Class(h) != CoreClass) return true;
            core = h;
            return false;
        }, IntPtr.Zero);
        return core;
    }

    private static string ProcessName(uint pid)
    {
        try { return System.Diagnostics.Process.GetProcessById((int)pid).ProcessName; }
        catch (ArgumentException) { return "?"; }
    }
}
