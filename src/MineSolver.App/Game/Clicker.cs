using System.Diagnostics;
using MineSolver.App.Capture;
using MineSolver.Automation;

namespace MineSolver.App.Game;

/// <summary>Posição e escala da janela em pixels físicos, no instante da leitura.</summary>
internal sealed record WindowStamp(Native.RECT Visible, Native.RECT Content, uint Dpi)
{
    public static WindowStamp? Read(GameWindow g) =>
        Win32.IsWindow(g.Frame) && !Native.IsIconic(g.Frame) && Native.Cloaked(g.Frame) == 0 && Win32.IsWindow(g.Core)
        && Native.Pid(g.Core) == g.GamePid && Native.GetAncestor(g.Core, Native.GA_ROOT) == g.Frame
            ? new WindowStamp(Native.VisibleBounds(g.Frame), Native.Rect(g.Core), Native.GetDpiForWindow(g.Frame)) : null;
}

/// <summary>ÚNICO componente que clica no jogo. Um clique por chamada, nunca repetido.</summary>
internal sealed class Clicker(GameWindow game, MouseGuard guard, Action<string>? log = null)
{
    private static readonly Lock Gate = new();
    private Native.POINT? _origin, _lastPoint;
    private const int IdleMs = 250, IdleLimitMs = 6000;

    /// <summary>Volta depois que qualquer clique em andamento terminou. Com o token já cancelado, garante que nenhum outro começa.</summary>
    public static void Settle() { lock (Gate) { } }

    /// <param name="cellUnchanged">Última conferência visual da casa. Se for false, nada é enviado e o resultado é false.</param>
    public bool Click(WindowStamp expected, int contentX, int contentY, Press press, Func<bool> cellUnchanged, CancellationToken ct)
    {
        int x = expected.Content.Left + contentX, y = expected.Content.Top + contentY;
        var p = new Native.POINT { X = x, Y = y };
        if (Native.PackageFamily(game.GamePid) != GameWindow.Family) throw new GameStopException(StopReason.WindowChanged, "A janela não pertence mais ao Microsoft Minesweeper.");

        // Rápida o bastante para ser repetida dentro do filtro do mouse, no instante da entrega.
        (StopReason, string)? Problem()
        {
            if (WindowStamp.Read(game) is not { } now) return (StopReason.WindowChanged, "A janela do jogo ficou indisponível.");
            if (now != expected) return (StopReason.WindowChanged, "A janela do jogo mudou de posição, tamanho ou escala.");
            if (Win32.GetForegroundWindow() != game.Frame) return (StopReason.FocusLost, "O jogo perdeu o foco.");
            if (Native.GetAncestor(Native.WindowFromPoint(p), Native.GA_ROOT) != game.Frame) return (StopReason.Covered, "Outra janela cobre a casa.");
            if (guard.UserClickedGame) return (StopReason.UserInterference, "Houve um clique seu na janela do jogo.");
            return null;
        }
        void Require() { ct.ThrowIfCancellationRequested(); if (Problem() is var (r, m)) throw new GameStopException(r, m); }

        // Dá passagem ao usuário: só age com o mouse parado e sem botões pressionados.
        var wait = Stopwatch.StartNew();
        while (guard.SinceUserActivity.TotalMilliseconds < IdleMs || Win32.AnyButtonDown)
        {
            Require();
            if (wait.ElapsedMilliseconds > IdleLimitMs) throw new GameStopException(StopReason.UserInterference, "O mouse está em uso.");
            Thread.Sleep(15);
        }

        lock (Gate)
        {
            Require();
            Win32.GetCursorPos(out var old);
            _origin ??= old;
            if (old.X == x && old.Y == y) Win32.Move(x + 1, y); // garante um movimento real, usado para confirmar que a proteção responde
            var moves = guard.OwnMoves;
            if (!Win32.Move(x, y)) throw new GameStopException(StopReason.ClickRefused, "O Windows recusou mover o cursor.");
            SpinWait.SpinUntil(() => guard.OwnMoves != moves, 150);
            if (guard.OwnMoves == moves) throw new GameStopException(StopReason.ClickRefused, "A proteção do mouse não respondeu; nenhum clique foi enviado.");
            Win32.GetCursorPos(out var at);
            if (at.X != x || at.Y != y) throw new GameStopException(StopReason.UserInterference, "O mouse foi movido no instante da jogada.");
            _lastPoint = p;
            if (!cellUnchanged()) return false;
            Require();
            if (Win32.AnyButtonDown) throw new GameStopException(StopReason.UserInterference, "Há um botão do mouse pressionado.");

            StopReason reason = StopReason.UserInterference;
            var before = Stopwatch.GetTimestamp();
            var (result, why) = guard.Guarded(x, y,
                () =>
                {
                    if (ct.IsCancellationRequested) return "interrompido";
                    if (Problem() is not var (r, m)) return null;
                    reason = r;
                    return m;
                },
                () => Win32.ClickBatch(x, y, press == Press.Left));

            // O cursor fica onde está: o jogo pode ler a posição só no quadro seguinte ao clique.
            _lastPoint = p;
            // Registrado ainda dentro da trava: "parada pedida" só é escrita depois dela, então a ordem do registro é a ordem real.
            if (result == Delivery.Delivered) log?.Invoke($"clique entregue em ({x},{y}) ({(press == Press.Left ? "esquerdo" : "direito")})");
            if (result == Delivery.Uncertain)
            {
                // Um botão pressionado pelo usuário depois do envio não é tocado.
                var user = guard.SinceUserPress < Stopwatch.GetElapsedTime(before);
                var freed = !user && Win32.ReleaseIfHeld(press == Press.Left);
                log?.Invoke($"clique sem confirmação em ({x},{y}); liberação defensiva: {(user ? "não, o mouse está em uso" : freed ? "enviada" : "desnecessária, o botão já está solto")}");
                // Antes de qualquer pedido de parada: quem interrompe precisa saber que pode ter havido um clique.
                throw new GameStopException(StopReason.ClickUncertain, why!);
            }
            if (result == Delivery.Discarded)
            {
                ct.ThrowIfCancellationRequested();
                throw new GameStopException(reason, why!);
            }
            return true;
        }
    }

    /// <summary>No fim da execução, devolve o cursor ao lugar de origem se o usuário não o tiver movido.</summary>
    public void RestoreCursor()
    {
        lock (Gate)
        {
            if (_origin is { } o && _lastPoint is { } l && Win32.GetCursorPos(out var at) && at.X == l.X && at.Y == l.Y && !Win32.AnyButtonDown) Win32.Move(o.X, o.Y);
            _origin = _lastPoint = null;
        }
    }
}

/// <summary>Impede duas automações ao mesmo tempo, inclusive em processos diferentes. Usar e liberar na mesma thread.</summary>
internal sealed class SingleRun : IDisposable
{
    public const string Name = @"Local\MineSolver.Automation";
    private readonly Mutex _mutex = new(false, Name);

    public SingleRun()
    {
        bool mine;
        try { mine = _mutex.WaitOne(0); }
        catch (AbandonedMutexException) { mine = true; } // o dono anterior foi encerrado à força
        if (mine) return;
        _mutex.Dispose();
        throw new InvalidOperationException("Outra automação do MineSolver já está em andamento.");
    }

    public void Dispose() { _mutex.ReleaseMutex(); _mutex.Dispose(); }
}

/// <summary>Tecla global F8, em thread própria: funciona sem foco e com a interface ocupada.</summary>
internal sealed class StopKey : IDisposable
{
    private readonly Thread _thread;
    private uint _threadId;

    public StopKey(Action pressed)
    {
        using var ready = new ManualResetEventSlim();
        var ok = false;
        _thread = new Thread(() =>
        {
            _threadId = Win32.GetCurrentThreadId();
            ok = Win32.RegisterHotKey(0, 1, 0x4000, 0x77); // MOD_NOREPEAT, F8
            ready.Set();
            if (!ok) return;
            while (Win32.GetMessageW(out var m, 0, 0, 0) > 0) if (m.Message == 0x0312) pressed();
            Win32.UnregisterHotKey(0, 1);
        }) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "F8" };
        _thread.Start();
        ready.Wait();
        if (!ok) throw new InvalidOperationException("A tecla F8 está em uso por outro programa. Sem ela, a automação não é iniciada.");
    }

    public void Dispose() { Win32.PostThreadMessageW(_threadId, 0x0012, 0, 0); _thread.Join(1000); }
}
