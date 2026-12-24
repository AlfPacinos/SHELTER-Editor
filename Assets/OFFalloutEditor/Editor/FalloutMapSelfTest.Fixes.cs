using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self tests for undo, script cleanup, file formats and Test in Game backups.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static int sourceSame, sourceDifferent;

        private static void TestFixes()
        {
            TestUndoHistory();
            TestScriptCleanup();
            TestStairsAndMiscProtos();
            TestEdgeVersion2();
            TestDialogueComments();
            TestTestMapBackups();
            TestEngineStart();
            TestGameExe();
            TestFixboy();
            TestSaveSafety();
            TestVersionedBackups();
            TestProtoReplace();
            TestMapChangeSummary();
            TestModConflictReport();
            TestProtoUsageParse();
            TestProtoBatch();
            TestLayoutDependentIndices();
            TestZeroPaddedScripts();
            TestCanvasLayoutPass();
            TestGridOpacity();
        }

        /// <summary>Each grid follows its own opacity and not the other one's.</summary>
        private static void TestGridOpacity()
        {
            var map = FalloutMap.CreateNew("GRIDS.MAP", FalloutGame.Fallout2);
            Color32[] Draw(bool hexGrid, float tile, float hex)
            {
                var canvas = new MapCanvasView { ShowHex = false, ShowGrid = !hexGrid, ShowHexGrid = hexGrid, GridOpacity = tile, HexGridOpacity = hex };
                canvas.Redraw(new Rect(0f, 0f, 400f, 300f), map, 0, -1, null, true);
                Color32[] px = canvas.Texture.GetPixels32();
                canvas.Dispose();
                return px;
            }
            bool Same(Color32[] a, Color32[] b) { return IdleWrong(a, b, 0) == 0; }
            Check(!Same(Draw(true, 0.1f, 0.1f), Draw(true, 0.1f, 0.9f)) && Same(Draw(true, 0.1f, 0.1f), Draw(true, 0.9f, 0.1f)), "The hex grid follows its own opacity only");
            Check(!Same(Draw(false, 0.1f, 0.1f), Draw(false, 0.9f, 0.1f)) && Same(Draw(false, 0.1f, 0.1f), Draw(false, 0.1f, 0.9f)), "The tile grid follows its own opacity only");
        }

        /// <summary>IMGUI Layout passes give a 1 x 1 dummy rect. They must not change how clicks map to hexes.</summary>
        private static void TestCanvasLayoutPass()
        {
            var canvas = new MapCanvasView();
            var map = FalloutMap.CreateNew("LAYOUT.MAP", FalloutGame.Fallout2);
            var rect = new Rect(100f, 50f, 800f, 600f);
            var dummy = new Rect(0f, 0f, 1f, 1f);
            canvas.RequestFit();
            canvas.Redraw(rect, map, 0, -1, null, true);
            canvas.ZoomAt(rect, new Vector2(300f, 200f), canvas.Zoom * 2f);
            canvas.Redraw(rect, map, 0, -1, null, true);
            var point = new Vector2(650f, 480f);
            int before, after, hx, hy;
            canvas.ScreenToHex(rect, point, out before, out hx, out hy);
            int sxBefore, syBefore, sxAfter, syAfter;
            canvas.ScreenToSquare(rect, point, out sxBefore, out syBefore);
            canvas.ScreenToHex(dummy, point, out after, out hx, out hy);
            canvas.Redraw(dummy, map, 0, -1, null, true);
            canvas.ScreenToHex(rect, point, out after, out hx, out hy);
            canvas.ScreenToSquare(rect, point, out sxAfter, out syAfter);
            Check(before >= 0 && after == before && sxAfter == sxBefore && syAfter == syBefore, "A Layout pass with a dummy rect does not change which hex or square a click hits (" + before + " -> " + after + ")");
            Check(canvas.Texture != null && canvas.Texture.width == 800 && canvas.Texture.height == 600, "A Layout pass with a dummy rect keeps the canvas texture");
            Vector2 hoverCenter, hoverHalf;
            int back;
            bool shown = canvas.HexToGui(rect, before, out hoverCenter, out hoverHalf);
            canvas.ScreenToHex(rect, hoverCenter, out back, out hx, out hy);
            Check(shown && back == before && hoverHalf.x > 0f, "The hover outline is drawn on the hex under the mouse (" + before + " -> " + back + ")");
        }

        private static void TestUndoHistory()
        {
            var map = FalloutMap.CreateNew("UNDO.MAP", FalloutGame.Fallout2);
            var history = new MapHistory();
            history.Reset(map);
            map.EnteringTile = 100;
            history.Commit(map);
            history.BreakGroup();
            map.EnteringTile = 200;
            history.Commit(map);
            map.EnteringTile = 300; // same group: one undo step with the edit before
            history.Commit(map);
            FalloutMap undone = history.Undo();
            Check(undone != null && undone.EnteringTile == 100, "Undo returns the map before the last edit group");
            FalloutMap first = history.Undo();
            Check(first != null && first.EnteringTile == 20100 && !history.CanUndo, "Undo walks back to the loaded map");
            FalloutMap redone = history.Redo();
            Check(redone != null && redone.EnteringTile == 100 && history.CanRedo, "Redo brings an undone edit back");
            redone.Tiles[0][5] = 77;
            history.Commit(redone);
            Check(!history.CanRedo, "A new edit clears the redo steps");
            FalloutMap again = history.Undo();
            Check(again.Tiles[0][5] == MapConstants.EmptySquare && again != redone, "Undo returns an independent copy of the map");
        }

        private static ProtoDatabase MakeScriptProtos()
        {
            var db = new ProtoDatabase();
            db.ByPid[0x00000001] = new ProtoInfo { Pid = 0x00000001, Subtype = 1, Name = "Box" };
            db.ByPid[0x00000002] = new ProtoInfo { Pid = 0x00000002, Subtype = 5, Name = "Holodisk" };
            db.ByPid[0x01000001] = new ProtoInfo { Pid = 0x01000001, Name = "Man" };
            return db;
        }

        private static void TestScriptCleanup()
        {
            ProtoDatabase db = MakeScriptProtos();
            var map = FalloutMap.CreateNew("SCRIPTS.MAP", FalloutGame.Fallout2);
            map.EnsureElevation(1);
            var man = MapObjectFactory.CreateFromProto(map, db.ByPid[0x01000001], 20100, 1, 0, false);
            map.Objects[1].Add(man);
            map.AttachObjectScript(man, 5);
            MapObjectFactory.AddInventoryItem(map, man, db.ByPid[0x00000002], 1);
            map.AttachObjectScript(man.Inventory[0].Item, 6);
            Check(map.Scripts[(int)ScriptType.Critter].Count == 1 && map.Scripts[(int)ScriptType.Item].Count == 1, "Test critter and its inventory item have scripts");
            map.RemoveElevation(1);
            Check(map.Scripts.All(l => l.Count == 0), "Remove elevation also removes the scripts of its objects and their items");

            var box = MapObjectFactory.CreateFromProto(map, db.ByPid[0x00000001], 20100, 0, 0, false);
            map.Objects[0].Add(box);
            MapObjectFactory.AddInventoryItem(map, box, db.ByPid[0x00000002], 4);
            map.AttachObjectScript(box.Inventory[0].Item, 9);
            map.RemoveObject(box);
            Check(map.Scripts.All(l => l.Count == 0), "Deleting an object also removes the scripts in its inventory");

            var store = MapObjectFactory.CreateFromProto(map, db.ByPid[0x00000001], 20100, 0, 0, false);
            map.Objects[0].Add(store);
            MapObjectFactory.AddInventoryItem(map, store, db.ByPid[0x00000002], 4);
            MapObject stack = store.Inventory[0].Item;
            map.AttachObjectScript(stack, 9);
            var other = MapObjectFactory.CreateFromProto(map, db.ByPid[0x00000001], 20102, 0, 0, false);
            map.Objects[0].Add(other);
            InventorySorter.MoveItem(map, db, store, other, 0, 1);
            MapObject copy = other.Inventory[0].Item;
            MapScriptRecord copyScript = map.FindScriptBySid(copy.Sid);
            Check(copy.Id != stack.Id && copy.Sid != -1 && copy.Sid != stack.Sid && copyScript != null && copyScript.OwnerId == copy.Id && copyScript.Index == 9,
                "A split stack gets its own object ID and its own script record");
            Check(map.FindScriptBySid(stack.Sid) != null && map.FindScriptBySid(stack.Sid).OwnerId == stack.Id, "The original stack keeps its script record");

            var loose = MapObjectFactory.CreateFromProto(map, db.ByPid[0x00000002], 20104, 0, 0, false);
            map.Objects[0].Add(loose);
            map.AttachObjectScript(loose, 11);
            int sid = loose.Sid;
            InventorySorter.CollectLooseItems(map, db, store);
            Check(loose.Sid == sid && map.FindScriptBySid(sid) != null, "Collect loose items keeps the scripts of the collected items");
        }

        private static void TestStairsAndMiscProtos()
        {
            var stairs = new ProtoInfo { Pid = 0x02000050, Subtype = 1, DestMap = 5, DestBuiltTile = 1234, Name = "Stairs" };
            var fo1 = FalloutMap.CreateNew("STAIRS.MAP", FalloutGame.Fallout1);
            var obj1 = MapObjectFactory.CreateFromProto(fo1, stairs, 20100, 0, 0, false);
            Check(obj1.Data.Length == 3 && obj1.Data[1] == 5 && obj1.Data[2] == 1234, "Fallout 1 stairs write destination map, then destination tile");
            var fo2 = FalloutMap.CreateNew("STAIRS.MAP", FalloutGame.Fallout2);
            var obj2 = MapObjectFactory.CreateFromProto(fo2, stairs, 20100, 0, 0, false);
            Check(obj2.Data.Length == 3 && obj2.Data[1] == 1234 && obj2.Data[2] == 5, "Fallout 2 stairs write destination tile, then destination map");
        }

        /// <summary>Called from the game data tests: misc prototypes have no script field.</summary>
        private static void CheckMiscProtosHaveNoScript(ProtoDatabase db, string label)
        {
            var misc = db.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Misc).ToList();
            Check(misc.Count > 0 && misc.All(p => p.Sid == -1), label + "Misc prototypes (exit grids) have no script (" + misc.Count + " checked)");
            ProtoInfo grid = misc.FirstOrDefault(p => PidUtil.IsExitGrid(p.Pid));
            if (grid == null) return;
            var map = FalloutMap.CreateNew("GRID.MAP", FalloutGame.Fallout2);
            var placed = MapObjectFactory.CreateFromProto(map, grid, 20100, 0, 0, true);
            Check(placed.Sid == -1 && map.Scripts.All(l => l.Count == 0), label + "A placed exit grid gets no script record");
        }

        private static void TestEdgeVersion2()
        {
            var w = new BigEndianWriter();
            w.Bytes(Encoding.ASCII.GetBytes("EDGE"));
            w.Int32(2);
            w.Int32(0);
            foreach (int v in new[] { 11, 22, 33, 44, 1 }) w.Int32(v);
            foreach (int v in new[] { 300, 10, 39000, 39900 }) w.Int32(v);
            byte[] v2 = w.ToArray();
            var map = FalloutMap.CreateNew("EDGE2.MAP", FalloutGame.Fallout2);
            var blocks = MapEdgeFile.Read(v2);
            Check(blocks.Count == 1 && blocks[0].Left == 300 && blocks[0].Version2Data != null && blocks[0].Version2Data[2] == 33, "EDG version 2 angled edge data is read");
            Check(MapEdgeFile.Write(blocks, map).SequenceEqual(v2), "EDG version 2 file is saved back unchanged");
            byte[] cut = v2.Take(v2.Length - 4).ToArray();
            bool rightError = false;
            try { MapEdgeFile.Read(cut); }
            catch (InvalidDataException) { rightError = true; }
            catch (Exception) { rightError = false; }
            Check(rightError, "A cut EDG version 2 file gives a clear format error");
        }

        private static void TestDialogueComments()
        {
            string source = "# Dialogue for a test\r\n# second comment\r\n{100}{}{Hello.}\r\n\r\n{200}{snd}{A long line\r\n   wrapped here.}\r\n# end\r\n";
            byte[] bytes = Encoding.ASCII.GetBytes(source);
            var doc = DialogueDocument.Read("CMT.MSG", bytes);
            Check(doc.Entries.Count == 2 && doc.Entries[1].Text == "A long line wrapped here." && doc.Entries[1].Sound == "snd", "Dialogue with comments reads every message");
            Check(doc.WriteBytes().SequenceEqual(bytes), "An unchanged dialogue file saves byte for byte, with comments and wrapping");
            doc.Entries[0].Text = "Hi.";
            doc.Entries.Add(new DialogueEntry { Id = 300, Text = "New line." });
            string saved = Encoding.ASCII.GetString(doc.WriteBytes());
            Check(saved.StartsWith("# Dialogue for a test\r\n# second comment\r\n{100}{}{Hi.}", StringComparison.Ordinal) && saved.Contains("{200}{snd}{A long line\r\n   wrapped here.}") && saved.Contains("# end") && saved.Contains("{300}{}{New line.}"),
                "Saving an edited dialogue keeps the comments and the other messages");
            var reread = DialogueDocument.Read("CMT.MSG", Encoding.ASCII.GetBytes(saved));
            Check(reread.Entries.Count == 3 && reread.Entries[2].Id == 300, "The edited dialogue reads back with the new message");
        }

        private static void TestTestMapBackups()
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_backup_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(temp, "data", "maps"));
            try
            {
                Encoding latin1 = Encoding.GetEncoding(28591);
                string ini = "[Main]\r\n; caf\u00e9 \u00e0 la carte\r\nMode=0\r\n[Misc]\r\n;StartingMap=\r\nVersionString=TEST\r\n";
                File.WriteAllBytes(GameTestRunner.ConfigPath(temp), latin1.GetBytes(ini));
                string oldMap = Path.Combine(temp, "data", "maps", "ARTEMPLE.MAP");
                byte[] original = { 1, 2, 3, 4 };
                File.WriteAllBytes(oldMap, original);
                File.WriteAllBytes(MapEdgeFile.GetEdgePath(oldMap), new byte[] { 9 });

                var existing = FalloutMap.CreateNew("ARTEMPLE.MAP", FalloutGame.Fallout2);
                string written = GameTestRunner.WriteTestMap(temp, existing, new byte[] { 7, 7 }, null);
                GameTestRunner.WriteTestMap(temp, existing, new byte[] { 8, 8 }, null); // second test keeps the first backup
                var added = FalloutMap.CreateNew("NEWTEST.MAP", FalloutGame.Fallout2);
                string addedPath = GameTestRunner.WriteTestMap(temp, added, new byte[] { 5 }, new byte[] { 6 });
                Check(File.ReadAllBytes(written).SequenceEqual(new byte[] { 8, 8 }) && !File.Exists(MapEdgeFile.GetEdgePath(written)), "Test in Game writes the map and removes an old .edg when Hi-Res Patch is off");
                string error;
                GameTestRunner.ApplyStartingMap(temp, "ARTEMPLE.MAP", out error);
                string afterTest = latin1.GetString(File.ReadAllBytes(GameTestRunner.ConfigPath(temp)));
                Check(afterTest.Contains("StartingMap=ARTEMPLE.MAP") && afterTest.Contains("caf\u00e9 \u00e0 la carte"), "StartingMap is set and non-English ddraw.ini text is kept");
                File.WriteAllBytes(GameTestRunner.ConfigPath(temp), latin1.GetBytes(afterTest.Replace("Mode=0", "Mode=4")));
                Check(GameTestRunner.HasSavedConfig(temp), "Restore is offered after a test");
                string message;
                GameTestRunner.RestoreConfig(temp, out message);
                string restored = latin1.GetString(File.ReadAllBytes(GameTestRunner.ConfigPath(temp)));
                Check(restored == ini.Replace("Mode=0", "Mode=4"), "Restore puts back only the StartingMap line and keeps later ddraw.ini changes");
                Check(File.ReadAllBytes(oldMap).SequenceEqual(original) && File.ReadAllBytes(MapEdgeFile.GetEdgePath(oldMap)).SequenceEqual(new byte[] { 9 }), "Restore puts back the game map and .edg file that the test replaced");
                Check(!File.Exists(addedPath) && !File.Exists(MapEdgeFile.GetEdgePath(addedPath)), "Restore deletes map files that only the test added");
                Check(!GameTestRunner.HasSavedConfig(temp) && !Directory.GetFiles(temp, "*" + GameTestRunner.BackupSuffix, SearchOption.AllDirectories).Any(), "Restore leaves no backup files behind");
            }
            finally
            {
                try { Directory.Delete(temp, true); } catch { }
            }
        }

        private static void TestVersionedBackups()
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_versioned_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                string path = Path.Combine(temp, "file.txt");
                File.WriteAllText(path, "v0");
                SafeFile.Write(path, Encoding.ASCII.GetBytes("v1"), true);
                Check(File.ReadAllText(path) == "v1" && File.Exists(path + ".bak")
                    && File.ReadAllText(path + ".bak") == "v0",
                    "Versioned backup: first write keeps .bak");
                SafeFile.Write(path, Encoding.ASCII.GetBytes("v2"), true);
                Check(File.ReadAllText(path) == "v2" && File.Exists(path + ".bak")
                    && File.ReadAllText(path + ".bak") == "v1"
                    && File.Exists(path + ".bak.2")
                    && File.ReadAllText(path + ".bak.2") == "v0",
                    "Versioned backup: second write rotates the old backup");
                // A stale deeper backup is removed when keeping only one version.
                File.WriteAllText(path + ".bak.2", "stale");
                SafeFile.Write(path, Encoding.ASCII.GetBytes("v3"), true, 1);
                Check(!File.Exists(path + ".bak.2"), "Versioned backup: keepVersions=1 removes stale deeper backups");
            }
            finally
            {
                try { Directory.Delete(temp, true); } catch { }
            }
        }

        private static void TestProtoReplace()
        {
            var map = FalloutMap.CreateNew("REPLACE.MAP", FalloutGame.Fallout2);
            var protoA = new ProtoInfo { Pid = 0x00000001, Subtype = 4, Name = "A" };
            var protoB = new ProtoInfo { Pid = 0x00000002, Subtype = 4, Name = "B" };
            var obj = MapObjectFactory.CreateFromProto(map, protoA, 20100, 0, 0, false);
            map.Objects[0].Add(obj);
            MapObjectFactory.AddInventoryItem(map, obj, protoA, 3);
            Check(ProtoReplace.CountInMap(map, 0x00000001, 0x00000002) == 2, "ProtoReplace.CountInMap reports 2 before replace");
            int n = ProtoReplace.ReplaceInMap(map, 0x00000001, 0x00000002);
            Check(n == 2, "ProtoReplace changes the object and its inventory item (" + n + ")");
            Check(map.Objects[0][0].Pid == 0x00000002 && map.Objects[0][0].Inventory[0].Item.Pid == 0x00000002, "ProtoReplace writes the new pid everywhere");
            // Different object type is not replaced.
            var critter = new ProtoInfo { Pid = 0x01000001, Name = "Man" };
            var c = MapObjectFactory.CreateFromProto(map, critter, 20102, 0, 0, false);
            map.Objects[0].Add(c);
            Check(ProtoReplace.ReplaceInMap(map, 0x00000002, 0x01000001) == 0, "ProtoReplace does not replace across object types");
        }

        private static void TestMapChangeSummary()
        {
            var a = FalloutMap.CreateNew("CHG.MAP", FalloutGame.Fallout2);
            var b = a.Clone();
            Check(MapChangeSummary.Changes(a, b, b.Name, null, null).Count == 0, "MapChangeSummary: identical maps report no changes");
            b.EnteringTile = 12345;
            var lines = MapChangeSummary.Changes(a, b, b.Name, null, null);
            Check(lines.Count == 1 && lines[0].Contains("entering tile"), "MapChangeSummary: a changed entering tile is reported (" + string.Join(" | ", lines) + ")");
        }

        private static void TestModConflictReport()
        {
            string root = Path.Combine(Path.GetTempPath(), "modconflict_test");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            string a = Path.Combine(root, "modA");
            string b = Path.Combine(root, "modB");
            Directory.CreateDirectory(Path.Combine(a, "maps"));
            Directory.CreateDirectory(Path.Combine(b, "maps"));
            File.WriteAllText(Path.Combine(a, "maps", "x.map"), "a");
            File.WriteAllText(Path.Combine(b, "maps", "x.map"), "b");
            File.WriteAllText(Path.Combine(b, "maps", "y.map"), "b");
            var lines = ModConflictReport.Conflicts(new[] { a, b });
            Check(lines.Count == 1 && lines[0].StartsWith("maps/x.map"), "ModConflictReport finds the shared file (" + string.Join(" | ", lines) + ")");
            Directory.Delete(root, true);
        }

        private static void TestLayoutDependentIndices()
        {
            int egPid = MapConstants.ExitGridFirstPid;
            string[] egLabels = ObjectLayouts.Labels(egPid, null, 20);
            Check(egLabels.Length >= 5 && egLabels[2] == "Destination tile" && egLabels[3] == "Destination elevation" && egLabels[4] == "Destination rotation",
                "Exit-grid data positions match ObjectLayouts (tile=2, elevation=3, rotation=4)");
            int critterPid = 0x01000001;
            string[] critLabels = ObjectLayouts.Labels(critterPid, null, 20);
            Check(critLabels.Length >= 9 && critLabels[8] == "Hit points",
                "Critter hit points are at data word 8 per ObjectLayouts");
        }

        private static void TestProtoBatch()
        {
            Check(ProtoReplace.BatchCounts(null, null, 1, 2).Count == 0, "ProtoReplace.BatchCounts returns nothing for no game folder");
            int maps, objects;
            maps = ProtoReplace.BatchApply(null, null, 1, 2, out objects);
            Check(maps == 0 && objects == 0, "ProtoReplace.BatchApply does nothing for no game folder");
        }

        private static void TestProtoUsageParse()
        {
            int pid;
            Check(!ProtoUsage.TryParsePid("-5", out pid), "ProtoUsage.TryParsePid rejects negative numbers");
            Check(!ProtoUsage.TryParsePid("-0x5", out pid), "ProtoUsage.TryParsePid rejects negative hex");
            Check(ProtoUsage.TryParsePid("5", out pid) && pid == 5, "ProtoUsage.TryParsePid accepts positive numbers");
        }

        private static void TestZeroPaddedScripts()
        {
            ProtoDatabase db = MakeScriptProtos();
            var map = FalloutMap.CreateNew("PADDED.MAP", FalloutGame.Fallout2);
            var man = MapObjectFactory.CreateFromProto(map, db.ByPid[0x01000001], 20100, 0, 0, false);
            map.Objects[0].Add(man);
            map.AttachObjectScript(man, 3);
            byte[] data = FalloutMapIO.WriteBytes(map, db.SubtypeOf);
            // Critter list: count, then 16 records of 16 words. Fill the 15 padding records with zeros.
            int listStart = FalloutMapIO.HeaderSize + MapConstants.SquareCount * 4 + 4 * 4;
            int padStart = listStart + 4 + 64;
            for (int i = padStart; i < padStart + 15 * 64; i++) data[i] = 0;
            try
            {
                var back = FalloutMapIO.ReadBytes(data, db.SubtypeOf);
                Check(back.Objects[0].Count == 1 && back.Scripts[(int)ScriptType.Critter].Count == 1, "Zero-filled script padding does not hide the objects");
            }
            catch (Exception ex)
            {
                Check(false, "Zero-filled script padding does not hide the objects: " + ex.Message);
            }
        }

        private static string[] RuntimeFilesUsingUnityEditor()
        {
            string dir = Path.Combine(UnityEngine.Application.dataPath, "OFFalloutEditor", "Runtime");
            return Directory.GetFiles(dir, "*.cs")
                .Where(f => File.ReadAllLines(f).Any(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal) && l.Contains("UnityEditor")))
                .Select(Path.GetFileName).ToArray();
        }
    }
}
