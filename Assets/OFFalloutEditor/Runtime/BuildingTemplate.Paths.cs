using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public sealed partial class BuildingTemplate
    {
        private const int CostDoorColumn = 60, CostFeatureColumn = 8, CostSeenJoin = 1, CostNewJoin = 25;
        private readonly Dictionary<(int, int, bool), int[]> pathCache = new Dictionary<(int, int, bool), int[]>();

        /// <summary>Per edge: plain wall columns that repeat (filler), and where the middle starts and ends.</summary>
        public readonly HashSet<string>[] Filler = new HashSet<string>[4];
        public readonly int[] Lo = new int[4], Hi = new int[4];

        private int Length(int edge) { return edge < 2 ? W : H; }

        /// <summary>A column of plain wall: not a door, window or hole.</summary>
        public static bool Plain(string sig) { return sig != null && !sig.StartsWith("~"); }

        private bool IsFiller(int edge, int pos) { return Plain(Sig[edge][pos]) && Filler[edge].Contains(Sig[edge][pos]); }

        /// <summary>
        /// Finds the filler columns of each edge and moves the corner ends out to the first filler column,
        /// so a corner never stops halfway through a window or a decoration.
        /// </summary>
        public void FindFiller(IList<BuildingTemplate> family = null)
        {
            for (int edge = 0; edge < 4; edge++)
            {
                string[] sig = Sig[edge];
                int t = Length(edge);
                // Plain wall pieces are the ones that repeat most along this wall in all houses of the style;
                // windows and decorations are rarer.
                var pidCount = new Dictionary<int, int>();
                foreach (string s in (family ?? new[] { this }).SelectMany(f => f.Sig[edge]).Where(Plain))
                    foreach (int pid in s.Split('|').Where(x => x != "-").SelectMany(x => x.Split(',')).Select(int.Parse))
                        pidCount[pid] = pidCount.TryGetValue(pid, out int c) ? c + 1 : 1;
                int top = pidCount.Count == 0 ? 0 : pidCount.Values.Max();
                int need = Math.Max(2, (int)Math.Ceiling(top * 0.4));
                Filler[edge] = new HashSet<string>();
                for (int a = 0; a < t; a++)
                {
                    if (!Plain(sig[a])) continue;
                    var pids = sig[a].Split('|').Where(s => s != "-").SelectMany(s => s.Split(',')).Select(int.Parse);
                    if (pids.All(pid => pidCount.TryGetValue(pid, out int pc) && pc >= need)) Filler[edge].Add(sig[a]);
                }
                int lo = Corner, hi = t - Corner;
                // A corner end grows past a window to plain wall, but never takes in a door.
                while (lo < hi - 1 && sig[lo] != null && !IsFiller(edge, lo)) lo++;
                if (!IsFiller(edge, lo)) lo = Corner;
                while (hi - 1 > lo && sig[hi - 1] != null && !IsFiller(edge, hi - 1)) hi--;
                if (!IsFiller(edge, hi - 1)) hi = t - Corner;
                Lo[edge] = lo; Hi[edge] = hi;
            }
        }

        /// <summary>Plain wall columns in the middle of the poorest wall: how well the house stretches.</summary>
        public int PlainScore
        {
            get
            {
                int worst = int.MaxValue;
                for (int e = 0; e < 4; e++) worst = Math.Min(worst, Enumerable.Range(Corner, Math.Max(0, Length(e) - 2 * Corner)).Count(a => IsFiller(e, a)));
                return worst;
            }
        }

        /// <summary>The smallest width and height: both corner ends of every edge must fit.</summary>
        public int MinW { get { return Math.Max(MinSize, Math.Max(Lo[0] + W - Hi[0], Lo[1] + W - Hi[1])); } }
        public int MinH { get { return Math.Max(MinSize, Math.Max(Lo[2] + H - Hi[2], Lo[3] + H - Hi[3])); } }

        /// <summary>All plain column signatures of an edge, with the parity of their hex.</summary>
        public HashSet<string> SigSet(int edge)
        {
            int start = edge < 2 ? X0 : Y0;
            var set = new HashSet<string>();
            for (int a = 0; a < Sig[edge].Length; a++) if (Plain(Sig[edge][a])) set.Add(ParityKey(edge, start + a) + ":" + Sig[edge][a]);
            return set;
        }

        /// <summary>
        /// Template positions for each of n cells along an edge: the corner ends as in the original, and in between
        /// a chain of columns that only jumps between filler columns that stand side by side in the original.
        /// With freeEnd the chain may stop anywhere (for single walls drawn by hand).
        /// </summary>
        public int[] EdgePath(int edge, int n, bool freeEnd = false)
        {
            if (pathCache.TryGetValue((edge, n, freeEnd), out int[] cached)) return cached;
            int t = Length(edge);
            if (!freeEnd && n == t) return pathCache[(edge, n, freeEnd)] = Enumerable.Range(0, n).ToArray();
            int lo = Lo[edge], hi = Hi[edge];
            int head = freeEnd ? 0 : lo, tail = freeEnd ? 0 : t - hi;
            int middle = Math.Max(0, n - head - tail);
            var result = new int[n];
            for (int v = 0; v < head && v < n; v++) result[v] = v;
            for (int v = 0; v < tail && v < n; v++) result[n - 1 - v] = t - 1 - v;
            int[] chain = Chain(edge, lo, hi, middle, freeEnd);
            for (int i = 0; i < middle; i++) result[head + i] = chain[i];
            pathCache[(edge, n, freeEnd)] = result;
            return result;
        }

        /// <summary>
        /// Cheapest chain of the given length, by dynamic programming. It starts at lo and ends at hi - 1, walks the
        /// original wall between them, and may jump to plain wall anywhere along the side (corners excluded).
        /// </summary>
        private int[] Chain(int edge, int lo, int hi, int length, bool freeEnd)
        {
            if (length <= 0) return new int[0];
            string[] sig = Sig[edge];
            int m = sig.Length;
            var allowed = new bool[m];
            for (int p = 0; p < m; p++) allowed[p] = (p >= lo && p < hi) || (p >= 2 && p < m - 2 && Plain(sig[p]));
            // Windows and decorations cost a little, so plain wall is preferred and they are not repeated.
            Func<int, int> colCost = pos => sig[pos] == null ? CostDoorColumn : !Plain(sig[pos]) || IsFiller(edge, pos) ? 0 : CostFeatureColumn;
            var cost = new int[length, m];
            var from = new int[length, m];
            for (int i = 0; i < length; i++) for (int p = 0; p < m; p++) cost[i, p] = int.MaxValue;
            for (int p = 0; p < m; p++)
            {
                if (!allowed[p]) continue;
                int c = p == lo ? 0 : (IsFiller(edge, p) && sig[p] == sig[lo]) ? CostSeenJoin
                    : IsFiller(edge, p) && ((p - lo) & 1) == 0 ? (freeEnd ? CostSeenJoin * 2 : CostNewJoin * 3)
                    : Plain(sig[p]) && ((p - lo) & 1) == 0 ? CostNewJoin * 5 : int.MaxValue;
                if (c != int.MaxValue) cost[0, p] = c + colCost(p);
            }
            for (int i = 1; i < length; i++)
                for (int p = 0; p < m; p++)
                {
                    if (cost[i - 1, p] == int.MaxValue) continue;
                    for (int q = 0; q < m; q++)
                    {
                        if (!allowed[q] || ((q - p) & 1) == 0) continue;
                        int step = Step(edge, hi, p, q);
                        if (step == int.MaxValue) continue;
                        int c = cost[i - 1, p] + step + colCost(q);
                        if (c < cost[i, q]) { cost[i, q] = c; from[i, q] = p; }
                    }
                }
            int last = hi - 1, best = -1, bestCost = int.MaxValue;
            for (int p = 0; p < m; p++)
            {
                if (cost[length - 1, p] == int.MaxValue) continue;
                int end = freeEnd || p == last ? 0 : (IsFiller(edge, p) && sig[p] == sig[last]) ? CostSeenJoin
                    : IsFiller(edge, p) && ((last - p) & 1) == 0 ? CostNewJoin * 3
                    : Plain(sig[p]) && ((last - p) & 1) == 0 ? CostNewJoin * 5 : int.MaxValue;
                if (freeEnd && !IsFiller(edge, p)) end = CostFeatureColumn * 4;
                if (end == int.MaxValue) continue;
                if (cost[length - 1, p] + end < bestCost) { bestCost = cost[length - 1, p] + end; best = p; }
            }
            var chain = new int[length];
            if (best < 0)
            {
                // No chain fits: alternate the first two columns.
                for (int i = 0; i < length; i++) chain[i] = lo + (i & 1);
                return chain;
            }
            for (int i = length - 1; i >= 0; i--) { chain[i] = best; best = from[i, best]; }
            return chain;
        }

        private bool Same(int edge, int a, int b)
        {
            string[] sig = Sig[edge];
            return a >= 0 && b >= 0 && a < sig.Length && b < sig.Length && sig[a] != null && sig[a] == sig[b];
        }

        /// <summary>Cost of putting column q right after column p. Jumps only leave and land on filler.</summary>
        private int Step(int edge, int hi, int p, int q)
        {
            if (q == p + 1) return 0;
            if (!IsFiller(edge, p) || !IsFiller(edge, q))
                return Plain(Sig[edge][p]) && Plain(Sig[edge][q]) ? CostNewJoin * 3 : int.MaxValue;
            // Wall sprites reach over a few hexes, so a jump needs two matching columns on one side.
            if ((Same(edge, p + 1, q) && Same(edge, p + 2, q + 1)) || (Same(edge, q - 1, p) && Same(edge, q - 2, p - 1))) return CostSeenJoin;
            return CostNewJoin;
        }
    }
}
