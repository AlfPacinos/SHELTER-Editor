using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the fixes of exit grids and hit points, and for changes on every map of a game folder.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestMapFixBatch()
        {
            var map = FalloutMap.CreateNew("BATCH.MAP", FalloutGame.Fallout2);
            Func<int, int[], MapObject> grid = (id, data) =>
            {
                var o = new MapObject { Id = id, Pid = MapConstants.ExitGridFirstPid, Tile = 20100 + id, Elevation = 0, Data = data };
                map.Objects[0].Add(o);
                return o;
            };
            MapObject exit = grid(1, new[] { 0, 0, 99999, 5, 9 }), start = grid(2, new[] { 0, 0, -1, 5, 9 }), world = grid(3, new[] { 0, -2, 99999, 5, 9 });
            var db = new ProtoDatabase();
            var issues = MapValidator.Validate(map, CompatibilityOptions.None, db, null).Where(i => i.Fix == MapFix.ExitGrid).ToList();
            Check(issues.Count == 3 && issues.All(i => i.Object == exit), "Exit grids: a wrong hex, elevation and direction are found, and one to the start of a map or to the world map is fine (" + issues.Count + ")");
            string said = MapFixes.Apply(map, MapFix.ExitGrid, issues, db, null);
            Check(said != null && exit.Data.SequenceEqual(new[] { 0, 0, -1, 0, 0 }) && start.Data[4] == 9 && world.Data[2] == 99999, "Exit grids: only the wrong one is repaired (" + said + ")");

            var man = new ProtoInfo { Pid = 0x01000002, Fid = 0x01000000, MaxHp = 10 };
            MapObject alive = MapObjectFactory.CreateFromProto(map, man, 20110, 0, 0, false), dead = MapObjectFactory.CreateFromProto(map, man,
                20112, 0, 0, false);
            alive.Data[8] = dead.Data[8] = -7; dead.Data[4] = 0x80;
            map.Objects[0].Add(alive); map.Objects[0].Add(dead);
            issues = MapValidator.Validate(map, CompatibilityOptions.None, db, null).Where(i => i.Fix == MapFix.CritterHp).ToList();
            MapFixes.Apply(map, MapFix.CritterHp, issues, db, null);
            Check(issues.Count == 2 && alive.Data[8] > 0 && dead.Data[8] == 0, "Hit points below 0: the living stay alive, the dead stay dead");

            map.EnsureElevation(1);
            List<EdgeBlock> edges = MapEdgeFile.CreateDefault(map);
            edges.RemoveAll(b => b.Elevation == 1);
            Check(MapFixBatch.ApplyEdges(map, edges) == 1 && edges.Any(b => b.Elevation == 1) && MapFixBatch.ApplyEdges(map, edges) == 0, "Edges: a missing elevation is added once");
            map.EnteringRotation = 9;
            Check(MapFixBatch.ApplyToMap(map, MapFix.StartTurn) == 1 && map.EnteringRotation == 0 && MapFixBatch.ApplyToMap(map, MapFix.StartTurn) == 0, "Start direction: a wrong one is repaired once");
        }

        /// <summary>A small game folder with three maps: one is closed, one is open, and one is open with unsaved changes.</summary>
        private static void TestEveryMap(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            string root = Path.Combine(Path.GetTempPath(), "of_everymap"), maps = Path.Combine(root, "data", "maps");
            DeleteGameFolder(root);
            string[] files = WriteTestMaps(maps, db, "AA", "BB", "CC");
            File.WriteAllBytes(Path.Combine(root, "data", "color.pal"), vfs.ReadFile("color.pal"));
            ProtoInfo from = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 3), to = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 3 && p.Fid != from.Fid);
            foreach (string f in files)
            {
                FalloutMap m = FalloutMapIO.ReadBytes(File.ReadAllBytes(f), db.SubtypeOf);
                m.Objects[0].Add(MapObjectFactory.CreateFromProto(m, from, 20100, 0, 3, false));
                File.WriteAllBytes(f, FalloutMapIO.WriteBytes(m, db.SubtypeOf));
            }
            Func<string, MapObject> wall = f => FalloutMapIO.ReadBytes(File.ReadAllBytes(f),
                db.SubtypeOf).Objects[0].First(o => o.ObjectType == ObjectType.Wall);
            using (GameFileSystem game = GameFileSystem.Open(root))
            using (EditorHand hand = EmptyEditor(game, db, art))
            {
                byte[] before = File.ReadAllBytes(files[0]);
                MapBatch.Result seen = ProtoReplace.Run(game, db, from, to, false);
                Check(seen.Changed.Count == 3 && seen.Total == 3 && seen.Failed.Count == 0 && File.ReadAllBytes(files[0]).SequenceEqual(before),
                    "Every map: the preview counts and writes nothing (" + seen.Changed.Count + ")");
                hand.Call("TryLoadMapFile", files[2]); hand.Map.EnteringTile = 777; hand.Set("dirty", true);
                hand.Call("TryLoadMapFile", files[1]);
                Func<bool, ICollection<string>, MapBatch.Result> run = (write, not) => ProtoReplace.Run(game, db, from, to, write, not);
                hand.Call("AskBatch", "Replace", run, (Action)(() => { }));
                string asked = hand.Get<string>("pendingModalMessage");
                hand.Get<Action>("pendingModalYes")();
                Check(asked.Contains("CC.MAP") && wall(files[0]).Pid == to.Pid && wall(files[0]).Fid == to.Fid && wall(files[0]).Rotation == 3
                    && wall(files[2]).Pid == from.Pid && File.ReadAllBytes(files[0] + ".bak").SequenceEqual(before),
                    "Every map: written with the new look, the old file is kept, and a map with unsaved changes is left out and named");
                Check(hand.Map.Name == "BB.MAP" && hand.Map.Objects[0].Any(o => o.Pid == to.Pid) && !hand.Get<bool>("dirty")
                    && hand.Get<List<MapTab>>("mapTabs").Any(t => t.Dirty && t.Map.EnteringTile == 777),
                    "Every map: an open map shows the change at once, and unsaved work stays");
                File.WriteAllBytes(files[0], new byte[50]);
                Check(ProtoReplace.Run(game, db, to, from, true).Failed.Any(f => f.StartsWith("AA.MAP", StringComparison.Ordinal)), "Every map: a map that cannot be read is named");
                TestReplaceHere(hand, db);
                foreach (MapTab t in hand.Get<List<MapTab>>("mapTabs")) t.Dirty = false;
                hand.Set("dirty", false);
            }
            DeleteGameFolder(root);
        }

        private static void TestReplaceHere(EditorHand hand, ProtoDatabase db)
        {
            FalloutMap map = hand.Map;
            ProtoInfo gun = db.Catalog.First(p => p.Subtype == 3 && PidUtil.TypeOf(p.Pid) == 0 && p.AmmoCapacity > 0),
                box = db.Catalog.First(p => p.Subtype == 1 && PidUtil.TypeOf(p.Pid) == 0);
            ProtoInfo armor = db.Catalog.First(p => p.Subtype == 0 && PidUtil.TypeOf(p.Pid) == 0), door = db.Catalog.First(p => p.Subtype == 0
                && PidUtil.TypeOf(p.Pid) == 2);
            ProtoInfo plain = db.Catalog.First(p => p.Subtype == 5 && PidUtil.TypeOf(p.Pid) == 2);
            MapObject full = MapObjectFactory.CreateFromProto(map, box, 20200, 0, 0, false);
            MapObjectFactory.AddInventoryItem(map, full, armor, 1, 3);
            map.Objects[0].Add(full);
            Check(ProtoReplace.Replace(map, box, armor) == 0 && ProtoReplace.Problem(door, plain) != null && ProtoReplace.Problem(gun, door) != null, "Replace a prototype: a full box, a door and another type are refused");
            hand.Call("MarkDirty");
            hand.Call("AskReplaceHere", armor, gun);
            hand.Get<Action>("pendingModalYes")();
            MapObject now = full.Inventory[0].Item;
            bool done = now.Pid == gun.Pid && now.Fid == gun.Fid && now.Data.Length == 3 && now.Data[1] == gun.AmmoCapacity
                && (now.Flags & 0x07000000) == 0x04000000;
            var labels = hand.Get<MapHistory>("history").UndoLabels.ToList();
            hand.Call("UndoEdit", false);
            Check(done && labels.Count(l => l == "Replace prototype") == 1 && hand.Map.AllObjectsRecursive().Any(o => o.Pid == armor.Pid), "Replace a prototype: an item gets its own values, is still worn, and one undo takes it back " + done + labels.Count);
            var list = (List<ProtoInfo>)hand.Call("TargetsOf", armor, gun.Name);
            Check(list.Count > 0 && list.All(p => p.Name.Equals(gun.Name, StringComparison.OrdinalIgnoreCase))
                && list.Any(p => p.Pid == gun.Pid), "Replace a prototype: a name finds it (" + list.Count + ")");
        }

        private static void TestKeptCopies(GameFileSystem fs, ProtoDatabase db, GameArt art)
        {
            string dir = Path.Combine(Path.GetTempPath(), "of_kept_" + Guid.NewGuid().ToString("N")), copy = Path.Combine(dir, "not opened 2026-01-01 00.00.00.000");
            FalloutMap one = FalloutMap.CreateNew("ONE.MAP", FalloutGame.Fallout2), two = FalloutMap.CreateNew("TWO.MAP", FalloutGame.Fallout2);
            MapRecovery.Save(copy, one, MapEdgeFile.CreateDefault(one), null, db.SubtypeOf, out _);
            MapRecovery.SaveExtras(copy, new List<(FalloutMap, List<EdgeBlock>, string)> { (two, MapEdgeFile.CreateDefault(two), null) }, db.SubtypeOf, out _);
            using (EditorHand hand = EmptyEditor(fs, db, art))
            {
                hand.Map.EnteringTile = 555; hand.Set("dirty", true);
                bool listed = MapRecovery.ListSnapshots(dir).Count == 1;
                hand.Call("OpenKeptCopy", copy);
                List<MapTab> open = hand.Get<List<MapTab>>("mapTabs");
                Check(listed && open.Count == 3 && hand.Map.Name == "ONE.MAP" && open[2].Name == "TWO.MAP" && open[0].Dirty && open[0].Map.EnteringTile == 555
                    && Directory.Exists(copy),
                    "Recover unsaved work: all kept maps open, and the unsaved map stays in its tab (" + open.Count + ")");
                foreach (MapTab t in open) t.Dirty = false;
                hand.Set("dirty", false);
            }
            Directory.Delete(dir, true);
            string json = "[{\"name\":\"S.H.E.L.T.E.R. 0.7\",\"draft\":false,\"published_at\":\"2026-12-24T10:00:00Z\",\"body\":\"**New**\\r\\n- **History**: a list\"},{\"name\":\"no\",\"draft\":true}]";
            var notes = FalloutMapPlayEditor.ReadReleases(json);
            Check(notes.Count == 1 && notes[0].published_at.StartsWith("2026-12-24") && FalloutMapPlayEditor.PlainNotes(notes[0].body) == "New\n\u2022 History: a list", "What's new: the published versions are read as plain text");
        }
    }
}
