using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The stairs or ladders of a new floor. They stand as in the original houses: stairs along the back wall, ladders against it.</summary>
    public sealed partial class BuildingLevels
    {
        private const int StairsUp = 0x0200015C, StairsDown = 0x02000164, LadderUp = 0x0200008B, LadderDown = 0x02000248;
        /// <summary>The smallest room for stairs, with its walls.</summary>
        private const int StairsWidth = 13, StairsHeight = 11;

        private static readonly (int, int)[] StairsShadow = { (1, 1), (3, 1), (5, 1) };
        private static readonly (string Name, int X, int Y)[] Rails = { ("rl03000", -4, 1), ("rl11000", -4, 2), ("rl09000", -2, 2) };

        /// <summary>Hexes in front of a piece where the originals let the player arrive, the usual one first.</summary>
        private static readonly Dictionary<int, (int, int)[]> Fronts = new Dictionary<int, (int, int)[]>
        {
            [StairsUp] = new[] { (0, 2), (-1, 2), (-2, 1), (-2, 2) }, [StairsDown] = new[] { (0, 3), (-1, 4), (1, 3), (0, 4) },
            [LadderUp] = new[] { (0, 2), (0, 1), (-1, 2), (1, 2) }, [LadderDown] = new[] { (0, 2), (-2, 0), (0, -2), (2, 0) }
        };

        private sealed class Spot { public int Pid, Tile, Arrive; }

        private bool Connect(int x0, int y0, int w, int h, out string way)
        {
            var room = new HashSet<int>();
            for (int x = x0 + 1; x < x0 + w - 1; x++) for (int y = y0 + 1; y < y0 + h - 1; y++) room.Add(BuildingGeometry.Tile(x, y));
            way = "stairs";
            Spot here = null, there = null;
            if (w >= StairsWidth && h >= StairsHeight)
            {
                here = FindSpot(basement ? StairsDown : StairsUp, from, house.Room, -1);
                there = here == null ? null : FindSpot(basement ? StairsUp : StairsDown, Level, room, here.Tile);
            }
            if (here == null || there == null)
            {
                way = "ladders";
                here = FindSpot(basement ? LadderDown : LadderUp, from, house.Room, -1);
                there = here == null ? null : FindSpot(basement ? LadderUp : LadderDown, Level, room, here.Tile);
            }
            if (here == null || there == null) return false;
            Here = PlaceWay(here, from, there.Arrive, Level);
            There = PlaceWay(there, Level, here.Arrive, from);
            Arrival = there.Arrive;
            return true;
        }

        private MapObject PlaceWay(Spot spot, int e, int toHex, int toLevel)
        {
            db.TryGet(spot.Pid, out ProtoInfo proto);
            MapObject o = MapObjectFactory.CreateFromProto(map, proto, spot.Tile, e, 0, true);
            MapLink.LinkKind kind = MapLink.KindOf(o.Pid, db);
            var link = new MapLink { Kind = kind, HasMap = true, Map = MapLink.NumberHere(kind, own), Hex = toHex, Level = toLevel, Turn = MapLink.UsualTurn };
            link.Write(o, map.Version);
            map.Objects[e].Add(o);
            SceneryBlockers.AddFor(map, o, db, art);
            foreach (var (pid, tile) in Extras(spot.Pid, spot.Tile))
                if (db.TryGet(pid, out ProtoInfo extra)) map.Objects[e].Add(MapObjectFactory.CreateFromProto(map, extra, tile, e, 0, true));
            return o;
        }

        /// <summary>The shadow under stairs that go up, and the rail round stairs that go down.</summary>
        private IEnumerable<(int Pid, int Tile)> Extras(int pid, int tile)
        {
            int x = BuildingGeometry.Hx(tile), y = BuildingGeometry.Hy(tile);
            if (pid == StairsUp)
                foreach (var (dx, dy) in StairsShadow)
                {
                    int shadow = dx == 5 ? 0x020007A0 : 0x0200079F;
                    if (db.TryGet(shadow, out ProtoInfo p) && (p.Name ?? "").ToLowerInvariant().Contains("shadow"))
                        yield return (shadow, BuildingGeometry.Tile(x + dx, y + dy));
                }
            if (pid == StairsDown)
                foreach (var rail in Rails)
                    if (byArt.TryGetValue(rail.Name, out ProtoInfo p)) yield return (p.Pid, BuildingGeometry.Tile(x + rail.X, y + rail.Y));
        }

        /// <summary>A place for a piece in a room: free floor, the right wall behind it, and nobody shut in. Null when there is none.</summary>
        private Spot FindSpot(int pid, int e, HashSet<int> room, int near)
        {
            if (!db.TryGet(pid, out ProtoInfo proto) || MapLink.KindOf(pid, db) == MapLink.LinkKind.None) return null;
            HashSet<int> closed = LinkBack.Closed(map, e, db);
            // Rugs, stains and shadows lie flat: stairs may stand on them.
            var taken = new HashSet<int>(closed);
            taken.UnionWith(map.Objects[e].Where(o => o.Tile >= 0 && (o.ObjectType == ObjectType.Item || o.ObjectType == ObjectType.Critter
                || PidUtil.IsExitGrid(o.Pid) || MapLink.KindOf(o.Pid, db) != MapLink.LinkKind.None)).Select(o => o.Tile));
            var walls = new HashSet<int>(map.Objects[e].Where(o => o.ObjectType == ObjectType.Wall).Select(o => o.Tile));
            walls.ExceptWith(map.Objects[e].Where(o => BuildingTemplate.IsDoor(db, o.Pid)).Select(o => o.Tile));
            bool Wall(int x, int y) { return BuildingGeometry.Inside(x, y) && walls.Contains(BuildingGeometry.Tile(x, y)); }
            bool Free(int x, int y, int left, int right, int top, int bottom)
            {
                for (int i = left; i <= right; i++)
                    for (int j = top; j <= bottom; j++)
                    {
                        if (!BuildingGeometry.Inside(x + i, y + j)) return false;
                        int t = BuildingGeometry.Tile(x + i, y + j);
                        if (!room.Contains(t) || taken.Contains(t)) return false;
                    }
                return true;
            }
            bool Fits(int t, int loose)
            {
                int x = BuildingGeometry.Hx(t), y = BuildingGeometry.Hy(t);
                switch (pid)
                {
                    case StairsUp: return (x & 1) == 1 && Free(x, y, -1, 5, -1, 3) && Enumerable.Range(0, 6).All(i => Wall(x + i, y - 2));
                    case StairsDown: return (x & 1) == 1 && Free(x, y, -5, 1, 0, 4) && Enumerable.Range(-4, 6).All(i => Wall(x + i, y - 1))
                        && Enumerable.Range(1, 4).All(i => Wall(x + 2, y + i));
                    // Furniture often fills the back wall: then a narrow place there will do, and last any free floor.
                    case LadderUp:
                        if (loose == 0) return (x & 1) == 0 && Free(x, y, -1, 1, 0, 2) && Enumerable.Range(-1, 3).All(i => Wall(x + i, y - 1));
                        return loose == 1 ? Free(x, y, 0, 0, 0, 1) && Wall(x, y - 1) : Free(x, y, -1, 1, -1, 1);
                    default: return Free(x, y, -1, 1, -1, 1);
                }
            }
            int maxX = room.Max(BuildingGeometry.Hx), minY = room.Min(BuildingGeometry.Hy);
            // Ends in the back right corner, where the originals have them; a ladder comes out near the hole above it.
            int Order(int t)
            {
                bool ladder = pid == LadderUp || pid == LadderDown;
                if (ladder && near >= 0) return LinkBack.Steps(t, near);
                return (maxX - BuildingGeometry.Hx(t)) + 3 * (BuildingGeometry.Hy(t) - minY);
            }
            for (int loose = 0; loose <= (pid == LadderUp ? 2 : 0); loose++)
                foreach (int t in room.Where(t => Fits(t, loose)).OrderBy(Order).Take(40))
                {
                    Spot spot = Check(proto, e, t, room, closed);
                    if (spot != null) return spot;
                }
            return null;
        }

        private Spot Check(ProtoInfo proto, int e, int tile, HashSet<int> room, HashSet<int> closed)
        {
            int flags = ObjectLayouts.FlagsFromProto(proto.Flags, false);
            var trial = new MapObject { Pid = proto.Pid, Fid = proto.Fid, Tile = tile, Elevation = e, Flags = flags };
            var after = new HashSet<int>(closed);
            after.UnionWith(SceneryBlockers.Plan(map, trial, db, art));
            if ((trial.Flags & 0x10) == 0) after.Add(tile);
            foreach (var (pid, at) in Extras(proto.Pid, tile)) if (PidUtil.TypeOf(pid) == (int)ObjectType.Wall) after.Add(at);
            int x = BuildingGeometry.Hx(tile), y = BuildingGeometry.Hy(tile);
            foreach (var (dx, dy) in Fronts[proto.Pid])
            {
                if (!BuildingGeometry.Inside(x + dx, y + dy)) continue;
                int arrive = BuildingGeometry.Tile(x + dx, y + dy);
                if (!room.Contains(arrive) || after.Contains(arrive)) continue;
                HashSet<int> walk = CaveCheck.Walk(arrive, after);
                HashSet<int> before = CaveCheck.Walk(arrive, closed);
                // The player walks up to it in the open part of the room, and nothing else of it gets shut off.
                if (!HexLattice.Ring1(tile).Any(walk.Contains) || room.Count(walk.Contains) * 2 < room.Count(r => !after.Contains(r)) || before.Count(b => !after.Contains(b) && !walk.Contains(b)) > 8) continue;
                return new Spot { Pid = proto.Pid, Tile = tile, Arrive = arrive };
            }
            return null;
        }
    }
}
