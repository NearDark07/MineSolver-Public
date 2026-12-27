using MineSolver.Core;

namespace MineSolver.App.Capture;

/// <summary>Localiza a janela do jogo pela identidade do pacote. Títulos de janelas não são consultados.</summary>
internal sealed partial record GameWindow(IntPtr Frame, IntPtr Core, uint GamePid, string Evidence)
{
    public const string Family = "Microsoft.MicrosoftMinesweeper_8wekyb3d8bbwe";
    private const string FrameClass = "ApplicationFrameWindow";
    private const string CoreClass = "Windows.UI.Core.CoreWindow";

    public sealed record Result(List<GameWindow> Found);

    public static Result Detect()
    {
        var found = new List<GameWindow>();

        Native.EnumWindows((h, _) =>
        {
            if (At(h) is { } game) found.Add(game);
            return true;
        }, IntPtr.Zero);

        return new Result(found);
    }

    public static bool IsGame(IntPtr h) => h != IntPtr.Zero && At(h) is not null;

    /// <summary>A janela h, se for a do jogo.</summary>
    private static GameWindow? At(IntPtr h)
    {
        if (Native.Class(h) != FrameClass) return null;
        var core = FindCore(h);
        var pid = core == IntPtr.Zero ? 0 : Native.Pid(core);
        var family = pid == 0 ? null : Native.PackageFamily(pid);
        var aumid = Native.Aumid(h);
        var byCore = family == Family;
        var byAumid = aumid?.StartsWith(Family + "!", StringComparison.OrdinalIgnoreCase) == true;
        // Se as duas evidências existirem, precisam concordar.
        return (byCore || byAumid) && (family is null || byCore) && (aumid is null || byAumid)
            ? new GameWindow(h, core, pid, $"pacote pelo processo: {(byCore ? "sim" : "indisponível")}; pacote pelo AUMID: {(byAumid ? "sim" : "indisponível")}")
            : null;
    }

    public static GameWindow Single()
    {
        var r = Detect();
        return r.Found.Count switch
        {
            1 => r.Found[0],
            0 => throw new InvalidOperationException(Texts.GameNotFound),
            _ => throw new InvalidOperationException(Texts.SeveralGames(r.Found.Count)),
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
}
