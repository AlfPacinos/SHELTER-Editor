using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The cliffs of the original caves as a line: which wall piece follows which, and how many hexes further on. The line
    /// is walked with the floor on the same side all the time, so back walls and dark front edges are never mixed up.
    /// </summary>
    public sealed partial class CaveLine
    {
        internal struct Link { public int To, Dx, Dy; public float Cost; }

        /// <summary>A wall piece where it stands in an original cave, with the piece after it.</summary>
        internal struct Spot { public int Source, Tile; }

        /// <summary>One wall piece of each kind; a kind is known by its number in this list.</summary>
        public readonly List<MapObject> Pieces = new List<MapObject>();
        /// <summary>The links from kind * 2 + (hex column odd).</summary>
        internal readonly Dictionary<int, List<Link>> Links = new Dictionary<int, List<Link>>();
        /// <summary>Every place in the originals where a kind stands, by kind * 2 + (hex column odd).</summary>
        internal readonly Dictionary<int, List<Spot>> Spots = new Dictionary<int, List<Spot>>();
        internal MapObject Hidden;
        public int LinkCount { get { return Links.Values.Sum(l => l.Count); } }

        internal static int Side(int tile, int dir) { return HexLattice.Step(tile, HexLattice.Offsets[((dir % 6) + 6) % 6]); }

        /// <summary>The direction (0..5) from a hex to its neighbour, or -1.</summary>
        internal static int DirectionTo(int from, int to)
        {
            for (int d = 0; d < 6; d++) if (Side(from, d) == to) return d;
            return -1;
        }

        /// <summary>Learns the line from the walls of a kit. Null when there are too few to draw with.</summary>
        internal static CaveLine Learn(CaveGenerator.Kit kit, ProtoDatabase db)
        {
            var line = new CaveLine();
            var kinds = new Dictionary<int, int>();
            var walls = new Dictionary<(int, int), int>();
            foreach (var w in kit.WallAt)
            {
                if (BuildingTemplate.IsHiddenWall(w.Value.Pid)) { if (line.Hidden == null) line.Hidden = w.Value; continue; }
                if (!kit.Style.CliffPids.Contains(w.Value.Pid)) continue;
                if (!kinds.TryGetValue(w.Value.Pid, out int kind)) { kinds[w.Value.Pid] = kind = line.Pieces.Count; line.Pieces.Add(w.Value); }
                walls[w.Key] = kind;
            }
            // Which side the floor is on, for each pair of neighbours, over all the caves together.
            int Floor(int source, int tile)
            {
                if (tile < 0 || !kit.Sample.TryGetValue((source, CaveBrush.SquareOf(tile)), out int i)) return 0;
                return kit.RockSet.Contains(kit.Style.Samples[i].Floor) ? -1 : 1;
            }
            var votes = new Dictionary<(int, int, int), float>();
            var pairs = new List<(int source, int a, int b, (int, int, int) key)>();
            foreach (var w in walls)
            {
                int source = w.Key.Item1, a = w.Key.Item2;
                for (int d = 0; d < 6; d++)
                {
                    int b = Side(a, d);
                    if (b < 0 || !walls.TryGetValue((source, b), out int kb)) continue;
                    int vote = 0;
                    int left = a, right = a;
                    for (int m = 1; m <= 4; m++)
                    {
                        left = left < 0 ? -1 : Side(left, d + (m % 2 == 1 ? 1 : 2));
                        right = right < 0 ? -1 : Side(right, d - (m % 2 == 1 ? 1 : 2));
                        if (m >= 2) vote += Floor(source, left) - Floor(source, right);
                    }
                    var key = (w.Value * 2 + (BuildingGeometry.Hx(a) & 1), kb, d);
                    votes[key] = votes.TryGetValue(key, out float v) ? v + vote : vote;
                    pairs.Add((source, a, b, key));
                }
            }
            votes = Agree(votes, pairs, walls);
            var next = new Dictionary<(int, int), int>();
            var before = new HashSet<(int, int)>();
            var count = new Dictionary<(int, int, int, int), int>();
            var own = new HashSet<(int, int, int, int)>();
            void Add(int source, int a, int b)
            {
                int from = walls[(source, a)] * 2 + (BuildingGeometry.Hx(a) & 1);
                var key = (from, walls[(source, b)], BuildingGeometry.Hx(b) - BuildingGeometry.Hx(a), BuildingGeometry.Hy(b) - BuildingGeometry.Hy(a));
                count[key] = count.TryGetValue(key, out int n) ? n + 1 : 1;
                if (kit.Own.Contains(source)) own.Add(key);
                next[(source, a)] = b;
                before.Add((source, b));
            }
            foreach (var p in pairs) if (votes[p.key] > 0) Add(p.source, p.a, p.b);
            line.LearnGround(kit, walls);
            line.LearnRocks(kit, walls, db);
            var direct = new HashSet<(int, int, int, int)>(count.Keys);
            line.JoinOverHidden(kit, walls, next, before, Add);
            HashSet<(int, int, int, int)> odd = OddJoins(count);
            HashSet<int> pillars = line.Pillars(kit.Art, count);
            foreach (var g in count.GroupBy(c => c.Key.Item1))
            {
                float total = g.Sum(c => c.Value);
                // Rare links may be mistakes in the originals; links the picked cave never uses come after its own.
                MapObject from = line.Pieces[g.Key / 2];
                line.Links[g.Key] = g.Select(c => new Link { To = c.Key.Item2, Dx = c.Key.Item3, Dy = c.Key.Item4, Cost = 0.45f * (float)Math.Log(total / c.Value) + (c.Value == 1 ? 3f : c.Value == 2 ? 1.2f : 0f) + (own.Contains(c.Key) ? 0f : 1.2f) + (direct.Contains(c.Key) ? 0f : 3f) + (Slit(kit.Art, from, g.Key & 1, line.Pieces[c.Key.Item2], c.Key.Item3, c.Key.Item4) ? 14f : 0f) + (odd.Contains(c.Key) ? 12f : 0f) + (pillars.Contains(c.Key.Item2) ? 30f : 0f) + 0.1f }).ToList();
            }
            foreach (var w in walls)
            {
                int key = w.Value * 2 + (BuildingGeometry.Hx(w.Key.Item2) & 1);
                if (!line.Spots.TryGetValue(key, out var list)) line.Spots[key] = list = new List<Spot>();
                list.Add(new Spot { Source = w.Key.Item1, Tile = w.Key.Item2 });
            }
            return count.Count < 150 ? null : line;
        }

        /// <summary>
        /// Links that reach or leave a piece on a side where the originals almost never do. The tall corner piece has a black
        /// strip below it, which the cliff before it hides only when that cliff stands three or four rows further down.
        /// </summary>
        private static HashSet<(int, int, int, int)> OddJoins(Dictionary<(int, int, int, int), int> count)
        {
            var found = new HashSet<(int, int, int, int)>();
            foreach (var into in count.GroupBy(c => c.Key.Item2).Concat(count.GroupBy(c => 1000 + c.Key.Item1 / 2)))
            {
                int all = into.Sum(c => c.Value);
                if (all < 12) continue;
                foreach (var c in into)
                    if (into.Where(o => o.Key.Item3 == c.Key.Item3 && Math.Abs(o.Key.Item4 - c.Key.Item4) <= 1).Sum(o => o.Value) * 10 < all) found.Add(c.Key);
            }
            return found;
        }

        /// <summary>
        /// The tall piece at a right corner: in the originals the side wall hides its upper part, and the front edge runs on behind it.
        /// In a line without that second edge it would stand up out of the front edge like a pillar.
        /// </summary>
        private HashSet<int> Pillars(GameArt art, Dictionary<(int, int, int, int), int> count)
        {
            var found = new HashSet<int>();
            if (art == null || Pieces.Count == 0) return found;
            List<int> heights = Pieces.Select(p => art.GetObjectFrame(p.Fid, p.Rotation, 0)?.Height ?? 0).ToList();
            int usual = heights.OrderBy(h => h).ElementAt(heights.Count / 2);
            foreach (var into in count.GroupBy(c => c.Key.Item2))
                if (heights[into.Key] * 4 > usual * 5 && into.Where(c => Math.Abs(c.Key.Item4) <= 1).Sum(c => c.Value) * 2 > into.Sum(c => c.Value)) found.Add(into.Key);
            return found;
        }

        /// <summary>True when the pictures of two pieces that follow each other leave a slit between them.</summary>
        private static bool Slit(GameArt art, MapObject a, int odd, MapObject b, int dx, int dy)
        {
            FrmFrame fa = art == null ? null : art.GetObjectFrame(a.Fid, a.Rotation, 0), fb = art == null ? null : art.GetObjectFrame(b.Fid, b.Rotation, 0);
            if (fa == null || fb == null) return false;
            MapScenePainter.HexCenter(BuildingGeometry.Tile(100 + odd, 100), out float ax, out _);
            MapScenePainter.HexCenter(BuildingGeometry.Tile(100 + odd + dx, 100 + dy), out float bx, out _);
            float a0 = ax + fa.ArtOffsetX + fa.OffsetX - fa.Width * 0.5f, b0 = bx + fb.ArtOffsetX + fb.OffsetX - fb.Width * 0.5f;
            return b0 > a0 + fa.Width + 1f || a0 > b0 + fb.Width + 1f;
        }

        /// <summary>
        /// At corners the ground alone does not always tell which way the line runs. A link then goes with its neighbours: the
        /// link before it ends where it starts, and the link after it starts where it ends.
        /// </summary>
        private static Dictionary<(int, int, int), float> Agree(Dictionary<(int, int, int), float> votes, List<(int source, int a, int b, (int, int, int) key)> pairs, Dictionary<(int, int), int> walls)
        {
            var times = pairs.GroupBy(p => p.key).ToDictionary(g => g.Key, g => g.Count());
            var own = votes.ToDictionary(v => v.Key, v => Math.Max(-1f, Math.Min(1f, v.Value / times[v.Key] / 3f)));
            var from = pairs.ToLookup(p => (p.source, p.a));
            var to = pairs.ToLookup(p => (p.source, p.b));
            // The neighbours of a link: not the third corner of a triangle, which stands beside it.
            var beside = pairs.Select(p => (p.key,
                to[(p.source, p.a)].Where(q => q.a != p.b && DirectionTo(q.a, p.b) < 0).Select(q => q.key).ToArray(),
                from[(p.source, p.b)].Where(q => q.b != p.a && DirectionTo(q.b, p.a) < 0).Select(q => q.key).ToArray())).ToList();
            var now = own;
            for (int round = 0; round < 12; round++)
            {
                var sum = own.ToDictionary(o => o.Key, o => 0f);
                foreach (var (key, before, after) in beside)
                {
                    foreach (var q in before) sum[key] += now[q] / before.Length;
                    foreach (var q in after) sum[key] += now[q] / after.Length;
                }
                now = own.ToDictionary(o => o.Key, o => Math.Max(-1f, Math.Min(1f, 0.4f * o.Value + 0.5f * sum[o.Key] / times[o.Key])));
            }
            return now;
        }

        /// <summary>At corners a hidden wall stands between two pieces: from a piece with none after it to the nearest with none before it.</summary>
        private void JoinOverHidden(CaveGenerator.Kit kit, Dictionary<(int, int), int> walls, Dictionary<(int, int), int> next, HashSet<(int, int)> before, Action<int, int, int> add)
        {
            foreach (var w in walls.Keys.Where(k => !next.ContainsKey(k)).ToList())
            {
                int source = w.Item1;
                var seen = new HashSet<int> { w.Item2 };
                var edge = new List<int> { w.Item2 };
                int found = -1;
                for (int step = 0; step < 4 && found < 0 && edge.Count > 0; step++)
                {
                    var further = new List<int>();
                    foreach (int h in edge)
                        foreach (int n in HexLattice.Ring1(h))
                        {
                            if (!seen.Add(n) || !kit.WallAt.ContainsKey((source, n))) continue;
                            if (walls.ContainsKey((source, n)) && !before.Contains((source, n)) && found < 0) found = n;
                            if (!walls.ContainsKey((source, n))) further.Add(n);
                        }
                    edge = further;
                }
                if (found >= 0) add(source, w.Item2, found);
            }
        }
    }
}
