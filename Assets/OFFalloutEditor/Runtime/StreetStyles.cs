using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Streets as the game's maps lay them out: a band of road tiles with a band of curb (sidewalk) tiles on each side,
    /// such as New Reno's 2 curb + 5 road + 2 curb. Learned per direction, so each curb tile faces the road the right way.
    /// </summary>
    public sealed partial class StreetStyles
    {
        public sealed class Profile
        {
            public string Road = "", Side = "";
            public int Dir, Left, Width, Right, Count;
            /// <summary>Per cross offset and along parity: tile -> count.</summary>
            public Dictionary<int, int>[,] Tiles;
            /// <summary>For roads of the user: the tile of each place, "Repeat" rows of Span tiles, and which tiles are road.</summary>
            public int[] Fixed;
            public int Repeat = 1;
            public readonly HashSet<int> RoadTiles = new HashSet<int>();
            public int Span { get { return Left + Width + Right; } }
            public string Label { get { return Fixed != null ? "* " + Side : Road + " with " + Side + " (" + Width + " wide)"; } }
        }

        private readonly TileBlend blend;
        private readonly Dictionary<string, Profile> profiles = new Dictionary<string, Profile>();

        public StreetStyles(TileBlend blend) { this.blend = blend; }

        private static int Sq(int dir, int along, int cross) { return dir == 0 ? cross * 100 + along : along * 100 + cross; }

        public void Add(uint[] tiles)
        {
            var fams = new string[100];
            for (int dir = 0; dir < 2; dir++)
                for (int along = 1; along < 99; along++)
                {
                    for (int c = 0; c < 100; c++) fams[c] = Fam(tiles, Sq(dir, along, c));
                    var runs = new List<(int start, int end, string fam)>();
                    for (int c = 0; c < 100;)
                    {
                        int end = c;
                        while (end + 1 < 100 && fams[end + 1] == fams[c]) end++;
                        runs.Add((c, end, fams[c]));
                        c = end + 1;
                    }
                    // A road: 3 to 8 squares between two runs of the same side tiles (curbs), mostly of one family;
                    // lane marks and cracks in it are other families.
                    for (int i = 0; i < runs.Count; i++)
                    {
                        string side = runs[i].fam;
                        if (side.Length == 0) continue;
                        for (int j = i + 2; j < runs.Count; j++)
                        {
                            int gapStart = runs[i].end + 1, gapEnd = runs[j].start - 1, w = gapEnd - gapStart + 1;
                            if (w > 8) break;
                            if (runs[j].fam != side) continue;
                            if (w < 3) break;
                            var inGap = Enumerable.Range(gapStart, w).Select(c => fams[c]).ToList();
                            if (inGap.Any(f => f.Length == 0 || f == side)) break;
                            var top = inGap.GroupBy(f => f).OrderByDescending(g => g.Count()).First();
                            if (top.Count() * 10 < w * 6) break;
                            int mid = gapStart + w / 2;
                            if (Fam(tiles, Sq(dir, along + 1, mid)) == fams[mid] && Fam(tiles, Sq(dir, along - 1, mid)) == fams[mid])
                            {
                                int left = Math.Min(3, runs[i].end - runs[i].start + 1), right = Math.Min(3, runs[j].end - runs[j].start + 1);
                                Record(tiles, dir, along, gapStart - left, top.Key, side, left, w, right);
                            }
                            break;
                        }
                    }
                }
        }

        private string Fam(uint[] tiles, int s)
        {
            int t = (int)(tiles[s] & 0x0FFF);
            return t <= 1 ? "" : blend.FamilyOfTile(t);
        }

        private void Record(uint[] tiles, int dir, int along, int start, string road, string side, int left, int width, int right)
        {
            string key = road + "|" + side + "|" + dir + "|" + left + "|" + width + "|" + right;
            if (!profiles.TryGetValue(key, out Profile p))
            {
                p = new Profile { Road = road, Side = side, Dir = dir, Left = left, Width = width, Right = right };
                p.Tiles = new Dictionary<int, int>[p.Span, 2];
                for (int i = 0; i < p.Span; i++) { p.Tiles[i, 0] = new Dictionary<int, int>(); p.Tiles[i, 1] = new Dictionary<int, int>(); }
                profiles[key] = p;
            }
            p.Count++;
            for (int i = 0; i < p.Span; i++)
            {
                int t = (int)(tiles[Sq(dir, along, start + i)] & 0x0FFF);
                var d = p.Tiles[i, along & 1];
                d[t] = d.TryGetValue(t, out int n) ? n + 1 : 1;
            }
        }

        /// <summary>Street kinds (road and side families) seen often enough in both directions, most used first.</summary>
        public List<string> Kinds()
        {
            return OwnKinds.Concat(profiles.Values.GroupBy(p => p.Road + "|" + p.Side)
                .Where(g => g.Any(p => p.Dir == 0 && p.Count >= 8) && g.Any(p => p.Dir == 1 && p.Count >= 8))
                .OrderBy(g => g.First().Road.Contains("road") ? 0 : 1).ThenByDescending(g => g.Sum(p => p.Count)).Select(g => g.Key)).ToList();
        }

        public Profile Best(string kind, int dir)
        {
            if (own.TryGetValue(kind ?? "", out Profile[] mine)) return mine[dir];
            return profiles.Values.Where(p => p.Road + "|" + p.Side == kind && p.Dir == dir && p.Left > 0 && p.Right > 0)
                .OrderByDescending(p => p.Count).FirstOrDefault();
        }

        public string Label(string kind)
        {
            Profile p = Best(kind, 0) ?? Best(kind, 1);
            return p != null ? p.Label : kind;
        }

        /// <summary>The road band (along a row or a column of squares) a drag from one square to another covers.</summary>
        public static void Line(int fromSquare, int toSquare, out int dir, out int along0, out int along1, out int cross)
        {
            int ax = fromSquare % 100, ay = fromSquare / 100, bx = toSquare % 100, by = toSquare / 100;
            dir = Math.Abs(bx - ax) >= Math.Abs(by - ay) ? 0 : 1;
            along0 = dir == 0 ? Math.Min(ax, bx) : Math.Min(ay, by);
            along1 = dir == 0 ? Math.Max(ax, bx) : Math.Max(ay, by);
            cross = dir == 0 ? ay : ax;
        }

        /// <summary>The squares a street drawn on the drag would cover, for the preview.</summary>
        public List<int> Squares(string kind, int fromSquare, int toSquare)
        {
            var list = new List<int>();
            Line(fromSquare, toSquare, out int dir, out int a0, out int a1, out int cross);
            Profile p = Best(kind, dir);
            if (p == null) return list;
            int start = cross - p.Left - p.Width / 2;
            for (int a = a0; a <= a1; a++)
                for (int i = 0; i < p.Span; i++)
                    if (start + i >= 0 && start + i < 100) list.Add(Sq(dir, a, start + i));
            return list;
        }

        /// <summary>
        /// Draws a street centred on the drag. Where it crosses a street of the same kind, the road goes on and the curb
        /// is left out, so streets join into crossings. Returns the squares changed.
        /// </summary>
        public int Draw(FalloutMap map, int elevation, string kind, int fromSquare, int toSquare, Random random)
        {
            Line(fromSquare, toSquare, out int dir, out int a0, out int a1, out int cross);
            Profile p = Best(kind, dir);
            if (p == null) return 0;
            int start = cross - p.Left - p.Width / 2, changed = 0;
            uint[] tiles = map.Tiles[elevation];
            for (int a = a0; a <= a1; a++)
                for (int i = 0; i < p.Span; i++)
                {
                    int c = start + i;
                    if (c < 0 || c >= 100) continue;
                    int s = Sq(dir, a, c);
                    bool roadPart = i >= p.Left && i < p.Left + p.Width;
                    if (!roadPart && (p.Fixed != null ? p.RoadTiles.Contains((int)(tiles[s] & 0x0FFF)) : Fam(tiles, s) == p.Road)) continue;
                    int tile = p.Fixed != null ? p.Fixed[a % p.Repeat * p.Span + i] : Pick(p.Tiles[i, a & 1], random, roadPart);
                    if (tile <= 1) continue;
                    map.SetTileArtId(elevation, s, false, tile, 0, true);
                    changed++;
                }
            return changed;
        }

        /// <summary>A tile for one square: the usual one for curbs; for the road a mix, as the maps have (cracks, lane marks).</summary>
        private static int Pick(Dictionary<int, int> counts, Random random, bool mix)
        {
            if (counts.Count == 0) return -1;
            if (!mix) return counts.OrderByDescending(kv => kv.Value).First().Key;
            int total = counts.Values.Sum();
            var usable = counts.Where(kv => kv.Value * 10 >= total).ToList();
            int roll = random.Next(usable.Sum(kv => kv.Value));
            foreach (var kv in usable) { roll -= kv.Value; if (roll < 0) return kv.Key; }
            return usable[0].Key;
        }
    }
}
