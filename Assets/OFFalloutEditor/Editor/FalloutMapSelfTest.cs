using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Batch-mode checks. Run with -executeMethod OFFalloutEditor.FalloutMapSelfTest.Run.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static readonly List<string> Lines = new List<string>();
        private static int failures;

        private static void TestGameData(string gameFolder)
        {
            if (string.IsNullOrEmpty(gameFolder) || !Directory.Exists(gameFolder))
            {
                Lines.Add("SKIP game data tests: folder not found: " + gameFolder);
                return;
            }
            using (var vfs = GameFileSystem.Open(gameFolder))
            {
                Lines.Add("INFO Game folder: " + vfs.GameRoot + "; archives: " + vfs.ArchiveSummary + "; Fallout 1: " + vfs.IsFallout1);
                Check(vfs.HasArchives, "Game folder archives open");
                bool hasModsOrder = File.Exists(Path.Combine(vfs.GameRoot, "mods", "mods_order.txt"));
                Lines.Add("INFO mods loaded: " + vfs.ModNames.Count + (vfs.ModNames.Count > 0 ? " (" + vfs.ModSummary + ")" : ""));
                if (hasModsOrder) Check(vfs.ModNames.Count > 0, "Mods from mods/mods_order.txt are loaded (" + vfs.ModNames.Count + ")");
                string engine = GameTestRunner.FindEngine(vfs.GameRoot);
                if (engine != null && GameTestRunner.IsFallout2Engine(engine)) Check(true, "Fallout 2 engine is found for Test in Game (" + engine + ")");
                else Lines.Add("SKIP no Fallout 2 engine in " + vfs.GameRoot + " (found: " + (engine ?? "none") + "); Test in Game is not available there");
                var db = ProtoDatabase.Load(vfs);
                Lines.Add("INFO prototypes loaded: " + db.LoadedFileCount + ", missing: " + db.MissingFileCount + ", scripts: " + db.ScriptNames.Length + ", tiles: " + db.TileNames.Length + ", archives: " + vfs.ArchiveSummary);
                Check(db.LoadedFileCount > 500, "Prototype database loads from the game archives");
                CheckMiscProtosHaveNoScript(db, "");
                Check(db.MissingFileCount == 0, "All prototype files listed in the loaded prototype lists are found");
                Check(db.ScriptNames.Length > 500, "scripts.lst loads from the game archives");
                Check(db.TileNames.Length > 100, "tiles.lst loads from the game archives");
                TestDialogueFiles(vfs);
                if (vfs.ModNames.Any(n => n.Equals("rpu.dat", StringComparison.OrdinalIgnoreCase)))
                {
                    Check(vfs.ListDialogueNames().Count > 802, "Dialogue files from mods are listed (rpu.dat)");
                    if (vfs.ModNames.Any(n => n.Equals("rpu_y_ecco.dat", StringComparison.OrdinalIgnoreCase)))
                    {
                        string[] itemList = ProtoDatabase.SplitLines(vfs.ReadFile("proto/items/items.lst"));
                        int itemLines = itemList.Count(l => l.Trim().Length > 0);
                        Check(itemLines > 596, "Later mods override earlier mods (rpu_y_ecco.dat items.lst has " + itemLines + " entries)");
                    }
                    byte[] modMap = vfs.ReadMapForEdit("ABBASEM.MAP");
                    Check(modMap != null, "A map from the RPU mod archive opens (ABBASEM.MAP)");
                    if (modMap != null) TestRealMap("ABBASEM.MAP", modMap, db);
                }
                TestGeneratedMaps(db, FalloutGame.Fallout2, "");
                List<ProtoInfo> containers = InventorySorter.ContainerProtos(db);
                Lines.Add("INFO storage container prototypes found: " + containers.Count + (containers.Count > 0 ? " (default: " + InventorySorter.PickDefaultContainer(db).DisplayLabel + ")" : ""));
                Check(containers.Count > 0 && InventorySorter.PickDefaultContainer(db) != null, "Storage container prototypes are found in the Fallout 2 game data");
                var names = vfs.ListMapNames();
                Lines.Add("INFO map names found: " + names.Count + " (" + string.Join(", ", names.Take(12).ToArray()) + (names.Count > 12 ? ", ..." : "") + ")");
                Check(names.Count >= 5, "Map names are listed from archives and loose files");

                var wanted = new[] { "ARROYO.MAP", "DENBUS1.MAP", "KLAMATH.MAP", "NCR1.MAP", "VAULT13.MAP", "MODMAIN.MAP", "ARVILLAG.MAP", "KLATOXCV.MAP" };
                foreach (string name in wanted)
                {
                    byte[] source = vfs.ReadMapForEdit(name);
                    if (source == null) { Lines.Add("SKIP map not found: " + name); continue; }
                    TestRealMap(name, source, db);
                }
                int tested = 0, failed = 0, skipped = 0;
                foreach (string name in names)
                {
                    if (tested >= 12) break;
                    if (wanted.Contains(name)) continue;
                    byte[] source = vfs.ReadMapForEdit(name);
                    if (source == null) continue;
                    try
                    {
                        var m = FalloutMapIO.ReadBytes(source, db.SubtypeOf);
                        byte[] written = FalloutMapIO.WriteBytes(m, db.SubtypeOf);
                        ReportSourceMatch(name, source, written, db);
                        var again = FalloutMapIO.ReadBytes(written, db.SubtypeOf);
                        if (m.AllTopLevelObjects().Count() != again.AllTopLevelObjects().Count()) { failed++; Lines.Add("FAIL extra map " + name + ": object count changed"); }
                        else tested++;
                    }
                    catch (Exception ex)
                    {
                        // Loose save maps may use prototypes from mods that are not installed.
                        if (ex.Message.Contains("was not found in the game data")) { skipped++; continue; }
                        failed++;
                        Lines.Add("FAIL extra map " + name + ": " + ex.Message);
                    }
                }
                Lines.Add("INFO extra maps: " + tested + " rewritten, " + skipped + " skipped for missing prototypes");
                Check(failed == 0 && tested >= 12, "Extra sample maps parse and rewrite (" + tested + " tested)");
            }
        }

        private static void TestDialogueFormat()
        {
            var doc = DialogueDocument.CreateNew("testdial");
            doc.Entries.Add(new DialogueEntry { Id = 100, Text = "Hello there." });
            doc.Entries.Add(new DialogueEntry { Id = 200, Sound = "TEST", Text = "Line with, comma and 'quote'." });
            byte[] bytes = doc.WriteBytes();
            string text = Encoding.ASCII.GetString(bytes);
            Check(doc.Name == "TESTDIAL.MSG" && text.Contains("{100}{}{Hello there.}\r\n") && text.Contains("{200}{TEST}{Line with, comma and 'quote'.}\r\n"), "Dialogue file writes the {id}{sound}{text} format");
            var back = DialogueDocument.Read("TESTDIAL.MSG", bytes);
            Check(back.Entries.Count == 2 && back.Entries[0].Id == 100 && back.Entries[0].Text == "Hello there." && back.Entries[1].Sound == "TEST" && back.Entries[1].Text == "Line with, comma and 'quote'.", "Dialogue file parse round-trips ids, sound and text");
            Check(back.WriteBytes().SequenceEqual(bytes), "Dialogue file is byte-stable after read and write");
            var multi = DialogueDocument.Read("WRAP.MSG", Encoding.ASCII.GetBytes("{300}{}{First part\r\nsecond part}\r\n"));
            Check(multi.Entries.Count == 1 && multi.Entries[0].Text == "First part second part", "Dialogue continuation lines join into one message");
            var dup = DialogueDocument.CreateNew("DUP.MSG");
            dup.Entries.Add(new DialogueEntry { Id = 1, Text = "a" });
            dup.Entries.Add(new DialogueEntry { Id = 1, Text = "b" });
            Check(dup.Validate().Any(p => p.Contains("more than once")), "Duplicate dialogue ids are reported");
            string err;
            Check(!DialogueDocument.IsValidName("TOO_LONG_NAME.MSG", out err) && DialogueDocument.IsValidName("DENBUS1.MSG", out err), "Dialogue 8.3 file names are checked");
        }

        private static void TestGameRunnerConfig()
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_runner_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                string original = "[Graphics]\r\nMode=0\r\n[Misc]\r\nWorldMapSlots=21\r\n;StartingMap=\r\nVersionString=TEST\r\n[Debugging]\r\nDebugMode=0\r\n";
                File.WriteAllText(GameTestRunner.ConfigPath(temp), original);
                string error;
                Check(GameTestRunner.ApplyStartingMap(temp, "TESTMAP.MAP", out error), "Starting map is written to ddraw.ini");
                string changed = File.ReadAllText(GameTestRunner.ConfigPath(temp));
                Check(changed == "[Graphics]\r\nMode=0\r\n[Misc]\r\nWorldMapSlots=21\r\nStartingMap=TESTMAP.MAP\r\nVersionString=TEST\r\n[Debugging]\r\nDebugMode=0\r\n", "StartingMap replaces the old [Misc] line and keeps other keys");
                Check(GameTestRunner.HasSavedConfig(temp) && File.ReadAllText(GameTestRunner.BackupPath(temp)) == original, "First StartingMap change keeps the original ddraw.ini as a backup");
                GameTestRunner.ApplyStartingMap(temp, "OTHER.MAP", out error);
                Check(File.ReadAllText(GameTestRunner.ConfigPath(temp)).Contains("StartingMap=OTHER.MAP") && File.ReadAllText(GameTestRunner.BackupPath(temp)) == original, "Second StartingMap change keeps the first backup");
                string message;
                Check(GameTestRunner.RestoreConfig(temp, out message) && File.ReadAllText(GameTestRunner.ConfigPath(temp)) == original && !GameTestRunner.HasSavedConfig(temp), "Restore Game Config puts the original ddraw.ini back");
            }
            finally
            {
                if (Directory.Exists(temp)) Directory.Delete(temp, true);
            }
        }

        private static void TestDialogueFiles(GameFileSystem vfs)
        {
            List<string> names = vfs.ListDialogueNames();
            Lines.Add("INFO dialogue files found: " + names.Count);
            Check(names.Count > 100, "Dialogue .MSG names are listed from the game data");
            byte[] raw = names.Count > 0 ? vfs.ReadFile(DialogueDocument.Folder + "/" + names[0].ToLowerInvariant()) : null;
            DialogueDocument doc = DialogueDocument.Read(names.Count > 0 ? names[0] : "NONE.MSG", raw);
            Check(doc.Entries.Count > 0, "A real Fallout 2 dialogue file is read (" + names.Count + " files listed, " + doc.Entries.Count + " lines in " + doc.Name + ")");
            DialogueDocument again = DialogueDocument.Read(doc.Name, doc.WriteBytes());
            bool same = again.Entries.Count == doc.Entries.Count && !doc.Entries.Any(e => e.Text.Contains("#"));
            for (int i = 0; same && i < doc.Entries.Count; i++)
                same = again.Entries[i].Id == doc.Entries[i].Id && again.Entries[i].Sound == doc.Entries[i].Sound && again.Entries[i].Text == doc.Entries[i].Text;
            Check(same, "A real Fallout 2 dialogue file keeps all entries after read and write");
        }

        private static void TestGeneratedMaps(ProtoDatabase db, FalloutGame game, string label)
        {
            foreach (GeneratedMapStyle style in new[] { GeneratedMapStyle.Town, GeneratedMapStyle.Wasteland, GeneratedMapStyle.Cave })
            {
                var p = new MapGeneratorParameters
                {
                    Game = game,
                    Name = "GENTEST.MAP",
                    Seed = 11,
                    Style = style,
                    AreaPercent = 70,
                    ElevationCount = 1,
                    Buildings = 5,
                    SceneryCount = 12,
                    CritterCount = 5,
                    ItemCount = 5
                };
                var map = FalloutMap.CreateNew(p.Name, p.Game);
                string summary = MapGenerator.Generate(map, p, db);
                var issues = MapValidator.Validate(map, CompatibilityOptions.Sfall | CompatibilityOptions.HiResPatch, db, MapEdgeFile.CreateDefault(map));
                ValidationIssue firstError = issues.FirstOrDefault(i => i.Severity == IssueSeverity.Error);
                Check(firstError == null, label + "Generated " + style + " map has no validation errors" + (firstError == null ? "" : ": " + firstError.Message));
                var back = FalloutMapIO.ReadBytes(FalloutMapIO.WriteBytes(map, db.SubtypeOf), db.SubtypeOf);
                bool same = back.AllTopLevelObjects().Count() == map.AllTopLevelObjects().Count() && back.EnteringTile == map.EnteringTile && back.EnteringElevation == 0;
                Check(same, label + "Generated " + style + " map writes and reads back");
                Check(FalloutMapIO.WriteBytes(back, db.SubtypeOf).SequenceEqual(FalloutMapIO.WriteBytes(map, db.SubtypeOf)), label + "Generated " + style + " map is byte-stable after read and write");
                var map2 = FalloutMap.CreateNew(p.Name, p.Game);
                MapGenerator.Generate(map2, p, db);
                Check(FalloutMapIO.WriteBytes(map2, db.SubtypeOf).SequenceEqual(FalloutMapIO.WriteBytes(map, db.SubtypeOf)), label + "Generated " + style + " map is the same for the same seed");
                Lines.Add("INFO " + label + " " + summary);
            }
        }

        private static void TestRealMap(string name, byte[] source, ProtoDatabase db)
        {
            try
            {
                var map = FalloutMapIO.ReadBytes(source, db.SubtypeOf);
                int objCount = map.AllTopLevelObjects().Count();
                byte[] written = FalloutMapIO.WriteBytes(map, db.SubtypeOf);
                var again = FalloutMapIO.ReadBytes(written, db.SubtypeOf);
                bool same = again.Version == map.Version && again.Name == map.Name && again.EnteringTile == map.EnteringTile &&
                            again.EnteringElevation == map.EnteringElevation && again.ScriptIndex == map.ScriptIndex &&
                            again.AllTopLevelObjects().Count() == objCount && again.Tiles[0] != null == (map.Tiles[0] != null);
                for (int i = 0; i < 5; i++) same &= again.Scripts[i].Count == map.Scripts[i].Count;
                bool stable = written.SequenceEqual(FalloutMapIO.WriteBytes(again, db.SubtypeOf));
                ReportSourceMatch(name, source, written, db);
                var issues = MapValidator.Validate(map, CompatibilityOptions.Sfall | CompatibilityOptions.HiResPatch, db, MapEdgeFile.CreateDefault(map));
                int errors = issues.Count(i => i.Severity == IssueSeverity.Error);
                int warnings = issues.Count(i => i.Severity == IssueSeverity.Warning);
                Lines.Add("INFO map " + name + ": v" + map.Version + ", " + objCount + " objects, " + map.PresentElevations().Length + " elevation(s), " + map.ScriptIndex + " map-script, " + errors + " validation error(s), " + warnings + " warning(s)");
                foreach (var issue in issues.Where(i => i.Severity == IssueSeverity.Error).Take(6)) Lines.Add("   ERROR: " + issue.Message);
                Check(same, "Real map " + name + " parses and rewrites");
                Check(stable, "Real map " + name + " is byte-stable after one rewrite");
                Check(errors == 0, "Real map " + name + " validates with no errors");
            }
            catch (Exception ex)
            {
                failures++;
                Lines.Add("FAIL real map " + name + ": " + ex.Message);
            }
        }
    }
}
