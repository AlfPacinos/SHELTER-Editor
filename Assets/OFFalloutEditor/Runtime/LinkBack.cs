using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// "Make the way back" on one map: a matching ladder, stairs or exit grids beside the place where the player arrives,
    /// leading back beside the object they came from.
    /// </summary>
    public static class LinkBack
    {
        /// <summary>A free area smaller than this is a gap, not a room.</summary>
        private const int RoomSize = 30;
        /// <summary>Screen offset of one step in each direction 0 to 5.</summary>
        public static readonly Vector2Int[] Turns = { new Vector2Int(16, -12), new Vector2Int(32, 0), new Vector2Int(16, 12), new Vector2Int(-16, 12), new Vector2Int(-32, 0), new Vector2Int(-16, -12) };

        /// <summary>What the original maps put at the other end (0x02...... pids). The other way round counts too.</summary>
        private static readonly (int, int)[] Pairs = { (0x248, 0x8B), (0x8CA, 0x8C9), (0x15C, 0x164), (0x66D, 0x66E), (0x67C, 0x670), (0x78F, 0x790), (0x511, 0x512), (0x7BC, 0x7BD), (0x7BE, 0x7BF) };

        /// <summary>Steps between two hexes.</summary>
        public static int Steps(int a, int b)
        {
            MapScenePainter.HexCenter(a, out float ax, out float ay);
            MapScenePainter.HexCenter(b, out float bx, out float by);
            int x = Mathf.RoundToInt(Mathf.Abs(ax - bx) / 16f), y = Mathf.RoundToInt(Mathf.Abs(ay - by) / 12f);
            return Mathf.Max(y, (x + y) / 2);
        }

        /// <summary>All exit grids that touch this one, itself too.</summary>
        public static List<MapObject> Group(FalloutMap map, MapObject grid)
        {
            var at = map.Objects[grid.Elevation].Where(o => o.Tile >= 0 && PidUtil.IsExitGrid(o.Pid) && o.Data.Length >= 5).ToLookup(o => o.Tile);
            var seen = new HashSet<int> { grid.Tile };
            var queue = new Queue<int>(seen);
            while (queue.Count > 0)
                foreach (int n in HexLattice.Ring1(queue.Dequeue())) if (at.Contains(n) && seen.Add(n)) queue.Enqueue(n);
            return seen.SelectMany(t => at[t]).ToList();
        }

        /// <summary>Hexes nobody can stand on. Doors open, so they do not count.</summary>
        public static HashSet<int> Closed(FalloutMap map, int level, ProtoDatabase db)
        {
            HashSet<int> closed = CaveCheck.Blocked(map, level, db);
            foreach (MapObject o in map.Objects[level]) if (o.Tile >= 0 && BuildingTemplate.IsDoor(db, o.Pid)) closed.Remove(o.Tile);
            return closed;
        }

        private static HashSet<int> Grids(FalloutMap map, int level) { return new HashSet<int>(map.Objects[level].Where(o => o.Tile >= 0 && PidUtil.IsExitGrid(o.Pid)).Select(o => o.Tile)); }

        /// <summary>An object near the arrival that already leads back beside the start.</summary>
        public static MapObject Existing(FalloutMap map, List<MapObject> from, MapLink to, int own, ProtoDatabase db)
        {
            return map.Objects[to.Level].FirstOrDefault(o => o.Tile >= 0 && !from.Contains(o) && Steps(o.Tile, to.Hex) <= 10
                && MapLink.TryRead(o, db, map.Version, out MapLink l) && !l.Nowhere && l.Hex >= 0 && l.StaysOn(own) && l.Level == from[0].Elevation && from.Any(f => Steps(f.Tile, l.Hex) <= 10));
        }

        /// <summary>A ladder or stairs beside the arrival that lead nowhere yet and fit the other end.</summary>
        public static MapObject Unused(FalloutMap map, MapObject from, MapLink to, ProtoDatabase db)
        {
            MapLink.LinkKind kind = MapLink.KindOf(from.Pid, db);
            MapLink.LinkKind fits = kind == MapLink.LinkKind.LadderDown ? MapLink.LinkKind.LadderUp : kind == MapLink.LinkKind.LadderUp ? MapLink.LinkKind.LadderDown : kind;
            return map.Objects[to.Level].Where(o => o != from && o.Tile >= 0 && Steps(o.Tile, to.Hex) <= 5 && MapLink.TryRead(o, db, map.Version, out MapLink l) && l.Kind == fits && l.Nowhere)
                .OrderBy(o => Steps(o.Tile, to.Hex)).FirstOrDefault();
        }

        /// <summary>The ladder or stairs for the other end: a kind this map uses already, or the one the original maps put there.</summary>
        public static ProtoInfo Partner(FalloutMap map, MapObject from, ProtoDatabase db)
        {
            MapLink.LinkKind kind = MapLink.KindOf(from.Pid, db);
            int low = from.Pid & 0xFFFFFF;
            int pair = Pairs.Where(p => p.Item1 == low).Select(p => p.Item2).Concat(Pairs.Where(p => p.Item2 == low).Select(p => p.Item1)).FirstOrDefault();
            if (kind == MapLink.LinkKind.Stairs)
                return db.TryGet(0x02000000 | (pair != 0 ? pair : 0x164), out ProtoInfo stairs) && MapLink.KindOf(stairs.Pid, db) == kind ? stairs : db.TryGet(from.Pid, out stairs) ? stairs : null;
            MapLink.LinkKind other = kind == MapLink.LinkKind.LadderDown ? MapLink.LinkKind.LadderUp : MapLink.LinkKind.LadderDown;
            int used = map.AllTopLevelObjects().Where(o => MapLink.KindOf(o.Pid, db) == other).GroupBy(o => o.Pid).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
            foreach (int pid in new[] { used, 0x02000000 | pair, 0x02000000 | (other == MapLink.LinkKind.LadderUp ? 0x8B : 0x248) })
                if (MapLink.KindOf(pid, db) == other && db.TryGet(pid, out ProtoInfo p)) return p;
            return db.Catalog.FirstOrDefault(p => MapLink.KindOf(p.Pid, db) == other);
        }

        /// <summary>A free hex to arrive on beside the start: in front of a ladder, some steps from exit grids. -1 when there is none.</summary>
        public static int ArriveBeside(FalloutMap map, List<MapObject> from, ProtoDatabase db, out int turn)
        {
            turn = MapLink.UsualTurn;
            MapObject start = from[0];
            HashSet<int> closed = Closed(map, start.Elevation, db), grids = Grids(map, start.Elevation);
            if (PidUtil.IsExitGrid(start.Pid)) return ArriveInside(map, from, closed, grids, out turn);
            Vector2 front = Center(start.Tile) + (Vector2)Turns[2];
            var free = HexLattice.Disc(start.Tile, 6).Where(h => h != start.Tile && !closed.Contains(h) && !grids.Contains(h)).ToList();
            if (free.Count == 0) return -1;
            // Not a closed gap between walls or furniture.
            Dictionary<int, HashSet<int>> areas = Areas(free, closed);
            int enough = Mathf.Min(RoomSize, areas.Values.Max(a => a.Count));
            return free.Where(h => areas[h].Count >= enough).OrderByDescending(h => HasFloor(map, start.Elevation, h)).ThenBy(h => Steps(h, start.Tile)).ThenBy(h => (Center(h) - front).sqrMagnitude).First();
        }

        /// <summary>Exit grids have two sides, and behind them lies the edge of the map: picks the side with the player start, people and things.</summary>
        private static int ArriveInside(FalloutMap map, List<MapObject> from, HashSet<int> closed, HashSet<int> grids, out int turn)
        {
            turn = MapLink.UsualTurn;
            int level = from[0].Elevation;
            List<int> free = HexLattice.Disc(from[0].Tile, 8).Where(h => !closed.Contains(h) && grids.All(g => Steps(g, h) >= 3)).ToList();
            if (free.Count == 0) return -1;
            var things = map.Objects[level].Where(o => o.Tile >= 0 && (o.ObjectType == ObjectType.Critter || o.ObjectType == ObjectType.Item)).Select(o => o.Tile).ToList();
            if (map.EnteringElevation == level && map.EnteringTile >= 0) things.AddRange(Enumerable.Repeat(map.EnteringTile, 5));
            Dictionary<int, HashSet<int>> areas = Areas(free, closed);
            var known = areas.Values.Distinct().ToDictionary(a => a, a => things.Count(a.Contains));
            // The rock and the black round a map reach its corner; the inside does not.
            HashSet<int> inside = known.OrderByDescending(a => a.Value).ThenBy(a => a.Key.Contains(0) || a.Key.Contains(MapConstants.HexCount - 1)).ThenByDescending(a => a.Key.Count).First().Key;
            List<int> pull = known[inside] > 0 ? things.Where(inside.Contains).ToList() : inside.ToList();
            var middle = new Vector2(pull.Average(h => Center(h).x), pull.Average(h => Center(h).y));
            int best = free.Where(inside.Contains).OrderBy(h => Mathf.Abs(from.Min(f => Steps(h, f.Tile)) - 5)).ThenBy(h => (Center(h) - middle).sqrMagnitude).First();
            turn = TurnTo(Center(best) - Center(from.OrderBy(f => Steps(f.Tile, best)).First().Tile));
            return best;
        }

        /// <summary>For every hex, all hexes that can be walked to from it.</summary>
        private static Dictionary<int, HashSet<int>> Areas(List<int> hexes, HashSet<int> closed)
        {
            var areas = new Dictionary<int, HashSet<int>>();
            foreach (int h in hexes)
            {
                if (areas.ContainsKey(h)) continue;
                HashSet<int> area = CaveCheck.Walk(h, closed);
                foreach (int f in hexes) if (area.Contains(f)) areas[f] = area;
            }
            return areas;
        }

        public static Vector2 Center(int hex)
        {
            MapScenePainter.HexCenter(hex, out float x, out float y);
            return new Vector2(x, y);
        }

        public static bool HasFloor(FalloutMap map, int level, int hex)
        {
            uint id = map.Tiles[level][CaveBrush.SquareOf(hex)] & 0x0FFF;
            return id != 0 && id != MapConstants.NoTile;
        }

        private static int TurnTo(Vector2 way)
        {
            return Enumerable.Range(0, 6).OrderByDescending(t => Vector2.Dot(way.normalized, ((Vector2)Turns[t]).normalized)).First();
        }

        /// <summary>Hexes where the player appears on a level: the start of the map, and where its other connections arrive.</summary>
        public static HashSet<int> Arrivals(FalloutMap map, int level, int own, ProtoDatabase db)
        {
            var at = new HashSet<int>();
            if (map.EnteringElevation == level && map.EnteringTile >= 0) at.Add(map.EnteringTile);
            foreach (MapObject o in map.AllTopLevelObjects())
                if (MapLink.TryRead(o, db, map.Version, out MapLink l) && l.Hex >= 0 && l.Level == level && l.StaysOn(own)) at.Add(l.Hex);
            return at;
        }

        /// <summary>Where to put the ladder or stairs: beside the arrival, up and left of it as the original maps do, without closing it in. -1 for no room.</summary>
        public static int SpotFor(FalloutMap map, ProtoInfo proto, MapLink to, int own, ProtoDatabase db, GameArt art)
        {
            HashSet<int> closed = Closed(map, to.Level, db), taken = new HashSet<int>(map.Objects[to.Level].Select(o => o.Tile));
            List<int> keep = Arrivals(map, to.Level, own, db).Where(h => h != to.Hex && !closed.Contains(h)).ToList();
            bool standing = !closed.Contains(to.Hex);
            int room = CaveCheck.Walk(to.Hex, closed).Count;
            Vector2 wanted = Center(to.Hex) + (Vector2)(proto.Pid == 0x0200015C ? Turns[1] : Turns[5]);
            bool floor = HasFloor(map, to.Level, to.Hex);
            foreach (int h in HexLattice.Disc(to.Hex, 4).Where(h => !taken.Contains(h) && h != to.Hex && !closed.Contains(h) && (!floor || HasFloor(map, to.Level, h))).OrderBy(h => (Center(h) - wanted).sqrMagnitude))
            {
                var trial = new MapObject { Pid = proto.Pid, Fid = proto.Fid, Tile = h, Elevation = to.Level, Flags = ObjectLayouts.FlagsFromProto(proto.Flags, false) };
                var after = new HashSet<int>(closed);
                after.UnionWith(SceneryBlockers.Plan(map, trial, db, art));
                if ((trial.Flags & 0x10) == 0) after.Add(h);
                if (after.Contains(to.Hex) || keep.Any(k => k == h || after.Contains(k))) continue;
                if (!standing) return h;
                HashSet<int> walk = CaveCheck.Walk(to.Hex, after);
                // The player has to walk up to it, and must not be shut in by it.
                if (walk.Count >= room - 60 && walk.Count * 2 >= room && (walk.Contains(h) || HexLattice.Ring1(h).Any(walk.Contains))) return h;
            }
            return -1;
        }

        /// <summary>Hexes for exit grids behind the arrival: a short line across the way, about five steps away.</summary>
        public static List<int> GridLine(FalloutMap map, MapLink to, int own, ProtoDatabase db)
        {
            HashSet<int> walk = CaveCheck.Walk(to.Hex, Closed(map, to.Level, db));
            var taken = new HashSet<int>(map.Objects[to.Level].Where(o => !BuildingTemplate.IsBlocker(db, o.Pid) && (o.ObjectType != ObjectType.Scenery || (o.Flags & 0x10) == 0)).Select(o => o.Tile));
            // A player who appears on an exit grid leaves at once.
            taken.UnionWith(Arrivals(map, to.Level, own, db));
            var best = new List<int>();
            foreach (int around in new[] { 3, 2, 4, 1, 5, 0 })
                foreach (int far in new[] { 5, 4, 6, 3 })
                {
                    int turn = (to.Turn + around) % 6, mid = to.Hex;
                    for (int i = 0; i < far && mid >= 0; i++) mid = HexLattice.Step(mid, Turns[turn]);
                    if (mid < 0) continue;
                    int x = BuildingGeometry.Hx(mid), y = BuildingGeometry.Hy(mid);
                    bool alongRow = turn == 2 || turn == 5;
                    var line = Enumerable.Range(-2, 5).Select(i => (x: alongRow ? x + i : x, y: alongRow ? y : y + i)).Where(p => BuildingGeometry.Inside(p.x, p.y)).Select(p => BuildingGeometry.Tile(p.x, p.y))
                        .Where(h => walk.Contains(h) && !taken.Contains(h) && Steps(h, to.Hex) >= 2).ToList();
                    if (line.Count == 5) return line;
                    if (line.Count > best.Count) best = line;
                }
            return best;
        }
    }
}
