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
    private bool _compact, _paused, _arranging;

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
            Records.Log($"jogada {(m.Guess ? "CHUTE" : m.Opening ? "PRIMEIRA" : m.Press == Press.Right ? "bandeira" : _session.Player.Mode.Detonates() ? "detonar" : "abrir")} L{m.Row + 1} C{m.Col + 1}; prova={m.Proof}; reação em {m.Reaction.TotalMilliseconds:F0} ms");
        };
        _session.Player.Batched += b => Records.Log($"lote: {b.Clicked} de {b.Planned} ações, {b.Skipped} já reveladas; {b.Changed} casas alteradas; cliques {b.Clicking.TotalMilliseconds:F0} ms; conferência {b.Settling.TotalMilliseconds:F0} ms{(b.Note == "" ? "" : $"; interrompido: {b.Note}")}");
        PreviewKeyDown += (_, e) => { if (e.Key == Key.F5 && BothButton.IsEnabled) { e.Handled = true; OnBoth(this, e); } };
        DarkBox.IsChecked = Theme.Saved();
        ApplyTheme(Theme.Saved());
        Hint(null);
        Buttons();
    }

    private (string Number, string Label, string Back, string Fore) _banner = ("–", "aguardando análise", "#E9EBF1", "#1F2430");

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
        var d = new OpenFileDialog { Filter = "Imagens|*.png;*.bmp;*.jpg", Title = "Abrir captura do jogo" };
        if (d.ShowDialog() == true) await Busy(async () => { SetShot(await Task.Run(() => Snapshot.FromFile(d.FileName))); await AnalyzeAsync(); });
    }

    private async void OnSave(object s, RoutedEventArgs e) => await Busy(async () =>
    {
        if (_shot is not { } shot) return;
        var reading = _reading;
        var kept = await Task.Run(() => Records.Keep(shot, reading, null));
        StatusText.Text = kept.Saved ? $"Captura salva em {kept.Path}" : $"Não foi possível salvar a captura: {kept.Error}";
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
        foreach (var b in new Control[] { ArrangeButton, BothButton, DetectButton, CaptureButton, OpenButton, StepButton, FirstBox, ContinuousBox, ConfirmButton, ModeBox }) b.IsEnabled = free;
        // A opção de marcar só vale onde o modo a deixa ao usuário. Em Automático, antes de reconhecer, todas ficam à mão.
        var shown = Manual ?? _shown;
        FlagsBox.IsEnabled = free && (shown is not { } f || f.MayFlag() && !f.MustFlag());
        GuessBox.IsEnabled = RaceBox.IsEnabled = free;
        GuessBox.Visibility = RaceBox.Visibility = (shown ?? GameMode.Treasure) == GameMode.Treasure ? Visibility.Visible : Visibility.Collapsed;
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
        StatusText.Text = "Organizando as janelas…";
        await Task.Run(() => WindowArranger.Place(handle, WindowArranger.PlaceGame(handle)));
        StatusText.Text = "Janelas organizadas. Você pode movê-las à vontade; elas não serão reposicionadas sozinhas.";
    });

    /// <summary>O modo escolhido pelo usuário, ou null em Automático.</summary>
    private GameMode? Manual => ModeBox.SelectedIndex > 0 ? (GameMode)(ModeBox.SelectedIndex - 1) : null;
    /// <summary>Em Automático, o último modo reconhecido, para a dica e as opções.</summary>
    private GameMode? _shown;

    /// <summary>Trocar de modo encerra a pausa: a próxima execução começa do zero.</summary>
    private async void OnMode(object s, SelectionChangedEventArgs e)
    {
        if (ModeHint is null || _busy || _session.Running) return; // chamado também durante a criação da tela
        _session.Player.Forget();
        _shown = null;
        Hint(null);
        Finish("Automação parada", null);
        if (IsLoaded) Records.Log($"modo escolhido: {Manual?.Label() ?? "Automático"}");
        await ReanalyzeAsync();
    }

    private void Hint(GameMode? recognised)
    {
        _shown = Manual ?? recognised ?? _shown;
        var what = _shown switch
        {
            GameMode.Normal => "Partida comum.",
            GameMode.Classic => "Abre só casas seguras; minas nunca são clicadas.",
            GameMode.Flags => "Só marca minas comprovadas; não revela casas.",
            GameMode.Detonation => "Clica de propósito só em minas comprovadas.",
            GameMode.Taps => "Abre só casas seguras; nunca marca bandeiras.",
            GameMode.Treasure => "Abre casas seguras; o tesouro, só quando comprovado.",
            _ => "O modo é reconhecido na tela antes de jogar.",
        };
        ModeHint.Text = Manual is null && _shown is { } m ? $"Reconhecido: {m.Label()}. {what}" : what;
        Buttons();
    }

    private void OnContinuous(object s, RoutedEventArgs e) => _session.Player.Continuous = ContinuousBox.IsChecked == true;

    internal void SelectMode(GameMode mode) => ModeBox.SelectedIndex = (int)mode + 1;

    private async void OnStep(object s, RoutedEventArgs e) => await Automate(true);
    private async void OnStart(object s, RoutedEventArgs e) { _session.Player.Forget(); await Automate(false); }
    private async void OnContinue(object s, RoutedEventArgs e) => await Automate(false);
    // Stop só volta quando um clique em andamento termina; a tela não precisa esperar.
    private void OnPause(object s, RoutedEventArgs e) => Task.Run(() => _session.Stop("Pausado pelo usuário."));

    private void OnEnd(object s, RoutedEventArgs e)
    {
        _paused = _ending = true;
        if (_session.Running) Task.Run(() => _session.Stop("Automação encerrada pelo usuário."));
        else if (!_closingRun) Finish("Automação parada", null);
    }

    /// <summary>O usuário encerrou; e a execução já parou, mas a tela ainda está mostrando o resultado dela.</summary>
    private bool _ending, _closingRun;

    private void Finish(string state, string? message)
    {
        _paused = _ending = false;
        AutoState.Text = state;
        AutoText.Text = message ?? "";
        AutoText.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        ConfirmButton.Visibility = Visibility.Collapsed;
        Buttons();
    }

    private async Task Automate(bool single)
    {
        if (_busy || _session.Running) return;
        _ending = false;
        _session.Player.AutoMode = Manual is null;
        if (Manual is { } chosen) _session.Player.Mode = chosen;
        _session.Player.OpenFirst = FirstBox.IsChecked == true;
        _session.Player.Continuous = ContinuousBox.IsChecked == true;
        _session.Player.PlaceFlags = FlagsBox.IsChecked == true;
        _session.Player.GuessTreasure = GuessBox.IsChecked == true;
        _session.Player.Race = RaceBox.IsChecked == true;
        ConfirmButton.Visibility = AutoText.Visibility = Visibility.Collapsed;
        AutoState.Text = single ? "Executando uma jogada…" : "Automação em andamento…";
        Records.Log($"{(single ? "início: uma jogada" : "início: automático")}; modo {Manual?.Label() ?? "Automático"}; primeira jogada={_session.Player.OpenFirst}; "
            + $"contínuo={_session.Player.Continuous}; bandeiras={_session.Player.PlaceFlags}; chute={_session.Player.GuessTreasure}; relógio={_session.Player.Race}");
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
            SetBanner("✓", "partida concluída", "#D9F2E3", "#00592A");
            SummaryText.Text = FactsText.Text = WarningText.Text = "";
        }
        var made = r.Moves == 0 ? "" : r.Moves == 1 ? " 1 jogada feita." : $" {r.Moves} jogadas feitas.";
        if (_ending) { Finish("Automação parada", $"Encerrada pelo usuário.{made}{(r.Reason == StopReason.ClickUncertain ? " " + r.Message : "")}"); return; }
        _paused = r.Reason != StopReason.Won && (!single || _paused); // "Continuar" retoma só o modo automático; uma jogada avulsa não desfaz a pausa
        AutoState.Text = r.Reason switch
        {
            StopReason.Won => "Partida concluída", StopReason.StepDone => "Jogada confirmada", StopReason.UnknownMode => "Escolha o modo",
            _ => single ? "Jogada não concluída" : "Automação pausada",
        };
        AutoText.Text = r.Message + made + (kept is null ? "" : kept.Saved ? " A captura foi preservada." : " Não foi possível gravar a captura desta tela.");
        AutoText.Visibility = Visibility.Visible;
        StatusText.Text = MinesNote(o: r.Seen);
        if (_reading is not null && _session.Player.Untrusted(_reading) is { Length: > 0 } doubt)
        {
            ConfirmButton.Content = $"Conferi no jogo: {(doubt.Length == 1 ? $"todo {doubt[0]} está correto" : $"os números {string.Join(", ", doubt)} estão corretos")}";
            ConfirmButton.Tag = doubt;
            ConfirmButton.Visibility = Visibility.Visible;
        }
    }

    /// <summary>Quantas minas foram comprovadas e quantas delas estão marcadas no jogo.</summary>
    private string MinesNote(Observation? o)
    {
        var known = _session.Player.KnownMines;
        if (known.Count == 0 || o?.Reading.Board is not { } b) return "Pronto.";
        var marked = known.Count(i => i < b.Cells.Count && b.Cells[i].Content is Seen.Flag or Seen.Detonated);
        return marked == 0 ? $"Minas comprovadas nesta partida, sem marcar no jogo: {known.Count}."
            : marked == known.Count ? $"Minas comprovadas nesta partida: {known.Count}, todas marcadas no jogo."
            : $"Minas comprovadas nesta partida: {known.Count} ({marked} marcadas no jogo).";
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
        if (unsaved is not null) StatusText.Text = $"Confirmado só até fechar o aplicativo: {unsaved}";
        else if (!kept.Saved) StatusText.Text = "Número confirmado. Não foi possível gravar a captura desta tela.";
    }

    internal void StopForClosing() => _session.Stop("Aplicativo fechado.");

    // ------------------------------------------------------------ apresentação

    private void SetShot(Snapshot shot)
    {
        // Uma captura nova invalida as conclusões da anterior.
        (_shot, _reading, _analysis) = (shot, null, null);
        RealBoard.Image = shot.ToBitmap();
        RealTitle.Text = $"Tabuleiro real: {shot.Origin}";
        ReadTitle.Text = "Tabuleiro interpretado";
        SetBanner("–", "aguardando análise", "#E9EBF1", "#1F2430");
        SummaryText.Text = FactsText.Text = WarningText.Text = "";
        MoveList.Items.Clear();
        StatusText.Text = $"Imagem de {shot.Width}x{shot.Height} pronta para análise.";
        Redraw();
    }

    private void SetBanner(string number, string label, string back, string fore)
    {
        _banner = (number, label, back, fore);
        CountText.Text = number;
        CountLabel.Text = label;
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
            SetBanner("–", unknownMode ? "modo não reconhecido" : "tabuleiro não interpretado", "#F6E3D3", "#7A3B00");
            SummaryText.Text = unknownMode ? $"Não reconheci o modo desta partida: {r.ModeNote}. Escolha o modo na lista." : r.Failure ?? "";
            FactsText.Text = WarningText.Text = "";
            StatusText.Text = unknownMode ? "Aguardando a escolha do modo." : "Não foi possível interpretar esta imagem.";
            Redraw();
            return;
        }

        var bad = a.Solution.Status == SolveStatus.Contradiction;
        var n = a.Actions;
        var what = a.Mode switch
        {
            GameMode.Flags => n == 1 ? "mina para marcar" : "minas para marcar",
            GameMode.Detonation => n == 1 ? "mina para detonar" : "minas para detonar",
            _ => n == 1 ? "jogada garantida" : "jogadas garantidas",
        };
        if (bad) SetBanner("!", "contradição encontrada", "#FBE0C4", "#8A4500");
        else if (a.Treasure is { Confirmed.Count: > 0 } found) SetBanner($"{found.Confirmed.Count}", found.Confirmed.Count == 1 ? "tesouro comprovado" : "tesouros comprovados", "#FCEBC0", "#6B4700");
        else if (a.Treasure is { Candidates.Count: > 0 } open && n == 0) SetBanner($"{open.Candidates.Count}", "casas candidatas ao tesouro", "#FCEBC0", "#6B4700");
        else SetBanner($"{n}", what, n > 0 ? "#D9F2E3" : "#E9EBF1", n > 0 ? "#00592A" : "#1F2430");
        SummaryText.Text = a.Summary;
        var sideText = a.Mode switch
        {
            GameMode.Detonation => $"Faltam detonar: {r.Side.Boxed?.ToString() ?? "não lido"}   Toques: {(r.Side.Plain.Count == 1 ? r.Side.Plain[0].ToString() : "não lido")}\n",
            GameMode.Flags => $"Bandeiras que faltam: {r.Side.Boxed?.ToString() ?? "não lido"}\n",
            GameMode.Taps => $"Toques que faltam: {r.Side.Boxed?.ToString() ?? "não lido"}\n",
            GameMode.Treasure when a.Treasure is { } t => $"Tesouros que faltam: {t.Remaining?.ToString() ?? "não lido"}\n"
                + $"Candidatas ao tesouro: {t.Candidates.Count} (sem a regra do tesouro: {t.Before}){(t.Complete ? "" : ", cálculo interrompido pelo tempo")}\n",
            _ => "",
        };
        var special = b.Cells.Count(c => c.IsBlocked);
        var blown = b.Count(Seen.Detonated);
        FactsText.Text = $"Tabuleiro: {b.Rows} linhas x {b.Cols} colunas\n"
            + sideText
            + (special > 0 ? $"Casas do desenho (X), sem jogada: {special}\n" : "")
            + (blown > 0 ? $"Minas detonadas: {blown}\n" : "")
            + $"Minas comprovadas: {a.Solution.Mines}\n"
            + $"Fechadas: {b.Count(Seen.Closed)}   Bandeiras: {b.Count(Seen.Flag)}   “?”: {b.Count(Seen.Question)}\n"
            + $"Não reconhecidas: {b.Count(Seen.Unknown)}\n"
            + $"Total: {a.TotalNote}";
        // Nos desafios o contador da lateral não é usado; não encontrá-lo não é um problema a apontar.
        WarningText.Text = string.Join("\n", r.Warnings.Where(w => a.Mode == GameMode.Normal || w != r.CounterNote).Select(w => "⚠ " + char.ToUpper(w[0]) + w[1..]));
        ReadTitle.Text = "Tabuleiro interpretado";
        StatusText.Text = $"Leitura em {r.Elapsed.TotalMilliseconds:F0} ms, solução em {a.Solution.Elapsed.TotalMilliseconds:F1} ms.";

        foreach (var s in a.Suggestions.OrderBy(s => s.Kind switch { ActionKind.RemoveFlag => 0, ActionKind.Open or ActionKind.Detonate => 1, _ => 2 }))
            MoveList.Items.Add(new Row($"{s.Kind switch { ActionKind.Open => "Abrir", ActionKind.Detonate => "Detonar", ActionKind.PlaceFlag => "Mina em", _ => "Bandeira errada em" }} L{s.Row + 1} C{s.Col + 1}  ·  {Why(s.Proof)}", s.Row, s.Col));
        // Poucas candidatas cabem na lista; muitas aparecem só no tabuleiro.
        if (a.Treasure is { Candidates.Count: <= 12 } hunt)
            foreach (var i in hunt.Candidates.Except(hunt.Confirmed))
                MoveList.Items.Add(new Row($"Possível tesouro L{i / b.Cols + 1} C{i % b.Cols + 1}{(i == hunt.Guess ? "  ·  padrão de chute" : "")}", i / b.Cols, i % b.Cols));
        Redraw();
    }

    private static string Why(Proof p) => p switch
    {
        Proof.Basic => "regra direta", Proof.Sets => "comparação de números", Proof.Enumeration => "todas as combinações", Proof.MineTotal => "total de minas",
        Proof.Treasure => "regra do tesouro", _ => "",
    };

    private void OnLayout(object s, SelectionChangedEventArgs e) => Arrange();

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
            { IsBlocked: true } => "X", { Content: Seen.Treasure } => "baú encontrado", { Content: Seen.Detonated } => "mina detonada", { Content: Seen.Open, Number: 0 } => "vazia", { Content: Seen.Open } x => $"número {x.Number}",
            { Content: Seen.Closed } => "fechada", { Content: Seen.Flag } => "bandeira", { Content: Seen.Question } => "interrogação", _ => "não reconhecida",
        };
        var verdict = a.Solution.Verdicts[i] switch
        {
            Verdict.Safe => $" Conclusão: segura ({Why(a.Solution.Proofs[i])}).", Verdict.Mine => $" Conclusão: mina ({Why(a.Solution.Proofs[i])}).",
            _ => b[r, c].Content == Seen.Open ? "" : " Conclusão: indeterminada.",
        };
        var note = _reading.Cells[i].Note;
        StatusText.Text = $"Linha {r + 1}, coluna {c + 1}: {seen}, semelhança {_reading.Cells[i].Score:P0}.{verdict}{(note == "" ? "" : $" Observação: {note}.")}";
    }

    private void Mark((int R, int C)? cell)
    {
        RealBoard.Hover = ReadBoard.Hover = cell;
        RealBoard.InvalidateVisual();
        ReadBoard.InvalidateVisual();
    }
}
