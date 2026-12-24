using MineSolver.Automation;

namespace MineSolver.Automation.Tests;

/// <summary>Atualidade da imagem, com captura simulada: em dia, parada, atrasada, interrompida ou indisponível.</summary>
public class LiveViewTests
{
    private sealed class Clock : TimeProvider
    {
        public TimeSpan Now = TimeSpan.FromHours(1);
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Now.Ticks;
    }

    private sealed record Image(string Content, TimeSpan Time);

    /// <summary>Como a captura do Windows: dois quadros na fila; com ela cheia, os seguintes se perdem.</summary>
    private sealed class Window(Clock clock) : IFrameFeed<Image>
    {
        private const int Buffers = 2;
        private readonly Queue<Image> _queue = new([new("inicial", clock.Now)]);
        private TimeSpan _nextFrame = clock.Now;
        public string Content = "inicial";
        /// <summary>Intervalo entre quadros; null é uma janela parada, que não gera quadro algum.</summary>
        public TimeSpan? Every;
        public bool Dead, RestartFails;
        public bool Ended { get; set; }
        public int Capacity => Buffers;
        public TimeSpan ClockError;
        public int Restarts;

        public void Pass(TimeSpan time)
        {
            var end = clock.Now + time;
            while (Every is { } step && _nextFrame + step <= end)
            {
                _nextFrame += step;
                if (!Dead && _queue.Count < Buffers) _queue.Enqueue(new(Content, _nextFrame));
            }
            clock.Now = end;
        }

        /// <summary>A janela parada muda uma vez, e gera um quadro.</summary>
        public void Change(string content)
        {
            Content = content;
            if (!Dead && _queue.Count < Buffers) _queue.Enqueue(new(content, clock.Now));
        }

        public Image? Next(TimeSpan timeout)
        {
            for (var left = timeout; _queue.Count == 0 && left > TimeSpan.Zero; left -= TimeSpan.FromMilliseconds(2)) Pass(TimeSpan.FromMilliseconds(2));
            return _queue.TryDequeue(out var f) ? f : null;
        }

        public TimeSpan ComposedAt(Image f) => f.Time + ClockError;

        public bool Restart()
        {
            Restarts++;
            if (RestartFails) return false;
            _queue.Clear();
            if (!Dead) _queue.Enqueue(new(Content, clock.Now));
            return true;
        }
    }

    private static readonly TimeSpan Frame = TimeSpan.FromMilliseconds(18);
    private readonly Clock _clock = new();
    private Window _window = null!;
    private LiveView<Image> _view = null!;

    private void Open(TimeSpan? every)
    {
        _window = new Window(_clock) { Every = every };
        _view = new LiveView<Image>(_window, _clock);
        _view.Pump(100);
    }

    private static void Nothing() { }

    [Fact]
    public void ARunningGameIsConfirmedAlmostForFree()
    {
        Open(Frame);
        var start = _clock.Now;
        for (var i = 0; i < 100; i++) { _window.Pass(TimeSpan.FromMilliseconds(5)); _view.Confirm(Nothing); }
        Assert.Equal(0, _window.Restarts);
        Assert.True(_clock.Now - start <= TimeSpan.FromMilliseconds(100 * (5 + 5)), $"{(_clock.Now - start).TotalMilliseconds} ms");
    }

    /// <summary>
    /// Enquanto ninguém lê (cálculo longo, espera pelo mouse), a fila enche de quadros velhos e os novos se
    /// perdem. Ler a fila uma vez daria uma imagem antiga como se fosse a atual.
    /// </summary>
    [Fact]
    public void OldFramesInTheQueueAreNotTheScreen()
    {
        Open(Frame);
        _window.Pass(TimeSpan.FromMilliseconds(60));
        _window.Content = "propaganda";
        _window.Pass(TimeSpan.FromMilliseconds(900));
        Assert.Equal("propaganda", _view.Confirm(Nothing).Content);
    }

    /// <summary>A última mudança se perdeu com a fila cheia e a janela parou: só uma sessão nova mostra o que há na tela.</summary>
    [Fact]
    public void AChangeLostWithAFullQueueIsRecovered()
    {
        Open(null);
        _window.Change("a"); _window.Change("b"); _window.Change("c");
        _window.Pass(TimeSpan.FromMilliseconds(400));
        Assert.Equal("c", _view.Confirm(Nothing).Content);
        Assert.Equal(1, _window.Restarts);
    }

    /// <summary>Mesmo recente, o último quadro de uma fila cheia não vale: a propaganda veio logo depois dele e se perdeu.</summary>
    [Fact]
    public void ARecentFrameFromAFullQueueIsNotEnough()
    {
        Open(null);
        _window.Change("a"); _window.Pass(Frame); _window.Change("b"); _window.Pass(Frame); _window.Change("propaganda");
        _window.Pass(TimeSpan.FromMilliseconds(30));
        Assert.Equal("propaganda", _view.Confirm(Nothing).Content);
    }

    [Fact]
    public void AStillWindowIsConfirmedByANewSessionAndNotTakenForAFailure()
    {
        Open(null);
        _window.Pass(TimeSpan.FromSeconds(5));
        var start = _clock.Now;
        Assert.Equal("inicial", _view.Confirm(Nothing).Content);
        Assert.Equal(1, _window.Restarts);
        Assert.True(_clock.Now - start < TimeSpan.FromMilliseconds(300));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACaptureThatDiedNeverConfirms(bool restartFails)
    {
        Open(Frame);
        (_window.Dead, _window.RestartFails) = (true, restartFails);
        _window.Pass(TimeSpan.FromMilliseconds(200));
        var start = _clock.Now;
        var e = Assert.Throws<GameStopException>(() => _view.Confirm(Nothing));
        Assert.Equal(StopReason.CaptureLost, e.Reason);
        Assert.True(_clock.Now - start < TimeSpan.FromSeconds(3)); // espera limitada
        Assert.Throws<GameStopException>(() => _view.Confirm(Nothing)); // e a imagem antiga não volta a valer
    }

    [Fact]
    public void ATemporaryFailureIsOvercome()
    {
        Open(Frame);
        _window.Dead = true;
        _window.Pass(TimeSpan.FromMilliseconds(300));
        var waits = 0;
        Assert.Equal("de volta", _view.Confirm(() => { if (++waits == 10) (_window.Dead, _window.Content) = (false, "de volta"); }).Content);
    }

    [Fact]
    public void AClosedWindowStopsAtOnce()
    {
        Open(Frame);
        _window.Ended = true;
        Assert.Equal(StopReason.CaptureLost, Assert.Throws<GameStopException>(() => _view.Confirm(Nothing)).Reason);
    }

    [Fact]
    public void StoppingInterruptsTheWait()
    {
        Open(Frame);
        _window.Dead = true;
        _window.Pass(TimeSpan.FromSeconds(1));
        var checks = 0;
        Assert.Throws<OperationCanceledException>(() => _view.Confirm(() => { if (++checks == 3) throw new OperationCanceledException(); }));
        Assert.Equal(3, checks);
    }

    /// <summary>Se o horário do quadro não for comparável com o do aplicativo, vale só a prova de chegada.</summary>
    [Theory]
    [InlineData(-3600)]
    [InlineData(3600)]
    public void AnUnusableTimestampOnlyCostsTheNextFrame(int seconds)
    {
        Open(Frame);
        _window.ClockError = TimeSpan.FromSeconds(seconds);
        _window.Pass(TimeSpan.FromMilliseconds(500));
        _window.Content = "nova";
        var start = _clock.Now;
        Assert.Equal("nova", _view.Confirm(Nothing).Content);
        Assert.Equal(0, _window.Restarts);
        Assert.True(_clock.Now - start <= TimeSpan.FromMilliseconds(40));
    }

    [Fact]
    public void SilenceIsNoticedWhileWaiting()
    {
        Open(Frame);
        Assert.False(_view.Silent);
        _window.Dead = true;
        while (_view.Pump(20) is not null) { }
        _window.Pass(TimeSpan.FromMilliseconds(600));
        Assert.True(_view.Silent);
    }
}
