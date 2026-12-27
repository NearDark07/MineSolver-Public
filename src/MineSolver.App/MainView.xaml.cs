using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using MineSolver.App.Game;
using MineSolver.Automation;
using MineSolver.Core;
using MineSolver.Vision;
using Seen = MineSolver.Core.Content;

namespace MineSolver.App;

/// <summary>Tela do aplicativo. As jogadas são feitas só por Session; aqui ficam os comandos e a apresentação.</summary>
public partial class MainView : UserControl
{
    private sealed record Row(string Text, int R, int C) { public override string ToString() => Text; }

    private Snapshot? _shot;
    private Reading? _reading;
    private Analysis? _analysis;
    private readonly Session _session = new();
    private bool _compact, _paused, _arranging, _translating, _won;
    /// <summary>Estado da automação mostrado; guardado como função para acompanhar a troca de idioma.</summary>
    private Func<string> _state = () => Texts.Idle;

    public MainView()
    {
        InitializeComponent();
        RealBoard.HoverChanged += Hover;
        ReadBoard.HoverChanged += Hover;
        Focusable = true;
        Loaded += (_, _) => Focus();
        SizeChanged += (_, _) => Arrange();
        // Nos desafios os números da lateral decidem quando parar; ficam no registro para conferência.
        _session.Player.Noted += m => Records.Log(m);
        _session.Player.Analyzed += (o, a) =>
        {
            if (a.Mode != GameMode.Normal) Records.Log($"lateral: quadro={o.Reading.Side.Boxed?.ToString() ?? "?"} brancos={string.Join('/', o.Reading.Side.Plain)}; {a.TotalNote}");
            if (a.Treasure is { } hunt) Records.Log($"tesouro: candidatas {hunt.Before} -> {hunt.Candidates.Count}; comprovadas {hunt.Confirmed.Count}");
        };
        _session.Player.Analyzed += (o, a) => Dispatcher.BeginInvoke(() => { if (o.Source is GameLink.Source s) SetShot(s.Shot); Show(o.Reading, a); });
        _session.Player.Progress += m => Dispatcher.BeginInvoke(() => { if (_session.Running) StatusText.Text = m; });
        _session.Player.Moved += m =>
        {
            Records.Log($"jogada {(m.Guess ? "CHUTE" : m.Aim == Aim.Explore ? "EXPLORAR" : m.Aim == Aim.Likely ? $"PROVÁVEL ({(m.Exact ? "" : "~")}{m.Chance:P1} de mina)" : m.Opening ? "PRIMEIRA" : m.Press == Press.Right ? "bandeira" : _session.Player.Mode.Detonates() ? "detonar" : "abrir")} L{m.Row + 1} C{m.Col + 1}; prova={m.Proof}; reação em {m.Reaction.TotalMilliseconds:F0} ms");
        };
        _session.Player.Batched += b => Records.Log($"lote: {b.Clicked} de {b.Planned} ações, {b.Skipped} já reveladas; {b.Changed} casas alteradas; cliques {b.Clicking.TotalMilliseconds:F0} ms; conferência {b.Settling.TotalMilliseconds:F0} ms{(b.Note == "" ? "" : $"; interrompido: {b.Note}")}");
        PreviewKeyDown += (_, e) => { if (e.Key == Key.F5 && BothButton.IsEnabled) { e.Handled = true; OnBoth(this, e); } };
        DarkBox.IsChecked = Theme.Saved();
        _translating = true;
        LanguageBox.SelectedIndex = (int)Texts.Language;
        _translating = false;
        ApplyLanguage();
        StatusText.Text = Texts.Welcome;
        ApplyTheme(Theme.Saved());
        Buttons();
    }

    private (string Number, Func<string> Label, string Back, string Fore) _banner = ("–", () => Texts.AwaitingAnalysis, "#E9EBF1", "#1F2430");

    // ------------------------------------------------------------ idioma

    private async void OnLanguage(object s, SelectionChangedEventArgs e)
    {
        if (_translating || LanguageBox.SelectedIndex < 0 || _busy || _session.Running) return;
        var language = (Language)LanguageBox.SelectedIndex;
        LanguageChoice.Use(language);
        LanguageChoice.Save(language);
        ApplyLanguage();
        // A mensagem da última execução foi escrita no idioma anterior; o estado continua à vista, já traduzido.
        AutoText.Visibility = Visibility.Collapsed;
        await RetranslateAsync();
    }

    /// <summary>Todos os textos fixos da janela. Nenhum fica no XAML.</summary>
    private void ApplyLanguage()
    {
        _translating = true;
        LanguageBox.ToolTip = Texts.LanguageHint;
        (ArrangeButton.Content, ArrangeButton.ToolTip) = (Texts.Arrange, Texts.ArrangeHint);
        BothButton.Content = Texts.CaptureAndAnalyze;
        DarkBox.Content = Texts.DarkTheme;
        ModeLabel.Text = Texts.Mode;
        Relabel(ModeBox, [Texts.ModeAutomatic, .. Enum.GetValues<GameMode>().Select(m => m.Label())]);
        (StartButton.Content, StepButton.Content, PauseButton.Content, ContinueButton.Content, EndButton.Content) = (Texts.Start, Texts.Step, Texts.Pause, Texts.Continue, Texts.End);
        (FirstBox.Content, FirstBox.ToolTip) = (Texts.FirstMove, Texts.FirstMoveHint);
        (ContinuousBox.Content, ContinuousBox.ToolTip) = (Texts.Continuous, Texts.ContinuousHint);
        (FlagsBox.Content, FlagsBox.ToolTip) = (Texts.PlaceFlags, Texts.PlaceFlagsHint);
        (ProbableBox.Content, ProbableBox.ToolTip) = (Texts.AllowProbableMoves, Texts.AllowProbableMovesHint);
        (GuessBox.Content, GuessBox.ToolTip) = (Texts.GuessTreasure, Texts.GuessTreasureHint);
        (RaceBox.Content, RaceBox.ToolTip) = (Texts.Race, Texts.RaceHint);
        (F8Text.Text, F8Text.ToolTip) = (Texts.Keys, Texts.KeysHint);
        AutoState.Text = _state();
        if (ConfirmButton.Tag is int[] doubt) ConfirmButton.Content = Texts.IConfirmed(doubt);
        Diagnostics.Header = Texts.Diagnostics;
        (DetectButton.Content, CaptureButton.Content, AnalyzeButton.Content, OpenButton.Content, SaveButton.Content) = (Texts.Detect, Texts.Capture, Texts.Analyze, Texts.OpenImage, Texts.SaveCapture);
        Relabel(LayoutBox, [Texts.SideBySideView, Texts.OnlyReal, Texts.OnlyRead]);
        RealTitle.Text = _shot is { } shot ? Texts.RealBoardFrom(shot.Origin()) : Texts.RealBoard;
        ReadTitle.Text = Texts.ReadBoard;
        (SafeBox.Content, MinesBox.Content, UnknownBox.Content) = (Texts.SafeCells, Texts.Mines, Texts.Unrecognised);
        ConclusionsTitle.Text = Texts.Conclusions;
        SetBanner(_banner.Number, _banner.Label, _banner.Back, _banner.Fore);
        Hint(null);
        _translating = false;
    }

    /// <summary>Troca os rótulos de uma lista; escolher de novo o item atualiza o que aparece com ela fechada.</summary>
    private static void Relabel(ComboBox box, string[] labels)
    {
        var selected = box.SelectedIndex;
        for (var i = 0; i < labels.Length; i++) ((ComboBoxItem)box.Items[i]).Content = labels[i];
        box.SelectedIndex = -1;
        box.SelectedIndex = selected;
    }

    /// <summary>Os textos de uma análise nascem na leitura; para trocar de idioma, a mesma imagem é lida de novo.</summary>
    private Task RetranslateAsync() => Busy(async () =>
    {
        if (_shot is not { } shot) { StatusText.Text = Texts.Welcome; return; }
        if (_won) return; // depois da vitória não há conclusões na tela
        if (_reading is null) { StatusText.Text = Texts.ImageReady(shot.Width, shot.Height); return; }
        var manual = Manual;
        var (r, a) = await Task.Run(() => Compute(shot, manual));
        Show(r, a);
    });

    private void OnTheme(object s, RoutedEventArgs e)
    {
        ApplyTheme(DarkBox.IsChecked == true);
        Theme.Save(Theme.Dark);
    }

    internal void ApplyTheme(bool dark)
    {
        Theme.Apply(this, dark);
        SetBanner(_banner.Number, _banner.Label, _banner.Back, _banner.Fore);
        Redraw();
    }

    /// <summary>Caminho completo e síncrono, usado para gerar a imagem da interface sem abrir janela.</summary>
    internal void Load(Snapshot shot) { SetShot(shot); Analyze(shot); }

    internal string Report() => string.Join(Environment.NewLine, [StatusText.Text, SummaryText.Text, FactsText.Text, WarningText.Text,
        _reading?.Board?.ToString() ?? "", .. MoveList.Items.Cast<Row>().Select(r => r.Text)]);

    // ------------------------------------------------------------ comandos

    private async void OnDetect(object s, RoutedEventArgs e) => await Busy(async () => StatusText.Text = (await Task.Run(Snapshot.Detect)).Message);
    private async void OnCapture(object s, RoutedEventArgs e) => await Busy(CaptureAsync);
    private async void OnAnalyze(object s, RoutedEventArgs e) => await Busy(AnalyzeAsync);
    private async void OnBoth(object s, RoutedEventArgs e) => await Busy(async () => { await CaptureAsync(); await AnalyzeAsync(); });

    private async Task CaptureAsync() => SetShot(await Task.Run(Snapshot.FromGame));

    private async Task AnalyzeAsync()
    {
        if (_shot is not { } shot) return;
        var manual = Manual; // a caixa só pode ser lida na thread da tela
        var (r, a) = await Task.Run(() => Compute(shot, manual));
        Show(r, a);
    }

    private void Analyze(Snapshot shot) { var (r, a) = Compute(shot, Manual); Show(r, a); }

    /// <summary>Análise para mostrar na tela, no modo escolhido ou, em Automático, no reconhecido. Sem modo, não há conclusões.</summary>
    private Analysis? Conclude(Reading r, GameMode? manual)
    {
        if (r.Board is null || (manual ?? r.Mode) is not { } mode) return null;
        _session.Player.Mode = mode;
        return _session.Player.Analyze(r);
    }

    /// <summary>Usa o mesmo critério de confiança da automação, para a tela nunca mostrar mais do que ela executaria.</summary>
    private (Reading, Analysis?) Compute(Snapshot shot, GameMode? manual)
    {
        var r = BoardReader.Read(shot.Bgra, shot.Width, shot.Height);
        return (r, Conclude(r, manual));
    }

    private async void OnOpen(object s, RoutedEventArgs e)
    {
        var d = new OpenFileDialog { Filter = Texts.ImageFilter, Title = Texts.OpenCaptureTitle };
        if (d.ShowDialog() == true) await Busy(async () => { SetShot(await Task.Run(() => Snapshot.FromFile(d.FileName))); await AnalyzeAsync(); });
    }

    private async void OnSave(object s, RoutedEventArgs e) => await Busy(async () =>
    {
        if (_shot is not { } shot) return;
        var reading = _reading;
        var kept = await Task.Run(() => Records.Keep(shot, reading, null));
        StatusText.Text = kept.Saved ? Texts.CaptureSaved(kept.Path!) : Texts.CaptureNotSaved(kept.Error!);
    });

    private bool _busy;

    private async Task Busy(Func<Task> work)
    {
        if (_busy || _session.Running) return;
        _busy = true;
        Buttons();
        try { await work(); }
        catch (Exception x) { StatusText.Text = x.Message; }
        finally { _busy = false; Buttons(); }
    }

    /// <summary>Repete a análise da leitura atual fora da thread da tela: no Tesouro ela pode levar alguns segundos.</summary>
    private Task ReanalyzeAsync() => Busy(async () =>
    {
        if (_reading is not { Board: not null } r) return;
        var manual = Manual;
        Show(r, await Task.Run(() => Conclude(r, manual)));
    });

    private void Buttons()
    {
        var run = _session.Running;
        var free = !_busy && !run;
        // As opções são preferências do usuário e ficam sempre à mão; o que cada modo aproveita delas é decidido em AutoPlayer.
        foreach (var b in new Control[] { ArrangeButton, BothButton, DetectButton, CaptureButton, OpenButton, StepButton, FirstBox, ContinuousBox, FlagsBox, ProbableBox, GuessBox, RaceBox, ConfirmButton, ModeBox, LanguageBox }) b.IsEnabled = free;
        AnalyzeButton.IsEnabled = SaveButton.IsEnabled = free && _shot is not null;
        StartButton.IsEnabled = free && !_paused;
        ContinueButton.IsEnabled = free && _paused;
        PauseButton.IsEnabled = run;
        EndButton.IsEnabled = run || _paused;
    }

    // ------------------------------------------------------------ automação

    private IntPtr OwnHandle => Window.GetWindow(this) is { } w ? new WindowInteropHelper(w).Handle : 0;

    private async void OnArrange(object s, RoutedEventArgs e) => await Busy(async () =>
    {
        var handle = OwnHandle;
        if (Window.GetWindow(this) is { } w) w.WindowState = WindowState.Normal;
        StatusText.Text = Texts.Arranging;
        await Task.Run(() => WindowArranger.Place(handle, WindowArranger.PlaceGame(handle)));
        StatusText.Text = Texts.Arranged;
    });

    /// <summary>O modo escolhido pelo usuário, ou null em Automático.</summary>
    private GameMode? Manual => ModeBox.SelectedIndex > 0 ? (GameMode)(ModeBox.SelectedIndex - 1) : null;
    /// <summary>Em Automático, o último modo reconhecido, para a dica e as opções.</summary>
    private GameMode? _shown;

    /// <summary>Trocar de modo encerra a pausa: a próxima execução começa do zero.</summary>
    private async void OnMode(object s, SelectionChangedEventArgs e)
    {
        if (ModeHint is null || _translating || _busy || _session.Running) return; // chamado também durante a criação da tela
        _session.Player.Forget();
        _shown = null;
        Hint(null);
        Finish(() => Texts.Idle, null);
        if (IsLoaded) Records.Log($"modo escolhido: {Manual?.Label() ?? "Automático"}");
        await ReanalyzeAsync();
    }

    private void Hint(GameMode? recognised)
    {
        _shown = Manual ?? recognised ?? _shown;
        var what = _shown switch
        {
            GameMode.Normal => Texts.HintNormal,
            GameMode.Classic => Texts.HintClassic,
            GameMode.Flags => Texts.HintFlags,
            GameMode.Detonation => Texts.HintDetonation,
            GameMode.Taps => Texts.HintTaps,
            GameMode.Treasure => Texts.HintTreasure,
            _ => Texts.HintAutomatic,
        };
        if (_shown is not null && ProbableBox.IsChecked == true) what = Texts.HintProbable;
        ModeHint.Text = Manual is null && _shown is { } m ? Texts.Recognised(m.Label(), what) : what;
        Buttons();
    }

    private void OnContinuous(object s, RoutedEventArgs e) => _session.Player.Continuous = ContinuousBox.IsChecked == true;

    private void OnProbable(object s, RoutedEventArgs e) => Hint(null);

    /// <summary>F1 com o jogo na frente: o mesmo que clicar em Iniciar ou em Continuar. Chamado de outra thread.</summary>
    internal void StartFromGame() => Dispatcher.BeginInvoke(async () =>
    {
        var action = StartKey.Decide(GameKey.GameInFront, _busy || _session.Running, _paused);
        Records.Log($"F1: {action}");
        if (action == StartAction.Ignore) return;
        if (action == StartAction.Start) _session.Player.Forget();
        await Automate(false);
    });

    internal void SelectMode(GameMode mode) => ModeBox.SelectedIndex = (int)mode + 1;

    private async void OnStep(object s, RoutedEventArgs e) => await Automate(true);
    private async void OnStart(object s, RoutedEventArgs e) { _session.Player.Forget(); await Automate(false); }
    private async void OnContinue(object s, RoutedEventArgs e) => await Automate(false);
    // Stop só volta quando um clique em andamento termina; a tela não precisa esperar.
    private void OnPause(object s, RoutedEventArgs e) => Task.Run(() => _session.Stop(Texts.PausedByUser));

    private void OnEnd(object s, RoutedEventArgs e)
    {
        _paused = _ending = true;
        if (_session.Running) Task.Run(() => _session.Stop(Texts.EndedByUser));
        else if (!_closingRun) Finish(() => Texts.Idle, null);
    }

    /// <summary>O usuário encerrou; e a execução já parou, mas a tela ainda está mostrando o resultado dela.</summary>
    private bool _ending, _closingRun;

    private void Finish(Func<string> state, string? message)
    {
        _paused = _ending = false;
        State(state);
        AutoText.Text = message ?? "";
        AutoText.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        ConfirmButton.Visibility = Visibility.Collapsed;
        Buttons();
    }

    private void State(Func<string> state) => AutoState.Text = (_state = state)();

    private async Task Automate(bool single)
    {
        if (_busy || _session.Running) return;
        _ending = false;
        _session.Player.AutoMode = Manual is null;
        if (Manual is { } chosen) _session.Player.Mode = chosen;
        _session.Player.OpenFirst = FirstBox.IsChecked == true;
        _session.Player.Continuous = ContinuousBox.IsChecked == true;
        _session.Player.PlaceFlags = FlagsBox.IsChecked == true;
        _session.Player.Probabilistic = ProbableBox.IsChecked == true;
        _session.Player.GuessTreasure = GuessBox.IsChecked == true;
        _session.Player.Race = RaceBox.IsChecked == true;
        ConfirmButton.Visibility = AutoText.Visibility = Visibility.Collapsed;
        ConfirmButton.Tag = null;
        State(single ? () => Texts.RunningOne : () => Texts.Running);
        Records.Log($"{(single ? "início: uma jogada" : "início: automático")}; modo {Manual?.Label() ?? "Automático"}; primeira jogada={_session.Player.OpenFirst}; "
            + $"contínuo={_session.Player.Continuous}; bandeiras={_session.Player.PlaceFlags}; probabilísticas={_session.Player.Probabilistic}; chute={_session.Player.GuessTreasure}; relógio={_session.Player.Race}");
        var run = _session.RunAsync(single, OwnHandle);
        Buttons();
        var r = await run;
        // Até o resultado estar na tela, nenhum outro comando começa.
        _busy = _closingRun = true;
        Buttons();
        try { await Present(r, single); }
        finally { _busy = _closingRun = false; Buttons(); }
    }

    private async Task Present(RunResult r, bool single)
    {
        Records.Log($"fim: {r.Reason}; jogadas={r.Moves}; {r.Message}");
        Records.Log($"desempenho: {r.Stats}");
        await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.Background); // esvazia as atualizações de tela pendentes

        SaveResult? kept = null;
        if (r.Seen is { Source: GameLink.Source src } o)
        {
            SetShot(src.Shot);
            var manual = Manual;
            Show(o.Reading, await Task.Run(() => Conclude(o.Reading, manual)));
            if (r.Keep)
            {
                kept = await Task.Run(() => Records.Keep(src.Shot, o.Reading, $"{r.Reason}: {r.Message}"));
                Records.Log(kept.Saved ? $"captura preservada: {kept.Path}" : $"captura NÃO preservada: {kept.Error}");
            }
        }
        if (r.Reason == StopReason.Won)
        {
            // Na tela de vitória o jogo revela minas que a leitura não conhece; isso não é um problema a apontar.
            _won = true;
            SetBanner("✓", () => Texts.BannerWon, "#D9F2E3", "#00592A");
            SummaryText.Text = FactsText.Text = WarningText.Text = "";
        }
        var made = r.Moves == 0 ? "" : " " + Texts.MovesMade(r.Moves);
        if (_ending) { Finish(() => Texts.Idle, $"{Texts.EndedSummary}{made}{(r.Reason == StopReason.ClickUncertain ? " " + r.Message : "")}"); return; }
        _paused = r.Reason is not (StopReason.Won or StopReason.Lost) && (!single || _paused); // "Continuar" retoma só o modo automático; uma jogada avulsa não desfaz a pausa
        State(r.Reason switch
        {
            StopReason.Won => () => Texts.GameWon, StopReason.Lost => () => Texts.GameLost, StopReason.StepDone => () => Texts.StepConfirmed, StopReason.UnknownMode => () => Texts.ChooseMode,
            _ => single ? () => Texts.StepNotFinished : () => Texts.Paused,
        });
        AutoText.Text = r.Message + made + (kept is null ? "" : " " + (kept.Saved ? Texts.CaptureKept : Texts.CaptureNotKept));
        AutoText.Visibility = Visibility.Visible;
        StatusText.Text = MinesNote(o: r.Seen);
        if (_reading is not null && _session.Player.Untrusted(_reading) is { Length: > 0 } doubt)
        {
            ConfirmButton.Content = Texts.IConfirmed(doubt);
            ConfirmButton.Tag = doubt;
            ConfirmButton.Visibility = Visibility.Visible;
        }
    }

    /// <summary>Quantas minas foram comprovadas e quantas delas estão marcadas no jogo.</summary>
    private string MinesNote(Observation? o)
    {
        var known = _session.Player.KnownMines;
        if (known.Count == 0 || o?.Reading.Board is not { } b) return Texts.Ready;
        var marked = known.Count(i => i < b.Cells.Count && b.Cells[i].Content is Seen.Flag or Seen.Detonated);
        return Texts.KnownMines(known.Count, marked);
    }

    private async void OnConfirm(object s, RoutedEventArgs e)
    {
        if (_busy || _session.Running || ConfirmButton.Tag is not int[] numbers || _shot is not { } shot || _reading is not { } reading) return;
        foreach (var n in numbers) _session.Player.Confirmed.Add(n);
        ConfirmButton.Visibility = Visibility.Collapsed;
        var list = string.Join(", ", numbers);
        string? unsaved = null;
        try { ConfirmedNumbers.Save(_session.Player.Confirmed); }
        catch (Exception x) when (ManagedFiles.IsDisk(x)) { unsaved = x.Message; }
        await ReanalyzeAsync();
        var kept = await Task.Run(() => Records.Keep(shot, reading, $"números confirmados: {list}"));
        Records.Log($"números confirmados pelo usuário: {list}; {(kept.Saved ? $"captura {kept.Path}" : $"captura NÃO preservada: {kept.Error}")}");
        if (unsaved is not null) StatusText.Text = Texts.ConfirmedUntilClose(unsaved);
        else if (!kept.Saved) StatusText.Text = Texts.ConfirmedNotCaptured;
    }

    internal void StopForClosing() => _session.Stop(Texts.AppClosed);

    // ------------------------------------------------------------ apresentação

    private void SetShot(Snapshot shot)
    {
        // Uma captura nova invalida as conclusões da anterior.
        (_shot, _reading, _analysis, _won) = (shot, null, null, false);
        RealBoard.Image = shot.ToBitmap();
        RealTitle.Text = Texts.RealBoardFrom(shot.Origin());
        ReadTitle.Text = Texts.ReadBoard;
        SetBanner("–", () => Texts.AwaitingAnalysis, "#E9EBF1", "#1F2430");
        SummaryText.Text = FactsText.Text = WarningText.Text = "";
        MoveList.Items.Clear();
        StatusText.Text = Texts.ImageReady(shot.Width, shot.Height);
        Redraw();
    }

    private void SetBanner(string number, Func<string> label, string back, string fore)
    {
        _banner = (number, label, back, fore);
        CountText.Text = number;
        CountLabel.Text = label();
        var (b, f) = Theme.Banner(back, fore);
        Banner.Background = b;
        CountText.Foreground = CountLabel.Foreground = f;
    }

    private void Show(Reading r, Analysis? a)
    {
        (_reading, _analysis) = (r, a);
        MoveList.Items.Clear();
        _shown = null;
        Hint(a?.Mode);
        if (a is null || r.Board is not { } b)
        {
            var unknownMode = r.Board is not null;
            SetBanner("–", unknownMode ? () => Texts.UnknownModeBanner : () => Texts.UnreadBoardBanner, "#F6E3D3", "#7A3B00");
            SummaryText.Text = unknownMode ? Texts.UnknownModeSummary(r.ModeNote) : r.Failure ?? "";
            FactsText.Text = WarningText.Text = "";
            StatusText.Text = unknownMode ? Texts.WaitingForMode : Texts.CannotRead;
            Redraw();
            return;
        }

        var bad = a.Solution.Status == SolveStatus.Contradiction;
        var n = a.Actions;
        var mode = a.Mode;
        Func<string> what = () => mode switch { GameMode.Flags => Texts.BannerFlags(n), GameMode.Detonation => Texts.BannerDetonate(n), _ => Texts.BannerSafe(n) };
        if (bad) SetBanner("!", () => Texts.BannerContradiction, "#FBE0C4", "#8A4500");
        else if (a.Treasure is { Confirmed.Count: > 0 } found) SetBanner($"{found.Confirmed.Count}", () => Texts.BannerTreasure(found.Confirmed.Count), "#FCEBC0", "#6B4700");
        else if (a.Treasure is { Candidates.Count: > 0 } open && n == 0) SetBanner($"{open.Candidates.Count}", () => Texts.BannerCandidates, "#FCEBC0", "#6B4700");
        else SetBanner($"{n}", what, n > 0 ? "#D9F2E3" : "#E9EBF1", n > 0 ? "#00592A" : "#1F2430");
        SummaryText.Text = a.Summary;
        var sideText = a.Mode switch
        {
            GameMode.Detonation => Texts.SideDetonation(r.Side.Boxed, r.Side.Plain.Count == 1 ? r.Side.Plain[0] : null),
            GameMode.Flags => Texts.SideFlags(r.Side.Boxed),
            GameMode.Taps => Texts.SideTaps(r.Side.Boxed),
            GameMode.Treasure when a.Treasure is { } t => Texts.SideTreasure(t.Remaining, t.Candidates.Count, t.Before, t.Complete),
            _ => "",
        };
        var special = b.Cells.Count(c => c.IsBlocked);
        var blown = b.Count(Seen.Detonated);
        FactsText.Text = Texts.BoardSize(b.Rows, b.Cols)
            + sideText
            + (special > 0 ? Texts.DrawingCells(special) : "")
            + (blown > 0 ? Texts.Detonated(blown) : "")
            + Texts.Facts(a.Solution.Mines, b.Count(Seen.Closed), b.Count(Seen.Flag), b.Count(Seen.Question), b.Count(Seen.Unknown), a.TotalNote);
        // Nos desafios o contador da lateral não é usado; não encontrá-lo não é um problema a apontar.
        WarningText.Text = string.Join("\n", r.Warnings.Where(w => a.Mode == GameMode.Normal || w != r.CounterNote).Select(w => "⚠ " + char.ToUpper(w[0]) + w[1..]));
        ReadTitle.Text = Texts.ReadBoard;
        StatusText.Text = Texts.Timing(r.Elapsed.TotalMilliseconds, a.Solution.Elapsed.TotalMilliseconds);

        foreach (var s in a.Suggestions.OrderBy(s => s.Kind switch { ActionKind.RemoveFlag => 0, ActionKind.Open or ActionKind.Detonate => 1, _ => 2 }))
            MoveList.Items.Add(new Row($"{s.Kind switch { ActionKind.Open => Texts.RowOpen, ActionKind.Detonate => Texts.RowDetonate, ActionKind.PlaceFlag => Texts.RowFlag, _ => Texts.RowWrongFlag }} {Texts.Cell(s.Row + 1, s.Col + 1)}  ·  {Why(s.Proof)}", s.Row, s.Col));
        // Poucas candidatas cabem na lista; muitas aparecem só no tabuleiro.
        if (a.Treasure is { Candidates.Count: <= 12 } hunt)
            foreach (var i in hunt.Candidates.Except(hunt.Confirmed))
                MoveList.Items.Add(new Row(Texts.PossibleTreasure(Texts.Cell(i / b.Cols + 1, i % b.Cols + 1), i == hunt.Guess), i / b.Cols, i % b.Cols));
        Redraw();
    }

    private static string Why(Proof p) => p switch
    {
        Proof.Basic => Texts.ProofBasic, Proof.Sets => Texts.ProofSets, Proof.Enumeration => Texts.ProofEnumeration, Proof.MineTotal => Texts.ProofTotal,
        Proof.Treasure => Texts.ProofTreasure, _ => "",
    };

    private void OnLayout(object s, SelectionChangedEventArgs e) { if (!_translating) Arrange(); }

    /// <summary>Ao lado do jogo (janela estreita) o tabuleiro real já está à vista; mostra só o interpretado e as conclusões abaixo.</summary>
    private void Arrange()
    {
        if (SideCard is null || _arranging) return; // chamado também durante a criação da tela
        _arranging = true;
        _compact = (ActualWidth > 0 ? ActualWidth : Width) < 900;
        GridLength on = new(1, GridUnitType.Star), off = new(0);
        var pick = _compact && LayoutBox.SelectedIndex == 0 ? 2 : LayoutBox.SelectedIndex;
        RealColumn.Width = pick == 2 ? off : on;
        ReadColumn.Width = pick == 1 ? off : on;
        GapColumn.Width = pick == 0 ? new GridLength(10) : off;
        RealCard.Visibility = pick == 2 ? Visibility.Collapsed : Visibility.Visible;
        ReadCard.Visibility = pick == 1 ? Visibility.Collapsed : Visibility.Visible;
        SideGap.Width = _compact ? off : new GridLength(10);
        SideColumn.Width = _compact ? off : new GridLength(310);
        SideRow.Height = _compact ? new GridLength(0.85, GridUnitType.Star) : off;
        System.Windows.Controls.Grid.SetRow(SideCard, _compact ? 1 : 0);
        System.Windows.Controls.Grid.SetColumn(SideCard, _compact ? 0 : 4);
        System.Windows.Controls.Grid.SetColumnSpan(SideCard, _compact ? 5 : 1);
        SideCard.Margin = new Thickness(0, _compact ? 8 : 0, 0, 0);
        DetectButton.Visibility = CaptureButton.Visibility = AnalyzeButton.Visibility = _compact ? Visibility.Collapsed : Visibility.Visible;
        _arranging = false;
    }

    internal void ShowOnlyReal() => LayoutBox.SelectedIndex = 1;

    private void OnToggle(object s, RoutedEventArgs e) => Redraw();

    private void Redraw()
    {
        foreach (var v in new[] { RealBoard, ReadBoard })
        {
            (v.Reading, v.Analysis, v.Mode, v.Hover) = (_reading, _analysis, _analysis?.Mode, null);
            (v.ShowSafe, v.ShowMines, v.ShowUnknown) = (SafeBox.IsChecked == true, MinesBox.IsChecked == true, UnknownBox.IsChecked == true);
            v.InvalidateVisual();
        }
    }

    private void OnSelect(object s, SelectionChangedEventArgs e) { if (MoveList.SelectedItem is Row r) Mark((r.R, r.C)); }

    private void Hover((int R, int C)? cell)
    {
        Mark(cell);
        if (cell is not var (r, c) || _reading?.Board is not { } b || _analysis is not { } a) return;
        var i = r * b.Cols + c;
        var seen = b[r, c] switch
        {
            { IsBlocked: true } => "X", { Content: Seen.Treasure } => Texts.SeenChest, { Content: Seen.Detonated } => Texts.SeenDetonated, { Content: Seen.Open, Number: 0 } => Texts.SeenEmpty, { Content: Seen.Open } x => Texts.SeenNumber(x.Number),
            { Content: Seen.Closed } => Texts.SeenClosed, { Content: Seen.Flag } => Texts.SeenFlag, { Content: Seen.Question } => Texts.SeenQuestion, _ => Texts.SeenUnknown,
        };
        var verdict = a.Solution.Verdicts[i] switch
        {
            Verdict.Safe => Texts.VerdictSafe(Why(a.Solution.Proofs[i])), Verdict.Mine => Texts.VerdictMine(Why(a.Solution.Proofs[i])),
            _ => b[r, c].Content == Seen.Open ? "" : Texts.VerdictOpen,
        };
        var note = _reading.Cells[i].Note;
        StatusText.Text = Texts.CellDetails(r + 1, c + 1, seen, _reading.Cells[i].Score, verdict, note);
    }

    private void Mark((int R, int C)? cell)
    {
        RealBoard.Hover = ReadBoard.Hover = cell;
        RealBoard.InvalidateVisual();
        ReadBoard.InvalidateVisual();
    }
}
