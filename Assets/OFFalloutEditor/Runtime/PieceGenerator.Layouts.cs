using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class PieceGenerator
    {
        /// <summary>Families that have learned edges onto the ground: the patches and roads the game draws on it.</summary>
        private static List<string> PatchFamilies(PieceKit kit, string ground, string group)
        {
            HashSet<string> seen = kit.Families.TryGetValue(group, out var f) ? f : new HashSet<string>();
            return kit.Blend.TopPairs(80).Where(pg => pg.EndsWith("|" + ground) && !pg.StartsWith(ground + "|") && seen.Contains(pg.Split('|')[0])).Select(pg => pg.Split('|')[0]).Distinct().ToList();
        }

        private static IEnumerable<int> Blob(int cx, int cy, int radius, Random random)
        {
            for (int y = cy - radius; y <= cy + radius; y++)
                for (int x = cx - radius; x <= cx + radius; x++)
                {
                    double d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) + random.NextDouble() * 1.2;
                    if (d <= radius && x >= 1 && y >= 1 && x < 99 && y < 99) yield return y * 100 + x;
                }
        }

        private static void MarkSquares(IEnumerable<int> squares, HashSet<int> used)
        {
            foreach (int s in squares) foreach (int h in CaveBrush.HexesOfSquare(s)) used.Add(h);
        }

        private static string MakeDesert(FalloutMap map, PieceMapParameters p, PieceKit kit, Random random, string ground, int s0x, int s1x, int s0y, int s1y, HashSet<int> used)
        {
            List<string> patches = PatchFamilies(kit, ground, "DESERT");
            int blobs = 0;
            if (patches.Count > 0)
                for (int i = 0; i < 3 + p.Size * 2; i++)
                {
                    string f = patches[random.Next(Math.Min(3, patches.Count))];
                    kit.Blend.Paint(map, 0, Blob(random.Next(s0x + 3, s1x - 2), random.Next(s0y + 3, s1y - 2), random.Next(2, 5), random), f, 1, random);
                    blobs++;
                }
            // A track across the area, wandering a little.
            string road = patches.FirstOrDefault(f => f.Contains("road") || f.Contains("dirt") || f.Contains("trl")) ?? patches.FirstOrDefault();
            var track = new List<int>();
            if (road != null)
            {
                int y = random.Next(s0y + 4, s1y - 3);
                for (int x = s0x - 2; x <= s1x + 2; x++)
                {
                    if (random.Next(4) == 0) y = Math.Max(s0y + 2, Math.Min(s1y - 2, y + random.Next(-1, 2)));
                    track.Add(y * 100 + x); track.Add((y + 1) * 100 + x);
                }
                kit.Blend.Paint(map, 0, track, road, 1, random);
            }
            int ruins = PlaceRuins(map, kit, random, p.Density / 40, s0x, s1x, s0y, s1y, used);
            return blobs + " ground patches" + (road != null ? ", a " + road + " track" : "") + ", " + ruins + " ruin pieces";
        }

        private static string MakeRuins(FalloutMap map, PieceMapParameters p, PieceKit kit, Random random, string ground, int s0x, int s1x, int s0y, int s1y, HashSet<int> used)
        {
            string kind = kit.Blend.Streets.Kinds().FirstOrDefault();
            int streets = 0;
            if (kind != null)
            {
                int cy = Mid + random.Next(-4, 5), cx = Mid + random.Next(-4, 5);
                foreach (var (a, b) in new[] { (cy * 100 + s0x - 2, cy * 100 + s1x + 2), ((s0y - 2) * 100 + cx, (s1y + 2) * 100 + cx) })
                {
                    MarkSquares(kit.Blend.Streets.Squares(kind, a, b), used);
                    kit.Blend.Streets.Draw(map, 0, kind, a, b, random);
                    streets++;
                }
                // Broken road: patches of ground eat into the street.
                for (int i = 0; i < 4 + p.Size * 3; i++)
                {
                    bool along = random.Next(2) == 0;
                    int x = along ? random.Next(s0x, s1x) : cx + random.Next(-3, 4), y = along ? cy + random.Next(-3, 4) : random.Next(s0y, s1y);
                    kit.Blend.Paint(map, 0, Blob(x, y, random.Next(1, 3), random), ground, 1, random);
                }
            }
            int ruins = PlaceRuins(map, kit, random, 4 + p.Size * 3 + p.Density / 12, s0x, s1x, s0y, s1y, used);
            return streets + " broken streets, " + ruins + " ruin pieces";
        }

        private static int PlaceRuins(FalloutMap map, PieceKit kit, Random random, int count, int s0x, int s1x, int s0y, int s1y, HashSet<int> used)
        {
            if (kit.Ruins == null || kit.Ruins.Fragments.Count == 0 || count <= 0) return 0;
            HexBox(s0x + 3, s1x - 3, s0y + 3, s1y - 3, out int hx0, out int hx1, out int hy0, out int hy1);
            int placed = 0;
            for (int tries = 0; tries < count * 12 && placed < count; tries++)
            {
                var f = kit.Ruins.Fragments[random.Next(kit.Ruins.Fragments.Count)];
                int w = f.Hx1 - f.Hx0, h = f.Hy1 - f.Hy0;
                if (w >= hx1 - hx0 || h >= hy1 - hy0) continue;
                int hx = random.Next(hx0, hx1 - w), hy = random.Next(hy0, hy1 - h);
                hx -= hx & 1; hy -= hy & 1;
                var box = new List<int>();
                for (int y = hy - 2; y <= hy + h + 2; y++) for (int x = hx - 2; x <= hx + w + 2; x++) box.Add(BuildingGeometry.Tile(x, y));
                if (box.Any(used.Contains)) continue;
                kit.Ruins.Place(map, 0, f, hx, hy);
                foreach (int t in box) used.Add(t);
                placed++;
            }
            return placed;
        }

        private static string MakeTown(FalloutMap map, PieceMapParameters p, PieceKit kit, Random random, string ground, int s0x, int s1x, int s0y, int s1y, HashSet<int> used)
        {
            string kind = kit.Blend.Streets.Kinds().FirstOrDefault();
            var streetHexes = new HashSet<int>();
            int streets = 0;
            if (kind != null)
            {
                // A main street across and side streets every 18 to 24 squares.
                var lines = new List<(int, int)> { (Mid * 100 + s0x - 2, Mid * 100 + s1x + 2) };
                for (int x = s0x + random.Next(8, 14); x < s1x - 6; x += random.Next(18, 25)) lines.Add(((s0y - 2) * 100 + x, (s1y + 2) * 100 + x));
                foreach (var (a, b) in lines)
                {
                    var sq = kit.Blend.Streets.Squares(kind, a, b);
                    foreach (int s in sq) foreach (int h in CaveBrush.HexesOfSquare(s)) streetHexes.Add(h);
                    kit.Blend.Streets.Draw(map, 0, kind, a, b, random);
                    streets++;
                }
                foreach (int h in streetHexes) used.Add(h);
            }
            BuildingTemplate style = kit.Buildings.FirstOrDefault(b => b.Label == p.BuildingStyle) ?? kit.Buildings.FirstOrDefault();
            int houses = 0, doors = 0;
            if (style != null)
            {
                var nearStreet = new HashSet<int>();
                foreach (int t in streetHexes) for (int dy = -3; dy <= 3; dy++) for (int dx = -3; dx <= 3; dx++) nearStreet.Add(BuildingGeometry.Tile(BuildingGeometry.Hx(t) + dx, BuildingGeometry.Hy(t) + dy));
                HexBox(s0x + 2, s1x - 2, s0y + 2, s1y - 2, out int hx0, out int hx1, out int hy0, out int hy1);
                int want = 3 + p.Size * 3 + p.Density / 15;
                for (int tries = 0; tries < want * 80 && houses < want; tries++)
                {
                    int w = random.Next(BuildingTemplate.MinSize + 2, BuildingTemplate.MinSize + 10), h = random.Next(BuildingTemplate.MinSize + 2, BuildingTemplate.MinSize + 8);
                    int x0 = random.Next(hx0, Math.Max(hx0 + 1, hx1 - w)), y0 = random.Next(hy0, Math.Max(hy0 + 1, hy1 - h));
                    // The house may grow to fit its style: reserve the size it will really have.
                    style.Snap(x0, y0, x0 + w - 1, y0 + h - 1, out int sx, out int sy, out int sw, out int sh);
                    if (sx + sw + 2 > hx1 || sy + sh + 2 > hy1) continue;
                    var box = new List<int>();
                    for (int y = sy - 2; y <= sy + sh + 2; y++) for (int x = sx - 2; x <= sx + sw + 2; x++) box.Add(BuildingGeometry.Tile(x, y));
                    if (box.Any(used.Contains)) continue;
                    // Only lots beside a street get a house.
                    if (nearStreet.Count > 0 && !box.Any(nearStreet.Contains)) continue;
                    BuildingEdit edit = style.Stamp(map, 0, kit.Db, sx, sy, sx + sw - 1, sy + sh - 1);
                    if (!edit.Done) continue;
                    foreach (int t in box) used.Add(t);
                    houses++;
                    if (AddFrontDoor(map, kit, edit, streetHexes)) doors++;
                }
            }
            return streets + " streets, " + houses + " " + (style != null ? style.Label + " " : "") + "houses, " + doors + " doors";
        }

        /// <summary>A door in the middle of the wall that faces the nearest street.</summary>
        private static bool AddFrontDoor(FalloutMap map, PieceKit kit, BuildingEdit edit, HashSet<int> streetHexes)
        {
            var sides = new[]
            {
                BuildingGeometry.Tile(edit.X0 + edit.W / 2, edit.Y0), BuildingGeometry.Tile(edit.X0 + edit.W / 2, edit.Y0 + edit.H - 1),
                BuildingGeometry.Tile(edit.X0, edit.Y0 + edit.H / 2), BuildingGeometry.Tile(edit.X0 + edit.W - 1, edit.Y0 + edit.H / 2)
            };
            Func<int, int> distance = t => streetHexes.Count == 0 ? 0 : streetHexes.Min(s => Math.Abs(BuildingGeometry.Hx(s) - BuildingGeometry.Hx(t)) + Math.Abs(BuildingGeometry.Hy(s) - BuildingGeometry.Hy(t)));
            foreach (int tile in sides.OrderBy(distance))
            {
                BuildingEdit door = BuildingTemplates.AddOpening(map, 0, kit.Db, kit.Buildings, tile, true);
                if (door.Done) return true;
            }
            return false;
        }
    }
}
