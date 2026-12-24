using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MineSolver.App.Capture;

/// <summary>Quadro em BGRA, já recortado para o tamanho de conteúdo informado pela captura.</summary>
internal sealed partial record Frame(int Width, int Height, byte[] Bgra, TimeSpan Time)
{
    public Frame Crop(int x, int y, int w, int h)
    {
        x = Math.Clamp(x, 0, Width); y = Math.Clamp(y, 0, Height);
        w = Math.Clamp(w, 0, Width - x); h = Math.Clamp(h, 0, Height - y);
        var dst = new byte[w * h * 4];
        for (var row = 0; row < h; row++)
            System.Buffer.BlockCopy(Bgra, ((y + row) * Width + x) * 4, dst, row * w * 4, w * 4);
        return new Frame(w, h, dst, Time);
    }
}

/// <summary>
/// Captura de UMA janela por Windows.Graphics.Capture. Só existe o caminho por HWND:
/// captura de monitor não é implementada de propósito.
/// </summary>
internal sealed unsafe partial class WindowCapture : IDisposable
{
    private const int Bgra8 = 87; // DXGI_FORMAT_B8G8R8A8_UNORM, o mesmo valor em DirectXPixelFormat

    private readonly IntPtr _hwnd;
    private readonly GraphicsDevice _device = new();
    private readonly ComRef _item;
    private ComRef _pool, _session;
    private Native.SIZE _size;

    public bool ItemClosed => !Native.IsWindow(_hwnd);

    /// <summary>Quadros que o Windows guarda enquanto ninguém os lê; os seguintes se perdem.</summary>
    public const int Buffers = 2;

    public WindowCapture(IntPtr hwnd)
    {
        _hwnd = hwnd;
        ComRef? item = null;
        try
        {
            _item = item = CreateItem(hwnd);
            Native.SIZE size;
            Check(((delegate* unmanaged<IntPtr, Native.SIZE*, int>)item[7])(item, &size)); // IGraphicsCaptureItem.Size
            _size = size;
            if (size.Width <= 0 || size.Height <= 0) throw new COMException($"CreateForWindow aceitou o HWND, mas o item tem tamanho {size.Width}x{size.Height}");
            (_pool, _session) = Open();
        }
        catch { item?.Dispose(); _device.Dispose(); throw; }
    }

    private static void Check(int hr) => Marshal.ThrowExceptionForHR(hr);

    private static ComRef CreateItem(IntPtr hwnd)
    {
        using (var support = ComRef.Factory("Windows.Graphics.Capture.GraphicsCaptureSession", "2224A540-5974-49AA-B232-0882536F4CB5"))
        {
            byte supported;
            Check(((delegate* unmanaged<IntPtr, byte*, int>)support[6])(support, &supported));
            if (supported == 0) throw new NotSupportedException("Windows.Graphics.Capture indisponível.");
        }
        using var interop = ComRef.Factory("Windows.Graphics.Capture.GraphicsCaptureItem", "3628E81B-3CAC-4C60-B7F4-23CE0E0C3356");
        var iid = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760"); // IGraphicsCaptureItem
        IntPtr item;
        var hr = ((delegate* unmanaged<IntPtr, IntPtr, Guid*, IntPtr*, int>)interop[3])(interop, hwnd, &iid, &item);
        return hr == 0 ? new ComRef(item) : throw new COMException($"CreateForWindow falhou (0x{hr:X8})", hr);
    }

    private (ComRef Pool, ComRef Session) Open()
    {
        using var factory = ComRef.Factory("Windows.Graphics.Capture.Direct3D11CaptureFramePool", "589B103F-6BBC-5DF5-A991-02E28B3B66D5");
        IntPtr p, s;
        Check(((delegate* unmanaged<IntPtr, IntPtr, int, int, Native.SIZE, IntPtr*, int>)factory[6])(factory, _device.WinRt, Bgra8, Buffers, _size, &p)); // CreateFreeThreaded
        var pool = new ComRef(p);
        ComRef? session = null;
        try
        {
            Check(((delegate* unmanaged<IntPtr, IntPtr, IntPtr*, int>)pool[10])(pool, _item, &s)); // CreateCaptureSession
            session = new ComRef(s);
            using (var options = session.As("2C39AE40-7D2E-5044-804E-8B6799D4CF9E"))
                Check(((delegate* unmanaged<IntPtr, byte, int>)options[7])(options, 0));           // IsCursorCaptureEnabled = false
            Check(((delegate* unmanaged<IntPtr, int>)session[6])(session));                         // StartCapture
            return (pool, session);
        }
        catch { session?.Close(); pool.Close(); throw; }
    }

    /// <summary>Troca a sessão por outra da mesma janela. A nova começa enviando um quadro, mesmo que a janela esteja parada.</summary>
    public void Restart()
    {
        var (pool, session) = (_pool, _session);
        (_pool, _session) = Open();
        session.Close();
        pool.Close();
    }

    /// <summary>Próximo quadro, ou null se nenhum chegar dentro do prazo. Com prazo zero, só o que já estiver pronto.</summary>
    public Frame? Next(TimeSpan timeout)
    {
        var sw = Stopwatch.StartNew();
        do
        {
            IntPtr f;
            Check(((delegate* unmanaged<IntPtr, IntPtr*, int>)_pool[7])(_pool, &f)); // TryGetNextFrame
            if (f == 0) { if (timeout > TimeSpan.Zero) Thread.Sleep(2); continue; }
            var frame = new ComRef(f);
            try
            {
                Native.SIZE content;
                Check(((delegate* unmanaged<IntPtr, Native.SIZE*, int>)frame[8])(frame, &content)); // ContentSize
                if (content.Width != _size.Width || content.Height != _size.Height)
                {
                    // A janela mudou de tamanho: este quadro pode estar cortado, então é descartado.
                    _size = content;
                    Check(((delegate* unmanaged<IntPtr, IntPtr, int, int, Native.SIZE, int>)_pool[6])(_pool, _device.WinRt, Bgra8, Buffers, _size)); // Recreate
                    continue;
                }
                long time;
                Check(((delegate* unmanaged<IntPtr, long*, int>)frame[7])(frame, &time)); // SystemRelativeTime
                IntPtr surface;
                Check(((delegate* unmanaged<IntPtr, IntPtr*, int>)frame[6])(frame, &surface));
                using var held = new ComRef(surface);
                return _device.Read(held, new TimeSpan(time)).Crop(0, 0, content.Width, content.Height);
            }
            finally { frame.Close(); }
        } while (sw.Elapsed < timeout);
        return null;
    }

    public void Dispose()
    {
        _session.Close();
        _pool.Close();
        _item.Dispose();
        _device.Dispose();
    }
}
