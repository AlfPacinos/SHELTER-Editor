using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Builds an encounter map from a plan: frame, ground with its grass, forest, small things and lots.</summary>
    public static class EncounterBuilder
    {
        /// <summary>Hexes around the player's start without trees and stones, so the party has room.</summary>
        private const int StartRoom = 5, OtherRoom = 3, Tries = 12;

        public static FalloutMap Build(EncounterKit kit, EncounterPlan plan, string name, out string report)
        {
            EncounterKit.Backdrop back = plan.Backdrop;
            FalloutMap map = FalloutMapIO.ReadBytes(back.Bytes, kit.Db.SubtypeOf);
            map.Name = name;
            map.MapIndex = 0;
            Strip(map, back);
            int e = back.Level;
            map.EnteringTile = plan.Start;
            var random = new Random(plan.Seed);
            uint[] dark = (uint[])map.Tiles[e].Clone();

            var taken = new HashSet<int>(back.Solid);
            foreach (EncounterPlan.Spot spot in plan.Lots.Concat(plan.Small)) foreach (int s in spot.Squares()) taken.UnionWith(BuildingGeometry.HexesOf(s));
            foreach (EncounterPlan.Person p in plan.People) taken.UnionWith(HexLattice.Disc(p.Tile, 1));
            var ids = new HashSet<int>(map.Objects[e].Select(o => o.Id));
            int next = ids.Count == 0 ? 1 : ids.Max() + 1;
            // Some maps of the game use a number twice.
            ids.Clear();
            foreach (MapObject o in map.Objects[e]) if (!ids.Add(o.Id)) o.Id = next++;
            ProtoInfo stop = SceneryBlockers.SeeThroughProto(kit.Db);
            foreach (int h in back.Gaps)
            {
                if (stop == null) break;
                MapObject o = MapObjectFactory.CreateFromProto(map, stop, h, e, 0, false);
                o.Id = next++;
                map.Objects[e].Add(o);
            }
            void Copy(MapObject from, int tile)
            {
                MapObject o = from.Clone();
                o.Tile = tile; o.Elevation = e; o.Id = next++; o.Sid = o.ScriptIndex = -1;
                map.Objects[e].Add(o);
            }

            // Streets and sidewalks stay clear of grass.
            foreach (var street in plan.Streets) foreach (int s in kit.Streets.Squares(street.kind, street.from, street.to)) taken.UnionWith(BuildingGeometry.HexesOf(s));
            int grass = LayGround(kit, plan, map, taken, random, Copy);
            foreach (var street in plan.Streets) kit.Streets.Draw(map, e, street.kind, street.from, street.to, random);
            foreach (int s in back.Dark) map.Tiles[e][s] = plan.Streets.Count == 0 ? map.Tiles[e][s] : dark[s];
            int trees = PlantWoods(kit, plan, taken, random, Copy);
            foreach (EncounterPlan.Spot spot in plan.Small.Concat(plan.Lots)) Put(kit, map, e, spot.Lot, spot.X, spot.Y);
            int people = PutPeople(kit, plan, map, e);
            report = back.Terrain + " encounter with the frame of " + back.Map + ": " + plan.Lots.Count + " lots, " + plan.Small.Count + " small things, " + trees + " trees, " + grass + " grass and stones" + (people > 0 ? ", " + people + " people" : "") + ".";
            return map;
        }

        /// <summary>People stand where they were put, or beside it when a lot came to stand there.</summary>
        private static int PutPeople(EncounterKit kit, EncounterPlan plan, FalloutMap map, int e)
        {
            if (plan.People.Count == 0) return 0;
            HashSet<int> blocked = CaveCheck.Blocked(map, e, kit.Db);
            int count = 0;
            foreach (EncounterPlan.Person p in plan.People)
            {
                int tile = Enumerable.Range(0, 5).SelectMany(r => HexLattice.Disc(p.Tile, r)).Where(h => plan.Backdrop.Open.Contains(h) && !blocked.Contains(h) && h != plan.Start).DefaultIfEmpty(-1).First();
                if (tile < 0 || p.Foe.Put(map, kit.Db, e, tile, p.Rotation >= 0 ? p.Rotation : EncounterFoe.Facing(tile, plan.Start), kit.HasPicture) == null) continue;
                blocked.Add(tile);
                count++;
            }
            return count;
        }

        /// <summary>Puts one lot down with its middle on a square.</summary>
        public static void Put(EncounterKit kit, FalloutMap map, int e, EncounterKit.Lot lot, int x, int y)
        {
            int middle = BuildingGeometry.HexesOf(y * 100 + x)[0];
            if (lot.Ruin != null) { kit.Pieces.Place(map, e, lot.Ruin, RuinFragments.MoveTo(lot.Ruin, middle)); return; }
            lot.Clip.Paste(map, e, lot.Clip.StepTo(middle));
        }

        internal static void Strip(FalloutMap map, EncounterKit.Backdrop back)
        {
            for (int e = 0; e < MapConstants.ElevationCount; e++) if (e != back.Level && map.HasElevation(e)) map.RemoveElevation(e);
            List<MapObject> all = map.Objects[back.Level];
            List<MapObject> stay = Enumerable.Range(0, all.Count).Where(back.Keep.Contains).Select(i => all[i]).ToList();
            var kept = new HashSet<MapObject>(stay);
            foreach (MapObject o in all.Where(o => !kept.Contains(o) && (o.Sid != -1 || o.Inventory.Count > 0)).ToList()) map.RemoveObject(o);
            all.Clear();
            all.AddRange(stay);
            map.Scripts[(int)ScriptType.Spatial].Clear();
        }

        /// <summary>New sand with patches of rough ground, each with its own grass. Roofs, cliffs and black floor stay.</summary>
        private static int LayGround(EncounterKit kit, EncounterPlan plan, FalloutMap map, HashSet<int> taken, Random random, Action<MapObject, int> put)
        {
            EncounterKit.Backdrop back = plan.Backdrop;
            uint[] tiles = map.Tiles[back.Level], now = (uint[])tiles.Clone();
            foreach (int s in back.Ground.Concat(back.Dark)) now[s] = (now[s] & 0xFFFF0000u) | MapConstants.NoTile;
            // Patches fall anywhere, also under the black covers: take the try that gives the open part its share.
            List<int> seen = back.Ground.Where(s => BuildingGeometry.HexesOf(s).Any(back.Open.Contains)).ToList();
            List<(GroundPatch patch, int x, int y)> patches = null;
            int[] floor = null;
            double off = double.MaxValue;
            for (int i = 0; i < Tries && off > 2; i++)
            {
                var laid = new List<(GroundPatch, int, int)>();
                int[] next = GroundFill.Desert(now, kit.Library, plan.Seed * 31 + i, plan.Rough, true, back.Sand, laid);
                double share = seen.Count == 0 ? plan.Rough : 100.0 * seen.Count(s => next[s] > MapConstants.NoTile && !kit.Library.Sand.IsSand(next[s])) / seen.Count;
                if (Math.Abs(share - plan.Rough) >= off) continue;
                off = Math.Abs(share - plan.Rough); floor = next; patches = laid;
            }
            foreach (int s in back.Ground) if (floor[s] != GroundFill.Keep) tiles[s] = (tiles[s] & 0xFFFF0000u) | (uint)floor[s];
            var room = new HashSet<int>(HexLattice.Disc(plan.Start, 1));
            int count = 0;
            foreach (var p in patches)
                foreach (var g in kit.GrassOn(p.patch, random))
                {
                    int s = (p.y + g.y) * 100 + p.x + g.x;
                    if (!back.Ground.Contains(s) || plan.Woods[s]) continue;
                    int tile = OnSquare(g.o, s);
                    if (taken.Contains(tile) || room.Contains(tile) || !Seen(back, tile)) continue;
                    put(g.o, tile);
                    count++;
                }
            return count;
        }

        /// <summary>The hex on another square that has the same place in it.</summary>
        private static int OnSquare(MapObject o, int square)
        {
            int first = BuildingGeometry.HexesOf(square)[0];
            return BuildingGeometry.Tile((BuildingGeometry.Hx(first) & ~1) + (BuildingGeometry.Hx(o.Tile) & 1), (BuildingGeometry.Hy(first) & ~1) + (BuildingGeometry.Hy(o.Tile) & 1));
        }

        private static bool Seen(EncounterKit.Backdrop back, int tile) { return back.Open.Contains(tile) || back.Exits.Contains(tile); }

        private static int PlantWoods(EncounterKit kit, EncounterPlan plan, HashSet<int> taken, Random random, Action<MapObject, int> put)
        {
            if (kit.Woods.Count == 0 || !plan.Woods.Any(w => w)) return 0;
            EncounterKit.Backdrop back = plan.Backdrop;
            var room = new HashSet<int>(HexLattice.Disc(plan.Start, StartRoom));
            // The game picks one of these for the player, so none may be inside the forest.
            foreach (int h in back.Starts) room.UnionWith(HexLattice.Disc(h, OtherRoom));
            const int size = EncounterKit.WoodSize;
            int trees = 0;
            for (int by = 0; by < MapConstants.HexHeight; by += size)
                for (int bx = 0; bx < MapConstants.HexWidth; bx += size)
                {
                    EncounterKit.Wood wood = kit.Woods[random.Next(kit.Woods.Count)];
                    foreach (var t in wood.Things)
                    {
                        int tile = BuildingGeometry.Tile(bx + t.x, by + t.y), square = HexShift.SquareOf(tile);
                        if (!plan.Woods[square] || !back.Ground.Contains(square) || taken.Contains(tile) || room.Contains(tile) || !Seen(back, tile)) continue;
                        put(t.o, tile);
                        if (EncounterKit.IsTree(kit.NameOf(t.o))) trees++;
                    }
                }
            return trees;
        }
    }
}
