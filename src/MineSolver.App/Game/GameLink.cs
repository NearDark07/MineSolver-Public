using System.Diagnostics;
using MineSolver.App.Capture;
using MineSolver.Automation;
using MineSolver.Core;
using MineSolver.Vision;

namespace MineSolver.App.Game;

/// <summary>Liga o motor de automação ao jogo real. Vive só durante uma execução.</summary>
internal sealed class GameLink : IGameLink, IDisposable
{
    /// <param name="Window">Quadro da janela inteira; Region, o tabuleiro dentro dele.</param>
    internal sealed record Source(Frame Window, Native.RECT Region, Snapshot Shot);

    private const int StableMs = 250, MinPixels = 12, ReadyLimitMs = 6000, ReactLimitMs = 3000, ResultLimitMs = 4000;
    /// <summary>Casa: pixels do miolo que precisam mudar para ela ser relida. Fim do lote: tempo com a mesma leitura leve.</summary>
    private const int CellPixels = 4, SettledMs = 60;

    private readonly GameWindow _game;
    private readonly WindowStamp _stamp;
    private readonly MouseGuard _guard;
    private readonly Clicker _clicker;
    private readonly WindowCapture _capture;
    private readonly IntPtr _ownWindow;
    private Frame? _latest;
    private bool _focused;
    private (Frame Frame, Observation Basis, VisualCell[] Cells)? _light;

    public GameLink(IntPtr ownWindow)
    {
        var (ready, message) = Snapshot.Detect();
        if (!ready) throw new GameStopException(StopReason.BoardUnavailable, message);
        _ownWindow = ownWindow;
        _game = GameWindow.Single();
        _stamp = WindowStamp.Read(_game) ?? throw new GameStopException(StopReason.WindowChanged, "A janela do jogo ficou indisponível.");
        _guard = new MouseGuard(_game.Frame);
        try { _capture = new WindowCapture(_game.Frame); }
        catch { _guard.Dispose(); throw; }
        _clicker = new Clicker(_game, _guard, Records.Log);
    }

    // ------------------------------------------------------------ condições

    private void Require(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (WindowStamp.Read(_game) != _stamp) throw new GameStopException(StopReason.WindowChanged, "A janela do jogo mudou de posição, tamanho ou escala. Continue para usar a posição nova.");
        if (_guard.UserClickedGame) throw new GameStopException(StopReason.UserInterference, "Houve um clique seu na janela do jogo.");
        if (!_focused) return;
        var now = Win32.GetForegroundWindow();
        if (now == _game.Frame) return;
        if (now == _ownWindow) throw new GameStopException(StopReason.User, "Pausado: você voltou ao MineSolver.");
        throw new GameStopException(StopReason.FocusLost, "O jogo perdeu o foco.");
    }

    private void Focus(CancellationToken ct)
    {
        if (_focused) return;
        if (Win32.GetForegroundWindow() != _game.Frame) Win32.SetForegroundWindow(_game.Frame);
        var w = Stopwatch.StartNew();
        while (Win32.GetForegroundWindow() != _game.Frame)
        {
            Require(ct);
            if (w.ElapsedMilliseconds > 2000) throw new GameStopException(StopReason.FocusLost, "O Windows não deu o foco ao jogo. Clique na barra de título do jogo e tente de novo.");
            Thread.Sleep(20);
        }
        _focused = true;
    }

    // ------------------------------------------------------------ imagem

    /// <summary>Quadro mais novo disponível. Sem quadro novo, a janela não mudou desde o último.</summary>
    private Frame? Pump(int waitMs)
    {
        Frame? got = null;
        for (var i = 0; i < 4 && _capture.Next(TimeSpan.FromMilliseconds(i == 0 ? waitMs : 0)) is { } f; i++) got = f;
        if (got is null) return null;
        if (got.Width != _stamp.Visible.Width || got.Height != _stamp.Visible.Height) throw new GameStopException(StopReason.WindowChanged, "A janela do jogo mudou de tamanho.");
        return _latest = got;
    }

    private static int Diff(Frame a, Frame b, Native.RECT r)
    {
        var n = 0;
        for (var y = Math.Max(0, r.Top); y < Math.Min(a.Height, r.Bottom); y++)
            for (int i = (y * a.Width + Math.Max(0, r.Left)) * 4, e = (y * a.Width + Math.Min(a.Width, r.Right)) * 4; i < e; i += 4)
                if (Math.Abs(a.Bgra[i] - b.Bgra[i]) > 10 || Math.Abs(a.Bgra[i + 1] - b.Bgra[i + 1]) > 10 || Math.Abs(a.Bgra[i + 2] - b.Bgra[i + 2]) > 10) n++;
        return n;
    }

    /// <summary>A área do jogo dentro do quadro da janela.</summary>
    private Snapshot GameArea(Frame f)
    {
        int dx = _stamp.Content.Left - _stamp.Visible.Left, dy = _stamp.Content.Top - _stamp.Visible.Top;
        var c = f.Crop(dx, dy, _stamp.Content.Width, _stamp.Content.Height);
        return new Snapshot(c.Bgra, c.Width, c.Height, $"captura das {DateTime.Now:HH:mm:ss}");
    }

    private Observation Read(Frame f, int reads = 1)
    {
        int dx = _stamp.Content.Left - _stamp.Visible.Left, dy = _stamp.Content.Top - _stamp.Visible.Top;
        var shot = GameArea(f);
        var r = BoardReader.Read(shot.Bgra, shot.Width, shot.Height);
        var region = r.Grid is { } g
            ? new Native.RECT { Left = dx + (int)g.Left, Top = dy + (int)g.Top, Right = dx + (int)Math.Ceiling(g.Right), Bottom = dy + (int)Math.Ceiling(g.Bottom) } : default;
        return new Observation(r, new Source(f, region, shot), reads);
    }

    /// <summary>Espera a região do tabuleiro ficar parada. Anúncios e relógio ficam fora dela e não contam.</summary>
    private void WaitStill(Native.RECT region, long deadline, Stopwatch clock, CancellationToken ct)
    {
        var prev = _latest!;
        var since = clock.ElapsedMilliseconds;
        while (clock.ElapsedMilliseconds - since < StableMs && clock.ElapsedMilliseconds < deadline)
        {
            Require(ct);
            if (Pump(40) is not { } f) continue;
            if (Diff(prev, f, region) >= MinPixels) since = clock.ElapsedMilliseconds;
            prev = f;
        }
    }

    // ------------------------------------------------------------ IGameLink

    public Observation Observe(CancellationToken ct)
    {
        Require(ct);
        Focus(ct);
        var clock = Stopwatch.StartNew();
        Observation? seen = null;
        var reads = 0;
        // Após ganhar o foco o jogo pode ainda estar retomando: vale a confirmação visual, não um atraso fixo.
        while (clock.ElapsedMilliseconds < ReadyLimitMs)
        {
            Require(ct);
            Pump(_latest is null ? 1000 : 60);
            if (_latest is null) continue;
            seen = Read(_latest);
            reads++;
            if (seen.Reading.Board is not { } first) continue;
            WaitStill(((Source)seen.Source!).Region, ReadyLimitMs, clock, ct);
            seen = Read(_latest, ++reads);
            if (seen.Reading.Board is not { } second || first.ToString() != second.ToString()) continue; // exige duas leituras iguais
            if (second.Count(Content.Unknown) > 0 && clock.ElapsedMilliseconds < 1500) continue;             // pode ser animação
            if (Covered(seen.Reading.Grid!)) throw new GameStopException(StopReason.Covered, "Outra janela cobre parte do tabuleiro.", seen);
            Require(ct);
            return seen;
        }
        throw new GameStopException(StopReason.BoardUnavailable, seen is null ? "O jogo não enviou nenhuma imagem." : seen.Reading.Failure ?? "O tabuleiro não ficou parado.", seen);
    }

    private bool Covered(Grid g)
    {
        for (var r = 0; r < g.Rows; r++)
            for (var c = 0; c < g.Cols; c++)
            {
                var (x, y) = Center(g, r, c);
                var p = new Native.POINT { X = _stamp.Content.Left + x, Y = _stamp.Content.Top + y };
                if (Native.GetAncestor(Native.WindowFromPoint(p), Native.GA_ROOT) != _game.Frame) return true;
            }
        return false;
    }

    private static (int X, int Y) Center(Grid g, int r, int c)
    {
        var (x, y, w, h) = g.Cell(r, c);
        return ((int)Math.Round(x + w / 2), (int)Math.Round(y + h / 2));
    }

    public bool Click(Observation basis, int row, int col, Press press, CancellationToken ct)
    {
        Require(ct);
        var (x, y) = Center(basis.Reading.Grid!, row, col);
        return _clicker.Click(_stamp, x, y, press, () =>
        {
            Pump(0);
            return ReadNow(basis, row, col) == basis.Reading.Board![row, col];
        }, ct);
    }

    /// <summary>O miolo da casa, a mesma área que a leitura usa, difere da imagem de basis?</summary>
    private bool CellChanged(Observation basis, Frame now, int row, int col)
    {
        var (x, y, w, h) = basis.Reading.Grid!.Cell(row, col);
        int dx = _stamp.Content.Left - _stamp.Visible.Left, dy = _stamp.Content.Top - _stamp.Visible.Top;
        var area = new Native.RECT { Left = dx + (int)(x + 0.15 * w), Top = dy + (int)(y + 0.15 * h), Right = dx + (int)(x + 0.85 * w) + 1, Bottom = dy + (int)(y + 0.85 * h) + 1 };
        return Diff(((Source)basis.Source!).Window, now, area) >= CellPixels;
    }

    /// <summary>A casa no último quadro: a de basis, se a imagem dela não mudou; senão, relida.</summary>
    private VisualCell ReadNow(Observation basis, int row, int col)
        => !CellChanged(basis, _latest!, row, col) ? basis.Reading.Board![row, col]
            : BoardReader.ReadCell(_latest!.Bgra, _latest.Width, _latest.Height, _stamp.Content.Left - _stamp.Visible.Left, _stamp.Content.Top - _stamp.Visible.Top,
                basis.Reading.Grid!, row, col).Cell;

    private IReadOnlyList<VisualCell> Light(Observation basis)
    {
        if (_light is { } known && ReferenceEquals(known.Frame, _latest) && ReferenceEquals(known.Basis, basis)) return known.Cells;
        var (b, f) = (basis.Reading.Board!, _latest!);
        var cells = b.Cells.ToArray();
        for (var i = 0; i < cells.Length; i++) if (!cells[i].IsBlocked) cells[i] = ReadNow(basis, i / b.Cols, i % b.Cols);
        _light = (f, basis, cells);
        return cells;
    }

    public IReadOnlyList<VisualCell> Glance(Observation basis, Func<IReadOnlyList<VisualCell>, bool>? until, CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        while (true)
        {
            Require(ct);
            Pump(until is null ? 0 : 20);
            var cells = Light(basis);
            if (until is null || until(cells) || clock.ElapsedMilliseconds > ReactLimitMs) return cells;
        }
    }

    public Observation WaitResult(Observation basis, Func<IReadOnlyList<VisualCell>, bool> ready, bool ending, CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        IReadOnlyList<VisualCell>? same = null;
        long since = 0;
        var reads = 0;
        while (clock.ElapsedMilliseconds < ResultLimitMs)
        {
            Require(ct);
            Pump(20);
            var cells = Light(basis);
            if (!ready(cells)) { same = null; continue; }
            if (ending)
            {
                // Brilhos passam por cima do tabuleiro sem parar: basta a leitura completa ver o que a leve viu mudar.
                var end = Read(_latest!, ++reads);
                if (end.Reading.Board is not { } e || e.Cells.Count != cells.Count || Enumerable.Range(0, cells.Count).All(i => cells[i] == e.Cells[i] || cells[i].Content == Content.Unknown
                    || cells[i] == basis.Reading.Board!.Cells[i])) return end;
                continue;
            }
            if (same is null || !same.SequenceEqual(cells)) { (same, since) = (cells, clock.ElapsedMilliseconds); continue; }
            if (clock.ElapsedMilliseconds - since < SettledMs) continue;
            var o = Read(_latest!, ++reads);
            // A leitura completa refaz tudo do zero e precisa concordar com a leve.
            if (o.Reading.Board is { } b && b.Cells.SequenceEqual(cells)) return o;
            Records.Log($"leitura completa diferente da leve: {string.Join(", ", o.Reading.Board is { } d && d.Cells.Count == cells.Count ? Enumerable.Range(0, cells.Count).Where(i => d.Cells[i] != cells[i]).Take(5).Select(i => $"L{i / d.Cols + 1} C{i % d.Cols + 1} {cells[i].Content} {cells[i].Number} -> {d.Cells[i].Content} {d.Cells[i].Number}") : [o.Reading.Failure ?? "?"])}");
            same = null;
        }
        return Read(_latest!, ++reads);
    }

    // ------------------------------------------------------------ entre partidas (modo contínuo)

    /// <summary>Intervalo entre as olhadas: o diálogo e as propagandas demoram segundos, não há pressa.</summary>
    private const int LookMs = 400;

    public Screen Look(CancellationToken ct)
    {
        Require(ct);
        Focus(ct);
        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < LookMs) { Require(ct); Pump(50); }
        if (_latest is null) return new Screen(ScreenKind.Unknown);
        var shot = GameArea(_latest);
        if (DialogReader.NewGameButton(shot.Bgra, shot.Width, shot.Height) is { } at)
            return new Screen(ScreenKind.NewGame, new Observation(new Reading(null, null, [], null, "", "Diálogo de vitória.", [], default), new Source(_latest, default, shot)), at);
        var o = Read(_latest);
        return new Screen(o.Reading is { Board: not null, Grid: { } g } && !Covered(g) ? ScreenKind.Board : ScreenKind.Unknown, o);
    }

    public bool PressNewGame(Screen basis, CancellationToken ct)
    {
        Require(ct);
        if (basis.Button is not var (x, y)) return false;
        // O botão precisa continuar ali no instante do clique: uma propaganda pode surgir por cima a qualquer momento.
        return _clicker.Click(_stamp, x, y, Press.Left, () =>
        {
            Pump(0);
            var shot = GameArea(_latest!);
            return DialogReader.NewGameButton(shot.Bgra, shot.Width, shot.Height) is var (nx, ny) && Math.Abs(nx - x) <= 4 && Math.Abs(ny - y) <= 4;
        }, ct);
    }

    public void Dispose() { _clicker.RestoreCursor(); _capture.Dispose(); _guard.Dispose(); }
}
