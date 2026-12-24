using System.Runtime.InteropServices;
using System.Text;

namespace MineSolver.App.Capture;

/// <summary>Chamadas Win32. Não há aqui nenhuma função de envio de mouse ou teclado.</summary>
internal static class Native
{
    public delegate bool EnumProc(IntPtr hwnd, IntPtr l);

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left, Top, Right, Bottom;
        public readonly int Width => Right - Left;
        public readonly int Height => Bottom - Top;
        public override readonly string ToString() => $"({Left},{Top}) {Width}x{Height}";
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    public struct WINDOWPLACEMENT
    {
        public int Length, Flags, ShowCmd;
        public POINT Min, Max;
        public RECT Normal;
    }

    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr h, EnumProc p, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll")] public static extern int GetWindowLongW(IntPtr h, int index);
    [DllImport("user32.dll")] public static extern bool GetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT p);
    [DllImport("user32.dll")] public static extern bool SetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT p);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);

    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern int GetPackageFamilyName(IntPtr process, ref uint len, StringBuilder? name);

    [DllImport("shell32.dll")] private static extern int SHGetPropertyStoreForWindow(IntPtr h, in Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);

    [DllImport("d3d11.dll")]
    public static extern int D3D11CreateDevice(IntPtr adapter, int driverType, IntPtr software, uint flags,
        IntPtr levels, uint levelCount, uint sdk, out IntPtr device, out int level, out IntPtr context);
    [DllImport("d3d11.dll")]
    public static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi, out IntPtr device);

    public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10;
    public const int SW_SHOWMINNOACTIVE = 7, SW_SHOWNOACTIVATE = 4, SW_RESTORE = 9;
    public const uint GA_ROOT = 2;

    public static string Text(IntPtr h) { var s = new StringBuilder(512); GetWindowTextW(h, s, 512); return s.ToString(); }
    public static string Class(IntPtr h) { var s = new StringBuilder(256); GetClassNameW(h, s, 256); return s.ToString(); }
    public static uint Pid(IntPtr h) { GetWindowThreadProcessId(h, out var p); return p; }
    public static RECT Rect(IntPtr h) { GetWindowRect(h, out var r); return r; }

    /// <summary>Limites visíveis da janela, sem as bordas invisíveis de redimensionamento.</summary>
    public static RECT VisibleBounds(IntPtr h)
        => DwmGetWindowAttribute(h, 9, out RECT r, Marshal.SizeOf<RECT>()) == 0 ? r : Rect(h);

    public static int Cloaked(IntPtr h)
        => DwmGetWindowAttribute(h, 14, out int v, sizeof(int)) == 0 ? v : -1;

    public static string? PackageFamily(uint pid)
    {
        var p = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
        if (p == IntPtr.Zero) return null;
        try
        {
            uint len = 0;
            GetPackageFamilyName(p, ref len, null);
            if (len == 0) return null;
            var s = new StringBuilder((int)len);
            return GetPackageFamilyName(p, ref len, s) == 0 ? s.ToString() : null;
        }
        finally { CloseHandle(p); }
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount(out uint n);
        void GetAt(uint i, out PROPERTYKEY k);
        [PreserveSig] int GetValue(in PROPERTYKEY k, out PROPVARIANT v);
        void SetValue(in PROPERTYKEY k, in PROPVARIANT v);
        void Commit();
    }

    [StructLayout(LayoutKind.Sequential)] private struct PROPERTYKEY { public Guid Fmt; public uint Pid; }
    [StructLayout(LayoutKind.Sequential)] private struct PROPVARIANT { public ushort Vt, R1, R2, R3; public IntPtr P; public IntPtr P2; }
    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PROPVARIANT v);

    /// <summary>AppUserModelID associado à janela (identidade do app mesmo com a janela minimizada).</summary>
    public static string? Aumid(IntPtr h)
    {
        if (SHGetPropertyStoreForWindow(h, typeof(IPropertyStore).GUID, out var store) != 0) return null;
        try
        {
            var key = new PROPERTYKEY { Fmt = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Pid = 5 };
            if (store.GetValue(key, out var v) != 0) return null;
            var s = v.Vt == 31 ? Marshal.PtrToStringUni(v.P) : null; // VT_LPWSTR
            PropVariantClear(ref v);
            return s;
        }
        finally { Marshal.ReleaseComObject(store); }
    }
}
