using MineSolver.Automation;
using MineSolver.Core;

namespace MineSolver.App.Game;

/// <summary>Uma sessão de automação: guarda o motor e garante que cada execução adquira e libere todos os recursos.</summary>
internal sealed class Session
{
    private CancellationTokenSource? _cts;
    private volatile string? _source;

    public AutoPlayer Player { get; private set; }
    public bool Running => _cts is not null;
    private IGameLink? _link;

    public Session()
    {
        Player = new AutoPlayer(new Relay(this));
        foreach (var n in ConfirmedNumbers.Load()) Player.Confirmed.Add(n);
    }

    /// <summary>O motor sobrevive às pausas; a ligação com o jogo é refeita em cada execução.</summary>
    private sealed class Relay(Session s) : IGameLink
    {
        public Observation Observe(CancellationToken ct) => s._link!.Observe(ct);
        public bool Click(Observation basis, int row, int col, Press press, CancellationToken ct) => s._link!.Click(basis, row, col, press, ct);
        public IReadOnlyList<VisualCell> Glance(Observation basis, Func<IReadOnlyList<VisualCell>, bool>? until, CancellationToken ct) => s._link!.Glance(basis, until, ct);
        public Observation WaitResult(Observation basis, Func<IReadOnlyList<VisualCell>, bool> ready, bool ending, CancellationToken ct) => s._link!.WaitResult(basis, ready, ending, ct);
        public Screen Look(CancellationToken ct) => s._link!.Look(ct);
        public bool PressNewGame(Screen basis, CancellationToken ct) => s._link!.PressNewGame(basis, ct);
    }

    public async Task<RunResult> RunAsync(bool single, IntPtr ownWindow)
    {
        if (_cts is not null) throw new InvalidOperationException(Texts.AlreadyRunning);
        using var cts = _cts = new CancellationTokenSource();
        _source = null;
        try
        {
            var r = await Task.Factory.StartNew(() =>
            {
                try
                {
                    using var only = new SingleRun();
                    using var key = new StopKey(Stop);
                    if (!key.HasF2) Records.Log("F2 em uso por outro programa; nesta execução, só o F8 interrompe");
                    using var link = new GameLink(ownWindow);
                    _link = link;
                    return Player.Run(single, cts.Token);
                }
                catch (GameStopException e) { return new RunResult(e.Reason, e.Message, 0, e.Seen, false); }
                catch (Exception e) when (e is not OutOfMemoryException) { return new RunResult(StopReason.Error, e.Message, 0, null, false); }
                finally { _link = null; }
            }, TaskCreationOptions.LongRunning);
            return r.Reason == StopReason.User && _source is { } s ? r.WithSource(s) : r;
        }
        finally { _cts = null; }
    }

    /// <summary>Quando retorna, nenhum clique novo pode começar.</summary>
    public void Stop(string source)
    {
        var c = _cts;
        if (c is null) return;
        _source ??= source;
        try { c.Cancel(); } catch (ObjectDisposedException) { return; }
        Records.Log($"pedido de parada recebido: {source}");
        Clicker.Settle();
        Records.Log($"parada efetiva: nenhum clique novo a partir daqui.");
    }
}
