using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Floor and roof of a merged building.</summary>
    public sealed partial class BuildingMerge
    {
        private int PaintFloor()
        {
            int painted = 0;
            for (int y = Y0 - 1; y < Y0 + H; y++)
                for (int x = X0; x < X0 + W; x++)
                {
                    if ((x & 1) != 0 || (y & 1) != 0 || !BuildingGeometry.Inside(x, y) || (y < Y0 && (x < X0 + 3 || Room(x, y)))) continue;
                    uint floor = style.FloorAt(x, y);
                    if (floor <= MapConstants.NoTile) continue;
                    int sq = BuildingGeometry.SquareOf(x, y);
                    map.Tiles[elevation][sq] = (map.Tiles[elevation][sq] & 0xFFFF0000u) | floor;
                    painted++;
                }
            return painted;
        }

        /// <summary>
        /// One roof over the whole outline when the standing building has the same kind. Over another kind of roof, or none,
        /// the new roof only covers the new box and its edges give way to the standing roof.
        /// </summary>
        private int PaintRoof()
        {
            if (style.Roof.Count == 0) return 0;
            var own = new HashSet<uint>(style.Roof.Values.Select(v => v & 0x0FFFu));
            uint[] tiles = map.Tiles[elevation];
            uint RoofOf(int x, int y) { return (tiles[BuildingGeometry.SquareOf(x, y)] >> 16) & 0x0FFFu; }
            var old = oldInside.Where(p => (p.Item1 & 1) == 0 && (p.Item2 & 1) == 0).Select(p => RoofOf(p.Item1, p.Item2)).ToList();
            bool same = old.Count > 0 && old.Count(own.Contains) * 10 >= old.Count * 9;
            var closed = new HashSet<(int, int)>();
            foreach (var (x, y) in same ? UnderOneRoof() : newInside)
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) closed.Add((x + dx, y + dy));
            // The eaves never touch the roof of a house next door.
            var next = new HashSet<(int, int)>(others.SelectMany(c => c).Where(c => !closed.Contains(c)).SelectMany(c => Enumerable.Range(0, 25).Select(i => (c.Item1 + i % 5 - 2, c.Item2 + i / 5 - 2))).Where(c => !closed.Contains(c)));
            int m = BuildingTemplate.RoofMargin, painted = 0;
            int x0 = closed.Min(c => c.Item1) - m, x1 = closed.Max(c => c.Item1) + m, y0 = closed.Min(c => c.Item2) - m, y1 = closed.Max(c => c.Item2) + m;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    if ((x & 1) != 0 || (y & 1) != 0 || !BuildingGeometry.Inside(x, y) || next.Contains((x, y)) || !Nearest(closed, x, y, m, out int nx, out int ny)) continue;
                    int left = nx, right = nx, top = ny, bottom = ny;
                    while (closed.Contains((left - 1, ny))) left--;
                    while (closed.Contains((right + 1, ny))) right++;
                    while (closed.Contains((nx, top - 1))) top--;
                    while (closed.Contains((nx, bottom + 1))) bottom++;
                    uint roof = style.RoofFor(nx - left, right - left + 1, x - nx, ny - top, bottom - top + 1, y - ny);
                    uint now = RoofOf(x, y);
                    if (same)
                    {
                        if (roof == 0 && !own.Contains(now)) continue;
                    }
                    else
                    {
                        bool edge = x != nx || y != ny || nx - left < BuildingTemplate.Corner || right - nx < BuildingTemplate.Corner || ny - top < BuildingTemplate.Corner || bottom - ny < BuildingTemplate.Corner;
                        if (roof == 0 || (edge && now > MapConstants.NoTile)) continue;
                    }
                    int sq = BuildingGeometry.SquareOf(x, y);
                    tiles[sq] = (tiles[sq] & 0xFFFFu) | ((roof == 0 ? (uint)MapConstants.NoTile : roof) << 16);
                    painted++;
                }
            return painted;
        }

        /// <summary>The merged area and the rooms beside it whose roof runs on over the wall between. A house next door has roof edges there.</summary>
        private HashSet<(int, int)> UnderOneRoof()
        {
            var all = new HashSet<(int, int)>(oldInside.Concat(newInside));
            var middle = new HashSet<uint>();
            foreach (var r in style.Roof)
            {
                int first = BuildingGeometry.HexesOf(r.Key)[0], x = BuildingGeometry.Hx(first) - style.X0, y = BuildingGeometry.Hy(first) - style.Y0;
                if (x >= BuildingTemplate.Corner && y >= BuildingTemplate.Corner && x < style.W - BuildingTemplate.Corner && y < style.H - BuildingTemplate.Corner) middle.Add(r.Value & 0x0FFFu);
            }
            var left = others.ToList();
            while (true)
            {
                int at = left.FindIndex(room =>
                {
                    int walls = 0, plain = 0;
                    foreach (var (x, y) in room)
                        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        {
                            if (!Before(x + dx, y + dy) || !all.Contains((x + 2 * dx, y + 2 * dy))) continue;
                            walls++;
                            if (middle.Contains((map.Tiles[elevation][BuildingGeometry.SquareOf(x + dx, y + dy)] >> 16) & 0x0FFFu)) plain++;
                        }
                    return walls > 0 && plain * 2 >= walls;
                });
                if (at < 0) return all;
                all.UnionWith(left[at]);
                left.RemoveAt(at);
            }
        }

        /// <summary>The hex of the building nearest to a hex, no further than the eaves reach.</summary>
        private static bool Nearest(HashSet<(int, int)> closed, int x, int y, int reach, out int nx, out int ny)
        {
            nx = x; ny = y;
            if (closed.Contains((x, y))) return true;
            int best = int.MaxValue;
            for (int dy = -reach; dy <= reach; dy++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int far = dx * dx + dy * dy;
                    if (far < best && closed.Contains((x + dx, y + dy))) { best = far; nx = x + dx; ny = y + dy; }
                }
            return best < int.MaxValue;
        }
    }
}
