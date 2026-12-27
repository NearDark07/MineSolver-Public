using System.Diagnostics;
using MineSolver.Core;
using MineSolver.Vision;

namespace MineSolver.Automation;

/// <param name="Seen">Última observação, para mostrar na tela e, se Keep, preservar como captura.</param>
public sealed record RunResult(StopReason Reason, string Message, int Moves, Observation? Seen, bool Keep)
{
    internal static string ByUser => Texts.InterruptedByUser;

    public RunStats Stats { get; init; } = new();

    /// <summary>Diz quem interrompeu, sem perder o aviso de clique enviado e não conferido.</summary>
    public RunResult WithSource(string source) => this with { Message = Message.Replace(ByUser, source) };
}

/// <summary>Contagem de uma execução, para o registro.</summary>
public sealed class RunStats
{
    /// <summary>Reconhecimentos completos e análises matemáticas.</summary>
    public int Reads, Analyses;
    public int Batches, Clicks;
    /// <summary>Ações planejadas que não foram feitas: a casa já havia mudado, ou o lote foi interrompido.</summary>
    public int Skipped, Dropped;
    /// <summary>Partidas vencidas no modo contínuo.</summary>
    public int Won;
    public TimeSpan Elapsed;

    internal void Add(RunStats o)
        => (Reads, Analyses, Batches, Clicks, Skipped, Dropped, Elapsed) = (Reads + o.Reads, Analyses + o.Analyses, Batches + o.Batches, Clicks + o.Clicks,
            Skipped + o.Skipped, Dropped + o.Dropped, Elapsed + o.Elapsed);

    public override string ToString() => $"{Elapsed.TotalSeconds:F1} s; {Clicks} cliques em {Batches} lotes ({(Batches == 0 ? 0 : (double)Clicks / Batches):F1} por lote); "
        + $"{Reads} leituras completas; {Analyses} análises; {Skipped} ações dispensadas; {Dropped} descartadas";
}

/// <param name="Reaction">Do envio do clique até a casa reagir na tela.</param>
/// <param name="Guess">Jogada sem garantia (chute do tesouro, quando a opção está marcada).</param>
/// <param name="Opening">Primeira jogada de um tabuleiro intocado, quando a opção está marcada.</param>
/// <param name="Aim">Diz se a jogada era comprovada, exploratória ou só provável.</param>
/// <param name="Chance">Chance de mina estimada para a casa, nas jogadas sem garantia do modo.</param>
/// <param name="Exact">A chance veio da contagem de todas as configurações, com o total de minas.</param>
public sealed record MoveDone(int Row, int Col, Press Press, Proof Proof, TimeSpan Reaction, bool Guess = false, bool Opening = false,
    Aim Aim = Aim.Sure, double? Chance = null, bool Exact = false);

/// <param name="Changed">Casas que mudaram, incluindo as reveladas em cascata.</param>
/// <param name="Note">Por que o lote parou antes do fim, ou vazio.</param>
public sealed record BatchDone(int Planned, int Clicked, int Skipped, int Changed, TimeSpan Clicking, TimeSpan Settling, string Note);

/// <summary>
/// Ciclo Capturar -> Reconhecer -> Resolver -> Executar o lote -> Conferir. Todas as conclusões de uma análise continuam válidas
/// enquanto só as próprias jogadas mudarem o tabuleiro; por isso o lote inteiro sai de uma análise só. Os cliques são
/// sequenciais: cada um espera o anterior aparecer na tela. O lote é conferido com uma leitura completa, que já serve de base
/// para a análise seguinte.
/// </summary>
public sealed class AutoPlayer(IGameLink link)
{
    private readonly HashSet<int> _acknowledged = [];
    private readonly HashSet<int> _mines = [];
    /// <summary>
    /// Quanto faltava para o objetivo na primeira leitura desta partida, quantas bandeiras ou detonações já havia ali e quantas
    /// jogadas foram feitas desde então. Entre um “Continuar” e outro só vale se um número já revelado se repetir, porque o quadro
    /// do jogo demora a atualizar. Serve só para saber quando parar; nenhuma conclusão sobre as casas depende dele.
    /// </summary>
    private int? _goal;
    private int _marks, _done;
    private VisualBoard? _played;
    /// <summary>Limites desta execução para números que o jogo atualiza com atraso: toques e corações que restam.</summary>
    private int? _taps, _lives;
    /// <summary>Bandeiras sem garantia postas nesta partida: em Bandeiras o jogo só confere na última.</summary>
    private int _unsure;
    /// <summary>Estado temporário da partida atual: total de minas e quantidade de baús vistos no começo.</summary>
    private readonly MineTotal _total = new();
    private readonly StartingCount _chests = new();

    /// <summary>Números que o usuário conferiu na tela, além dos que a leitura já marca como validados.</summary>
    public ISet<int> Confirmed { get; } = new HashSet<int>();
    public bool PlaceFlags { get; set; }
    /// <summary>Maior lote permitido; 1 faz uma análise para cada jogada.</summary>
    public int MaxBatch { get; set; } = int.MaxValue;
    /// <summary>Caça ao Tesouro: abre primeiro as casas que informam sobre as candidatas.</summary>
    public bool TreasureFirst { get; set; } = true;
    /// <summary>Caça ao Tesouro: permite um palpite no padrão do tesouro quando não há jogada garantida. Desligado por padrão.</summary>
    public bool GuessTreasure { get; set; }
    /// <summary>Caça ao Tesouro contra o relógio: chuta assim que o padrão aparece, antes das jogadas garantidas. Já inclui o chute.</summary>
    public bool Race { get; set; }
    /// <summary>
    /// Sem jogada garantida útil, permite uma jogada escolhida pela probabilidade ou, na Detonação, o uso de toques que sobram para
    /// obter informação. Uma por análise. Desligado por padrão.
    /// </summary>
    public bool Probabilistic { get; set; }
    /// <summary>Muda o que se faz com as conclusões; o cálculo é o mesmo. Com AutoMode, é o modo reconhecido na tela.</summary>
    public GameMode Mode { get; set; }
    /// <summary>Usa o modo reconhecido na tela. Sem reconhecimento, nenhum clique sai.</summary>
    public bool AutoMode { get; set; }
    /// <summary>Em um tabuleiro intocado, abre uma casa qualquer em vez de esperar o usuário. Desligado por padrão.</summary>
    public bool OpenFirst { get; set; }
    /// <summary>Depois de vencer uma partida Normal, clica em “Novo Jogo” e segue. Desligado por padrão.</summary>
    public bool Continuous { get; set; }
    /// <summary>Sorteio da primeira casa: recebe a quantidade de casas e devolve o índice.</summary>
    public Func<int, int> Pick { get; set; } = Random.Shared.Next;
    /// <summary>Modo contínuo: quanto esperar pela tela de nova partida e pelo tabuleiro novo, propagandas incluídas.</summary>
    public TimeSpan ScreenLimit { get; set; } = TimeSpan.FromSeconds(90);
    private GameMode? _recognised;
    /// <summary>Tamanho da partida que o modo contínuo está esperando abrir.</summary>
    private (int Rows, int Cols)? _awaiting;
    /// <summary>Minas comprovadas na partida, guardadas só aqui; não dependem de bandeiras no jogo.</summary>
    public IReadOnlyCollection<int> KnownMines => _mines;

    public event Action<Observation, Analysis>? Analyzed;
    public event Action<MoveDone>? Moved;
    public event Action<BatchDone>? Batched;
    public event Action<string>? Progress;
    /// <summary>Acontecimentos que valem registro: tabuleiro novo, modo reconhecido, modo contínuo.</summary>
    public event Action<string>? Noted;

    /// <summary>Números presentes na leitura que não podem fundamentar jogadas.</summary>
    public int[] Untrusted(Reading reading) => [.. reading.UnverifiedNumbers.Where(n => !Confirmed.Contains(n))];

    /// <summary>Análise de uma leitura avulsa: nada garante que ela seja da mesma partida que a anterior.</summary>
    public Analysis Analyze(Reading reading) => Analyze(reading, false);

    private Analysis Analyze(Reading reading, bool continues)
    {
        var no = Untrusted(reading);
        return Analyzer.Analyze(reading.Board!, null, n => !no.Contains(n), Mode, _total, ChestsLeft(reading, continues), continues);
    }

    /// <summary>
    /// Baús que faltam. O quadro pode atrasar, então um baú já visto aberto também é descontado. Se já há baú aberto e não se sabe
    /// quantos havia no começo desta partida, o número é desconhecido: contar um a mais produziria provas falsas.
    /// </summary>
    private int? ChestsLeft(Reading reading, bool continues = false)
    {
        if (Mode != GameMode.Treasure || reading.Side.Boxed is not { } shown || reading.Board is not { } b || b.Count(Content.Unknown) > 0)
        {
            if (!continues) _chests.Break();
            return null;
        }
        var found = b.Count(Content.Treasure);
        return _chests.Read(b, Mode, shown, found, continues) is { } total ? Math.Max(0, Math.Min(shown, total - found)) : shown == 0 ? 0 : null;
    }

    /// <summary>Pedido do usuário para recomeçar do zero: estado da partida, modo reconhecido e partida esperada pelo modo contínuo.</summary>
    public void Forget() { ForgetGame(); _recognised = null; _awaiting = null; }

    /// <summary>Partida nova: descarta o estado matemático da anterior e volta a avisar sobre cada número não validado.</summary>
    private void ForgetGame() { _acknowledged.Clear(); _mines.Clear(); _total.Forget(); _chests.Forget(); (_goal, _done, _played, _unsure) = (null, 0, null, 0); }

    private sealed record Plan(IReadOnlyList<Move> Moves, bool Guess = false, bool Opening = false, double? Chance = null, bool Exact = false)
    {
        public Aim Aim => Moves is [var m] ? m.Aim : Aim.Sure;
    }

    /// <summary>Uma partida ou, no modo contínuo, uma depois da outra até algo pedir o usuário.</summary>
    public RunResult Run(bool single, CancellationToken ct)
    {
        var total = new RunStats();
        var moves = 0;
        var resuming = _awaiting is not null;
        RunResult Sum(RunResult r)
        {
            total.Add(r.Stats);
            return r with { Stats = total, Moves = moves + r.Moves, Message = total.Won == 0 ? r.Message : $"{r.Message} {Texts.GamesWon(total.Won)}" };
        }
        while (true)
        {
            if (!single && Continuous && _awaiting is not null && NextGame(resuming, ct) is { } stopped) return Sum(stopped);
            resuming = false;
            var r = RunGame(single, ct);
            // A partida pode ter sido concluída fora daqui (o último toque foi do usuário) ou o diálogo ter surgido antes da conferência.
            if (!single && Continuous && r.Reason is StopReason.BoardUnavailable or StopReason.PossibleEnd && _played is not null && Mode == GameMode.Normal && WinDialogShown(ct))
                r = r with { Reason = StopReason.Won, Message = Texts.GameFinished, Keep = false };
            if (single || !Continuous || r.Reason != StopReason.Won || _played is not { } last) return Sum(r);
            if (Mode != GameMode.Normal)
                return Sum(r with { Message = $"{r.Message} {Texts.DailyNotRepeatable}" });
            total.Add(r.Stats);
            total.Won++;
            moves += r.Moves;
            _awaiting = (last.Rows, last.Cols);
            Noted?.Invoke($"modo contínuo: partida {total.Won} vencida ({r.Moves} jogadas); aguardando a tela de nova partida");
        }
    }

    /// <summary>
    /// Do fim de uma partida ao tabuleiro da próxima. Só clica quando o diálogo de vitória é reconhecido; diante de qualquer outra
    /// tela (propaganda, menu, aviso) apenas espera, até o prazo.
    /// </summary>
    /// <param name="resuming">O usuário pediu para continuar: se já há uma partida na tela, é ela que vale.</param>
    /// <returns>null quando o tabuleiro novo apareceu; senão, por que parou.</returns>
    private RunResult? NextGame(bool resuming, CancellationToken ct)
    {
        var (rows, cols) = _awaiting!.Value;
        var clock = Stopwatch.StartNew();
        var pressed = TimeSpan.Zero;
        var (presses, dialog, covered) = (0, 0, false);
        Observation? seen = null;
        RunResult End(StopReason r, string m) => new(r, m, 0, seen, r == StopReason.NoNewGame) { Stats = new RunStats { Elapsed = clock.Elapsed } };
        try
        {
            Progress?.Invoke(Texts.WaitingNewGameScreen);
            while (clock.Elapsed < ScreenLimit)
            {
                ct.ThrowIfCancellationRequested();
                var screen = link.Look(ct);
                seen = screen.Seen ?? seen;
                if (screen.Kind == ScreenKind.NewGame)
                {
                    // Duas olhadas seguidas, porque o diálogo ainda pode estar se montando. O clique só se repete se outra tela
                    // entrou no meio e o diálogo voltou.
                    if (++dialog >= 2 && (presses == 0 || covered && presses < 3 && clock.Elapsed - pressed > TimeSpan.FromSeconds(5)) && link.PressNewGame(screen, ct))
                    {
                        (presses, pressed, covered) = (presses + 1, clock.Elapsed, false);
                        Noted?.Invoke("modo contínuo: clique em “Novo Jogo”");
                        Progress?.Invoke(Texts.WaitingNewBoard);
                    }
                    continue;
                }
                dialog = 0;
                if (screen.Kind == ScreenKind.Unknown) { covered = true; continue; }
                if (screen.Seen?.Reading.Board is not { } board) continue;
                if (board.Rows == rows && board.Cols == cols && Untouched(board) || resuming && presses == 0)
                {
                    ForgetGame();
                    _awaiting = null;
                    Noted?.Invoke("modo contínuo: partida nova no tabuleiro");
                    return null;
                }
            }
            var seconds = (int)ScreenLimit.TotalSeconds;
            return End(StopReason.NoNewGame, presses == 0 ? Texts.NoNewGameScreen(seconds) : Texts.NoNewBoard(seconds));
        }
        catch (OperationCanceledException) { return End(StopReason.User, RunResult.ByUser); }
        catch (GameStopException e) { return End(e.Reason, e.Message); }
    }

    private bool WinDialogShown(CancellationToken ct)
    {
        try { return link.Look(ct).Kind == ScreenKind.NewGame; }
        catch (Exception e) when (e is OperationCanceledException or GameStopException) { return false; }
    }

    /// <summary>Partida que ninguém tocou: nada aberto, marcado ou detonado.</summary>
    private static bool Untouched(VisualBoard b) => b.Cells.All(c => c.IsBlocked || c.Content == Content.Closed);

    private RunResult RunGame(bool single, CancellationToken ct)
    {
        var moves = 0;
        var stats = new RunStats();
        var clock = Stopwatch.StartNew();
        Observation? seen = null;
        var ready = false; // seen já é a leitura feita depois do último lote
        string? pending = null; // clique entregue cujo resultado ainda não foi conferido
        var guesses = new List<string>();
        var (likely, missed, explored) = (0, 0, 0);
        var last = "";
        RunResult End(StopReason r, string m)
        {
            stats.Elapsed = clock.Elapsed;
            return new(r, (pending is null ? m : $"{m} {Texts.PendingClick(pending)}")
                + (guesses.Count == 0 ? "" : $" {Texts.Guesses(string.Join(", ", guesses))}")
                + (likely == 0 ? "" : " " + (Mode.MustFlag() ? Texts.LikelyFlags(likely) : Mode.Detonates() ? Texts.LikelyDetonations(likely, missed) : Texts.LikelyOpens(likely, missed)))
                + (explored == 0 ? "" : " " + Texts.Explored(explored)), moves, seen, r is StopReason.UnknownCells or StopReason.BoardUnavailable or StopReason.UnverifiedNumber
                or StopReason.UnknownMode or StopReason.UnexpectedResult or StopReason.PossibleEnd or StopReason.Contradiction) { Stats = stats };
        }
        Observation Careful()
        {
            var o = link.Observe(ct);
            stats.Reads += o.Reads;
            return o;
        }
        try
        {
            _mines.Clear();
            (_taps, _lives) = (null, null);
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                if (!ready)
                {
                    Progress?.Invoke(Texts.Capturing);
                    seen = Careful();
                }
                if (seen!.Reading.Board is not { } board) return End(StopReason.BoardUnavailable, seen.Reading.Failure ?? Texts.BoardMissing);
                // Entre um comando e outro o usuário pode ter trocado de partida: o modo é reconhecido de novo, sem herança.
                if (!ready) _recognised = null;
                if (_played is not null && board.Count(Content.Unknown) == 0 && !Continuity.Possible(_played, board))
                {
                    ForgetGame();
                    _recognised = null;
                    Noted?.Invoke("tabuleiro novo: estado da partida anterior descartado");
                }
                if (Identify(seen.Reading) is { } unfit) return End(unfit.Reason, unfit.Message);
                Track(seen.Reading, board, ready);
                var analysis = Analyze(seen.Reading, ready);
                stats.Analyses++;
                Analyzed?.Invoke(seen, analysis);
                if (ready)
                {
                    if (analysis.Solution.Status == SolveStatus.Contradiction) return End(StopReason.Contradiction, analysis.Summary);
                    if (Finished(analysis)) return End(StopReason.Won, Texts.Won);
                    if (Mode.HasObjective() && Left(seen.Reading) == 0) return End(Unsure ? StopReason.PossibleEnd : StopReason.Won, Unsure ? Texts.FlagsUnchecked(_unsure) : Texts.ObjectiveMet);
                    if (single) return End(StopReason.StepDone, Texts.MoveConfirmed(last, analysis.Summary));
                }
                if (Decide(seen, analysis, out var plan) is { } stop) return End(stop.Reason, stop.Message);
                foreach (var i in Enumerable.Range(0, board.Cells.Count)) if (analysis.Solution.Verdicts[i] == Verdict.Mine) _mines.Add(i);
                if (single || plan.Moves.Count > MaxBatch) plan = plan with { Moves = [.. plan.Moves.Take(single ? 1 : MaxBatch)] };

                // Última barreira, independente da escolha acima: nunca clicar em mina fora da Detonação, nem revelar onde o modo não revela.
                if (!plan.Moves.All(m => Allowed(seen.Reading, analysis, m, plan))) return End(StopReason.Error, Texts.MoveBlocked);

                var basis = seen;
                var objective = Mode == GameMode.Treasure ? ChestsLeft(basis.Reading, true) : Left(basis.Reading);
                var lives = Lives(basis.Reading);
                var done = new List<Move>();
                var skipped = 0;
                var note = "";
                var foreign = false;
                var shown = Content.Unknown; // o que a última casa clicada mostrou, antes de o jogo desenhar por cima
                string Name(int i) => Texts.Cell(i / board.Cols + 1, i % board.Cols + 1);
                var start = clock.Elapsed;
                foreach (var m in plan.Moves)
                {
                    ct.ThrowIfCancellationRequested();
                    var now = link.Glance(basis, null, ct);
                    if (MoveCheck.Obscured(board, now)) { note = Texts.BoardObscured; break; }
                    if (MoveCheck.Unexplained(analysis, now, done)) { note = Texts.BoardChangedOtherwise; foreign = true; break; }
                    // As faíscas da jogada anterior passam por cima das vizinhas: ilegível agora não quer dizer que mudou.
                    if (now[m.Cell].Content == Content.Unknown) now = link.Glance(basis, x => x[m.Cell].Content != Content.Unknown, ct);
                    if (now[m.Cell].Content == Content.Unknown) { note = Texts.Unreadable(Name(m.Cell)); break; }
                    if (now[m.Cell] != board.Cells[m.Cell]) { skipped++; continue; } // já revelada em cascata
                    last = Name(m.Cell);
                    Progress?.Invoke(plan.Guess ? Texts.Guessing(last) : m.Aim == Aim.Explore ? Texts.Exploring(last)
                        : m.Aim == Aim.Likely ? Texts.PlayingLikely(last, plan.Chance ?? 0, plan.Exact) : m.Press == Press.Right ? Texts.Flagging(last) : Mode.Detonates() ? Texts.Detonating(last) : Texts.Opening(last));
                    var sent = clock.Elapsed;
                    var sentIt = false;
                    for (var tries = 0; tries < 5 && !sentIt; tries++)
                    {
                        // false: nada foi enviado, a casa estava coberta naquele instante. Só insiste se ela voltar a ser a da análise.
                        if (tries > 0 && link.Glance(basis, x => x[m.Cell] == board.Cells[m.Cell], ct)[m.Cell] != board.Cells[m.Cell]) break;
                        sentIt = link.Click(basis, m.Cell / board.Cols, m.Cell % board.Cols, m.Press, ct);
                    }
                    if (!sentIt) { note = Texts.ChangedBeforeClick(last); break; }
                    pending = last;
                    done.Add(m);
                    stats.Clicks++;
                    // Só depois da reação o próximo clique pode sair: o jogo lê a posição do cursor no quadro seguinte.
                    // E, se ainda há o que fazer, o que apareceu precisa ser legível: assim nada é clicado depois de uma surpresa.
                    var final = m == plan.Moves[^1];
                    now = link.Glance(basis, x => x[m.Cell] != board.Cells[m.Cell] && (final || x[m.Cell].Content != Content.Unknown), ct);
                    if (now[m.Cell] == board.Cells[m.Cell]) { note = Texts.NoReaction(last); break; }
                    pending = null;
                    shown = now[m.Cell].Content;
                    moves++;
                    if (m.Press == (Mode.MustFlag() ? Press.Right : Press.Left)) { _done++; _taps--; }
                    Moved?.Invoke(new MoveDone(m.Cell / board.Cols, m.Cell % board.Cols, m.Press, analysis.Solution.Proofs[m.Cell], clock.Elapsed - sent, plan.Guess, plan.Opening,
                        m.Aim, plan.Chance, plan.Exact));
                    // Se ela pode abrir outras, as próximas do lote talvez já não precisem de clique: espera a cascata terminar.
                    if (final) break;
                    if (now[m.Cell].Content == Content.Unknown) { note = Texts.NotReadable(last); break; }
                    if (m.Press == Press.Left && !Mode.Detonates() && MoveCheck.MayCascade(analysis, m.Cell))
                    {
                        bool Open(IReadOnlyList<VisualCell> x) => x[m.Cell].Content != Content.Unknown && MoveCheck.CascadesDone(board, x);
                        if (!Open(link.Glance(basis, Open, ct))) { note = Texts.CascadeSlow(last); break; }
                    }
                }
                var clicked = clock.Elapsed;
                stats.Batches++;
                stats.Skipped += skipped;
                stats.Dropped += plan.Moves.Count - done.Count - skipped;

                // Mesmo com parada pedida depois do último clique, o motor não envia mais nada: só confere.
                var mayEnd = MoveCheck.MayEnd(analysis, done, objective);
                var after = link.WaitResult(basis, x => MoveCheck.Ready(analysis, x, done, mayEnd), mayEnd, ct);
                stats.Reads += after.Reads;
                // Na primeira casa de um desafio com corações, uma mina custa uma vida e a partida continua, como num chute.
                var risky = plan.Guess || plan.Opening && Mode == GameMode.Treasure;
                var bad = MoveCheck.Compare(analysis, after, done, objective, risky);
                if (bad is { Reason: StopReason.UnexpectedResult or StopReason.UnknownCells } && after.Reading.Board is not null)
                {
                    // Antes de concluir que algo deu errado, uma segunda leitura, com o tabuleiro parado por mais tempo.
                    seen = after;
                    after = Careful();
                    bad = MoveCheck.Compare(analysis, after, done, objective, risky);
                }
                pending = null;
                seen = after;
                ready = true;
                if (plan.Opening && done.Count > 0 && after.Reading.Board?.Cells[plan.Moves[0].Cell].Content == Content.Detonated) _lives = lives - 1;
                if (plan.Guess)
                {
                    var found = after.Reading.Board?.Cells[plan.Moves[0].Cell].Content;
                    if (found == Content.Detonated) _lives = lives - 1; // o jogo pode demorar a mostrar o coração perdido
                    guesses.Add($"{last} {found switch
                    {
                        Content.Treasure => Texts.GuessFoundChest, Content.Detonated => Texts.GuessWasMine, Content.Open => Texts.GuessNoChest, _ => Texts.GuessUnread,
                    }}");
                }
                if (done.Count > 0 && plan.Aim == Aim.Explore) explored++;
                if (done.Count > 0 && plan.Aim == Aim.Likely)
                {
                    likely++;
                    var found = after.Reading.Board?.Cells[plan.Moves[0].Cell].Content ?? shown;
                    if (Mode.MustFlag()) _unsure++;
                    else if (found == (Mode.Detonates() ? Content.Open : Content.Detonated)) missed++;
                    if (found == Content.Detonated && !Mode.Detonates())
                    {
                        _lives = lives - 1;
                        _done--; // na dúvida, uma mina não conta como toque; se contar, o quadro do jogo mostra
                    }
                    // Um aviso do jogo cobriu o tabuleiro logo depois de um erro: a casa já tinha dito o que aconteceu.
                    if (bad is { Reason: StopReason.PossibleEnd } && Mode == GameMode.Normal && found == Content.Detonated) bad = (StopReason.Lost, Texts.LostByChance);
                }
                Batched?.Invoke(new BatchDone(plan.Moves.Count, done.Count, skipped,
                    after.Reading.Board is { } b2 && b2.Cells.Count == board.Cells.Count ? board.Cells.Zip(b2.Cells).Count(p => p.First != p.Second) : 0,
                    clicked - start, clock.Elapsed - clicked, note));
                if (bad is { } b)
                {
                    // A última bandeira faz o jogo conferir todas. Se alguma não era garantida, só a tela dele diz o resultado.
                    if (Unsure && objective is { } flags && done.Count >= flags) return End(StopReason.PossibleEnd, Texts.FlagsUnchecked(_unsure));
                    if (b.Reason is not (StopReason.Won or StopReason.Lost) && moves > 0 && done.Count > 0) moves--;
                    return foreign && b.Reason != StopReason.Won ? End(StopReason.UserInterference, Texts.ChangedWithoutPlaying) : End(b.Reason, b.Message);
                }
                if (done.Any(m => after.Reading.Board!.Cells[m.Cell].Content == Content.Treasure) && ChestsLeft(after.Reading, true) == 0)
                    return End(StopReason.Won, Texts.TreasureFound);
            }
        }
        catch (OperationCanceledException) { return End(StopReason.User, RunResult.ByUser); }
        catch (GameStopException e)
        {
            seen = e.Seen ?? seen;
            return End(e.Reason, e.Message);
        }
    }

    /// <summary>
    /// Modo automático: adota o modo reconhecido e o mantém até o tabuleiro mudar. Modo manual: vale a escolha, a não ser que
    /// a tela prove outro modo (jogar com as regras erradas pode perder o desafio).
    /// </summary>
    private (StopReason Reason, string Message)? Identify(Reading reading)
    {
        if (!AutoMode)
            return reading.Mode is { } other && other != Mode
                ? (StopReason.WrongMode, Texts.WrongModeRecognised(other.Label(), Mode.Label()))
                : null;
        if (reading.Mode is { } found && found != _recognised)
        {
            if (_recognised is not null) ForgetGame();
            _recognised = found;
            Noted?.Invoke($"modo reconhecido: {found.Label()}");
        }
        if (_recognised is not { } mode)
            return (StopReason.UnknownMode, Texts.ModeNotRecognised(reading.ModeNote));
        Mode = mode;
        return null;
    }

    /// <summary>Guarda o objetivo e os toques da primeira leitura da partida, antes que o quadro comece a atrasar.</summary>
    private void Track(Reading reading, VisualBoard board, bool continues)
    {
        if (board.Count(Content.Unknown) > 0) return;
        if (_played is not null && !(continues ? Continuity.Possible(_played, board) : Continuity.Supported(_played, board))) (_goal, _done) = (null, 0);
        _played = board;
        if (_goal is null && reading.Side.Boxed is { } boxed) (_goal, _marks, _done) = (boxed, Marks(board), 0);
        if (Mode.Detonates() && reading.Side.Plain.Count == 1) _taps = Math.Min(_taps ?? int.MaxValue, reading.Side.Plain[0]);
    }

    /// <summary>
    /// Ações que ainda faltam para o objetivo. O quadro do jogo tem uma animação e chega a mostrar 5 quando as 10
    /// bandeiras já estão postas; por isso vale o menor entre ele e a conta feita pelo que se vê no tabuleiro
    /// (bandeiras ou detonações) ou, nos Toques, pelas jogadas feitas.
    /// </summary>
    private int? Left(Reading reading)
    {
        if (_goal is not { } goal || !Mode.HasObjective()) return reading.Side.Boxed;
        var made = reading.Board is { } b && Mode != GameMode.Taps ? Marks(b) - _marks : _done;
        return Math.Max(0, Math.Min(goal - made, reading.Side.Boxed ?? int.MaxValue));
    }

    private int Marks(VisualBoard b) => b.Count(Mode == GameMode.Detonation ? Content.Detonated : Content.Flag);

    /// <summary>Não resta casa segura fechada. Em Bandeiras e Detonação quem encerra é o objetivo do jogo.</summary>
    private static bool Finished(Analysis a)
    {
        if (!a.Mode.OpensSafeCells() || a.Board.Count(Content.Unknown) > 0) return false;
        var hidden = Enumerable.Range(0, a.Board.Cells.Count)
            .Where(i => a.Board.Cells[i] is { IsBlocked: false, Content: not (Content.Open or Content.Detonated or Content.Treasure) }).ToArray();
        return hidden.All(i => a.Solution.Verdicts[i] == Verdict.Mine) || a.TotalMines is { } t && t == hidden.Length;
    }

    /// <summary>Corações da lateral, o segundo número branco; só vale se o primeiro for o mesmo contador de minas já lido.</summary>
    private int? Lives(Reading r)
        => r.Counter is { } counter && r.Side.Plain is [var mines, var lives, ..] && mines == counter && lives is >= 1 and <= 5 ? Math.Min(lives, _lives ?? lives) : null;

    private bool Unsure => Mode.MustFlag() && _unsure > 0;

    /// <summary>Toques que sobram depois de detonar tudo o que falta; null se algum dos dois números não foi lido.</summary>
    private int? Margin(Reading r) => Mode.Detonates() && _taps is { } taps && Left(r) is { } need ? taps - need : null;

    private bool Allowed(Reading reading, Analysis a, Move move, Plan plan)
    {
        var (target, press) = (move.Cell, move.Press);
        var cell = a.Board.Cells[target];
        if (cell.IsBlocked || cell.Content != Content.Closed) return false;
        var verdict = a.Solution.Verdicts[target];
        // As duas jogadas sem cálculo, ambas marcadas pelo usuário: a primeira casa de um tabuleiro intocado e o chute do
        // tesouro, que nunca pode encerrar a partida.
        if (plan.Opening) return OpenFirst && press == Press.Left && a.Mode.OpensSafeCells() && Untouched(a.Board);
        if (plan.Guess) return (GuessTreasure || Race) && a.Mode == GameMode.Treasure && press == Press.Left && a.Treasure?.Guess == target && Lives(reading) >= 2;
        // As jogadas da opção probabilística: sempre sozinhas, nunca com a última vida e sem tirar da Detonação os toques de que ela precisa.
        if (move.Aim == Aim.Explore) return Probabilistic && plan.Moves.Count == 1 && press == Press.Left && verdict == Verdict.Safe && Margin(reading) > 0;
        if (move.Aim == Aim.Likely)
            return Probabilistic && plan.Moves.Count == 1 && verdict == Verdict.Undetermined && press == (a.Mode.MustFlag() ? Press.Right : Press.Left)
                && a.Mode switch { GameMode.Normal or GameMode.Flags => true, GameMode.Detonation => Margin(reading) > 0, _ => Lives(reading) >= 2 };
        return press == Press.Right ? a.Mode.MayFlag() && verdict == Verdict.Mine
            : a.Mode.Detonates() ? verdict == Verdict.Mine
            : a.Mode.OpensSafeCells() && verdict == Verdict.Safe;
    }

    private (StopReason Reason, string Message)? Decide(Observation o, Analysis a, out Plan plan)
    {
        plan = new([]);
        var b = a.Board;
        // Jogar um desafio como partida comum pode perder o desafio (em Bandeiras não se revela nada).
        if (Mode == GameMode.Normal && b.Cells.Any(c => c.IsBlocked))
            return (StopReason.WrongMode, Texts.ChallengeAsNormal);
        if (Mode == GameMode.Normal && b.Cells.Any(c => c.Content == Content.Detonated))
            return (StopReason.WrongMode, Texts.AlreadyLost);
        if (b.Count(Content.Unknown) is var u and > 0)
            return (StopReason.UnknownCells, Texts.UnknownCellsStop(u));
        // Um número não validado interrompe na primeira vez. Se o usuário continuar sem confirmá-lo, ele não fundamenta jogadas.
        var fresh = Untrusted(o.Reading).Where(n => !_acknowledged.Contains(n)).ToArray();
        if (fresh.Length > 0)
        {
            foreach (var n in fresh) _acknowledged.Add(n);
            return (StopReason.UnverifiedNumber, Texts.NewUnverified(string.Join(", ", fresh)));
        }
        if (a.Solution.Status == SolveStatus.Contradiction) return (StopReason.Contradiction, a.Summary);
        if (Mode == GameMode.Treasure && b.Count(Content.Treasure) > 0 && ChestsLeft(o.Reading, true) == 0) return (StopReason.Won, Texts.AllTreasuresFound);
        if (Finished(a)) return (StopReason.Won, Texts.AlreadyFinished);
        // Indicadores da lateral: só valem quando lidos; na dúvida, seguem as regras do tabuleiro.
        var side = o.Reading.Side;
        var left = Left(o.Reading);
        if (Mode.HasObjective() && left == 0) return Unsure ? (StopReason.PossibleEnd, Texts.FlagsUnchecked(_unsure)) : (StopReason.Won, Texts.ObjectiveAlreadyMet);
        if (Mode.Detonates() && left is { } need && _taps is { } taps && taps < need)
            return (StopReason.OutOfTaps, Texts.OutOfTaps(need, taps));
        if (b.Count(Content.Open) == 0)
        {
            // No Tesouro a primeira casa pode custar um coração: só com 2 ou mais lidos, para a partida não acabar ali.
            if (OpenFirst && Mode.OpensSafeCells() && Untouched(b) && (Mode != GameMode.Treasure || Lives(o.Reading) >= 2))
            {
                int[] playable = [.. Enumerable.Range(0, b.Cells.Count).Where(i => !b.Cells[i].IsBlocked)];
                plan = new([new(playable[Pick(playable.Length)], Press.Left)], Opening: true);
                return null;
            }
            return (StopReason.NoGuaranteedMoves, Texts.ClosedBoard(OpenFirst));
        }

        // Só casas fechadas comuns: "?" e bandeira são marcas do usuário e não são alteradas.
        int[] Cells(ActionKind kind) => [.. a.Suggestions.Where(s => s.Kind == kind && b[s.Row, s.Col].Content == Content.Closed).Select(s => s.Row * b.Cols + s.Col)];
        // Nunca mais ações do que o objetivo pede: a última encerra o desafio.
        var most = Mode.HasObjective() && left is { } most0 ? most0 : int.MaxValue;
        if (Mode.Detonates())
        {
            plan = new([.. Cells(ActionKind.Detonate).Take(Math.Min(most, _taps ?? int.MaxValue)).Select(i => new Move(i, Press.Left))]);
            if (plan.Moves.Count > 0) return null;
            if (a.Suggestions.Any(s => s.Kind == ActionKind.Detonate)) return (StopReason.NoGuaranteedMoves, Texts.MinesUnderQuestion);
            return Uncertain(o, a, out plan) is { } why ? (StopReason.NoGuaranteedMoves, Texts.NothingToDetonate + why + Incomplete(a)) : null;
        }
        var ignored = Untrusted(o.Reading);
        // O padrão do chute, quando permitido: casa ainda fechada e nenhum número deixado de lado.
        var spot = Mode == GameMode.Treasure && (GuessTreasure || Race) && ignored.Length == 0
            && a.Treasure?.Guess is { } pattern && b.Cells[pattern].Content == Content.Closed ? pattern : -1;
        if (Race && spot >= 0 && Lives(o.Reading) >= 2)
        {
            plan = new([new(spot, Press.Left)], true);
            return null;
        }
        var opens = Cells(ActionKind.Open);
        // Um tesouro comprovado é aberto sozinho e antes de tudo: ele encerra o desafio.
        if (opens.Where(i => a.Solution.Proofs[i] == Proof.Treasure).ToArray() is [var chest, ..])
        {
            plan = new([new(chest, Press.Left)]);
            return null;
        }
        if (TreasureFirst && a.Treasure is { } region) opens = TreasureFinder.Prioritize(b, a.Solution, region.Candidates, opens);
        // As que podem abrir outras ficam por último: cada uma exige esperar a cascata.
        var list = (Mode.MustFlag() || PlaceFlags && Mode.MayFlag() ? Cells(ActionKind.PlaceFlag) : []).Select(i => new Move(i, Press.Right))
            .Concat(opens.OrderBy(i => MoveCheck.MayCascade(a, i)).Select(i => new Move(i, Press.Left))).Take(most).ToArray();
        if (list.Length > 0)
        {
            plan = new(list);
            return null;
        }
        var hint = "";
        if (spot >= 0)
        {
            if (Lives(o.Reading) >= 2)
            {
                plan = new([new(spot, Press.Left)], true);
                return null;
            }
            hint = Texts.GuessNeedsLives;
        }
        // Se ainda há jogada comprovada, só que debaixo de uma marca do usuário, não é hora de arriscar.
        if (Mode.MustFlag() && a.Suggestions.Any(s => s.Kind == ActionKind.PlaceFlag)) return (StopReason.NoGuaranteedMoves, Texts.MinesUnderQuestion);
        if (!Mode.MustFlag() && a.Suggestions.Any(s => s.Kind == ActionKind.RemoveFlag)) return (StopReason.NoGuaranteedMoves, Texts.FlagOnSafeOnly);
        if (!Mode.MustFlag() && a.Opens > 0) return (StopReason.NoGuaranteedMoves, Texts.OpensUnderQuestion);
        if (Uncertain(o, a, out plan) is not { } reason) return null;
        hint += reason;
        if (Mode.MustFlag()) return (StopReason.NoGuaranteedMoves, Texts.NothingToFlag + hint + Incomplete(a));
        return (StopReason.NoGuaranteedMoves,
            a.Treasure is { Candidates.Count: > 0 } hunt ? Texts.TreasureChoose(hunt.Candidates.Count)
                + hint + Incomplete(a)
            : Texts.NoSafeMove + hint + (ignored.Length > 0 ? Texts.UnusedNumbers(string.Join(", ", ignored)) : "")
                + Incomplete(a));
    }

    /// <summary>
    /// Sem jogada garantida útil: escolhe UMA jogada pela probabilidade, conforme o objetivo do modo. Na Detonação, os toques que
    /// sobram servem antes para abrir uma casa comprovadamente segura que possa esclarecer as vizinhas.
    /// </summary>
    /// <returns>null se há jogada; senão, por que não.</returns>
    private string? Uncertain(Observation o, Analysis a, out Plan plan)
    {
        plan = new([]);
        var b = a.Board;
        var margin = Margin(o.Reading);
        // Sem toque de sobra só valem as detonações comprovadas: um único erro já impediria cumprir o desafio.
        if (margin <= 0) return Texts.ProbableNeedsSpareTap;
        if (!Probabilistic) return margin > 0 ? Texts.AllowProbableTaps(margin.Value) : Texts.AllowProbable;
        if (Untrusted(o.Reading).Length > 0) return Texts.ProbableNeedsNumbers;
        if (Mode is GameMode.Classic or GameMode.Taps or GameMode.Treasure && !(Lives(o.Reading) >= 2)) return Texts.ProbableNeedsLives;
        if (Mode.Detonates() && margin is null) return Texts.ProbableNeedsTaps;

        var problem = a.Problem!;
        // Em Bandeiras só se vence com todas certas: a próxima é escolhida supondo que as já postas estão.
        if (Mode.MustFlag()) problem = problem with { ForcedMines = [.. problem.ForcedMines, .. Enumerable.Range(0, b.Cells.Count).Where(i => b.Cells[i].Content == Content.Flag)] };
        if (Solver.Estimate(problem, a.Solution.Verdicts, b.Count(Content.Detonated)) is not { } odds) return Mode.MustFlag() ? Texts.FlagsConflict : Texts.NoEstimate;

        int[] Closed(Verdict v) => [.. Enumerable.Range(0, b.Cells.Count).Where(i => b.Cells[i] is { IsBlocked: false, Content: Content.Closed } && a.Solution.Verdicts[i] == v)];
        if (margin > 0 && Choice.MostInformative(b, odds, Closed(Verdict.Safe)) is { } known)
        {
            plan = new([new(known, Press.Left, Aim.Explore)]);
            return null;
        }
        var open = Closed(Verdict.Undetermined);
        var pick = Mode.MustFlag() || Mode.Detonates() ? Choice.Likeliest(b, odds, open) : Choice.Safest(b, odds, open, a.Treasure is { } hunt
            ? tied => TreasureFinder.Prioritize(b, a.Solution, hunt.Candidates, tied) : null);
        if (pick is not { } cell) return Texts.NoEstimate;
        plan = new([new(cell, Mode.MustFlag() ? Press.Right : Press.Left, Aim.Likely)], Chance: odds.Mine[cell], Exact: odds.Exact);
        return null;
    }

    private static string Incomplete(Analysis a) => a.Solution.Status == SolveStatus.Incomplete ? " " + a.Solution.Message : "";
}
