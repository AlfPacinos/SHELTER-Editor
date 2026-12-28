using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The house under a hex: its box from wall line to wall line, the room that was clicked, and its style.</summary>
    public sealed class BuildingFootprint
    {
        public int X0, Y0, W, H;
        public int X1 { get { return X0 + W - 1; } }
        public int Y1 { get { return Y0 + H - 1; } }
        /// <summary>The floor hexes of the room that was clicked.</summary>
        public HashSet<int> Room = new HashSet<int>();
        public BuildingTemplate Style;
        /// <summary>Why there is no house here; null when there is one.</summary>
        public string Problem;

        /// <summary>A doorway without a door is at most this wide.</summary>
        private const int Gap = 5;

        private static BuildingFootprint No(string why) { return new BuildingFootprint { Problem = why }; }

        public static BuildingFootprint Find(FalloutMap map, int e, ProtoDatabase db, IList<BuildingTemplate> styles, int tile)
        {
            if (map == null || db == null || tile < 0 || !map.HasElevation(e)) return No("Click inside a house.");
            var walls = new BuildingTemplates.WallMap(map, e, db);
            if (walls.At.Count == 0) return No("There is no house on this level. Draw one with the tool Building first.");
            var blocked = new HashSet<int>(walls.At.Keys.Select(k => BuildingGeometry.Tile(k.Item1, k.Item2)));
            bool onWall = blocked.Contains(tile);
            bool[] inside = BuildingTemplates.InsideMask(map, e, blocked);
            if (onWall) tile = HexLattice.Disc(tile, 2).Where(t => inside[t]).DefaultIfEmpty(tile).First();
            if (!inside[tile])
            {
                blocked.UnionWith(Doorways(walls));
                inside = BuildingTemplates.InsideMask(map, e, blocked);
                if (!inside[tile]) return No("That is not inside a closed house. Click the floor of a house. A gap in its walls has to be closed first, with a wall or a door.");
            }
            List<BuildingTemplate> known = (styles ?? new BuildingTemplate[0]).Where(s => !s.IsTent && s.Kit != null).ToList();
            if (known.Count == 0) return No("There are no house styles to build with.");
            List<BuildingKit> kits = BuildingAreas.Kits(known, known[0]);
            bool IsRoom(List<int> area) { return area.Count <= MostHexes && BuildingAreas.IsBuilding(area, walls, kits, db); }
            HashSet<int> room = Flood(tile, inside);
            HashSet<int> house = House(room, inside, blocked, IsRoom);
            int minX = house.Min(BuildingGeometry.Hx), maxX = house.Max(BuildingGeometry.Hx);
            int minY = house.Min(BuildingGeometry.Hy), maxY = house.Max(BuildingGeometry.Hy);
            const int most = BuildingTemplates.MaxSize + 10;
            if (maxX - minX > most || maxY - minY > most) return No("That is not a house, or it is too large.");
            var found = new BuildingFootprint { Room = room, Style = StyleOf(house, walls, known) };
            if (found.Style == null) return No("The walls here are not from a house style. Tents, caves and ruins cannot get another floor.");
            if (!IsRoom(room.ToList())) return No("Most of the walls here do not belong to a house.");
            Largest(house, minX, minY, maxX, maxY, found);
            if (found.W < BuildingTemplate.MinSize || found.H < BuildingTemplate.MinSize)
                return No("This house is too small. It needs " + BuildingTemplate.MinSize + " x " + BuildingTemplate.MinSize + " hexes with its walls.");
            return found;
        }

        /// <summary>The hexes between two walls of a row or column that stand close together: doorways without a door.</summary>
        private static IEnumerable<int> Doorways(BuildingTemplates.WallMap walls)
        {
            foreach (var (x, y) in walls.At.Keys)
                foreach (var (dx, dy) in new[] { (1, 0), (0, 1) })
                    for (int far = 2; far <= Gap; far++)
                    {
                        if (!walls.At.ContainsKey((x + dx * far, y + dy * far))) continue;
                        for (int i = 1; i < far; i++) yield return BuildingGeometry.Tile(x + dx * i, y + dy * i);
                        break;
                    }
        }

        private const int MostHexes = 4000;

        private static IEnumerable<int> Around(int t, bool corners)
        {
            int x = BuildingGeometry.Hx(t), y = BuildingGeometry.Hy(t);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if ((dx != 0 || dy != 0) && (corners || dx == 0 || dy == 0) && BuildingGeometry.Inside(x + dx, y + dy))
                        yield return BuildingGeometry.Tile(x + dx, y + dy);
        }

        private static HashSet<int> Flood(int start, bool[] inside)
        {
            var seen = new HashSet<int> { start };
            var queue = new Queue<int>(seen);
            while (queue.Count > 0)
                foreach (int n in Around(queue.Dequeue(), false)) if (inside[n] && seen.Add(n)) queue.Enqueue(n);
            return seen;
        }

        /// <summary>A room, its walls, and the rooms behind them. A walled yard or a valley round the house is not one of its rooms.</summary>
        private static HashSet<int> House(HashSet<int> room, bool[] inside, HashSet<int> walls, Func<List<int>, bool> isRoom)
        {
            var house = new HashSet<int>(room);
            var looked = new HashSet<int>(room);
            var rooms = new Queue<HashSet<int>>(new[] { room });
            while (rooms.Count > 0)
            {
                var edge = new HashSet<int>(rooms.Dequeue().SelectMany(t => Around(t, true)).Where(walls.Contains));
                house.UnionWith(edge);
                foreach (int t in edge.SelectMany(w => Around(w, true)).Where(t => inside[t]).ToList())
                {
                    if (looked.Contains(t)) continue;
                    HashSet<int> next = Flood(t, inside);
                    looked.UnionWith(next);
                    if (!isRoom(next.ToList())) continue;
                    house.UnionWith(next);
                    rooms.Enqueue(next);
                }
            }
            return house;
        }

        private static BuildingTemplate StyleOf(HashSet<int> house, BuildingTemplates.WallMap walls, List<BuildingTemplate> styles)
        {
            List<int> pids = walls.At.Where(w => house.Contains(BuildingGeometry.Tile(w.Key.Item1, w.Key.Item2))).SelectMany(w => w.Value)
                .Where(o => o.ObjectType == ObjectType.Wall && !BuildingTemplate.IsHiddenWall(o.Pid)).Select(o => o.Pid).ToList();
            if (pids.Count == 0 || styles.Count == 0) return null;
            var best = styles.Select(s => (Style: s, Count: pids.Count(p => s.Kit.Owns(p) || s.Inner.Kit.Owns(p)), Drawn: pids.Count(s.Kit.Draws)))
                .OrderByDescending(s => s.Count).ThenByDescending(s => s.Drawn).ThenBy(s => s.Style.Kit.IsOwn).First();
            return best.Count * 2 >= pids.Count ? best.Style : null;
        }

        /// <summary>The largest box that fits in the house. Joined houses are no box, so a wing may stay without the new floor.</summary>
        private static void Largest(HashSet<int> house, int minX, int minY, int maxX, int maxY, BuildingFootprint into)
        {
            var depth = new int[maxX - minX + 1];
            int best = 0;
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = 0; x < depth.Length; x++) depth[x] = house.Contains(BuildingGeometry.Tile(minX + x, y)) ? depth[x] + 1 : 0;
                for (int left = 0; left < depth.Length; left++)
                {
                    int low = int.MaxValue;
                    for (int right = left; right < depth.Length && depth[right] > 0; right++)
                    {
                        low = Math.Min(low, depth[right]);
                        int size = low * (right - left + 1);
                        if (size <= best) continue;
                        best = size;
                        into.X0 = minX + left; into.W = right - left + 1; into.Y0 = y - low + 1; into.H = low;
                    }
                }
            }
        }

        /// <summary>The wall line of the box, for the outline under the mouse.</summary>
        public List<int> Outline()
        {
            var line = new List<int>();
            for (int x = X0; x <= X1; x++) { line.Add(BuildingGeometry.Tile(x, Y0)); line.Add(BuildingGeometry.Tile(x, Y1)); }
            for (int y = Y0 + 1; y < Y1; y++) { line.Add(BuildingGeometry.Tile(X0, y)); line.Add(BuildingGeometry.Tile(X1, y)); }
            return line;
        }
    }
}
