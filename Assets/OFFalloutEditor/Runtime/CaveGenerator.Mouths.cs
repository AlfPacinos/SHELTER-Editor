using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Entrances with sand: their passage keeps the shape of the original, and the sand ends at a straight column of the game's own edge tiles.</summary>
    public static partial class CaveGenerator
    {
        private static int HexAt(CavePlan.Entrance e, int dx, int dy)
        {
            int x = 2 * e.X + dx, y = 2 * e.Y + dy;
            return x >= 0 && y >= 0 && x < HW && y < HW ? y * HW + x : -1;
        }

        /// <summary>
        /// Cuts the passages of the entrances with sand into the plan, with rock round them, and leads each one into the cave
        /// from the side of its seam. Returns the hexes that have to stay rock.
        /// </summary>
        private static HashSet<int> ShapeMouths(HashSet<int> inside, CavePlan plan)
        {
            var closed = new HashSet<int>();
            List<CavePlan.Entrance> sandy = plan.Entrances.Where(e => e.Mouth.HasSand).ToList();
            foreach (CavePlan.Entrance e in sandy)
                foreach (var s in e.Footprint().Where(s => !s.open && s.x >= 0 && s.y >= 0 && s.x < 100 && s.y < 100))
                    closed.UnionWith(CaveBrush.HexesOfSquare(s.y * 100 + s.x));
            // An entrance laid over another one keeps its own opening free.
            foreach (CavePlan.Entrance e in plan.Entrances)
                foreach (var s in e.Footprint().Where(s => s.open && s.x >= 0 && s.y >= 0 && s.x < 100 && s.y < 100))
                    closed.ExceptWith(CaveBrush.HexesOfSquare(s.y * 100 + s.x));
            var passages = sandy.Select(e => new HashSet<int>(e.Mouth.Passage.Select(p => HexAt(e, p.dx, p.dy)).Where(h => h >= 0 && InMiddle(h)))).ToList();
            foreach (var p in passages) closed.ExceptWith(p);
            inside.ExceptWith(closed);
            foreach (var p in passages) inside.ExceptWith(p);
            for (int i = 0; i < sandy.Count; i++)
            {
                CaveMouth m = sandy[i].Mouth;
                HashSet<int> passage = passages[i];
                if (passage.Count == 0) continue;
                int inner = passage.Min(h => (h % HW - 2 * sandy[i].X) * m.Outward);
                List<int> throat = passage.Where(h => (h % HW - 2 * sandy[i].X) * m.Outward <= inner + 1).ToList();
                var others = new HashSet<int>(closed.Concat(passages.SelectMany(p => p)).Except(throat));
                List<int> way = inside.Count == 0 ? null : Passage(throat, inside.Contains, others);
                if (way != null) foreach (int h in way) inside.UnionWith(Round(h, 4).Where(n => !others.Contains(n)));
            }
            foreach (var p in passages) inside.UnionWith(p);
            return closed;
        }

        /// <summary>Sand from the seam to the end of the passage. Where it would run out over the cave there is no sand at all, only cave floor.</summary>
        private static void LayMouthGround(FalloutMap map, int elevation, CavePlan.Entrance e, HashSet<int> squares, Random random)
        {
            CaveMouth m = e.Mouth;
            if (!m.HasSand) return;
            int seam = e.X + m.Seam;
            bool Outside(int s) { return (s % 100 - seam) * m.Outward > 0; }
            var sand = new HashSet<int>(e.Footprint().Where(s => s.open && s.x >= 0 && s.y >= 0 && s.x < 100 && s.y < 100).Select(s => s.y * 100 + s.x).Where(s => Outside(s) && squares.Contains(s)));
            // The ground behind the way out is sand too.
            int most = 2 * sand.Count + 90;
            var queue = new Queue<int>(sand);
            while (queue.Count > 0)
            {
                int s = queue.Dequeue();
                foreach (int n in new[] { s % 100 > 0 ? s - 1 : -1, s % 100 < 99 ? s + 1 : -1, s - 100, s + 100 })
                    if (n >= 0 && Outside(n) && squares.Contains(n) && sand.Add(n)) queue.Enqueue(n);
                if (sand.Count > most) return;
            }
            void Lay(int s, int tile) { map.Tiles[elevation][s] = ((uint)MapConstants.NoTile << 16) | (uint)tile; }
            int Original(int s) { return m.Sand.TryGetValue((s % 100 - e.X, s / 100 - e.Y), out int t) ? t : 0; }
            // The seam: the floor beside the sand, and what follows above and below it.
            foreach (int s in squares.Where(s => s % 100 == seam && (sand.Contains(s + m.Outward) || sand.Contains(s + m.Outward - 100) || sand.Contains(s + m.Outward + 100))))
                Lay(s, Original(s) > 0 ? Original(s) : m.EdgeTiles[random.Next(m.EdgeTiles.Count)]);
            var laid = new Dictionary<int, int>();
            foreach (int s in sand) if (Original(s) > 0) laid[s] = Original(s);
            List<int> kinds = m.Sand.Where(t => t.Key.Item1 != m.Seam).Select(t => t.Value).ToList();
            var left = sand.Where(s => !laid.ContainsKey(s)).ToList();
            int Beside(int s) { return (laid.ContainsKey(s - 1) ? 1 : 0) + (laid.ContainsKey(s + 1) ? 1 : 0) + (laid.ContainsKey(s - 100) ? 1 : 0) + (laid.ContainsKey(s + 100) ? 1 : 0); }
            while (left.Count > 0)
            {
                // Further sand: a tile that lies beside the same neighbours in the originals.
                int s = left.OrderByDescending(Beside).First();
                left.Remove(s);
                int Fits(int t)
                {
                    int n = 0;
                    if (laid.TryGetValue(s - 1, out int a) && m.Pairs.Contains((a, t, true))) n++;
                    if (laid.TryGetValue(s + 1, out int b) && m.Pairs.Contains((t, b, true))) n++;
                    if (laid.TryGetValue(s - 100, out int c) && m.Pairs.Contains((c, t, false))) n++;
                    if (laid.TryGetValue(s + 100, out int d) && m.Pairs.Contains((t, d, false))) n++;
                    return n;
                }
                laid[s] = kinds.OrderByDescending(Fits).ThenBy(t => random.Next()).First();
            }
            foreach (var t in laid) Lay(t.Key, t.Value);
        }
    }
}
