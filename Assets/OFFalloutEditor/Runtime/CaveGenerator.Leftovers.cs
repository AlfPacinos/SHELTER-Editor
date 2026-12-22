using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Floor that peeps out in slivers between or below the pictures of the front cliffs.</summary>
    public static partial class CaveGenerator
    {
        /// <summary>Narrower or lower than this, in pixels, a visible patch of floor is a leftover.</summary>
        private const int SliverWidth = 46, SliverHeight = 16;

        /// <summary>
        /// The squares of which only slivers can be seen: they get rock top, as the cliff pictures beside them show. Squares
        /// that are covered altogether stay floor: the game draws the walls see-through round the player.
        /// </summary>
        private static List<int> Slivers(Kit kit, HashSet<int> squares, List<CaveLine.Step> rows)
        {
            var found = new List<int>();
            if (kit.Art == null || rows.Count == 0) return found;
            var near = new HashSet<int>();
            foreach (CaveLine.Step r in rows)
            {
                int s = CaveBrush.SquareOf(r.Tile);
                for (int dy = -4; dy <= 4; dy++) for (int dx = -4; dx <= 4; dx++) if (s % 100 + dx >= 0 && s % 100 + dx < 100 && squares.Contains(s + dy * 100 + dx)) near.Add(s + dy * 100 + dx);
            }
            const int W = 8040, H = 3760, Up = 1240; // The map starts at -1188 on the screen.
            var floor = new bool[W * H];
            var owner = new List<(int s, int x, int y)>();
            foreach (int s in squares)
            {
                // The middle of the square on the screen, from its four hexes; a tile is a slanted 80 x 36 shape.
                float mx = 0, my = 0;
                foreach (int h in CaveBrush.HexesOfSquare(s)) { MapScenePainter.HexCenter(h, out float x, out float y); mx += x / 4; my += (y + Up) / 4; }
                if (near.Contains(s)) owner.Add((s, (int)mx, (int)my));
                Diamond((int)mx, (int)my, (x, y) => floor[y * W + x] = true);
            }
            foreach (CaveLine.Step r in rows)
            {
                MapObject o = kit.Line.Pieces[r.Kind];
                FrmFrame f = kit.Art.GetObjectFrame(o.Fid, o.Rotation, 0);
                if (f == null || f.Pixels == null) continue;
                MapScenePainter.HexCenter(r.Tile, out float cx, out float cy);
                int left = (int)(cx + f.ArtOffsetX + f.OffsetX - f.Width * 0.5f), top = (int)(cy + Up + f.ArtOffsetY + f.OffsetY - f.Height + 1f);
                for (int y = Math.Max(0, -top); y < f.Height && top + y < H; y++)
                    for (int x = Math.Max(0, -left); x < f.Width && left + x < W; x++)
                        if (f.Pixels[y * f.Width + x] != 0) floor[(top + y) * W + left + x] = false;
            }
            bool Wide(int x, int y)
            {
                int n = 1;
                for (int i = x - 1; i >= 0 && n < SliverWidth && floor[y * W + i]; i--) n++;
                for (int i = x + 1; i < W && n < SliverWidth && floor[y * W + i]; i++) n++;
                if (n < SliverWidth) return false;
                n = 1;
                for (int i = y - 1; i >= 0 && n < SliverHeight && floor[i * W + x]; i--) n++;
                for (int i = y + 1; i < H && n < SliverHeight && floor[i * W + x]; i++) n++;
                return n >= SliverHeight;
            }
            foreach (var (s, mx, my) in owner)
            {
                int seen = 0, solid = 0;
                Diamond(mx, my, (x, y) =>
                {
                    if ((x + y * 3) % 5 != 0 || !floor[y * W + x]) return;
                    seen++;
                    if (Wide(x, y)) solid++;
                });
                if (seen > 0 && solid * 4 < seen) found.Add(s);
            }
            return found;

            void Diamond(int mx, int my, Action<int, int> at)
            {
                // Edges of the shape: one square further along a row is (48, -12) on the screen, along a column (32, 24).
                for (int y = -18; y <= 18; y++)
                    for (int x = -40; x <= 40; x++)
                    {
                        float a = (24f * x - 32f * y) / 1536f, b = (12f * x + 48f * y) / 1536f;
                        if (Math.Abs(a) <= 0.5f && Math.Abs(b) <= 0.5f && mx + x >= 0 && my + y >= 0 && mx + x < W && my + y < H) at(mx + x, my + y);
                    }
            }
        }

        /// <summary>Dark rock tops whose surroundings (5 x 5 squares) are not open in the same places as in the original would cover floor: they go.</summary>
        private static int RemoveMisfitDark(FalloutMap map, Kit kit, List<(MapObject o, int source, int from, int to)> dark, HashSet<int> open)
        {
            int removed = 0;
            foreach (var d in dark)
            {
                bool fits = true;
                for (int dy = -2; dy <= 2 && fits; dy++)
                    for (int dx = -2; dx <= 2 && fits; dx++)
                    {
                        int fx = d.from % 100 + dx, fy = d.from / 100 + dy, tx = d.to % 100 + dx, ty = d.to / 100 + dy;
                        if (tx < 0 || ty < 0 || tx >= 100 || ty >= 100) continue;
                        bool was = fx >= 0 && fy >= 0 && fx < 100 && fy < 100 && kit.Sample.TryGetValue((d.source, fy * 100 + fx), out int i) && (kit.Style.Samples[i].Key & 256) == 0;
                        fits = was == open.Contains(ty * 100 + tx);
                    }
                if (!fits) { map.RemoveObject(d.o); removed++; }
            }
            return removed;
        }
    }
}
