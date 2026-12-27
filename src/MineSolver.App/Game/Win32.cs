using System.Runtime.InteropServices;
using MineSolver.App.Capture;

namespace MineSolver.App.Game;

/// <summary>Chamadas de entrada e foco. SendInput é privado de propósito: só Clicker, por meio de ClickBatch, gera cliques.</summary>
internal static class Win32
{
    /// <summary>Marca os eventos desta ferramenta, para distingui-los dos do usuário.</summary>
    public const int Signature = 0x4D5333;

    [StructLayout(LayoutKind.Sequential)] private struct MOUSEINPUT { public int Dx, Dy, Data; public uint Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] private struct INPUT { public uint Type; public MOUSEINPUT Mouse; }
    [StructLayout(LayoutKind.Sequential)] public struct MSG { public IntPtr Hwnd; public uint Message; public IntPtr W, L; public uint Time; public Native.POINT P; public uint Private; }
    [StructLayout(LayoutKind.Sequential)] public struct MOUSEHOOK { public Native.POINT P; public uint Data, Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int Size; public Native.RECT Monitor, Work; public uint Flags; }
    public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);

    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Native.POINT p);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, IntPtr proc);
    [DllImport("user32.dll")] public static extern int GetMessageW(out MSG m, IntPtr h, uint min, uint max);
    [DllImport("user32.dll")] public static extern bool PeekMessageW(out MSG m, IntPtr h, uint min, uint max, uint remove);
    [DllImport("user32.dll")] public static extern bool PostThreadMessageW(uint thread, uint msg, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookExW(int id, HookProc proc, IntPtr mod, uint thread);
    [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandleW(string? name);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(Native.POINT p, uint flags);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll")] public static extern bool GetMonitorInfoW(IntPtr m, ref MONITORINFO i);
    [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);

    private const uint MOVE = 1, LDOWN = 2, LUP = 4, RDOWN = 8, RUP = 0x10, VIRTUALDESK = 0x4000, ABSOLUTE = 0x8000;

    private static INPUT Mouse(uint flags, int dx = 0, int dy = 0) => new() { Mouse = new MOUSEINPUT { Dx = dx, Dy = dy, Flags = flags, Extra = Signature } };

    private static INPUT MoveTo(int x, int y)
    {
        // O Windows converte n -> piso(n * largura / 65536); arredondar para cima devolve o pixel exato.
        int vx = GetSystemMetrics(76), vy = GetSystemMetrics(77), vw = GetSystemMetrics(78), vh = GetSystemMetrics(79);
        return Mouse(MOVE | ABSOLUTE | VIRTUALDESK, (int)(((long)(x - vx) * 65536 + vw - 1) / vw), (int)(((long)(y - vy) * 65536 + vh - 1) / vh));
    }

    private static uint Send(params INPUT[] i) => SendInput((uint)i.Length, i, Marshal.SizeOf<INPUT>());
    private static bool Swapped => GetSystemMetrics(23) != 0;

    public static bool AnyButtonDown => GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0 || GetAsyncKeyState(4) < 0;
    public static bool Move(int x, int y) => Send(MoveTo(x, y)) == 1;

    /// <summary>
    /// Mover, pressionar e soltar em um único lote. O Windows insere o lote inteiro de uma vez, então o processo não pode
    /// ser encerrado com o botão pressionado no meio. Se só parte for aceita, o botão é solto em seguida.
    /// </summary>
    /// <returns>true se um botão chegou a ser pressionado.</returns>
    public static bool ClickBatch(int x, int y, bool left)
    {
        var physicalLeft = left != Swapped;
        INPUT up = Mouse(physicalLeft ? LUP : RUP);
        var n = Send(MoveTo(x, y), Mouse(physicalLeft ? LDOWN : RDOWN), up);
        if (n == 2 && Send(up) != 1) Send(up);
        return n >= 2;
    }

    /// <summary>
    /// Liberação defensiva, quando a soltura de um clique não foi confirmada: solta o botão se ele ainda consta como pressionado.
    /// Soltar nunca abre nem marca nada por si; o clique não é refeito.
    /// </summary>
    /// <returns>true se o botão constava como pressionado e a soltura foi enviada de novo.</returns>
    public static bool ReleaseIfHeld(bool left)
    {
        var physicalLeft = left != Swapped;
        if (GetAsyncKeyState(physicalLeft ? 1 : 2) >= 0) return false;
        return Send(Mouse(physicalLeft ? LUP : RUP)) == 1;
    }
}
