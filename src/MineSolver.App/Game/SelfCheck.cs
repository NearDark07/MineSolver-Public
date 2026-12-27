using System.Diagnostics;
using System.Runtime.InteropServices;
using MineSolver.App.Capture;
using MineSolver.Automation;

namespace MineSolver.App.Game;

/// <summary>Confere as proteções sem abrir janela, mover o cursor, clicar ou mudar o foco.</summary>
internal static class SelfCheck
{
    public static int Run(string log)
    {
        var lines = new List<string>();
        var failed = 0;
        void Check(string name, Func<(bool, string)> f)
        {
            bool ok; string note;
            try { (ok, note) = f(); } catch (Exception e) { (ok, note) = (false, e.Message); }
            if (!ok) failed++;
            lines.Add($"{(ok ? "OK    " : "FALHA ")} {name}: {note}");
        }
        string? OnOtherThread(Action a)
        {
            string? error = null;
            var t = new Thread(() => { try { a(); } catch (Exception e) { error = e.Message; } });
            t.Start(); t.Join();
            return error;
        }

        Check("F8 global", () => { using var k = new StopKey(_ => { }); return (OnOtherThread(() => new StopKey(_ => { }).Dispose()) is not null, $"registrada; segundo registro recusado; F2 {(k.HasF2 ? "registrada" : "em uso por outro programa")}"); });
        Check("F8 liberada depois", () => { new StopKey(_ => { }).Dispose(); return (true, "registrada de novo"); });
        Check("F1 só com o jogo na frente", () => { using var k = new GameKey(() => { }); return (true, GameKey.GameInFront ? "jogo na frente: registrada" : "outra janela na frente: não registrada"); });
        Check("proteção do mouse", () => { using var g = new MouseGuard(0); return (g.OwnMoves == 0, "ativada e removida"); });
        Check("execução única", () => { using var a = new SingleRun(); var e = OnOtherThread(() => new SingleRun().Dispose()); return (e is not null, e ?? "a segunda foi aceita"); });
        Check("execução única liberada", () => { var e = OnOtherThread(() => new SingleRun().Dispose()); return (e is null, e ?? "livre"); });
        Check("parada sem execução", () => { new Session().Stop("teste"); return (true, "sem efeito"); });
        Check("jogo", () =>
        {
            var (ready, m) = Snapshot.Detect();
            if (!ready) return (true, m);
            var g = GameWindow.Single();
            var i = new Win32.MONITORINFO { Size = Marshal.SizeOf<Win32.MONITORINFO>() };
            var mon = Win32.MonitorFromWindow(g.Frame, 2);
            Win32.GetMonitorInfoW(mon, ref i);
            Win32.GetDpiForMonitor(mon, 0, out var dpi, out _);
            var plan = SideBySide.Compute(new Box(i.Work.Left, i.Work.Top, i.Work.Width, i.Work.Height), dpi / 96.0);
            var sw = Stopwatch.StartNew();
            var stamp = WindowStamp.Read(g);
            return (stamp is not null, $"{m} Divisão prevista: {(plan is var (a, b) ? $"jogo {a}, painel {b}" : "não cabe")}. Conferência da janela em {sw.Elapsed.TotalMilliseconds:F2} ms");
        });
        File.WriteAllLines(log, lines);
        return failed;
    }
}
