using MineSolver.App.Capture;
using MineSolver.Core;

namespace MineSolver.App.Game;

/// <summary>Teclas globais, registradas e recebidas em uma thread própria: funcionam com a interface ocupada.</summary>
internal abstract class HotKeys : IDisposable
{
    protected const uint F1 = 0x70, F2 = 0x71, F8 = 0x77;
    private const uint NoRepeat = 0x4000, Quit = 0x0012, Timer = 0x0113, HotKey = 0x0312;
    private Thread? _thread;
    private uint _threadId;

    protected static bool Register(uint key) => Win32.RegisterHotKey(0, (int)key, NoRepeat, key);
    protected static void Release(uint key) => Win32.UnregisterHotKey(0, (int)key);

    /// <summary>Roda na thread das teclas, antes de esperar por elas. false desiste.</summary>
    protected abstract bool Begin();
    protected abstract void Pressed(uint key);
    protected abstract void End();
    protected virtual void Tick() { }

    protected bool Listen(string name)
    {
        using var ready = new ManualResetEventSlim();
        var ok = false;
        _thread = new Thread(() =>
        {
            _threadId = Win32.GetCurrentThreadId();
            Win32.PeekMessageW(out _, 0, 0, 0, 0); // cria a fila de mensagens antes de alguém pedir o fim
            ok = Begin();
            ready.Set();
            if (!ok) return;
            while (Win32.GetMessageW(out var m, 0, 0, 0) > 0)
                if (m.Message == HotKey) Pressed((uint)m.W); else if (m.Message == Timer) Tick();
            End();
        }) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = name };
        _thread.Start();
        ready.Wait();
        return ok;
    }

    public void Dispose() { Win32.PostThreadMessageW(_threadId, Quit, 0, 0); _thread?.Join(1000); }
}

/// <summary>F8 e F2 interrompem com qualquer janela em primeiro plano. Só existem durante uma execução.</summary>
internal sealed class StopKey : HotKeys
{
    private readonly Action<string> _stop;
    /// <summary>O F2 é uma comodidade: se outro programa já o usa, a execução segue protegida pelo F8.</summary>
    public bool HasF2 { get; private set; }

    public StopKey(Action<string> stop)
    {
        _stop = stop;
        if (!Listen("F8")) throw new InvalidOperationException(Texts.F8Taken);
    }

    protected override bool Begin()
    {
        if (!Register(F8)) return false;
        HasF2 = Register(F2);
        return true;
    }

    protected override void Pressed(uint key) => _stop(Texts.StoppedByKey(key == F2 ? "F2" : "F8"));
    protected override void End() { Release(F8); if (HasF2) Release(F2); }
}

/// <summary>
/// F1, só enquanto o jogo é a janela em primeiro plano: nos outros programas a tecla continua sendo deles. A janela da frente é
/// conferida algumas vezes por segundo e, de novo, no instante da tecla.
/// </summary>
internal sealed class GameKey : HotKeys
{
    private readonly Action _pressed;
    private bool _held;
    private IntPtr _checked;

    public GameKey(Action pressed) { _pressed = pressed; Listen("F1"); }

    public static bool GameInFront => GameWindow.IsGame(Win32.GetForegroundWindow());

    protected override bool Begin() { Win32.SetTimer(0, 0, 200, 0); Tick(); return true; }

    protected override void Tick()
    {
        var front = Win32.GetForegroundWindow();
        if (front == _checked && _held) return;
        _checked = front;
        var game = GameWindow.IsGame(front);
        if (game && !_held) _held = Register(F1);
        else if (!game && _held) { Release(F1); _held = false; }
    }

    protected override void Pressed(uint key) { if (GameInFront) _pressed(); }
    protected override void End() { if (_held) Release(F1); }
}
