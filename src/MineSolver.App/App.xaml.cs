using System.IO;
using System.Windows;
using System.Windows.Interop;
using MineSolver.App.Game;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MineSolver.Core;

namespace MineSolver.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        LanguageChoice.Use(LanguageChoice.Initial());
        if (e.Args is ["--render", var source, var output]) { Environment.ExitCode = Render(source, output); Shutdown(Environment.ExitCode); return; }

        if (e.Args is ["--verificar", var log]) { Environment.ExitCode = SelfCheck.Run(log); Shutdown(Environment.ExitCode); return; }

        // Argumento desconhecido nunca abre a janela: um comando de verificação digitado errado não pode interferir na tela.
        if (e.Args.Length > 0) { Environment.ExitCode = 2; Shutdown(2); return; }

        DispatcherUnhandledException += (_, x) => { MessageBox.Show(x.Exception.Message, "MineSolver", MessageBoxButton.OK, MessageBoxImage.Error); x.Handled = true; };
        var view = new MainView();
        MainWindow = new Window { Title = $"MineSolver {typeof(App).Assembly.GetName().Version?.ToString(3)}", Width = 1440, Height = 820, MinWidth = 400, MinHeight = 560, Content = view, WindowStartupLocation = WindowStartupLocation.Manual };
        MainWindow.SourceInitialized += (_, _) =>
        {
            WindowArranger.OpenOnPrimary(new WindowInteropHelper(MainWindow).Handle, 1440, 820);
            Theme.TitleBar(MainWindow);
        };
        MainWindow.Closing += (_, _) => view.StopForClosing();
        MainWindow.Show();
        var start = new GameKey(view.StartFromGame);
        MainWindow.Closed += (_, _) => start.Dispose();
    }

    /// <summary>Gera a imagem da interface sem abrir janela. source: arquivo de imagem, ou "jogo" para capturar o jogo aberto.</summary>
    private static int Render(string source, string output)
    {
        try
        {
            int w = 1440, h = 820;
            if (Environment.GetEnvironmentVariable("MINESOLVER_LAYOUT") == "painel") (w, h) = (446, int.TryParse(Environment.GetEnvironmentVariable("MINESOLVER_ALTURA"), out var px) ? px : 1000);
            if (Environment.GetEnvironmentVariable("MINESOLVER_IDIOMA") is { Length: > 0 } language) LanguageChoice.Use(Core.Texts.FromCulture(language));
            var view = new MainView { Width = w, Height = h };
            if (Enum.TryParse<Core.GameMode>(Environment.GetEnvironmentVariable("MINESOLVER_MODO"), out var mode)) view.SelectMode(mode);
            if (Environment.GetEnvironmentVariable("MINESOLVER_TEMA") == "escuro") view.ApplyTheme(true);
            view.Load(source == "jogo" ? Snapshot.FromGame() : Snapshot.FromFile(source));
            if (Environment.GetEnvironmentVariable("MINESOLVER_LAYOUT") == "real") view.ShowOnlyReal();
            view.Measure(new Size(w, h));
            view.Arrange(new Rect(0, 0, w, h));
            view.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
            view.UpdateLayout();
            var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            b.Render(view);
            using (var file = File.Create(output)) Snapshot.SavePng(b, file);
            File.WriteAllText(Path.ChangeExtension(output, ".txt"), view.Report());
            return 0;
        }
        catch (Exception x) { File.WriteAllText(Path.ChangeExtension(output, ".erro.txt"), x.ToString()); return 1; }
    }
}
