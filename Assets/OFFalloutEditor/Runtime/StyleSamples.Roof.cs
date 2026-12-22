using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Which roof squares belong to a house, and which house shows the usual roof of its style.</summary>
    internal sealed partial class StyleSamples
    {
        private readonly GameArt art;
        private readonly ProtoDatabase db;

        public StyleSamples(ProtoDatabase db, GameArt art) { this.db = db; this.art = art; }

        /// <summary>
        /// Drops the roof of the house next door: its squares can lie beside this roof, but the pictures do not touch.
        /// "inside" are the squares over this house.
        /// </summary>
        private void KeepOwnRoof(Dictionary<int, uint> roof, IEnumerable<int> inside)
        {
            var own = new HashSet<int>(inside);
            var next = new Queue<int>(own);
            while (next.Count > 0)
            {
                int s = next.Dequeue();
                foreach (int n in new[] { s - 1, s + 1, s - MapConstants.SquareWidth, s + MapConstants.SquareWidth })
                    if (!own.Contains(n) && roof.ContainsKey(n) && Touch(s, roof[s], n, roof[n])) { own.Add(n); next.Enqueue(n); }
            }
            foreach (int s in roof.Keys.Where(s => !own.Contains(s)).ToList()) roof.Remove(s);
        }

        /// <summary>Whether the pictures of two roof tiles meet on the screen.</summary>
        private bool Touch(int squareA, uint tileA, int squareB, uint tileB)
        {
            FrmFrame a = art.GetTileFrame((int)(tileA & 0x0FFF)), b = art.GetTileFrame((int)(tileB & 0x0FFF));
            if (a == null || b == null) return false;
            MapScenePainter.SquareTopLeft(squareA, out float ax, out float ay);
            MapScenePainter.SquareTopLeft(squareB, out float bx, out float by);
            int dx = (int)Math.Round(ax - bx), dy = (int)Math.Round(ay - by);
            for (int y = 0; y < a.Height; y++)
                for (int x = 0; x < a.Width; x++)
                {
                    if (a.Pixels[y * a.Width + x] == 0) continue;
                    for (int ny = Math.Max(0, y + dy - 1); ny <= Math.Min(b.Height - 1, y + dy + 1); ny++)
                        for (int nx = Math.Max(0, x + dx - 1); nx <= Math.Min(b.Width - 1, x + dx + 1); nx++)
                            if (b.Pixels[ny * b.Width + nx] != 0) return true;
                }
            return false;
        }

        /// <summary>The sprite family most of a roof is made of, such as "roof" or "red".</summary>
        private string RoofKind(IEnumerable<uint> tiles)
        {
            return tiles.Select(t => (int)(t & 0x0FFF)).Select(t => t < db.TileNames.Length ? BuildingGeometry.StylePrefix(db.TileNames[t]) ?? "" : "")
                .GroupBy(p => p).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? "";
        }

        /// <summary>The best house, leaving out a kind of roof that fewer than one in five houses of the style has.</summary>
        private House Best()
        {
            List<House> roofed = found.Where(h => h.Roof.Count > 0).ToList();
            List<House> usual = roofed.GroupBy(h => h.Kind).Where(g => g.Count() * 5 >= roofed.Count).SelectMany(g => g).ToList();
            return found.Where(h => usual.Count == 0 || usual.Contains(h)).OrderByDescending(h => h.Score).FirstOrDefault();
        }
    }
}
