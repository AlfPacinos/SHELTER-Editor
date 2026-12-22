using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public sealed partial class CaveLine
    {
        /// <summary>A piece on the map: its kind and hex.</summary>
        internal struct Step { public int Kind, Tile; }

        private struct State { public float Cost; public int BackAt, BackKey; }

        /// <summary>How many hexes of the outline one link may pass.</summary>
        private const int Window = 9;

        /// <summary>The outlines of a set of hexes: the hexes just outside it, in order, with the set on the left hand.</summary>
        internal static List<List<int>> Outlines(HashSet<int> inside)
        {
            var loops = new List<List<int>>();
            var seen = new HashSet<(int, int)>();
            foreach (int start in inside)
                for (int d0 = 0; d0 < 6; d0++)
                {
                    int o0 = Side(start, d0);
                    if (o0 < 0 || inside.Contains(o0) || seen.Contains((start, o0))) continue;
                    var loop = new List<int>();
                    int i = start, o = o0;
                    do
                    {
                        seen.Add((i, o));
                        if (loop.Count == 0 || loop[loop.Count - 1] != o) loop.Add(o);
                        int c = Side(i, DirectionTo(i, o) + 1);
                        if (c < 0) break;
                        if (inside.Contains(c)) i = c; else o = c;
                    } while (!(i == start && o == o0) && loop.Count < 20000);
                    if (loop.Count > 1 && loop[0] == loop[loop.Count - 1]) loop.RemoveAt(loop.Count - 1);
                    loops.Add(loop);
                }
            return loops;
        }

        private static int Apart(int a, int b)
        {
            MapScenePainter.HexCenter(a, out float ax, out float ay);
            MapScenePainter.HexCenter(b, out float bx, out float by);
            float dx = Math.Abs(ax - bx) / 16f, dy = Math.Abs(ay - by) / 12f;
            return (int)Math.Round(dy + Math.Max(0f, (dx - dy) / 2f));
        }

        /// <summary>
        /// The cheapest row of pieces along a closed outline in which every piece follows the one before it as it does in the
        /// originals. Null when no such row stays within the reach of the outline.
        /// </summary>
        internal List<Step> Draw(List<int> loop, int reach, Random random, float slack = 16f)
        {
            int n = loop.Count;
            if (n < 12) return null;
            // Once round freely to find a good place to start, then round again and back to the same piece.
            var free = Run(loop, reach, 0, n + n / 2 + Window, -1, -1, random, slack);
            if (free == null) return null;
            for (int tries = 0; tries < 6; tries++)
            {
                int at = free.Count * (tries + 2) / 9;
                (int t, Step s) = free[at];
                var closed = Run(loop, reach, t, t + n, s.Kind, s.Tile, random, slack);
                if (closed != null) return closed.Take(closed.Count - 1).Select(c => c.s).ToList();
            }
            return null;
        }

        private List<(int t, Step s)> Run(List<int> loop, int reach, int from, int to, int kind, int tile, Random random, float slack)
        {
            int n = loop.Count, length = to - from;
            var at = new Dictionary<int, State>[length + 1];
            int Key(int k, int h) { return h * 512 + k; }
            for (int i = 0; i <= length; i++) at[i] = new Dictionary<int, State>();
            if (kind >= 0) at[0][Key(kind, tile)] = new State { BackAt = -1 };
            else
                foreach (int key in Links.Keys)
                    if ((BuildingGeometry.Hx(loop[from % n]) & 1) == (key & 1)) at[0][Key(key / 2, loop[from % n])] = new State { BackAt = -1, Cost = 3 };
            // A little luck for each kind of piece: another seed gives another cave.
            var luck = Pieces.Select(p => (float)random.NextDouble() * 0.5f).ToArray();
            for (int i = 0; i < length; i++)
            {
                if (at[i].Count == 0) continue;
                float limit = at[i].Values.Min(s => s.Cost) + slack;
                foreach (var st in at[i])
                {
                    if (st.Value.Cost > limit) continue;
                    int k = st.Key % 512, h = st.Key / 512, hx = BuildingGeometry.Hx(h), hy = BuildingGeometry.Hy(h);
                    if (!Links.TryGetValue(k * 2 + (hx & 1), out var links)) continue;
                    foreach (Link l in links)
                    {
                        int x = hx + l.Dx, y = hy + l.Dy;
                        if (!BuildingGeometry.Inside(x, y)) continue;
                        int target = BuildingGeometry.Tile(x, y), best = -1, off = reach + 1;
                        for (int w = 1; w <= Window && i + w <= length; w++)
                        {
                            int a = Apart(target, loop[(from + i + w) % n]);
                            if (a < off) { off = a; best = i + w; }
                        }
                        if (best < 0) continue;
                        float cost = st.Value.Cost + l.Cost + luck[l.To] + 0.8f * off * off + (Strange(l.To, target) ? 5f : 0f);
                        int key = Key(l.To, target);
                        if (!at[best].TryGetValue(key, out State old) || cost < old.Cost) at[best][key] = new State { Cost = cost, BackAt = i, BackKey = st.Key };
                    }
                }
            }
            int end = kind >= 0 ? Key(kind, tile) : -1;
            if (kind >= 0 && !at[length].ContainsKey(end)) return null;
            int e = length;
            if (kind < 0)
            {
                while (e > length - Window && at[e].Count == 0) e--;
                if (at[e].Count == 0) return null;
                end = at[e].OrderBy(s => s.Value.Cost).First().Key;
            }
            var path = new List<(int, Step)>();
            while (e >= 0)
            {
                path.Add((from + e, new Step { Kind = end % 512, Tile = end / 512 }));
                State s = at[e][end];
                e = s.BackAt;
                end = s.BackKey;
            }
            path.Reverse();
            return path;
        }
    }
}
