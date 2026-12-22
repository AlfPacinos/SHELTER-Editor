using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Houses drawn before 0.6.7.3 have no floor under their back wall, so a strip of bare ground shows inside. Finds those strips
    /// and the floor that belongs there.
    /// </summary>
    public sealed class BackFloors
    {
        private const int DoorGap = 12;
        /// <summary>Squares to fill, by house: the square and its floor tile.</summary>
        public readonly List<Dictionary<int, uint>> Houses = new List<Dictionary<int, uint>>();
        /// <summary>A hex of each house, to show it.</summary>
        public readonly List<int> Spots = new List<int>();

        public static List<BuildingKit> Kits(ProtoDatabase db, GameArt art)
        {
            Dictionary<string, ProtoInfo> byArt = BuildingKit.IndexArt(db, art);
            return BuildingKits.All().Where(k => k.Resolve(byArt)).ToList();
        }

        public static BackFloors Find(FalloutMap map, int e, ProtoDatabase db, IList<BuildingKit> kits)
        {
            var result = new BackFloors();
            var walls = new BuildingTemplates.WallMap(map, e, db);
            var solid = new HashSet<int>(walls.At.Keys.Select(c => BuildingGeometry.Tile(c.Item1, c.Item2)));
            if (solid.Count == 0) return result;
            solid.UnionWith(map.Objects[e].Where(o => o != null && o.Tile >= 0 && BuildingTemplate.IsBlocker(db, o.Pid)).Select(o => o.Tile));
            bool[] inside = BuildingTemplates.InsideMask(map, e, solid);
            uint Floor(int x, int y) { return map.Tiles[e][BuildingGeometry.SquareOf(x, y)] & 0x0FFFu; }
            bool In(int x, int y) { return BuildingGeometry.Inside(x, y) && inside[BuildingGeometry.Tile(x, y)]; }
            foreach (List<int> room in BuildingTemplates.Components(inside, 9, 6000))
            {
                if (!Repeats(room, map.Tiles[e], out uint[] floor) || !BuildingAreas.IsBuilding(room, walls, kits, db)) continue;
                var fill = new Dictionary<int, uint>();
                int spot = -1;
                var rows = new Dictionary<int, SortedSet<int>>();
                foreach (int h in room)
                {
                    int x = BuildingGeometry.Hx(h), y = BuildingGeometry.Hy(h) - 1;
                    if ((x & 1) != 0 || (y & 1) == 0 || !BuildingGeometry.Inside(x, y) || !solid.Contains(BuildingGeometry.Tile(x, y)) || In(x, y - 1) || !In(x - 1, y + 1) || !In(x - 2, y + 1)) continue;
                    if (!rows.TryGetValue(y, out SortedSet<int> row)) rows[y] = row = new SortedSet<int>();
                    row.Add(x);
                }
                foreach (var r in rows)
                {
                    int last = r.Value.Min;
                    foreach (int to in r.Value)
                    {
                        // The frame of a door leaves a gap in the wall.
                        for (int x = to - last <= DoorGap ? last : to; x <= to; x += 2)
                        {
                            if (floor.Contains(Floor(x, r.Key)) || In(x, r.Key - 1)) continue;
                            fill[BuildingGeometry.SquareOf(x, r.Key)] = floor[Place(x, r.Key)];
                            spot = BuildingGeometry.Tile(x, r.Key + 1);
                        }
                        last = to;
                    }
                }
                if (fill.Count == 0) continue;
                result.Houses.Add(fill);
                result.Spots.Add(spot);
            }
            return result;
        }

        private static int Place(int x, int y) { return ((x >> 1) & 1) + 2 * ((y >> 1) & 1); }

        /// <summary>The editor lays one block of 2 x 2 tiles over the whole room. A floor laid by hand is left alone.</summary>
        private static bool Repeats(List<int> room, uint[] tiles, out uint[] floor)
        {
            floor = new uint[4];
            foreach (int h in room)
            {
                int x = BuildingGeometry.Hx(h), y = BuildingGeometry.Hy(h), at = Place(x, y);
                uint tile = tiles[BuildingGeometry.SquareOf(x, y)] & 0x0FFFu;
                if (tile <= MapConstants.NoTile || (floor[at] != 0 && floor[at] != tile)) return false;
                floor[at] = tile;
            }
            return floor.All(f => f != 0);
        }

        public int Fill(FalloutMap map, int e)
        {
            foreach (var f in Houses.SelectMany(h => h)) map.Tiles[e][f.Key] = (map.Tiles[e][f.Key] & 0xFFFF0000u) | f.Value;
            return Houses.Count;
        }
    }
}
