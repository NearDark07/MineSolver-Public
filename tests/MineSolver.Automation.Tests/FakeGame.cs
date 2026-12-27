using MineSolver.Automation;
using MineSolver.Core;
using MineSolver.Vision;

namespace MineSolver.Automation.Tests;

/// <summary>Campo Minado simulado, com o comportamento do jogo: o direito alterna fechada, bandeira, "?" e fechada.</summary>
internal sealed class FakeGame : IGameLink
{
    public readonly int Rows, Cols;
    public readonly bool[] Mines;
    public readonly Content[] State;
    public readonly List<(int Cell, Press Press)> Clicks = [];
    public bool Lost;
    public int Observations;
    public HashSet<int> Verified = [0, 1, 2, 3, 4, 5, 6, 7, 8];
    public Func<FakeGame, VisualCell[], VisualCell[]>? Distort;
    public Action<FakeGame>? BeforeClick, AfterClick;
    public bool IgnoreClicks, HideAfterClick, RevealMinesAtEnd;
    /// <summary>Posições X dos desafios: sem mina, sem clique.</summary>
    public readonly HashSet<int> Blocked = [];
    /// <summary>Detonação: clicar em mina a explode e não é derrota; o jogo abre as vizinhas de números já resolvidos.</summary>
    public bool Detonation;
    public int? Objective, Taps;
    /// <summary>O quadro do objetivo tem animação e mostra um valor atrasado (nunca menor que o verdadeiro).</summary>
    public int CounterLag;
    /// <summary>Toques: cada abertura conta para o objetivo; ao cumpri-lo, o jogo revela as minas.</summary>
    public bool CountTaps;
    private int _initial = -1;

    /// <summary>Modo que a tela mostra, como o leitor o reconheceria; null = inconclusivo.</summary>
    public GameMode? Recognised;
    /// <summary>Partida Normal: ao vencer aparece o diálogo com “Novo Jogo”, e o novo jogo nunca tem mina na primeira casa.</summary>
    public bool OffersNewGame;
    /// <summary>Quantas olhadas seguidas uma propaganda cobre a tela, antes do diálogo e depois do clique em “Novo Jogo”.</summary>
    public int AdBefore, AdAfter;
    /// <summary>Cliques em “Novo Jogo”, e quantos deles sem o diálogo à vista.</summary>
    public int Presses, BadPresses, Looks, Games = 1;
    private int _ad;
    private bool _dialogShown = true;

    public FakeGame(int rows, int cols, bool[] mines, int first)
    {
        (Rows, Cols, Mines) = (rows, cols, mines);
        State = Enumerable.Repeat(Content.Closed, rows * cols).ToArray();
        Open(first);
    }

    public static FakeGame Random(int seed, int rows, int cols, int count)
    {
        var r = new Random(seed);
        var first = rows / 2 * cols + cols / 2;
        var skip = Solver.Neighbors(rows, cols, first).Append(first).ToHashSet();
        var mines = new bool[rows * cols];
        foreach (var i in Enumerable.Range(0, rows * cols).Where(i => !skip.Contains(i)).OrderBy(_ => r.Next()).Take(count)) mines[i] = true;
        return new FakeGame(rows, cols, mines, first);
    }

    public int Number(int i) => Solver.Neighbors(Rows, Cols, i).Count(j => Mines[j]);

    /// <summary>Tabuleiro de desafio: um bloco X no meio e minas só fora dele.</summary>
    public static FakeGame Challenge(int seed, int rows, int cols, int count)
    {
        var r = new Random(seed);
        var block = (from y in Enumerable.Range(rows / 2 - 1, 3) from x in Enumerable.Range(cols / 2 - 1, 3) select y * cols + x).ToHashSet();
        var skip = Solver.Neighbors(rows, cols, 0).Append(0).ToHashSet();
        var mines = new bool[rows * cols];
        foreach (var i in Enumerable.Range(0, rows * cols).Where(i => !skip.Contains(i) && !block.Contains(i)).OrderBy(_ => r.Next()).Take(count)) mines[i] = true;
        var g = new FakeGame(rows, cols, mines, -1);
        foreach (var i in block) g.Blocked.Add(i);
        g.Open(0);
        return g;
    }

    private void AfterDetonation()
    {
        for (var again = true; again;)
        {
            again = false;
            for (var i = 0; i < State.Length; i++)
            {
                if (State[i] != Content.Open || Mines[i]) continue;
                var around = Solver.Neighbors(Rows, Cols, i).ToArray();
                if (!around.Any(j => Mines[j]) || around.Any(j => Mines[j] && State[j] != Content.Detonated)) continue;
                foreach (var j in around)
                    if (State[j] == Content.Closed && !Blocked.Contains(j) && !Mines[j]) { State[j] = Content.Open; again = true; }
            }
        }
    }

    /// <summary>Caça ao Tesouro: casas com baú. Objective é o quadro (baús que faltam).</summary>
    public HashSet<int> Chests { get; } = [];
    public int? Lives;

    public void Open(int start)
    {
        if (start < 0) return;
        // Como no jogo real, a primeira casa de um tabuleiro novo nunca é mina.
        if (_fresh && Mines[start]) { var free = Enumerable.Range(0, Mines.Length).First(i => !Mines[i] && i != start); (Mines[start], Mines[free]) = (false, true); }
        _fresh = false;
        _opening.Push(start);
        Spread(SlowCascade ? 1 : int.MaxValue);
    }

    private bool _fresh;

    /// <summary>Deixa o tabuleiro fechado e intocado, como logo depois de “Novo Jogo”.</summary>
    public void Restart()
    {
        Array.Fill(State, Content.Closed);
        _fresh = true;
        _opening.Clear();
    }

    private bool Over => Lost || CountTaps && Objective == 0 || Enumerable.Range(0, Mines.Length).All(i => Mines[i] || State[i] == Content.Open);

    public Screen Look(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Looks++;
        Spread(int.MaxValue);
        if (Over && AdBefore > 0 || _ad > 0)
        {
            if (_ad > 0) _ad--; else AdBefore--;
            return new Screen(ScreenKind.Unknown);
        }
        if (OffersNewGame && Over && _dialogShown) return new Screen(ScreenKind.NewGame, Button: (10, 10));
        return new Screen(ScreenKind.Board, Snapshot());
    }

    public bool PressNewGame(Screen basis, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Presses++;
        if (!(OffersNewGame && Over)) { BadPresses++; return true; }
        _ad = AdAfter;
        Games++;
        Restart();
        return true;
    }

    private void Spread(int cells)
    {
        var q = _opening;
        while (q.Count > 0 && cells > 0)
        {
            var i = q.Pop();
            if (State[i] is Content.Open or Content.Flag or Content.Detonated || Blocked.Contains(i)) continue;
            if (Chests.Contains(i)) { State[i] = Content.Treasure; Objective--; continue; }
            State[i] = Content.Open;
            cells--;
            if (Mines[i])
            {
                // Desafios com corações: a mina explode, custa uma vida e a partida só acaba sem nenhuma.
                if (Lives is null) { Lost = true; if (RedMines) State[i] = Content.Detonated; return; }
                State[i] = Content.Detonated;
                Lost = --Lives == 0;
                return;
            }
            if (Number(i) == 0) foreach (var j in Solver.Neighbors(Rows, Cols, i)) q.Push(j);
        }
    }

    /// <summary>Quando o jogo cobre o tabuleiro com um aviso depois da jogada, como ao faltarem toques.</summary>
    public Func<FakeGame, bool>? Dialog;

    /// <summary>Partida comum: a mina que perdeu o jogo aparece em vermelho, como no jogo real.</summary>
    public bool RedMines;

    /// <summary>Cascata animada: cada leitura leve mostra só mais algumas casas abertas.</summary>
    public bool SlowCascade;
    /// <summary>Cliques em casas que já não estavam fechadas.</summary>
    public int Wasted;
    private readonly Stack<int> _opening = [];

    private Observation Snapshot()
    {
        var cells = State.Select((s, i) => Blocked.Contains(i) ? VisualCell.X : s != Content.Open ? new VisualCell(s) : Mines[i] ? VisualCell.Unknown : VisualCell.Open(Number(i))).ToArray();
        if (RevealMinesAtEnd && Over) for (var i = 0; i < cells.Length; i += 1 + i % 2) if (Mines[i]) cells[i] = VisualCell.Unknown;
        if (Distort is not null) cells = Distort(this, cells);
        var counter = Mines.Count(m => m) - State.Count(s => s == Content.Flag || Lives is not null && s == Content.Detonated);
        if (LateCounter) counter = _shownCounter ?? counter;
        return new Observation(new Reading(new VisualBoard(Rows, Cols, cells, counter), null,
            cells.Select(c => new CellReading(c, 1, "", c.Content != Content.Open || Verified.Contains(c.Number))).ToArray(), counter, "", null, [], default)
            { Side = new SideNumbers(Shown(), Lives is { } l ? [counter, l] : Taps is { } t ? [t] : []), Mode = Recognised, ModeNote = "sem provas suficientes" });
    }

    /// <summary>Depois das jogadas, o contador de minas ainda mostra o valor de antes delas.</summary>
    public bool LateCounter;
    private int? _shownCounter, _before;

    private int? Shown()
    {
        if (Objective is not { } left) return null;
        if (_initial < 0) _initial = left;
        return Math.Min(_initial, left + CounterLag);
    }

    public Observation Observe(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Observations++;
        Spread(int.MaxValue);
        _before = Mines.Count(m => m) - State.Count(s => s == Content.Flag);
        _shownCounter = null; // entre um comando e outro já houve tempo de atualizar
        // O diálogo de vitória cobre o tabuleiro: não há o que ler.
        if (OffersNewGame && Over) return new Observation(new Reading(null, null, [], null, "", "Tabuleiro não encontrado.", [], default));
        return Snapshot();
    }

    /// <summary>Quantas vezes o próximo clique é recusado porque algo passava por cima da casa naquele instante.</summary>
    public int Refuse;

    public bool Click(Observation basis, int row, int col, Press press, CancellationToken ct)
    {
        BeforeClick?.Invoke(this);
        ct.ThrowIfCancellationRequested(); // o adaptador real confere a parada no último instante
        if (Refuse > 0) { Refuse--; return false; }
        var i = row * Cols + col;
        Clicks.Add((i, press));
        if (State[i] != Content.Closed) Wasted++;
        if (!IgnoreClicks)
        {
            if (press == Press.Left && Detonation)
            {
                Taps--;
                if (!Mines[i]) Open(i);
                else { State[i] = Content.Detonated; Objective--; AfterDetonation(); }
            }
            else if (press == Press.Right && State[i] == Content.Closed && Objective is not null)
            {
                // Bandeiras: o erro só aparece quando a última é colocada.
                State[i] = Content.Flag;
                if (--Objective == 0) Lost = Enumerable.Range(0, Mines.Length).Any(k => State[k] == Content.Flag && !Mines[k]);
            }
            else if (press == Press.Left) { Open(i); if (CountTaps) Objective--; }
            else State[i] = State[i] switch { Content.Closed => Content.Flag, Content.Flag => Content.Question, Content.Question => Content.Closed, var s => s };
        }
        AfterClick?.Invoke(this);
        return true;
    }

    public IReadOnlyList<VisualCell> Glance(Observation basis, Func<IReadOnlyList<VisualCell>, bool>? until, CancellationToken ct)
    {
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            Glances++;
            BeforeGlance?.Invoke(this);
            IReadOnlyList<VisualCell> cells = HideAfterClick && Clicks.Count > 0 ? [.. State.Select(_ => VisualCell.Unknown)] : Snapshot().Reading.Board!.Cells;
            var busy = _opening.Count > 0;
            if (until is null || until(cells) || !busy) return cells; // sem nada em andamento, esperar não mudaria o resultado
            Spread(3);
        }
    }

    public int Glances;
    public Action<FakeGame>? BeforeGlance;

    public Observation WaitResult(Observation basis, Func<IReadOnlyList<VisualCell>, bool> ready, bool ending, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Spread(int.MaxValue);
        Observations++;
        var late = _before;
        _before = Mines.Count(m => m) - State.Count(s => s == Content.Flag);
        _shownCounter = late;
        return HideAfterClick || Dialog?.Invoke(this) == true ? new Observation(new Reading(null, null, [], null, "", "Tabuleiro não encontrado.", [], default)) : Snapshot();
    }
}
