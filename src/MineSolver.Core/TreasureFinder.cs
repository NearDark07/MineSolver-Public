using System.Diagnostics;

namespace MineSolver.Core;

/// <summary>Situação do tesouro num tabuleiro. Casas por índice (linha * colunas + coluna).</summary>
/// <param name="Before">Casas que o solver convencional não descartaria: cobertas e não comprovadas como mina.</param>
/// <param name="Candidates">Onde um baú ainda é possível.</param>
/// <param name="Confirmed">Onde há um baú em todas as configurações compatíveis.</param>
/// <param name="Remaining">Baús que faltam, quando reconhecido.</param>
/// <param name="Complete">false: o tempo de cálculo acabou e algumas candidatas não foram testadas.</param>
public sealed record TreasureHunt(int Before, IReadOnlyList<int> Candidates, IReadOnlyList<int> Confirmed, int? Remaining, bool Complete)
{
    /// <summary>PALPITE, não conclusão: candidata no padrão "3 em linha mais quina". Só é usado se o usuário marcar a opção.</summary>
    public int? Guess { get; init; }
}

/// <summary>
/// Regra do modo Caça ao Tesouro: o baú está numa casa sem mina, nunca na borda do tabuleiro, com as vizinhas
/// todas minadas (casas X não contam), e portanto nunca encosta num número nem numa casa vazia. Uma candidata só vale se essa
/// configuração inteira couber nos números e no total; vizinhas que "podem ser mina" cada uma por si não bastam.
/// </summary>
public static class TreasureFinder
{
    private const int MaxSets = 400, MaxMilliseconds = 4000;

    /// <summary>
    /// Padrão de chute: três minas comprovadas num lado da casa e mais uma encostada numa das pontas,
    /// formando a quina. Entre as que se encaixam, a que tem mais minas comprovadas em volta.
    /// </summary>
    public static int? PatternGuess(VisualBoard b, Solution s, IReadOnlyList<int> candidates)
    {
        bool Mine(int r, int c) => r >= 0 && r < b.Rows && c >= 0 && c < b.Cols && s.Verdicts[r * b.Cols + c] == Verdict.Mine;
        bool Fits(int i)
        {
            int r = i / b.Cols, c = i % b.Cols;
            foreach (var d in new[] { -1, 1 })
            {
                if (Mine(r + d, c - 1) && Mine(r + d, c) && Mine(r + d, c + 1) && (Mine(r, c - 1) || Mine(r, c + 1))) return true; // lado de cima ou de baixo
                if (Mine(r - 1, c + d) && Mine(r, c + d) && Mine(r + 1, c + d) && (Mine(r - 1, c) || Mine(r + 1, c))) return true; // lado esquerdo ou direito
            }
            return false;
        }
        return candidates.Where(Fits).OrderByDescending(i => Solver.Neighbors(b.Rows, b.Cols, i).Count(j => s.Verdicts[j] == Verdict.Mine))
            .Select(i => (int?)i).FirstOrDefault();
    }

    /// <summary>
    /// Casas seguras que valem a pena abrir primeiro, em ordem: as que ficam a duas casas de uma candidata, porque o número delas
    /// fala das vizinhas do possível baú. Pesam mais as candidatas já cercadas por mais minas comprovadas. As que não informam
    /// nada sobre candidata alguma só voltam quando não houver outra.
    /// </summary>
    public static int[] Prioritize(VisualBoard b, Solution s, IReadOnlyList<int> candidates, int[] safe)
    {
        if (candidates.Count == 0 || safe.Length < 2) return safe;
        var weight = new int[b.Cells.Count];
        foreach (var c in candidates) weight[c] = 1 + Solver.Neighbors(b.Rows, b.Cols, c).Count(j => s.Verdicts[j] == Verdict.Mine) is var w ? w * w : 0;
        int Score(int i)
        {
            int r = i / b.Cols, c = i % b.Cols, sum = 0;
            for (var y = Math.Max(0, r - 2); y <= Math.Min(b.Rows - 1, r + 2); y++)
                for (var x = Math.Max(0, c - 2); x <= Math.Min(b.Cols - 1, c + 2); x++) sum += weight[y * b.Cols + x];
            return sum;
        }
        var scored = safe.Select(i => (Cell: i, Score: Score(i))).OrderByDescending(x => x.Score).ToArray();
        var near = scored.Where(x => x.Score > 0).Select(x => x.Cell).ToArray();
        return near.Length > 0 ? near : safe;
    }

    public static TreasureHunt Find(VisualBoard b, Problem p, Solution s, int? remaining, SolverLimits? limits = null)
    {
        var clock = Stopwatch.StartNew();
        var complete = true;
        bool Hidden(int i) => !b.Cells[i].IsBlocked && b.Cells[i].Content is Content.Closed or Content.Flag or Content.Question;
        IEnumerable<int> Around(int i) => Solver.Neighbors(b.Rows, b.Cols, i);

        var before = Enumerable.Range(0, b.Cells.Count).Where(i => Hidden(i) && s.Verdicts[i] != Verdict.Mine).ToList();
        var numbered = Enumerable.Range(0, b.Cells.Count).Where(i => p.Numbers[i] >= 0).SelectMany(Around).ToHashSet();
        var isolated = new Dictionary<(int, int), bool>();

        bool Edge(int i) => i / b.Cols == 0 || i / b.Cols == b.Rows - 1 || i % b.Cols == 0 || i % b.Cols == b.Cols - 1;
        bool Possible(int c) => !Edge(c) && Around(c).All(j => b.Cells[j].IsBlocked || b.Cells[j].Content == Content.Detonated
            || Hidden(j) && s.Verdicts[j] != Verdict.Safe);

        bool Feasible(IReadOnlyList<int> chests)
        {
            var mines = chests.SelectMany(Around).Where(Hidden).ToHashSet();
            if (chests.Any(mines.Contains)) return false; // baús não se encostam
            // Longe de qualquer número, só importa quantas casas a hipótese fixa.
            var far = !chests.Concat(mines).Any(numbered.Contains) && p.ForcedMines.Count == 0;
            if (far && isolated.TryGetValue((chests.Count, mines.Count), out var known)) return known;
            var solved = Solver.Solve(p with { ForcedMines = [.. p.ForcedMines, .. mines], ForcedSafe = [.. chests] }, limits);
            var ok = solved.Status != SolveStatus.Contradiction;
            if (far) isolated[(chests.Count, mines.Count)] = ok;
            return ok;
        }

        var candidates = new List<int>();
        foreach (var c in before.Where(Possible))
        {
            // Sem tempo, a casa continua candidata: isso nunca produz uma confirmação indevida.
            if (clock.ElapsedMilliseconds > MaxMilliseconds) { candidates.Add(c); complete = false; }
            else if (Feasible([c])) candidates.Add(c);
        }

        IReadOnlyList<int> confirmed = [];
        // Só se confirma quando o quadro dos baús foi lido: é ele que garante que ainda existe um baú a achar.
        if (remaining is { } k and > 0 && b.Count(Content.Unknown) == 0 && s.Status != SolveStatus.Contradiction)
        {
            // Se só um lugar serve, é nele que está um dos baús.
            if (candidates.Count == 1) confirmed = candidates;
            else if (k > 1 && k <= candidates.Count) confirmed = InEverySet(k);
        }
        return new TreasureHunt(before.Count, candidates, confirmed, remaining, complete);

        // Vários baús: confirmada é a casa presente em todos os conjuntos de k candidatas que são possíveis juntas.
        IReadOnlyList<int> InEverySet(int k)
        {
            double sets = 1;
            for (var i = 0; i < k; i++) sets = sets * (candidates.Count - i) / (i + 1);
            if (sets > MaxSets) return [];
            HashSet<int>? common = null;
            var chosen = new List<int>();
            bool Walk(int from)
            {
                if (chosen.Count == k)
                {
                    if (clock.ElapsedMilliseconds > MaxMilliseconds) return false;
                    if (Feasible(chosen))
                    {
                        if (common is null) common = [.. chosen];
                        else common.IntersectWith(chosen);
                    }
                    return common is not { Count: 0 };
                }
                for (var i = from; i <= candidates.Count - (k - chosen.Count); i++)
                {
                    chosen.Add(candidates[i]);
                    var on = Walk(i + 1);
                    chosen.RemoveAt(chosen.Count - 1);
                    if (!on) return false;
                }
                return true;
            }
            return Walk(0) && common is not null ? [.. common.Order()] : [];
        }
    }
}
