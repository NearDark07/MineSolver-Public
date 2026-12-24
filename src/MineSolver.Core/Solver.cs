using System.Diagnostics;
using System.Numerics;

namespace MineSolver.Core;

/// <summary>Conclusão MATEMÁTICA sobre uma casa sem número. Só Safe e Mine são garantias.</summary>
public enum Verdict : byte { Undetermined, Safe, Mine }

/// <summary>Primeiro método que provou a conclusão.</summary>
public enum Proof : byte { None, Basic, Sets, Enumeration, MineTotal, Treasure }

public enum SolveStatus { Solved, Contradiction, Incomplete }

/// <param name="Rows">Linhas.</param>
/// <param name="Cols">Colunas.</param>
/// <param name="Numbers">Número de cada casa aberta, ou null se a casa pode conter mina.</param>
/// <param name="TotalMines">Total de minas entre as casas null, ou null se não for confiável.</param>
public sealed record Problem(int Rows, int Cols, int?[] Numbers, int? TotalMines)
{
    /// <summary>Casa aberta (portanto sem mina) cujo número não deve ser usado, por não ser confiável.</summary>
    public const int OpenWithoutNumber = -1;

    /// <summary>Casas null que se sabe (ou se supõe, ao testar uma hipótese) terem mina.</summary>
    public IReadOnlyList<int> ForcedMines { get; init; } = [];

    /// <summary>Casas null que se supõe não terem mina.</summary>
    public IReadOnlyList<int> ForcedSafe { get; init; } = [];
}

public sealed record SolverLimits(int MaxTransitions = 3_000_000, int MaxMilliseconds = 2000);

/// <param name="Conflict">Casas numeradas envolvidas na contradição, quando identificáveis.</param>
public sealed record Solution(SolveStatus Status, Verdict[] Verdicts, Proof[] Proofs, string Message,
    IReadOnlyList<int> Conflict, int Regions, int IncompleteRegions, TimeSpan Elapsed)
{
    public int Safe => Verdicts.Count(v => v == Verdict.Safe);
    public int Mines => Verdicts.Count(v => v == Verdict.Mine);
}

/// <summary>
/// Motor de Campo Minado convencional. Uma casa só recebe Safe ou Mine se isso valer em TODAS as configurações
/// compatíveis com os números (e com o total, se informado). Nunca estima probabilidades nem escolhe palpites.
/// </summary>
public static class Solver
{
    private sealed class ContradictionException(string message, IEnumerable<int> cells) : Exception(message)
    {
        public int[] Cells { get; } = cells.ToArray();
    }

    private sealed class LimitException : Exception;

    /// <summary>Soma de minas em Cells = Mines. Sources: casas numeradas de onde veio.</summary>
    private sealed record Constraint(HashSet<int> Cells, int Mines, HashSet<int> Sources);

    public static Solution Solve(Problem p, SolverLimits? limits = null)
    {
        limits ??= new SolverLimits();
        if (p.Numbers.Length != p.Rows * p.Cols) throw new ArgumentException("quantidade de casas incompatível");
        var clock = Stopwatch.StartNew();
        var n = p.Numbers.Length;
        var verdicts = new Verdict[n];
        var proofs = new Proof[n];
        int regions = 0, incomplete = 0;

        Solution Done(SolveStatus s, string m, IReadOnlyList<int>? conflict = null) =>
            new(s, verdicts, proofs, m, conflict ?? [], regions, incomplete, clock.Elapsed);

        try
        {
            var original = Constraints(p);
            Deduce(original, verdicts, proofs);
            var parts = Regions(original, verdicts);
            regions = parts.Count;
            incomplete = Enumerate(p, parts, original, verdicts, proofs, limits, clock);
        }
        catch (ContradictionException e)
        {
            // Com informação contraditória nada é confiável, nem o que já havia sido deduzido.
            Array.Clear(verdicts);
            Array.Clear(proofs);
            return Done(SolveStatus.Contradiction, e.Message, e.Cells);
        }
        return incomplete > 0
            ? Done(SolveStatus.Incomplete, $"Limite de cálculo atingido em {incomplete} de {regions} regiões. Só as deduções comprovadas foram mantidas.")
            : Done(SolveStatus.Solved, "Análise completa.");
    }

    public static IEnumerable<int> Neighbors(int rows, int cols, int i)
    {
        int r = i / cols, c = i % cols;
        for (var y = Math.Max(0, r - 1); y <= Math.Min(rows - 1, r + 1); y++)
            for (var x = Math.Max(0, c - 1); x <= Math.Min(cols - 1, c + 1); x++)
                if (y != r || x != c) yield return y * cols + x;
    }

    private static List<Constraint> Constraints(Problem p)
    {
        var list = new List<Constraint>();
        for (var i = 0; i < p.Numbers.Length; i++)
        {
            if (p.Numbers[i] is not { } number || number == Problem.OpenWithoutNumber) continue;
            var cells = Neighbors(p.Rows, p.Cols, i).Where(j => p.Numbers[j] is null).ToHashSet();
            if (number < 0 || number > cells.Count)
                throw new ContradictionException($"O número {number} exige mais minas do que as {cells.Count} casas possíveis ao redor.", [i]);
            if (cells.Count > 0) list.Add(new Constraint(cells, number, [i]));
        }
        foreach (var i in p.ForcedMines) list.Add(new Constraint([i], 1, []));
        foreach (var i in p.ForcedSafe) list.Add(new Constraint([i], 0, []));
        return list;
    }

    // ---------------------------------------------------------------- etapas 1 e 2: regras diretas e conjuntos

    private const int MaxDerived = 3000;

    private static void Deduce(List<Constraint> original, Verdict[] verdicts, Proof[] proofs)
    {
        var active = original.Select(c => c with { Cells = [.. c.Cells] }).ToList();

        bool Set(int cell, bool mine, Proof proof, HashSet<int> sources)
        {
            var v = mine ? Verdict.Mine : Verdict.Safe;
            if (verdicts[cell] == v) return false;
            if (verdicts[cell] != Verdict.Undetermined) throw new ContradictionException("Os números exigem que a mesma casa seja segura e mina.", sources);
            verdicts[cell] = v;
            proofs[cell] = proof;
            return true;
        }

        // Retira das restrições as casas já resolvidas e aplica "0 minas" e "todas são minas".
        void Basic()
        {
            for (var again = true; again;)
            {
                again = false;
                for (var i = active.Count - 1; i >= 0; i--)
                {
                    var c = active[i];
                    var known = c.Cells.Count(x => verdicts[x] == Verdict.Mine);
                    if (c.Cells.Any(x => verdicts[x] != Verdict.Undetermined))
                        active[i] = c = c with { Cells = c.Cells.Where(x => verdicts[x] == Verdict.Undetermined).ToHashSet(), Mines = c.Mines - known };
                    if (c.Mines < 0 || c.Mines > c.Cells.Count) throw new ContradictionException("Há números incompatíveis entre si.", c.Sources);
                    if (c.Mines != 0 && c.Mines != c.Cells.Count) continue;
                    foreach (var x in c.Cells) again |= Set(x, c.Mines > 0, c.Sources.Count > 1 ? Proof.Sets : Proof.Basic, c.Sources);
                    active.RemoveAt(i);
                }
            }
        }

        Basic();
        for (var again = true; again;)
        {
            again = false;
            var seen = active.Select(Key).ToHashSet();
            var byCell = new Dictionary<int, List<Constraint>>();
            foreach (var c in active) foreach (var x in c.Cells) (byCell.TryGetValue(x, out var l) ? l : byCell[x] = []).Add(c);

            var derived = new List<Constraint>();
            foreach (var a in active)
                foreach (var b in a.Cells.SelectMany(x => byCell[x]).Distinct())
                {
                    if (ReferenceEquals(a, b)) continue;
                    var onlyB = b.Cells.Where(x => !a.Cells.Contains(x)).ToHashSet();
                    // O excedente de b sobre a só cabe nas casas exclusivas de b: elas são todas minas e as exclusivas de a, seguras.
                    if (b.Mines - a.Mines == onlyB.Count)
                    {
                        HashSet<int> src = [.. a.Sources, .. b.Sources];
                        foreach (var x in onlyB) again |= Set(x, true, Proof.Sets, src);
                        foreach (var x in a.Cells.Where(x => !b.Cells.Contains(x))) again |= Set(x, false, Proof.Sets, src);
                    }
                    // a contida em b: a diferença é uma restrição nova.
                    else if (onlyB.Count == b.Cells.Count - a.Cells.Count && onlyB.Count > 0 && active.Count + derived.Count < MaxDerived)
                    {
                        var d = new Constraint(onlyB, b.Mines - a.Mines, [.. a.Sources, .. b.Sources]);
                        if (d.Mines < 0 || d.Mines > onlyB.Count) throw new ContradictionException("Há números incompatíveis entre si.", d.Sources);
                        if (seen.Add(Key(d))) derived.Add(d);
                    }
                }
            active.AddRange(derived);
            again |= derived.Count > 0;
            Basic();
        }
    }

    private static string Key(Constraint c) => c.Mines + ":" + string.Join(',', c.Cells.Order());

    // ---------------------------------------------------------------- etapa 3: regiões independentes e enumeração

    /// <summary>Casas que participam exatamente das mesmas restrições: só importa quantas delas têm mina.</summary>
    private sealed record Group(int[] Cells, int[] Touching);

    private sealed record Region(List<Group> Groups, int[] Need, int[][] Sources)
    {
        public int CellCount => Groups.Sum(g => g.Cells.Length);
    }

    private static List<Region> Regions(List<Constraint> original, Verdict[] verdicts)
    {
        var open = new List<Constraint>();
        foreach (var c in original)
        {
            var cells = c.Cells.Where(x => verdicts[x] == Verdict.Undetermined).ToHashSet();
            var need = c.Mines - c.Cells.Count(x => verdicts[x] == Verdict.Mine);
            if (need < 0 || need > cells.Count) throw new ContradictionException("Há números incompatíveis entre si.", c.Sources);
            if (cells.Count > 0) open.Add(new Constraint(cells, need, c.Sources));
        }

        var touching = new Dictionary<int, List<int>>();
        for (var i = 0; i < open.Count; i++) foreach (var x in open[i].Cells) (touching.TryGetValue(x, out var l) ? l : touching[x] = []).Add(i);

        var visited = new bool[open.Count];
        var result = new List<Region>();
        for (var start = 0; start < open.Count; start++)
        {
            if (visited[start]) continue;
            var members = new List<int>();
            var stack = new Stack<int>([start]);
            visited[start] = true;
            while (stack.Count > 0)
            {
                var i = stack.Pop();
                members.Add(i);
                foreach (var j in open[i].Cells.SelectMany(x => touching[x]))
                    if (!visited[j]) { visited[j] = true; stack.Push(j); }
            }
            var local = members.Select((id, k) => (id, k)).ToDictionary(t => t.id, t => t.k);
            var groups = members.SelectMany(i => open[i].Cells).Distinct()
                .GroupBy(x => string.Join(',', touching[x]))
                .Select(g => new Group([.. g.Order()], touching[g.First()].Select(i => local[i]).ToArray())).ToList();
            result.Add(new Region(Order(groups, members.Count), members.Select(i => open[i].Mines).ToArray(), members.Select(i => open[i].Sources.ToArray()).ToArray()));
        }
        return result;
    }

    /// <summary>Ordem que mantém poucas restrições abertas ao mesmo tempo, para os estados se fundirem cedo.</summary>
    private static List<Group> Order(List<Group> groups, int constraints)
    {
        List<Group>? best = null;
        var bestCost = double.MaxValue;
        foreach (var seed in groups.OrderBy(g => g.Touching.Length).ThenBy(g => g.Cells[0]).Take(8))
        {
            var left = new int[constraints];
            foreach (var g in groups) foreach (var t in g.Touching) left[t]++;
            var opened = new bool[constraints];
            var rest = new List<Group>(groups);
            var order = new List<Group>();
            int width = 0;
            double cost = 0;
            var next = seed;
            while (true)
            {
                rest.Remove(next);
                order.Add(next);
                foreach (var t in next.Touching)
                {
                    if (!opened[t]) { opened[t] = true; width++; }
                    if (--left[t] == 0) width--;
                }
                cost += Math.Pow(3, width);
                if (rest.Count == 0) break;
                next = rest.MinBy(g => (g.Touching.Sum(t => (opened[t] ? 0 : 1) - (left[t] == 1 ? 1 : 0)), g.Touching.Any(t => opened[t]) ? 0 : 1, g.Cells[0]))!;
            }
            if (cost < bestCost) (best, bestCost) = (order, cost);
        }
        return best!;
    }

    private sealed class StateComparer : IEqualityComparer<sbyte[]>
    {
        public bool Equals(sbyte[]? a, sbyte[]? b) => a.AsSpan().SequenceEqual(b);
        public int GetHashCode(sbyte[] a)
        {
            var h = new HashCode();
            h.AddBytes(System.Runtime.InteropServices.MemoryMarshal.AsBytes(a.AsSpan()));
            return h.ToHashCode();
        }
    }

    /// <summary>
    /// Todas as configurações de uma região, agrupadas por estado. Layers[i][s] = conjunto (bits) das quantidades de minas
    /// usadas nos grupos anteriores a i que levam ao estado s. Equivale a enumerar tudo, sem repetir trechos iguais.
    /// </summary>
    private sealed class Walk(Region region, Action tick)
    {
        public readonly List<Dictionary<sbyte[], BigInteger>> Layers = [];
        public BigInteger Totals;

        public void Forward()
        {
            var last = new int[region.Need.Length];
            for (var i = 0; i < region.Groups.Count; i++) foreach (var t in region.Groups[i].Touching) last[t] = i;
            _room = new int[region.Groups.Count + 1][];
            _room[^1] = new int[region.Need.Length];
            for (var i = region.Groups.Count - 1; i >= 0; i--)
            {
                _room[i] = [.. _room[i + 1]];
                foreach (var t in region.Groups[i].Touching) _room[i][t] += region.Groups[i].Cells.Length;
            }

            var layer = new Dictionary<sbyte[], BigInteger>(new StateComparer()) { [region.Need.Select(x => (sbyte)x).ToArray()] = BigInteger.One };
            Layers.Add(layer);
            for (var i = 0; i < region.Groups.Count; i++)
            {
                var next = new Dictionary<sbyte[], BigInteger>(new StateComparer());
                foreach (var (state, sums) in layer)
                    for (var v = 0; v <= region.Groups[i].Cells.Length; v++)
                        if (Step(i, state, v) is { } s)
                            next[s] = (next.TryGetValue(s, out var old) ? old : BigInteger.Zero) | sums << v;
                Layers.Add(layer = next);
            }
            Totals = layer.Values.Aggregate(BigInteger.Zero, (a, b) => a | b);
        }

        private int[][] _room = [];

        private sbyte[]? Step(int i, sbyte[] state, int v)
        {
            tick();
            foreach (var t in region.Groups[i].Touching)
                if (state[t] < v || state[t] - v > _room[i + 1][t]) return null;
            var s = (sbyte[])state.Clone();
            foreach (var t in region.Groups[i].Touching) s[t] -= (sbyte)v;
            return s;
        }

        /// <summary>Para cada grupo, as quantidades de minas possíveis quando o total da região está em allowed.</summary>
        public HashSet<int>[] Possible(BigInteger allowed)
        {
            var result = new HashSet<int>[region.Groups.Count];
            var after = Layers[^1].Keys.ToDictionary(s => s, _ => allowed, new StateComparer());
            for (var i = region.Groups.Count - 1; i >= 0; i--)
            {
                result[i] = [];
                var here = new Dictionary<sbyte[], BigInteger>(new StateComparer());
                foreach (var (state, sums) in Layers[i])
                {
                    var need = BigInteger.Zero;
                    for (var v = 0; v <= region.Groups[i].Cells.Length; v++)
                    {
                        if (Step(i, state, v) is not { } s || !after.TryGetValue(s, out var rest)) continue;
                        var before = rest >> v;
                        need |= before;
                        if (!(before & sums).IsZero) result[i].Add(v);
                    }
                    if (!need.IsZero) here[state] = need;
                }
                after = here;
            }
            return result;
        }
    }

    private static int Enumerate(Problem p, List<Region> regions, List<Constraint> original, Verdict[] verdicts, Proof[] proofs, SolverLimits limits, Stopwatch clock)
    {
        var walks = new Walk?[regions.Count];
        var totals = new BigInteger[regions.Count];
        var incomplete = 0;
        // As regiões pequenas primeiro: uma região enorme não impede as conclusões das demais.
        foreach (var i in Enumerable.Range(0, regions.Count).OrderBy(i => regions[i].Groups.Count))
        {
            var steps = 0;
            var walk = new Walk(regions[i], () =>
            {
                if (++steps > limits.MaxTransitions || (steps & 1023) == 1 && clock.ElapsedMilliseconds > limits.MaxMilliseconds) throw new LimitException();
            });
            try
            {
                walk.Forward();
                if (walk.Totals.IsZero) throw new ContradictionException("Nenhuma distribuição de minas satisfaz estes números.", regions[i].Sources.SelectMany(s => s));
                Apply(regions[i], walk.Possible(walk.Totals), Proof.Enumeration, verdicts, proofs);
                walks[i] = walk;
                totals[i] = walk.Totals;
            }
            catch (LimitException)
            {
                incomplete++;
                totals[i] = AllUpTo(regions[i].CellCount); // superconjunto: não gera conclusão indevida
            }
        }

        if (p.TotalMines is not { } total) return incomplete;

        // Etapa 4: total de minas, combinando as regiões e as casas sem nenhum número vizinho.
        var numbered = original.SelectMany(c => c.Cells).ToHashSet();
        var interior = Enumerable.Range(0, p.Numbers.Length).Where(i => p.Numbers[i] is null && !numbered.Contains(i)).ToArray();
        var left = total - verdicts.Where((v, i) => v == Verdict.Mine && !IsPending(i)).Count();
        bool IsPending(int i) => proofs[i] == Proof.Enumeration;

        var sets = totals.Append(AllUpTo(interior.Length)).ToArray();
        var prefix = new BigInteger[sets.Length + 1];
        var suffix = new BigInteger[sets.Length + 1];
        prefix[0] = suffix[^1] = BigInteger.One;
        for (var i = 0; i < sets.Length; i++) prefix[i + 1] = Sum(prefix[i], sets[i]);
        for (var i = sets.Length - 1; i >= 0; i--) suffix[i] = Sum(suffix[i + 1], sets[i]);
        if (left < 0 || (prefix[^1] >> left & 1).IsZero)
            throw new ContradictionException($"Os números não são compatíveis com o total de {total} minas.", []);

        for (var i = 0; i < sets.Length; i++)
        {
            var others = Sum(prefix[i], suffix[i + 1]);
            var allowed = BigInteger.Zero;
            for (var k = 0; k <= left; k++)
                if (!(sets[i] >> k & 1).IsZero && !(others >> (left - k) & 1).IsZero) allowed |= BigInteger.One << k;

            if (i == regions.Count)
            {
                if (interior.Length == 0) continue;
                var v = allowed.IsOne ? Verdict.Safe : allowed == BigInteger.One << interior.Length ? Verdict.Mine : Verdict.Undetermined;
                if (v != Verdict.Undetermined) foreach (var x in interior) { verdicts[x] = v; proofs[x] = Proof.MineTotal; }
            }
            else if (walks[i] is { } walk && allowed != sets[i])
            {
                try { Apply(regions[i], walk.Possible(allowed), Proof.MineTotal, verdicts, proofs); }
                catch (LimitException) { incomplete++; }
            }
        }
        return incomplete;
    }

    private static void Apply(Region region, HashSet<int>[] possible, Proof proof, Verdict[] verdicts, Proof[] proofs)
    {
        for (var g = 0; g < possible.Length; g++)
        {
            if (possible[g].Count != 1) continue;
            var cells = region.Groups[g].Cells;
            var v = possible[g].Single();
            if (v != 0 && v != cells.Length) continue;
            foreach (var x in cells)
                if (verdicts[x] == Verdict.Undetermined) { verdicts[x] = v == 0 ? Verdict.Safe : Verdict.Mine; proofs[x] = proof; }
        }
    }

    private static BigInteger AllUpTo(int n) => (BigInteger.One << (n + 1)) - 1;

    /// <summary>Conjunto {a + b}, com conjuntos representados por bits.</summary>
    private static BigInteger Sum(BigInteger a, BigInteger b)
    {
        var r = BigInteger.Zero;
        for (var k = 0; b >> k != 0; k++) if (!(b >> k & 1).IsZero) r |= a << k;
        return r;
    }
}
