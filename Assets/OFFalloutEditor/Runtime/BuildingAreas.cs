using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Tells the inside of a building from other closed ground: a cave, a valley between cliffs, or a map closed by blockers.</summary>
    internal static class BuildingAreas
    {
        private const int Reach = 3;

        /// <summary>True when most of the outer edge of the area is wall of a building style.</summary>
        public static bool IsBuilding(IEnumerable<int> area, BuildingTemplates.WallMap walls, IList<BuildingKit> kits, ProtoDatabase db)
        {
            var rows = new Dictionary<int, (int min, int max)>();
            var columns = new Dictionary<int, (int min, int max)>();
            void Grow(Dictionary<int, (int min, int max)> d, int key, int v) { d[key] = d.TryGetValue(key, out var r) ? (System.Math.Min(r.min, v), System.Math.Max(r.max, v)) : (v, v); }
            foreach (int t in area)
            {
                int x = BuildingGeometry.Hx(t), y = BuildingGeometry.Hy(t);
                Grow(rows, y, x);
                Grow(columns, x, y);
            }
            int ours = 0, others = 0;
            void Look(int x, int y, int dx, int dy)
            {
                bool hidden = false;
                for (int d = 1; d <= Reach; d++)
                {
                    int ax = x + dx * d, ay = y + dy * d;
                    if (walls.Any(ax, ay, p => kits.Any(k => k.Owns(p)) || BuildingTemplate.IsDoor(db, p))) { ours++; return; }
                    if (walls.Any(ax, ay, p => !BuildingTemplate.IsHiddenWall(p))) break;
                    hidden |= walls.At.ContainsKey((ax, ay));
                }
                // The hidden wall under a tall corner says nothing.
                if (!hidden) others++;
            }
            foreach (var r in rows) { Look(r.Value.min, r.Key, -1, 0); Look(r.Value.max, r.Key, 1, 0); }
            foreach (var c in columns) { Look(c.Key, c.Value.min, 0, -1); Look(c.Key, c.Value.max, 0, 1); }
            return ours > others;
        }

        /// <summary>Every wall set that can stand on the map: all styles, their indoor walls, and the style in use.</summary>
        public static List<BuildingKit> Kits(IEnumerable<BuildingTemplate> styles, BuildingTemplate style)
        {
            return BuildingTemplates.WithRooms(new[] { style }.Concat(styles ?? new BuildingTemplate[0])).Select(s => s.Kit).Distinct().ToList();
        }
    }
}
