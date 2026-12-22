using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Each hint of "What is missing" comes when it should, and goes when the thing is there.</summary>
        private static void TestCheckHints(GameFileSystem vfs, ProtoDatabase db)
        {
            bool Says(FalloutMap m, string text) { return MapMissing.Find(m, db, checkMusic, checkPlaces).Any(h => h.Message.Contains(text)); }
            FalloutMap good = CheckRoom(db);
            var none = MapMissing.Find(good, db, checkMusic, checkPlaces);
            Check(none.Count == 0, "What is missing: a good small map gets no hint" + (none.Count > 0 ? ": " + none[0].Message : ""));

            FalloutMap map = CheckRoom(db);
            map.Name = "NOTHERE.MAP";
            Check(Says(map, "not in the game's list"), "What is missing: a map that maps.txt does not know");
            string text = checkMusic.Text;
            checkMusic.Set("DESERT1.MAP", "");
            Check(Says(good, "no music"), "What is missing: a map without music");
            int number = checkMusic.Add("NOTHERE.MAP");
            Check(Says(map, "belongs to no place") && Says(map, "in maps.txt it is map " + number), "What is missing: a map no place of the world map leads to, and a wrong map index");
            checkMusic = new MapMusic(text);

            map = CheckRoom(db);
            map.EnteringTile = BuildingGeometry.Tile(60, 100);
            Check(Says(map, "no floor under"), "What is missing: no floor under the player start");

            map = CheckRoom(db);
            MapObject exit = map.Objects[0][0];
            exit.Data[1] = 9999;
            Check(Says(map, "1 ladder, stairs or exit grid leads nowhere") && Says(map, "Nothing leads off"), "What is missing: an exit grid to a map that does not exist leads nowhere");
            map.Objects[0].Clear();
            Check(Says(map, "Nothing leads off"), "What is missing: a map with no exit");

            // The game finds the number of a listed map by its name, whatever the map file says.
            map = CheckRoom(db);
            map.Name = "DESERT2.MAP";
            int own = checkMusic.IndexOf(map.Name);
            map.MapIndex = own + 1;
            exit = map.Objects[0][0];
            exit.Data[1] = own + 1; exit.Data[2] = map.EnteringTile;
            bool leaves = !Says(map, "Nothing leads off");
            exit.Data[1] = own;
            Check(own > 0 && leaves && Says(map, "Nothing leads off"), "What is missing: with a wrong map index, an exit grid to that index leads to the other map, and one to the listed number stays here");

            exit.Data[1] = 0; exit.Data[2] = 0;
            Check(!Says(map, "Nothing leads off") && !Says(map, "leads nowhere"), "What is missing: an exit grid to map 0 leads to the world map, as on the game's desert maps");

            // The start closed in; then a ladder in there to the other level, where the exit is.
            map = CheckRoom(db);
            ProtoInfo blocker = WallBlockers.FindBlockerProto(db), ladder = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Scenery && p.Subtype == 4);
            HashSet<int> inner = HexLattice.Disc(map.EnteringTile, 3);
            foreach (int h in HexLattice.Disc(map.EnteringTile, 4).Where(h => !inner.Contains(h))) map.Objects[0].Add(MapObjectFactory.CreateFromProto(map, blocker, h, 0));
            bool closed = Says(map, "cannot walk from the start");
            map.EnsureElevation(1);
            MapObject down = MapObjectFactory.CreateFromProto(map, ladder, HexLattice.Ring1(map.EnteringTile).First(), 0, 0, false);
            map.Objects[0].Add(down);
            bool dead = Says(map, "leads nowhere");
            down.Data[1] = 0; down.Data[2] = PidUtil.PackBuiltTile(BuildingGeometry.Tile(86, 90), 1, 0);
            map.Objects[1].Add(MapObjectFactory.CreateFromProto(map, db.ByPid[MapConstants.ExitGridFirstPid], BuildingGeometry.Tile(84, 90), 1));
            Check(closed && dead && !Says(map, "cannot walk from the start") && !Says(map, "leads nowhere"), "What is missing: a closed-in start has no way out, a ladder to another elevation with an exit is one, and a ladder without a place leads nowhere");

            map = CheckRoom(db);
            ProtoInfo critter = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Critter);
            for (int i = 0; i < 3; i++) map.Objects[0].Add(MapObjectFactory.CreateFromProto(map, critter, BuildingGeometry.Tile(104 + i * 2, 100), 0, 0, false));
            map.Objects[0].Add(MapObjectFactory.CreateFromProto(map, InventorySorter.PickDefaultContainer(db), BuildingGeometry.Tile(100, 106), 0, 0, false));
            map.AttachObjectScript(map.Objects[0][1], 3);
            Check(Says(map, "2 critters have no script") && Says(map, "1 container is empty"), "What is missing: people without a script and empty containers are counted");
        }

        private static void TestCheckEditor(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            FalloutMap map = CheckRoom(db);
            ProtoInfo table = ByArt(db, art, "ltable1"), critter = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Critter);
            for (int i = 0; i < 3; i++) map.Objects[0].Add(MapObjectFactory.CreateFromProto(map, critter, BuildingGeometry.Tile(104 + i * 2, 110), 0, 0, false));
            foreach (MapObject o in map.Objects[0]) o.Id = 7;
            map.Objects[0].Add(MapObjectFactory.CreateFromProto(map, WallBlockers.FindBlockerProto(db), map.EnteringTile, 0, 0, false));
            map.Objects[0].Add(MapObjectFactory.CreateFromProto(map, table, BuildingGeometry.Tile(90, 104), 0, 0, false));
            using (var hand = new EditorHand(map, db, art))
            {
                int start = map.EnteringTile, objects = map.Objects[0].Count;
                hand.Set("edges", MapEdgeFile.CreateDefault(map));
                hand.Call("RefreshCheckLists");
                var groups = hand.Get<List<IssueGroup>>("checkGroups");
                IssueGroup ids = groups.First(g => g.Fix == MapFix.Id);
                Check(ids.Count == 3 && ids.Text.StartsWith("3 objects") && ids.Spots.Count == 3 && hand.Get<int>("simpleProblems") == 4 && groups.Count(g => g.Fix != MapFix.None) == 2, "Check tab: issues of one kind are one entry with a count (" + ids.Text + ")");
                hand.Call("ShowNext", ids);
                MapObject first = hand.Get<MapObject>("selectedObject");
                hand.Call("ShowNext", ids);
                MapObject second = hand.Get<MapObject>("selectedObject");
                bool went = first == ids.Spots[0].Object && second == ids.Spots[1].Object && hand.Get<List<int>>("issueHex").SequenceEqual(new[] { second.Tile }) && hand.Status.StartsWith("2 of 3: ");
                hand.Call("ShowNext", ids); hand.Call("ShowNext", ids);
                Check(went && hand.Get<MapObject>("selectedObject") == first, "Check tab: Show next selects one object after the other and starts again: " + hand.Status);

                hand.Call("FixAllSimple");
                string said = hand.Status;
                hand.Call("RefreshCheckLists");
                bool solved = hand.Get<int>("simpleProblems") == 0 && hand.Map.EnteringTile != start && hand.Map.Objects[0].Select(o => o.Id).Distinct().Count() == objects;
                IssueGroup open = hand.Get<List<IssueGroup>>("missingGroups").FirstOrDefault(g => g.Fix == MapFix.Blockers);
                hand.Undo();
                bool back = hand.Map.EnteringTile == start && hand.Map.Objects[0].Count(o => o.Id == 7) == 4 && !hand.Get<MapHistory>("history").CanUndo;
                Check(solved && back, "Check tab: Fix all simple problems is one Undo step: " + said);
                hand.Call("RefreshCheckLists");
                Check(hand.Get<int>("simpleProblems") == 4, "Check tab: after Undo the problems are listed again");

                hand.Call("FixOne", MapFix.Blockers);
                said = hand.Status;
                hand.Call("RefreshCheckLists");
                bool closed = !hand.Get<List<IssueGroup>>("missingGroups").Any(g => g.Fix == MapFix.Blockers) && hand.Map.Objects[0].Count > objects + 3;
                hand.Undo();
                Check(open != null && open.Count == 1 && closed && hand.Map.Objects[0].Count == objects, "Check tab: the hint about a table without blockers adds them, and one Undo takes them away: " + said);
                hand.Call("FixOne", MapFix.MapScript);
                Check(!hand.Get<MapHistory>("history").CanUndo && hand.Status.Contains("Nothing was changed"), "Check tab: a repair with nothing to do leaves no Undo step");
            }
            // The lists also follow changes that are no edit of the map: its name after Save As, and the world map.
            using (var hand = new EditorHand(CheckRoom(db), db, art))
            {
                hand.Set("gameFs", vfs);
                hand.Set("edges", MapEdgeFile.CreateDefault(hand.Map));
                bool Hint(string text) { hand.Call("RefreshCheckLists"); return hand.Get<List<IssueGroup>>("missingGroups").Any(g => g.Text.Contains(text)); }
                bool before = Hint("not in the game's list");
                hand.Map.Name = "NOTHERE.MAP";
                bool renamed = Hint("not in the game's list");
                hand.Map.Name = "DESERT1.MAP";
                WorldLocations world = WorldLocations.Load(vfs);
                hand.Set("worldLocations", world);
                bool placed = !Hint("belongs to no place");
                world.Locations.Clear();
                hand.Set("worldUndoState", new List<WorldLocation>());
                Check(!before && renamed && placed && Hint("belongs to no place"), "Check tab: the hints follow a new map name and changes on the world map");
                hand.Map.Name = "NOTHERE.MAP";
                hand.Set("moduleEdit", System.Activator.CreateInstance(typeof(FalloutMapPlayEditor).GetNestedType("ModuleEdit", System.Reflection.BindingFlags.NonPublic), true));
                hand.Set("checkedFor", null);
                hand.Call("RefreshCheckLists");
                Check(hand.Get<List<IssueGroup>>("missingGroups").Count == 0, "Check tab: a cave module gets no hints about maps");
                hand.Set("moduleEdit", null);
            }
            // A game map where the first blockers make room for more.
            FalloutMap game = FalloutMapIO.ReadBytes(vfs.ReadMapForEdit("ARGARDEN.MAP"), db.SubtypeOf);
            using (var hand = new EditorHand(game, db, art))
            {
                hand.Call("FixOne", MapFix.Blockers);
                Check(hand.Call("OpenScenery") == null && hand.Status.StartsWith("Fixed: Added"), "Check tab: on a game map one click adds all blockers that are missing: " + hand.Status);
            }
        }
    }
}
