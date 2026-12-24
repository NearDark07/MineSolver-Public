using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using WinRT;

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
internal sealed partial class WindowCapture : IDisposable
{
    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IGraphicsCaptureItemInterop
    {
        [PreserveSig] int CreateForWindow(IntPtr window, in Guid iid, out IntPtr result);
    }

    private readonly GraphicsCaptureItem _item;
    private readonly IDirect3DDevice _device;
    private Direct3D11CaptureFramePool _pool;
    private GraphicsCaptureSession _session;
    private SizeInt32 _size;

    private volatile bool _closed;
    public bool ItemClosed => _closed;

    /// <summary>Quadros que o Windows guarda enquanto ninguém os lê; os seguintes se perdem.</summary>
    public const int Buffers = 2;

    public WindowCapture(IntPtr hwnd)
    {
        if (!GraphicsCaptureSession.IsSupported()) throw new NotSupportedException("Windows.Graphics.Capture indisponível.");

        var interop = GraphicsCaptureItem.As<IGraphicsCaptureItemInterop>();
        var hr = interop.CreateForWindow(hwnd, new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760"), out var abi);
        if (hr != 0) throw new COMException($"CreateForWindow falhou (0x{hr:X8})", hr);
        var item = GraphicsCaptureItem.FromAbi(abi);
        Marshal.Release(abi);
        _item = item;
        _item.Closed += OnClosed;

        _size = item.Size;
        if (_size.Width <= 0 || _size.Height <= 0)
            throw new COMException($"CreateForWindow aceitou o HWND, mas o item tem tamanho {_size.Width}x{_size.Height}");
        _device = CreateDevice();
        (_pool, _session) = Open();
    }

    private (Direct3D11CaptureFramePool, GraphicsCaptureSession) Open()
    {
        var pool = Direct3D11CaptureFramePool.CreateFreeThreaded(_device, DirectXPixelFormat.B8G8R8A8UIntNormalized, Buffers, _size);
        GraphicsCaptureSession? session = null;
        try
        {
            session = pool.CreateCaptureSession(_item);
            session.IsCursorCaptureEnabled = false;
            session.StartCapture();
            return (pool, session);
        }
        catch { session?.Dispose(); pool.Dispose(); throw; }
    }

    /// <summary>Troca a sessão por outra da mesma janela. A nova começa enviando um quadro, mesmo que a janela esteja parada.</summary>
    public void Restart()
    {
        var (pool, session) = (_pool, _session);
        (_pool, _session) = Open();
        session.Dispose();
        pool.Dispose();
    }

    /// <summary>Próximo quadro, ou null se nenhum chegar dentro do prazo. Com prazo zero, só o que já estiver pronto.</summary>
    public Frame? Next(TimeSpan timeout)
    {
        var sw = Stopwatch.StartNew();
        do
        {
            using var f = _pool.TryGetNextFrame();
            if (f is null) { if (timeout > TimeSpan.Zero) Thread.Sleep(2); continue; }

            var content = f.ContentSize;
            if (content.Width != _size.Width || content.Height != _size.Height)
            {
                // A janela mudou de tamanho: este quadro pode estar cortado, então é descartado.
                _size = content;
                _pool.Recreate(_device, DirectXPixelFormat.B8G8R8A8UIntNormalized, Buffers, _size);
                continue;
            }
            return Copy(f);
        } while (sw.Elapsed < timeout);
        return null;
    }

    private static Frame Copy(Direct3D11CaptureFrame f)
    {
        using var bmp = SoftwareBitmap.CreateCopyFromSurfaceAsync(f.Surface, BitmapAlphaMode.Premultiplied).AsTask().GetAwaiter().GetResult();
        var buffer = new Windows.Storage.Streams.Buffer((uint)(bmp.PixelWidth * bmp.PixelHeight * 4));
        bmp.CopyToBuffer(buffer);
        var full = new Frame(bmp.PixelWidth, bmp.PixelHeight, buffer.ToArray(), f.SystemRelativeTime);
        return full.Crop(0, 0, f.ContentSize.Width, f.ContentSize.Height);
    }

    internal static IDirect3DDevice CreateDevice()
    {
        // D3D_DRIVER_TYPE_HARDWARE = 1, D3D11_CREATE_DEVICE_BGRA_SUPPORT = 0x20, D3D11_SDK_VERSION = 7
        Marshal.ThrowExceptionForHR(Native.D3D11CreateDevice(0, 1, 0, 0x20, 0, 0, 7, out var dev, out _, out var ctx));
        try
        {
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(dev, new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c"), out var dxgi));
            try
            {
                Marshal.ThrowExceptionForHR(Native.CreateDirect3D11DeviceFromDXGIDevice(dxgi, out var insp));
                try { return MarshalInterface<IDirect3DDevice>.FromAbi(insp); }
                finally { Marshal.Release(insp); }
            }
            finally { Marshal.Release(dxgi); }
        }
        finally { Marshal.Release(ctx); Marshal.Release(dev); }
    }

    private void OnClosed(GraphicsCaptureItem sender, object args) => _closed = true;

    public void Dispose()
    {
        _item.Closed -= OnClosed; // sem isto, cada sessão encerrada deixava um identificador para trás
        _session.Dispose();
        _pool.Dispose();
        _device.Dispose();
    }
}
