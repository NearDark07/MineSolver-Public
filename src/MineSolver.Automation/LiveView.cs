namespace MineSolver.Automation;

/// <summary>De onde vêm os quadros da janela.</summary>
public interface IFrameFeed<T> where T : class
{
    /// <summary>Próximo quadro, na ordem em que chegaram, ou null se nenhum vier no prazo. Uma falha da captura também é null.</summary>
    T? Next(TimeSpan timeout);
    /// <summary>Quando o Windows compôs o quadro, no relógio de <see cref="TimeProvider.GetTimestamp"/>.</summary>
    TimeSpan ComposedAt(T frame);
    /// <summary>Quantos quadros cabem na fila. Com ela cheia, os seguintes se perdem.</summary>
    int Capacity { get; }
    /// <summary>A janela capturada foi fechada.</summary>
    bool Ended { get; }
    /// <summary>Abre uma sessão nova da mesma janela, que sempre começa por um quadro. Devolve false se não for possível.</summary>
    bool Restart();
}

/// <summary>
/// A imagem atual da janela e a prova de que ela é atual. A captura só envia quadros quando a janela muda, e descarta quadros
/// enquanto ninguém os lê; então a falta de um quadro novo não diz, sozinha, se a imagem está parada, atrasada ou se a captura
/// morreu. Uma imagem vale como atual se foi composta há pouco e nenhum quadro posterior pode ter se perdido, se chegou depois de a fila estar vazia ou se é a primeira de uma
/// sessão recém-aberta. Sem nenhuma dessas provas, Confirm interrompe.
/// </summary>
public sealed class LiveView<T>(IFrameFeed<T> feed, TimeProvider? time = null) where T : class
{
    /// <summary>Idade máxima da imagem que autoriza um clique; o jogo desenha dezenas de quadros por segundo.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromMilliseconds(100);
    /// <summary>Quanto esperar por um quadro novo antes de abrir outra sessão, e quanto esperar pelo primeiro dela.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(120), RestartLimit = TimeSpan.FromMilliseconds(800);
    private const int Restarts = 2, MaxDrain = 8;

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private TimeSpan? _provenAt;
    private TimeSpan _heardAt = TimeSpan.MinValue;

    public T? Latest { get; private set; }
    /// <summary>Sessões reabertas porque a anterior ficou em silêncio.</summary>
    public int Reopened { get; private set; }

    private TimeSpan Now => TimeSpan.FromSeconds((double)_time.GetTimestamp() / _time.TimestampFrequency);
    private bool Proven => Latest is not null && _provenAt is { } at && Now - at <= MaxAge;
    /// <summary>Nenhum quadro há bastante tempo: a imagem pode não ser mais a da tela.</summary>
    public bool Silent => Latest is null || Now - _heardAt > TimeSpan.FromMilliseconds(500);

    private void Take(T frame, bool arrivedNow, bool lossy = false)
    {
        var now = Now;
        var composed = feed.ComposedAt(frame);
        Latest = frame;
        _heardAt = now;
        // Um horário no futuro não é confiável: aí só vale a prova de chegada.
        _provenAt = arrivedNow ? now : lossy ? null : composed <= now + TimeSpan.FromMilliseconds(20) ? composed : null;
    }

    /// <summary>Lê os quadros que estão na fila e fica com o mais novo; se não havia nenhum, espera por um até o prazo.</summary>
    /// <returns>O quadro novo, ou null se nada chegou.</returns>
    public T? Pump(int waitMs)
    {
        T? got = null;
        // O último de uma fila cheia não prova nada: depois dele podem ter se perdido outros.
        for (var i = 0; i < MaxDrain && feed.Next(TimeSpan.Zero) is { } f; i++) Take(got = f, false, i == feed.Capacity - 1);
        // A fila estava vazia: o que chegar agora foi composto agora.
        if (got is null && waitMs > 0 && feed.Next(TimeSpan.FromMilliseconds(waitMs)) is { } fresh) Take(got = fresh, true);
        return got;
    }

    /// <summary>
    /// Devolve uma imagem comprovadamente atual. Se a sessão está em silêncio, abre outra: numa janela parada ela entrega a mesma
    /// imagem e a execução segue; numa captura interrompida não entrega nada, e a execução para.
    /// </summary>
    /// <param name="check">Chamado durante as esperas; lança exceção se o usuário pediu para parar ou a janela mudou.</param>
    public T Confirm(Action check)
    {
        check();
        if (feed.Ended) throw Lost("A janela do jogo foi fechada.");
        Pump(0);
        for (var start = Now; !Proven && Now - start < Patience; check()) Pump(20);
        for (var tries = 0; !Proven && tries < Restarts; tries++)
        {
            if (feed.Ended) throw Lost("A janela do jogo foi fechada.");
            Reopened++;
            if (!feed.Restart()) continue;
            T? first = null;
            for (var start = Now; first is null && Now - start < RestartLimit; check()) first = feed.Next(TimeSpan.FromMilliseconds(50));
            if (first is null) continue;
            Take(first, true);
            // O primeiro quadro pode ter sido desenhado um instante antes; se vierem outros logo em seguida, vale o mais novo.
            for (var i = 0; i < 3 && feed.Next(TimeSpan.FromMilliseconds(40)) is { } next; i++) Take(next, true);
        }
        return Proven ? Latest! : throw Lost("A imagem do jogo deixou de ser atualizada, e não foi possível confirmar o que está na tela. Nada foi clicado depois disso.");
    }

    private static GameStopException Lost(string message) => new(StopReason.CaptureLost, message);
}
