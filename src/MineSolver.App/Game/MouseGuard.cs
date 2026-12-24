using System.Diagnostics;
using System.Runtime.InteropServices;
using MineSolver.App.Capture;
using MineSolver.Automation;

namespace MineSolver.App.Game;

/// <summary>
/// Observa o mouse durante a automação. Os eventos do usuário NUNCA são bloqueados nem alterados. Só um clique enviado por este
/// programa pode ser descartado, se no instante da entrega ele não estiver no ponto pedido ou alguma condição tiver mudado.
/// </summary>
internal sealed class MouseGuard : IDisposable
{
    private sealed class Expected(int x, int y, Func<string?> check)
    {
        public readonly int X = x, Y = y;
        public readonly Func<string?> Check = check;
        public readonly ManualResetEventSlim Released = new();
        public volatile string? Blocked;
        public volatile bool Pressed, Late;
    }

    private readonly Thread _thread;
    private readonly IntPtr _game;
    private uint _threadId;
    private long _lastUser, _lastPress;
    /// <summary>Bem abaixo do prazo em que o Windows desiste de um filtro (300 ms por padrão).</summary>
    private static readonly TimeSpan SlowHook = TimeSpan.FromMilliseconds(150);
    private int _ownMoves, _touched;
    private volatile Expected? _expected;
    private bool _swallowUp;

    /// <summary>O usuário pressionou um botão do mouse dentro da janela do jogo.</summary>
    public bool UserClickedGame => Volatile.Read(ref _touched) != 0;
    public int OwnMoves => Volatile.Read(ref _ownMoves);
    /// <summary>Desde que o usuário pressionou um botão, em qualquer lugar.</summary>
    public TimeSpan SinceUserPress => Volatile.Read(ref _lastPress) is var t and not 0 ? Stopwatch.GetElapsedTime(t) : TimeSpan.MaxValue;
    public TimeSpan SinceUserActivity => Volatile.Read(ref _lastUser) is var t and not 0 ? Stopwatch.GetElapsedTime(t) : TimeSpan.MaxValue;

    public MouseGuard(IntPtr gameWindow)
    {
        _game = gameWindow;
        using var ready = new ManualResetEventSlim();
        var ok = false;
        _thread = new Thread(() =>
        {
            _threadId = Win32.GetCurrentThreadId();
            Win32.HookProc proc = Hook;
            var hook = Win32.SetWindowsHookExW(14, proc, Win32.GetModuleHandleW(null), 0);
            ok = hook != 0;
            Win32.PeekMessageW(out _, 0, 0, 0, 0); // cria a fila antes de liberar o construtor
            ready.Set();
            if (!ok) return;
            while (Win32.GetMessageW(out _, 0, 0, 0) > 0) { }
            Win32.UnhookWindowsHookEx(hook);
            GC.KeepAlive(proc);
        }) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "mouse" };
        _thread.Start();
        ready.Wait();
        if (!ok) throw new InvalidOperationException("A proteção do mouse não pôde ser ativada; nenhum clique será enviado.");
    }

    private IntPtr Hook(int code, IntPtr w, IntPtr l)
    {
        if (code < 0) return Win32.CallNextHookEx(0, code, w, l);
        var d = Marshal.PtrToStructure<Win32.MOUSEHOOK>(l);
        var m = (int)w;
        bool down = m is 0x201 or 0x204 or 0x207 or 0x20B, up = m is 0x202 or 0x205;
        if (d.Extra != Win32.Signature)
        {
            Volatile.Write(ref _lastUser, Stopwatch.GetTimestamp());
            if (down) Volatile.Write(ref _lastPress, Stopwatch.GetTimestamp());
            if (down && Native.GetAncestor(Native.WindowFromPoint(d.P), Native.GA_ROOT) == _game) Interlocked.Exchange(ref _touched, 1);
            return Win32.CallNextHookEx(0, code, w, l);
        }

        if (m == 0x200) Interlocked.Increment(ref _ownMoves);
        if (down)
        {
            var e = _expected;
            string? why;
            var asked = Stopwatch.GetTimestamp();
            try { why = e is null ? "clique não solicitado" : d.P.X != e.X || d.P.Y != e.Y ? $"o cursor foi desviado para ({d.P.X},{d.P.Y})" : e.Check(); }
            catch (Exception x) { why = x.Message; }
            if (why is not null)
            {
                if (e is not null) { e.Late = Stopwatch.GetElapsedTime(asked) > SlowHook; e.Blocked = why; }
                _swallowUp = true;
                return 1;
            }
            e!.Pressed = true;
        }
        if (up)
        {
            _expected?.Released.Set();
            if (_swallowUp) { _swallowUp = false; return 1; } // o "pressionar" correspondente não foi entregue
        }
        return Win32.CallNextHookEx(0, code, w, l);
    }

    /// <summary>Executa send com a conferência final armada.</summary>
    /// <returns>Se o clique foi entregue no ponto, se certamente não foi, ou se não há como saber; e por quê.</returns>
    public (Delivery Result, string? Why) Guarded(int x, int y, Func<string?> check, Func<bool> send)
    {
        var e = new Expected(x, y, check);
        _expected = e;
        try
        {
            var sent = send();
            var released = sent && e.Released.Wait(300);
            return DeliveryRules.Judge(sent, e.Blocked, e.Pressed, released, e.Late);
        }
        finally { _expected = null; }
    }

    public void Dispose() { Win32.PostThreadMessageW(_threadId, 0x0012, 0, 0); _thread.Join(1000); }
}
