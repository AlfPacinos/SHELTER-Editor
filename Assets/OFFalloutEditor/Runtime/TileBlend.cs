using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Floor tile families (by name, such as "road" or "dirt") and the edge tiles the original maps put around them.
    /// For each family it learns, from every map, which tile stands next to it for each pattern of its 8 neighbours,
    /// so a road painted on dirt gets the same ragged edges as in the game.
    /// </summary>
    public sealed class TileBlend
    {
        private static readonly int[] Dx = { -1, 0, 1, -1, 1, -1, 0, 1 }, Dy = { -1, -1, -1, 0, 0, 1, 1, 1 };
        public readonly string[] FamilyOf;
        /// <summary>Family -> neighbour mask -> tile -> count, for tiles beside that family.</summary>
        private readonly Dictionary<string, Dictionary<int, Dictionary<int, int>>> edges = new Dictionary<string, Dictionary<int, Dictionary<int, int>>>();
        /// <summary>The same, per family and the ground around it ("road|dirt"), so a road on sand gets sand edges.</summary>
        private readonly Dictionary<string, Dictionary<int, Dictionary<int, int>>> pairEdges = new Dictionary<string, Dictionary<int, Dictionary<int, int>>>();
        /// <summary>Family -> tile -> count, for tiles surrounded by their own family.</summary>
        public readonly Dictionary<string, Dictionary<int, int>> Inner = new Dictionary<string, Dictionary<int, int>>();
        private readonly Dictionary<int, int> total = new Dictionary<int, int>();
        private readonly Dictionary<(int, string), int> besideCount = new Dictionary<(int, string), int>();
        public int MapsRead;
        /// <summary>Street cross-sections learned in the same pass.</summary>
        public readonly StreetStyles Streets;
        /// <summary>The 10 x 10 picture of the desert floor, learned in the same pass.</summary>
        public readonly SandBlock Sand;

        public TileBlend(string[] tileNames)
        {
            FamilyOf = tileNames.Select(Family).ToArray();
            Streets = new StreetStyles(this);
            Sand = new SandBlock(tileNames);
        }

        /// <summary>The letters before the number, lower case: "ROAD12.FRM" is "road".</summary>
        public static string Family(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string s = name.ToLowerInvariant();
            int dot = s.IndexOf('.');
            if (dot >= 0) s = s.Substring(0, dot);
            int end = 0;
            while (end < s.Length && char.IsLetter(s[end])) end++;
            return s.Substring(0, end);
        }

        public string FamilyOfTile(int id) { return id >= 0 && id < FamilyOf.Length ? FamilyOf[id] : ""; }
        private static int Floor(uint value) { return (int)(value & 0x0FFF); }

        public static TileBlend Learn(GameFileSystem vfs, ProtoDatabase db, int maxMaps = 1000)
        {
            var blend = new TileBlend(db.TileNames);
            foreach (string name in vfs.ListMapNames().Take(maxMaps))
            {
                try
                {
                    byte[] data = vfs.ReadMapForEdit(name);
                    if (data == null) continue;
                    FalloutMap map = FalloutMapIO.ReadBytes(data, db.SubtypeOf);
                    for (int e = 0; e < MapConstants.ElevationCount; e++) if (map.HasElevation(e)) blend.Add(map.Tiles[e]);
                    blend.MapsRead++;
                }
                catch (Exception) { }
            }
            return blend;
        }

        private static void Inc<TK>(Dictionary<TK, int> d, TK key) { d[key] = d.TryGetValue(key, out int c) ? c + 1 : 1; }

        public void Add(uint[] tiles)
        {
            Streets.Add(tiles);
            Sand.Add(tiles);
            for (int sy = 0; sy < 100; sy++)
                for (int sx = 0; sx < 100; sx++)
                {
                    int t = Floor(tiles[sy * 100 + sx]);
                    if (t <= 1) continue;
                    string own = FamilyOfTile(t);
                    Inc(total, t);
                    var masks = new Dictionary<string, int>();
                    for (int k = 0; k < 8; k++)
                    {
                        int nx = sx + Dx[k], ny = sy + Dy[k];
                        if (nx < 0 || ny < 0 || nx >= 100 || ny >= 100) continue;
                        int n = Floor(tiles[ny * 100 + nx]);
                        if (n <= 1) continue;
                        string f = FamilyOfTile(n);
                        if (f == own || f.Length == 0) continue;
                        masks[f] = (masks.TryGetValue(f, out int m) ? m : 0) | (1 << k);
                    }
                    if (masks.Count == 0)
                    {
                        if (!Inner.TryGetValue(own, out var inner)) Inner[own] = inner = new Dictionary<int, int>();
                        Inc(inner, t);
                        continue;
                    }
                    foreach (var kv in masks)
                    {
                        Record(edges, kv.Key, kv.Value, t);
                        Record(pairEdges, kv.Key + "|" + GroundAround(tiles, sx * 1 + sy * 100, kv.Key), kv.Value, t);
                        Inc(besideCount, (t, kv.Key));
                    }
                }
        }

        private static void Record(Dictionary<string, Dictionary<int, Dictionary<int, int>>> table, string key, int mask, int tile)
        {
            if (!table.TryGetValue(key, out var byMask)) table[key] = byMask = new Dictionary<int, Dictionary<int, int>>();
            if (!byMask.TryGetValue(mask, out var counts)) byMask[mask] = counts = new Dictionary<int, int>();
            Inc(counts, tile);
        }

        /// <summary>The most common family two squares around a square, leaving out the given family: the ground there.</summary>
        public string GroundAround(uint[] tiles, int square, string notFamily)
        {
            var count = new Dictionary<string, int>();
            int sx = square % 100, sy = square / 100;
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != 2) continue;
                    int nx = sx + dx, ny = sy + dy;
                    if (nx < 0 || ny < 0 || nx >= 100 || ny >= 100) continue;
                    int n = Floor(tiles[ny * 100 + nx]);
                    string f = FamilyOfTile(n);
                    if (n <= 1 || f == notFamily || f.Length == 0) continue;
                    Inc(count, f);
                }
            return count.Count == 0 ? "" : count.OrderByDescending(kv => kv.Value).First().Key;
        }

        /// <summary>True when the tile is mostly found beside the family: an edge tile made for it.</summary>
        public bool IsEdgeOf(int tile, string family)
        {
            int all = total.TryGetValue(tile, out int a) ? a : 0;
            int beside = besideCount.TryGetValue((tile, family), out int b) ? b : 0;
            return all >= 3 && beside >= all * 0.6;
        }

        /// <summary>The edge tile the original maps use beside the family for this neighbour pattern, or -1 to leave the square.</summary>
        public int EdgeFor(string family, int mask, string ground = "")
        {
            int best = ground.Length > 0 && pairEdges.TryGetValue(family + "|" + ground, out var pair) ? Best(pair, family, mask) : -1;
            return best >= 0 ? best : edges.TryGetValue(family, out var byMask) ? Best(byMask, family, mask) : -1;
        }

        private int Best(Dictionary<int, Dictionary<int, int>> byMask, string family, int mask)
        {
            int best = -1, bestDistance = 3, bestCount = 0;
            foreach (var kv in byMask)
            {
                int distance = BitCount(kv.Key ^ mask);
                if (distance > bestDistance) continue;
                foreach (var tc in kv.Value)
                {
                    if (!IsEdgeOf(tc.Key, family)) continue;
                    if (distance < bestDistance || tc.Value > bestCount) { best = tc.Key; bestDistance = distance; bestCount = tc.Value; }
                }
            }
            return best;
        }

        /// <summary>Family and ground pairs ("road|dirt") with the most learned edge tiles.</summary>
        public List<string> TopPairs(int count)
        {
            return pairEdges.OrderByDescending(kv => kv.Value.Values.Sum(c => c.Where(t => IsEdgeOf(t.Key, kv.Key.Split('|')[0])).Sum(t => t.Value))).Take(count).Select(kv => kv.Key).ToList();
        }

        private static int BitCount(int v) { int c = 0; while (v != 0) { c += v & 1; v >>= 1; } return c; }

        /// <summary>A tile of the family for the inside of an area, picked by how often the maps use it.</summary>
        public int InnerTile(string family, Random random, int fallback)
        {
            if (!Inner.TryGetValue(family, out var tiles) || tiles.Count == 0) return fallback;
            int sum = tiles.Values.Sum(), roll = random.Next(sum);
            foreach (var kv in tiles) { roll -= kv.Value; if (roll < 0) return kv.Key; }
            return fallback;
        }

        /// <summary>Families that have edge tiles learned, most used first: the ones a road brush can paint.</summary>
        public List<string> BrushFamilies()
        {
            return edges.Where(kv => kv.Value.Values.Any(c => c.Keys.Any(t => IsEdgeOf(t, kv.Key)))).Select(kv => kv.Key)
                .OrderByDescending(f => Inner.TryGetValue(f, out var i) ? i.Values.Sum() : 0).ToList();
        }

        /// <summary>
        /// Paints the family on the squares (inside tiles), then gives every square beside them the learned edge tile.
        /// Returns the squares changed.
        /// </summary>
        public int Paint(FalloutMap map, int elevation, IEnumerable<int> squares, string family, int fallbackTile, Random random)
        {
            uint[] tiles = map.Tiles[elevation];
            var painted = new HashSet<int>(squares.Where(s => s >= 0 && s < 10000));
            int changed = 0;
            foreach (int s in painted)
            {
                if (FamilyOfTile(Floor(tiles[s])) == family && !IsEdgeOf(Floor(tiles[s]), family)) continue;
                map.SetTileArtId(elevation, s, false, InnerTile(family, random, fallbackTile), 0, true);
                changed++;
            }
            var ring = new HashSet<int>();
            foreach (int s in painted)
                for (int r = 0; r < 8; r++)
                {
                    int nx = s % 100 + Dx[r], ny = s / 100 + Dy[r];
                    if (nx >= 0 && ny >= 0 && nx < 100 && ny < 100) ring.Add(ny * 100 + nx);
                }
            foreach (int s in ring)
            {
                int t = Floor(tiles[s]);
                if (FamilyOfTile(t) == family && !IsEdgeOf(t, family)) continue;
                int mask = 0;
                for (int k = 0; k < 8; k++)
                {
                    int nx = s % 100 + Dx[k], ny = s / 100 + Dy[k];
                    if (nx < 0 || ny < 0 || nx >= 100 || ny >= 100) continue;
                    int n = Floor(tiles[ny * 100 + nx]);
                    if (FamilyOfTile(n) == family && !IsEdgeOf(n, family)) mask |= 1 << k;
                }
                int edge = mask == 0 ? -1 : EdgeFor(family, mask, GroundAround(tiles, s, family));
                if (edge < 0 || edge == t) continue;
                map.SetTileArtId(elevation, s, false, edge, 0, true);
                changed++;
            }
            return changed;
        }
    }
}
