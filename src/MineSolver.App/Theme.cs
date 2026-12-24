using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace MineSolver.App;

/// <summary>Cores claras e escuras da interface. A escolha fica guardada ao lado do aplicativo; o padrão é o claro.</summary>
internal static class Theme
{
    public static bool Dark { get; private set; }

    //  nome                 claro      escuro
    private static readonly (string Key, string Light, string Night)[] Colours =
    [
        ("Back", "#F3F4F7", "#1B1D23"), ("Fore", "#1F2430", "#E6E8EE"), ("CardBack", "#FFFFFF", "#24272F"), ("CardLine", "#DDE0E7", "#363A45"),
        ("ButtonBack", "#FFFFFF", "#2E323C"), ("ButtonLine", "#C4C9D4", "#4A4F5C"), ("Hover", "#E5EEFB", "#3A4252"), ("Dim", "#5B6272", "#A0A7B5"),
        ("Warn", "#A35200", "#FFB45C"), ("SafeText", "#009646", "#4FD68A"), ("MineText", "#CD1E1E", "#FF7A7A"), ("UnsureText", "#AA00BE", "#E08CF0"),
        ("ConfirmBack", "#FFF1DC", "#4A3820"),
    ];

    /// <summary>Selo de contagem: fundo e texto claros são a referência; no escuro há um par para cada um.</summary>
    private static readonly Dictionary<string, (string Back, string Fore)> Banners = new()
    {
        ["#E9EBF1"] = ("#2F3440", "#E6E8EE"), ["#D9F2E3"] = ("#173D2A", "#7EE2A8"), ["#F6E3D3"] = ("#46301F", "#FFC48A"),
        ["#FBE0C4"] = ("#4C3114", "#FFC078"), ["#FCEBC0"] = ("#463A18", "#FFD76A"),
    };

    private static string File_ => System.IO.Path.Combine(AppContext.BaseDirectory, "tema.txt");

    public static bool Saved()
    {
        try { return System.IO.File.Exists(File_) && System.IO.File.ReadAllText(File_).Trim() == "escuro"; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    public static void Save(bool dark)
    {
        try { System.IO.File.WriteAllText(File_, dark ? "escuro" : "claro"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // vale só até fechar
    }

    public static Brush Brush(string hex) => BoardView.Frozen((Color)ColorConverter.ConvertFromString(hex));

    public static (Brush Back, Brush Fore) Banner(string back, string fore)
        => Dark && Banners.TryGetValue(back, out var night) ? (Brush(night.Back), Brush(night.Fore)) : (Brush(back), Brush(fore));

    public static void Apply(FrameworkElement root, bool dark)
    {
        Dark = dark;
        foreach (var (key, light, night) in Colours) root.Resources[key] = Brush(dark ? night : light);
        if (Window.GetWindow(root) is { } window) TitleBar(window);
    }

    /// <summary>A barra de título acompanha o tema.</summary>
    public static void TitleBar(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == 0) return;
        var on = Dark ? 1 : 0;
        _ = DwmSetWindowAttribute(handle, 20, ref on, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE
    }

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
