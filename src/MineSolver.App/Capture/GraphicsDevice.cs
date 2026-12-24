using System.Runtime.InteropServices;

namespace MineSolver.App.Capture;

/// <summary>Referência a um objeto COM do Windows, chamado pela posição do método na tabela da interface.</summary>
internal sealed unsafe class ComRef(IntPtr p) : IDisposable
{
    [DllImport("combase.dll", CharSet = CharSet.Unicode)] private static extern int WindowsCreateString(string s, int length, out IntPtr h);
    [DllImport("combase.dll")] private static extern int WindowsDeleteString(IntPtr h);
    [DllImport("combase.dll")] private static extern int RoGetActivationFactory(IntPtr name, in Guid iid, out IntPtr factory);
    [DllImport("ole32.dll")] private static extern int CoIncrementMTAUsage(out IntPtr cookie);

    // As classes do Windows usadas aqui não dependem de thread; basta o COM estar ativo no processo.
    static ComRef() => Marshal.ThrowExceptionForHR(CoIncrementMTAUsage(out _));

    private IntPtr _p = p;

    public static implicit operator IntPtr(ComRef r) => r._p != 0 ? r._p : throw new ObjectDisposedException(nameof(ComRef));
    public void* this[int method] => (*(void***)(IntPtr)this)[method];

    public static ComRef Factory(string name, string iid)
    {
        Marshal.ThrowExceptionForHR(WindowsCreateString(name, name.Length, out var h));
        try
        {
            Marshal.ThrowExceptionForHR(RoGetActivationFactory(h, new Guid(iid), out var f));
            return new ComRef(f);
        }
        finally { _ = WindowsDeleteString(h); }
    }

    public ComRef As(string iid)
    {
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(this, new Guid(iid), out var other));
        return new ComRef(other);
    }

    /// <summary>Encerra o objeto (IClosable) e solta a referência.</summary>
    public void Close()
    {
        if (_p == 0) return;
        try { using var c = As("30D5A829-7FA4-4026-83BB-D75BAE4EA99E"); _ = ((delegate* unmanaged<IntPtr, int>)c[6])(c); }
        finally { Dispose(); }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _p, 0) is var p and not 0) Marshal.Release(p);
    }
}

/// <summary>Dispositivo Direct3D 11 da captura e a cópia de um quadro para a memória comum.</summary>
internal sealed unsafe class GraphicsDevice : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct TextureDesc { public int Width, Height, MipLevels, ArraySize, Format, Samples, Quality, Usage, Bind, Cpu, Misc; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Mapped { public byte* Data; public int RowPitch, DepthPitch; }

    private readonly ComRef _device, _context;
    private ComRef? _staging;
    private int _width, _height;

    /// <summary>O mesmo dispositivo, na forma que a captura do Windows recebe (IDirect3DDevice).</summary>
    public ComRef WinRt { get; }

    public GraphicsDevice()
    {
        // D3D_DRIVER_TYPE_HARDWARE = 1, D3D11_CREATE_DEVICE_BGRA_SUPPORT = 0x20, D3D11_SDK_VERSION = 7
        Marshal.ThrowExceptionForHR(Native.D3D11CreateDevice(0, 1, 0, 0x20, 0, 0, 7, out var device, out _, out var context));
        (_device, _context) = (new ComRef(device), new ComRef(context));
        try
        {
            // A captura usa o dispositivo em outra thread.
            using (var threads = _device.As("9B7E4E00-342C-4106-A19F-4F2704F689F0"))
                ((delegate* unmanaged<IntPtr, int, int>)threads[5])(threads, 1); // SetMultithreadProtected
            using var dxgi = _device.As("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
            Marshal.ThrowExceptionForHR(Native.CreateDirect3D11DeviceFromDXGIDevice(dxgi, out var winrt));
            WinRt = new ComRef(winrt);
        }
        catch { _context.Dispose(); _device.Dispose(); throw; }
    }

    public Frame Read(ComRef surface, TimeSpan time)
    {
        using var access = surface.As("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"); // IDirect3DDxgiInterfaceAccess
        var iid = new Guid("6F15AAF2-D208-4E89-9AB4-489535D34F9C");            // ID3D11Texture2D
        IntPtr t;
        Marshal.ThrowExceptionForHR(((delegate* unmanaged<IntPtr, Guid*, IntPtr*, int>)access[3])(access, &iid, &t));
        using var texture = new ComRef(t);
        TextureDesc d;
        ((delegate* unmanaged<IntPtr, TextureDesc*, void>)texture[10])(texture, &d);
        if (_staging is null || d.Width != _width || d.Height != _height)
        {
            _staging?.Dispose();
            _staging = null;
            // D3D11_USAGE_STAGING = 3, D3D11_CPU_ACCESS_READ = 0x20000
            var copy = d with { MipLevels = 1, ArraySize = 1, Samples = 1, Quality = 0, Usage = 3, Bind = 0, Cpu = 0x20000, Misc = 0 };
            IntPtr s;
            Marshal.ThrowExceptionForHR(((delegate* unmanaged<IntPtr, TextureDesc*, void*, IntPtr*, int>)_device[5])(_device, &copy, null, &s)); // CreateTexture2D
            (_staging, _width, _height) = (new ComRef(s), d.Width, d.Height);
        }
        ((delegate* unmanaged<IntPtr, IntPtr, IntPtr, void>)_context[47])(_context, _staging, texture); // CopyResource
        Mapped m;
        Marshal.ThrowExceptionForHR(((delegate* unmanaged<IntPtr, IntPtr, int, int, int, Mapped*, int>)_context[14])(_context, _staging, 0, 1, 0, &m)); // Map, leitura
        try
        {
            var pixels = new byte[d.Width * d.Height * 4];
            for (var y = 0; y < d.Height; y++) new ReadOnlySpan<byte>(m.Data + (long)y * m.RowPitch, d.Width * 4).CopyTo(pixels.AsSpan(y * d.Width * 4));
            return new Frame(d.Width, d.Height, pixels, time);
        }
        finally { ((delegate* unmanaged<IntPtr, IntPtr, int, void>)_context[15])(_context, _staging, 0); } // Unmap
    }

    public void Dispose()
    {
        _staging?.Dispose();
        WinRt.Dispose();
        _context.Dispose();
        _device.Dispose();
    }
}
