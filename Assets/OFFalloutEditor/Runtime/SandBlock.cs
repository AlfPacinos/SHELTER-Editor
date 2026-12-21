using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The desert floor of the game (tiles edg5000 to edg5007) is one picture of 10 x 10 squares, laid again and again: the
    /// tile follows from the place on the grid. A sand tile in the wrong place shows a seam. The block is learned from the
    /// game's maps; a few maps have it moved, so painting on a map goes on with the place that map uses.
    /// </summary>
    public sealed class SandBlock
    {
        public const int Size = 10;
        private readonly HashSet<int> sand;
        private readonly Dictionary<int, int>[] votes = Enumerable.Range(0, Size * Size).Select(i => new Dictionary<int, int>()).ToArray();
        private int[] block;

        public SandBlock(string[] tileNames)
        {
            sand = new HashSet<int>(Enumerable.Range(0, tileNames.Length).Where(i => IsSandName(tileNames[i])));
        }

        private static bool IsSandName(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            return n.Length >= 7 && n.StartsWith("edg500") && n[6] >= '0' && n[6] <= '7' && (n.Length == 7 || n[7] == '.');
        }

        public bool IsSand(int tile) { return sand.Contains(tile); }

        private static int Phase(int square, int ox, int oy) { return (square / 100 + oy) % Size * Size + (square % 100 + ox) % Size; }

        public void Add(uint[] tiles)
        {
            for (int s = 0; s < 10000; s++)
            {
                int t = (int)(tiles[s] & 0x0FFF);
                if (!sand.Contains(t)) continue;
                Dictionary<int, int> v = votes[Phase(s, 0, 0)];
                v[t] = v.TryGetValue(t, out int c) ? c + 1 : 1;
            }
            block = null;
        }

        /// <summary>True when the maps read agree on one block.</summary>
        public bool Ready { get { return Block() != null; } }

        private int[] Block()
        {
            if (block == null && votes.All(v => v.Count > 0)) block = votes.Select(v => v.OrderByDescending(kv => kv.Value).First().Key).ToArray();
            return block;
        }

        /// <summary>The sand tile that belongs on a square.</summary>
        public int TileAt(int square, (int x, int y) offset) { return Block()[Phase(square, offset.x, offset.y)]; }

        /// <summary>How far the block is moved on this map; no move when it has little sand or none that follows the block.</summary>
        public (int x, int y) OffsetOf(uint[] tiles, out float match)
        {
            match = 0f;
            var here = new List<(int square, int tile)>();
            for (int s = 0; s < 10000; s++) { int t = (int)(tiles[s] & 0x0FFF); if (sand.Contains(t)) here.Add((s, t)); }
            if (here.Count < 200 || !Ready) return (0, 0);
            var best = (0, 0);
            for (int o = 0; o < Size * Size; o++)
            {
                int ox = o % Size, oy = o / Size;
                float m = here.Count(h => block[Phase(h.square, ox, oy)] == h.tile) / (float)here.Count;
                if (m > match) { match = m; best = (ox, oy); }
            }
            return match > 0.5f ? best : (0, 0);
        }
    }
}
