using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self tests that place, move, delete and undo through the editor's own code.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>The Play mode editor without its window: private fields and methods by name.</summary>
        private sealed class EditorHand : IDisposable
        {
            private const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Instance;
            private readonly GameObject host = new GameObject("blocker test") { hideFlags = HideFlags.HideAndDontSave };
            private readonly FalloutMapPlayEditor ed;
            public EditorHand(FalloutMap map, ProtoDatabase db, GameArt art)
            {
                ed = host.AddComponent<FalloutMapPlayEditor>();
                Set("map", map); Set("protos", db);
                Get<MapCanvasView>("canvas").Art = art;
                Get<MapHistory>("history").Reset(map, Get<List<EdgeBlock>>("edges"));
            }
            public FalloutMapPlayEditor Editor { get { return ed; } }
            public FalloutMap Map { get { return Get<FalloutMap>("map"); } }
            public string Status { get { return Get<string>("statusMessage"); } }
            public T Get<T>(string name) { return (T)typeof(FalloutMapPlayEditor).GetField(name, Any).GetValue(ed); }
            public void Set(string name, object value) { typeof(FalloutMapPlayEditor).GetField(name, Any).SetValue(ed, value); }
            public void SetTool(string mode) { FieldInfo f = typeof(FalloutMapPlayEditor).GetField("tool", Any); f.SetValue(ed, Enum.Parse(f.FieldType, mode)); }
            public void SetEnum(string name, string value) { FieldInfo f = typeof(FalloutMapPlayEditor).GetField(name, Any); f.SetValue(ed, Enum.Parse(f.FieldType, value)); }
            public object Call(string name, params object[] args) { return typeof(FalloutMapPlayEditor).GetMethod(name, Any).Invoke(ed, args); }
            public MapObject Place(ProtoInfo p, int tile)
            {
                Get<MapHistory>("history").BreakGroup();
                Set("selectedProto", p); Call("PlaceObjectAt", tile); Call("CommitPendingEdit");
                return Get<MapObject>("selectedObject");
            }
            public void Delete(MapObject o) { Get<MapHistory>("history").BreakGroup(); Set("selectedObject", o); Call("DeleteSelectedObject"); Call("CommitPendingEdit"); }
            public void Type(MapObject o, string tile) { Set("selectedObject", o); Set("tileText", tile); Set("tileTextFor", o); Call("CommitTileText"); Call("CommitPendingEdit"); }
            public void Undo() { Call("UndoEdit", false); }
            // Not dirty: the editor would keep an unsaved map in the user's folder.
            public void Dispose() { Set("dirty", false); UnityEngine.Object.DestroyImmediate(host); }
        }

        private static ProtoInfo ByArt(ProtoDatabase db, GameArt art, string name)
        {
            return db.Catalog.First(p => Path.GetFileNameWithoutExtension(art.ResolveObjectArt(p.Fid) ?? "") == name && PidUtil.TypeOf(p.Pid) == ((p.Fid >> 24) & 0xF) && (PidUtil.TypeOf(p.Pid) == 0 || p.Subtype == 5));
        }

        private static HashSet<int> BlockerHexes(FalloutMap map, ProtoDatabase db) { return new HashSet<int>(map.Objects[0].Where(o => BuildingTemplate.IsBlocker(db, o.Pid)).Select(o => o.Tile)); }
        private static string Picture(FalloutMap map) { return string.Join(";", map.Objects[0].Select(o => o.Pid + "@" + o.Tile).OrderBy(s => s)); }

        private static void TestBlockerEditing(ProtoDatabase db, GameArt art)
        {
            ProtoInfo table = ByArt(db, art, "ltable1"), locker = ByArt(db, art, "locker1"), tree = ByArt(db, art, "tree7"), guessed = ByArt(db, art, "wartabl2");
            var map = FalloutMap.CreateNew("BLOCK.MAP", FalloutGame.Fallout2);
            map.EnteringTile = BuildingGeometry.Tile(30, 30);
            int home = BuildingGeometry.Tile(100, 100);
            using (var hand = new EditorHand(map, db, art))
            {
                MapObject t = hand.Place(table, home);
                List<MapObject> blocks = hand.Map.Objects[0].Where(o => BuildingTemplate.IsBlocker(db, o.Pid)).ToList();
                var shape = new HashSet<int>(SceneryBlockers.Hexes(t, db, art, out _));
                Check(blocks.Count == shape.Count && blocks.Count >= 6 && blocks.All(b => shape.Contains(b.Tile) && b.Pid == 0x02000043 && b.Flags == unchecked((int)0xA0000008) && b.Sid == -1 && b.Data.Length == 1 && b.Data[0] == 0) && hand.Map.Objects[0].Last() == t && hand.Map.Objects[0].Select(o => o.Id).Distinct().Count() == blocks.Count + 1,
                    "Placing a table adds the game's see-through blockers under it (" + blocks.Count + "): " + hand.Status);
                Check(shape.All(h => WallBlockers.IsBlocked(hand.Map, 0, h)) && shape.Append(t.Tile).All(h => !CaveCheck.Walk(BuildingGeometry.Tile(30, 30), CaveCheck.Blocked(hand.Map, 0, db)).Contains(h)), "The player cannot walk on any hex of the table");
                string withOne = Picture(hand.Map);
                hand.Delete(t);
                bool gone = hand.Map.Objects[0].Count == 0 && hand.Status.Contains("Removed its " + blocks.Count + " blockers");
                hand.Undo();
                bool back = Picture(hand.Map) == withOne;
                hand.Undo();
                Check(gone && back && hand.Map.Objects[0].Count == 0, "Deleting the table removes its blockers and says how many; one Undo brings all back, one more takes the table away again");

                // A second table that shares a hex, and a blocker of somebody else.
                t = hand.Place(table, home);
                int foreignHex = HexLattice.Step(home, new Vector2Int(0, 72));
                hand.Set("blockerRemove", false); hand.Call("BlockerStroke", -1, foreignHex); hand.Call("CommitPendingEdit");
                MapObject second = hand.Place(table, HexLattice.Step(home, new Vector2Int(-64, 0)));
                var one = new HashSet<int>(SceneryBlockers.Hexes(t, db, art, out _));
                List<int> shared = SceneryBlockers.Hexes(second, db, art, out _).Where(h => one.Contains(h)).ToList();
                hand.Delete(t);
                bool kept = shared.Count > 0 && shared.All(BlockerHexes(hand.Map, db).Contains);
                hand.Delete(second);
                Check(kept && BlockerHexes(hand.Map, db).SetEquals(new[] { foreignHex }), "Two tables share " + shared.Count + " blockers: they stay with the second table and go with it; a blocker of something else stays");

                // Moving: over a hex where a half-typed number would have met other blockers.
                hand.Call("BlockerStroke", -1, 2); hand.Call("BlockerStroke", -1, 201); hand.Call("CommitPendingEdit");
                t = hand.Place(table, home);
                string before = Picture(hand.Map);
                int count = hand.Map.Objects[0].Count, goal = BuildingGeometry.Tile(70, 120);
                hand.Type(t, goal.ToString());
                HashSet<int> after = BlockerHexes(hand.Map, db);
                var there = new HashSet<int>(SceneryBlockers.Hexes(t, db, art, out _)) { foreignHex, 2, 201 };
                bool moved = t.Tile == goal && after.SetEquals(there) && hand.Map.Objects[0].Count == count;
                hand.Undo();
                Check(moved && Picture(hand.Map) == before, "Typing a new hex moves the table with its blockers and nothing else, as one Undo step");
                hand.Type(hand.Map.Objects[0].Last(o => o.Pid == table.Pid), "abc");
                Check(Picture(hand.Map) == before, "A Tile field with no number in it moves nothing");
            }
            TestBlockerOwners(db, art, guessed, locker, tree, home);
        }

        private static void TestBlockerOwners(ProtoDatabase db, GameArt art, ProtoInfo guessed, ProtoInfo locker, ProtoInfo tree, int home)
        {
            var map = FalloutMap.CreateNew("BLOCK2.MAP", FalloutGame.Fallout2);
            map.EnteringTile = BuildingGeometry.Tile(30, 30);
            using (var hand = new EditorHand(map, db, art))
            {
                int trees = hand.Place(tree, BuildingGeometry.Tile(50, 50)) == null ? -1 : BlockerHexes(hand.Map, db).Count;
                hand.Undo();
                MapObject box = hand.Place(locker, home);
                bool own = BlockerHexes(hand.Map, db).Contains(home);
                Check(trees == 0 && own && hand.Call("ObjectAt", home) == box, "A locker gets a blocker on its own hex, and a click there still finds the locker; a tree gets none");
                hand.Set("blockerRemove", true); hand.Call("BlockerStroke", -1, home);
                Check(!BlockerHexes(hand.Map, db).Contains(home) && hand.Map.Objects[0].Contains(box), "Wall blocker, Remove takes the blocker and leaves the locker");
                hand.Set("autoWallBlockers", false);
                hand.Place(locker, BuildingGeometry.Tile(60, 60));
                Check(BlockerHexes(hand.Map, db).Count == 0, "With Wall blockers off, nothing is added");
                hand.Set("autoWallBlockers", true);

                // A picture the maps do not know: a blocker that was there first may close a gap, so it stays. Checked after saving.
                hand.Undo(); hand.Undo(); hand.Undo();
                var probe = new MapObject { Pid = guessed.Pid, Fid = guessed.Fid, Tile = home, Flags = ObjectLayouts.FlagsFromProto(guessed.Flags, false) };
                List<int> shape = SceneryBlockers.Hexes(probe, db, art, out bool learned);
                hand.Set("blockerRemove", false); hand.Call("BlockerStroke", -1, shape[0]); hand.Call("CommitPendingEdit");
                hand.Place(guessed, home);
                FalloutMap again = FalloutMapIO.ReadBytes(FalloutMapIO.WriteBytes(hand.Map, db.SubtypeOf), db.SubtypeOf);
                bool same = Picture(again) == Picture(hand.Map);
                hand.Set("map", again);
                hand.Delete(again.Objects[0].First(o => o.Pid == guessed.Pid));
                Check(!learned && shape.Count >= 3 && same && BlockerHexes(again, db).SetEquals(new[] { shape[0] }) && hand.Status.Contains("Left 1 blocker"), "After saving and opening, an object with a guessed shape takes its own " + (shape.Count - 1) + " blockers away and leaves the one that was there first: " + hand.Status);

                // Block all, through the button.
                hand.Set("autoWallBlockers", false);
                hand.Place(ByArt(db, art, "ltable1"), home);
                hand.Set("autoWallBlockers", true);
                int before = again.Objects[0].Count;
                hand.Call("AskBlockAll");
                bool asked = hand.Map.Objects[0].Count == before && hand.Get<string>("pendingModalTitle") == "Block all scenery here?";
                string question = hand.Get<string>("pendingModalMessage");
                hand.Get<Action>("pendingModalYes")?.Invoke(); hand.Call("CommitPendingEdit");
                int with = hand.Map.Objects[0].Count;
                hand.Undo();
                Check(asked && with > before + 4 && hand.Map.Objects[0].Count == before, "Block all scenery here asks first, adds " + (with - before) + ", and is one Undo step: " + question.Split('\n')[0]);
            }
        }

        private static void TestBlockerRules(ProtoDatabase db, GameArt art)
        {
            ProtoInfo table = ByArt(db, art, "ltable1");
            var map = FalloutMap.CreateNew("RULES.MAP", FalloutGame.Fallout2);
            int start = map.EnteringTile = BuildingGeometry.Tile(100, 100);
            MapObject Put(ProtoInfo p, int tile) { MapObject o = MapObjectFactory.CreateFromProto(map, p, tile, 0, 0, false); map.Objects[0].Add(o); return o; }
            // A table at every hex near the start and near a door in a wall: neither is ever closed.
            ProtoInfo door = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 2 && p.Subtype == 0), wall = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 3 && WallBlockers.WantsBlockers(p));
            int doorHex = BuildingGeometry.Tile(60, 60);
            for (int x = 40; x < 80; x++) Put(x == 60 ? door : wall, BuildingGeometry.Tile(x, 60));
            Put(db.ByPid[MapConstants.ExitGridFirstPid], BuildingGeometry.Tile(130, 130));
            int onTarget = 0, closed = 0, tried = 0;
            HashSet<int> free = new BlockerGround(map, 0, db).Blocked;
            foreach (int target in new[] { start, doorHex, BuildingGeometry.Tile(130, 130) })
            {
                List<List<int>> sides = Sides(target, free);
                foreach (int hex in HexLattice.Disc(target, 4).Where(h => h != target && !free.Contains(h)))
                {
                    var o = new MapObject { Pid = table.Pid, Fid = table.Fid, Tile = hex, Flags = ObjectLayouts.FlagsFromProto(table.Flags, false) };
                    var plan = new HashSet<int>(SceneryBlockers.Plan(map, o, db, art));
                    tried++;
                    if (plan.Contains(target)) onTarget++;
                    // A side of one hex under the table itself was closed by the table, not by its blockers.
                    if (sides.Any(s => s.All(h => plan.Contains(h) || h == hex) && s.Any(plan.Contains))) closed++;
                }
            }
            Check(tried > 100 && onTarget == 0 && closed == 0, "Blockers never lie on the start, a door or an exit grid, and leave every side of them a way (" + tried + " places tried, " + onTarget + " on it, " + closed + " closed)");

            ProtoInfo see = db.ByPid[SceneryBlockers.SeeThroughPid];
            string name = see.Name;
            see.Name = "My own name";
            bool still = BuildingTemplate.IsBlocker(db, see.Pid) && SceneryBlockers.SeeThroughProto(db) == see;
            see.Name = name;
            Check(still && WallBlockers.FindBlockerProto(db).Pid == 0x02000080, "The game's blockers are found by number, even with another name; walls keep the one that stops light");
            var no = new[] { 0x01, 0x08, 0x10 }.Count(f => SolidShapes.Candidate(db, new MapObject { Pid = table.Pid, Fid = table.Fid, Flags = f }, art.GetObjectFrame(table.Fid, 0, 0)));
            ProtoInfo thin = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 2 && p.Subtype == 5 && (p.Flags & 0x18) == 0 && !BuildingTemplate.IsBlocker(db, p.Pid) && (art.GetObjectFrame(p.Fid, 0, 0)?.Width ?? 99) < SolidShapes.MinWidth);
            if (SolidShapes.Candidate(db, new MapObject { Pid = thin.Pid, Fid = thin.Fid }, art.GetObjectFrame(thin.Fid, 0, 0))) no++;
            ProtoInfo gun = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 0 && p.Subtype == 3);
            Check(no == 0 && !SolidShapes.Candidate(db, new MapObject { Pid = gun.Pid, Fid = gun.Fid }, null) && !SolidShapes.Candidate(db, new MapObject { Pid = door.Pid, Fid = door.Fid }, art.GetObjectFrame(door.Fid, 0, 0)), "Flat, hidden, thin and walk-through scenery, doors and weapons get no blockers");
        }

        private static void TestBlockerHelpers(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            var map = FalloutMap.CreateNew("HELP.MAP", FalloutGame.Fallout2);
            using (var hand = new EditorHand(map, db, art))
            {
                hand.Call("AddStorageContainer", ByArt(db, art, "bokcas5"));
                MapObject box = hand.Get<MapObject>("selectedObject");
                HashSet<int> blocks = BlockerHexes(map, db);
                Check(blocks.Contains(box.Tile) && blocks.Count > 1 && !blocks.Contains(map.EnteringTile) && HexLattice.Ring1(map.EnteringTile).All(h => !blocks.Contains(h)) && hand.Status.Contains("blocking hex"), "Add storage container adds blockers too (" + blocks.Count + "), away from the player start");
                hand.Set("tileText", (box.Tile + 10).ToString()); hand.Set("tileTextFor", box);
                hand.Call("DeleteSelectedObject"); hand.Call("CommitTileText");
                Check(map.Objects[0].Count == 0, "A half-typed hex of a deleted object does nothing");

                // Ruins bring their blockers along; only what the edge of the box cut off is added.
                RuinFragments ruins = RuinFragments.Learn(vfs, db, art);
                hand.Set("ruins", ruins);
                int more = 0, pieces = 0, inside = 0, home = BuildingGeometry.Tile(100, 100);
                for (int i = 0; i < ruins.Fragments.Count; i++)
                {
                    RuinFragments.Fragment f = ruins.Fragments[i];
                    var plain = FalloutMap.CreateNew("PLAIN.MAP", FalloutGame.Fallout2);
                    plain.EnteringTile = 0;
                    ruins.Place(plain, 0, f, RuinFragments.MoveTo(f, home));
                    FalloutMap with = FalloutMap.CreateNew("WITH.MAP", FalloutGame.Fallout2);
                    with.EnteringTile = 0;
                    hand.Set("map", with); hand.Set("ruinIndex", i);
                    hand.Call("PlaceRuinAt", home);
                    HashSet<int> old = BlockerHexes(plain, db), now = BlockerHexes(with, db);
                    int added = with.Objects[0].Count - plain.Objects[0].Count;
                    if (added > 0) { more += added; pieces++; }
                    var walls = plain.Objects[0].Select(o => o.Tile).ToList();
                    int x0 = walls.Min(BuildingGeometry.Hx), x1 = walls.Max(BuildingGeometry.Hx), y0 = walls.Min(BuildingGeometry.Hy), y1 = walls.Max(BuildingGeometry.Hy);
                    inside += now.Count(h => !old.Contains(h) && BuildingGeometry.Hx(h) > x0 && BuildingGeometry.Hx(h) < x1 && BuildingGeometry.Hy(h) > y0 && BuildingGeometry.Hy(h) < y1);
                }
                Check(pieces > 0 && inside == 0, "Ruins: scenery cut by the edge of the piece gets its blockers back (" + more + " in " + pieces + " of " + ruins.Fragments.Count + " pieces), and nothing is added inside");
            }
        }

        /// <summary>The free hexes round a hex, in groups that lie side by side.</summary>
        private static List<List<int>> Sides(int target, HashSet<int> blocked)
        {
            var left = new HashSet<int>(HexLattice.Ring1(target).Where(h => !blocked.Contains(h)));
            var sides = new List<List<int>>();
            while (left.Count > 0)
            {
                var side = new List<int> { left.First() };
                left.Remove(side[0]);
                for (int i = 0; i < side.Count; i++) foreach (int n in HexLattice.Ring1(side[i])) if (left.Remove(n)) side.Add(n);
                sides.Add(side);
            }
            return sides;
        }
    }
}
