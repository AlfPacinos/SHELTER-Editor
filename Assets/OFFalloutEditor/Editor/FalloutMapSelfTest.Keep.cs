using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace OFFalloutEditor
{
    /// <summary>What stays when the editor closes or stops: open maps, autosave. Also replacing words, reports and the move check.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static string EditorFolder(string name)
        {
            return (string)typeof(FalloutMapPlayEditor).GetProperty(name, BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        }

        private static void TestKeep(GameFileSystem fs, ProtoDatabase db, GameArt art)
        {
            TestSessionTabs(fs, db, art);
            TestAutosave(fs, db, art);
            TestReplaceWords(db, art);
            TestFoundInside(fs, db, art);
            TestMoveCheck(fs, art);
            TestSnapshots(fs, db, art);
            TestEveryMap(fs, db, art);
            TestKeptCopies(fs, db, art);
            string hidden = ErrorLog.HidePaths("[2026] Error: C:\\Users\\Some One\\My Mods\\a.map and D:/Games/Fallout 2/data/b.msg (at C:/x/y.cs:12) \\\\server\\share\\c.txt");
            Check(!hidden.Contains("Some One") && !hidden.Contains("Games") && !hidden.Contains("server") && hidden.Contains("a.map") && hidden.Contains("b.msg") && hidden.Contains("y.cs:12"),
                "Error report: folders are left out, file names stay: " + hidden);
            var steps = new MapHistory();
            FalloutMap map = FalloutMap.CreateNew("H.MAP", FalloutGame.Fallout2);
            steps.Reset(map);
            foreach (string label in new[] { "Paint", null })
            {
                map.EnteringTile++;
                steps.Commit(map, null, label);
                if (label != null) steps.Undo();
            }
            Check(steps.UndoLabels.SequenceEqual(new[] { "Map edit" }), "History: a step without a name does not take the name of the step before");
        }

        private static EditorHand EmptyEditor(GameFileSystem fs, ProtoDatabase db, GameArt art)
        {
            var hand = new EditorHand(FalloutMap.CreateNew("NEWMAP.MAP", FalloutGame.Fallout2), db, art);
            hand.Set("gameFs", fs); hand.Set("gameFolder", fs.GameRoot);
            hand.Call("AddActiveTab");
            return hand;
        }

        private static string[] WriteTestMaps(string dir, ProtoDatabase db, params string[] names)
        {
            Directory.CreateDirectory(dir);
            return names.Select(n =>
            {
                string path = Path.Combine(dir, n + ".map");
                File.WriteAllBytes(path, FalloutMapIO.WriteBytes(FalloutMap.CreateNew(n + ".MAP", FalloutGame.Fallout2), db.SubtypeOf));
                return path;
            }).ToArray();
        }

        private static void TestSessionTabs(GameFileSystem fs, ProtoDatabase db, GameArt art)
        {
            string dir = Path.Combine(Path.GetTempPath(), "of_session"), kept = EditorFolder("RecoveryDir");
            string[] files = WriteTestMaps(dir, db, "AA", "BB", "CC");
            Func<EditorHand, string> tabs = h => string.Join(" ", h.Get<List<MapTab>>("mapTabs").Select(t => t.Name.Replace(".MAP", "")));
            using (EditorHand hand = EmptyEditor(fs, db, art))
            {
                // A new map that was never saved stands in front, and is not kept: it must not shift the open tab.
                hand.Map.Name = "OWN.MAP";
                foreach (string f in files) hand.Call("TryLoadMapFile", f);
                hand.Call("SwitchToTab", 2);
                hand.Get<MapCanvasView>("canvas").Zoom = 0.37f;
                hand.Call("SaveSession");
            }
            using (EditorHand hand = EmptyEditor(fs, db, art))
            {
                hand.Call("RestoreSession");
                float zoom = hand.Get<MapCanvasView>("canvas").Zoom;
                bool same = tabs(hand) == "AA BB CC" && hand.Map.Name == "BB.MAP" && Math.Abs(zoom - 0.37f) < 0.001f;
                hand.Call("OpenOrShow", files[2]);
                Check(same && tabs(hand) == "AA BB CC" && hand.Map.Name == "CC.MAP", "Session: the same tab is open again with its zoom, and an open file is not opened twice (" + tabs(hand) + ", " + zoom + ")");
                hand.Call("SwitchToTab", 0);
                hand.Map.EnteringTile = 777; hand.Set("dirty", true);
                hand.Call("KeepUnsavedMap", kept); hand.Call("SaveSession");
            }
            using (EditorHand hand = EmptyEditor(fs, db, art))
            {
                hand.Call("RecoverUnsavedMap", kept); hand.Call("RestoreSession");
                Check(tabs(hand) == "AA BB CC" && hand.Map.Name == "AA.MAP" && hand.Map.EnteringTile == 777, "Session: an unsaved map comes back once, in front of the others (" + tabs(hand) + ")");
                foreach (MapTab t in hand.Get<List<MapTab>>("mapTabs")) t.Dirty = false;
            }
            Directory.Delete(dir, true);
        }

        private static void TestAutosave(GameFileSystem fs, ProtoDatabase db, GameArt art)
        {
            string dir = EditorFolder("AutosaveDir");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            using (EditorHand hand = EmptyEditor(fs, db, art))
            {
                hand.Map.EnteringTile = 555; hand.Set("dirty", true);
                hand.Set("graph", DialogueGraph.CreateNew("KEEPTEST")); hand.Set("graphDirty", true);
                hand.Call("AutosaveNow");
                bool kept = MapRecovery.Exists(dir) && File.Exists(Path.Combine(dir, "dialogue.json"));
                using (EditorHand next = EmptyEditor(fs, db, art))
                {
                    next.Call("RecoverAutosave", dir); next.Call("RecoverOtherWork", dir);
                    bool back = next.Map.EnteringTile == 555 && next.Get<bool>("dirty") && !MapRecovery.Exists(dir);
                    bool told = next.Get<string>("pendingModalTitle") == "Unsaved work was kept" && Directory.GetFiles(dir, "dialogue.json", SearchOption.AllDirectories).Length == 1;
                    Check(kept && back && told && !File.Exists(Path.Combine(dir, "dialogue.json")), "Autosave: a map comes back after a crash, and other work is put aside with a message " + kept + back + told);
                    foreach (MapTab t in next.Get<List<MapTab>>("mapTabs")) t.Dirty = false;
                }
                hand.Call("AutosaveNow");
                hand.Set("dirty", false); hand.Set("graphDirty", false);
                hand.Call("AutosaveNow");
                Check(Directory.GetFiles(dir).Length == 0, "Autosave: what is saved by now does not stay as an old copy");
            }
            Directory.Delete(dir, true);
        }

        private static void TestReplaceWords(ProtoDatabase db, GameArt art)
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_replace_" + Guid.NewGuid().ToString("N"));
            try
            {
                WriteTestText(Path.Combine(temp, "Master.dat", "ART", "x.txt"), "A");
                WriteTestText(Path.Combine(temp, "Master.dat", "data", "maps.txt"), "M");
                WriteTestText(Path.Combine(temp, "Master.dat", "text", "english", "dialog", "one.msg"), "{100}{}{Hello Klint, KLINT!}\r\n{101}{}{Bye.}\r\n");
                WriteTestText(Path.Combine(temp, "data", "text", "english", "dialog", "two.msg"), "{100}{}{Ask Klint.}\r\n");
                using (GameFileSystem fs = GameFileSystem.Open(temp))
                using (EditorHand hand = EmptyEditor(fs, db, art))
                {
                    hand.Set("dialogueNames", fs.ListDialogueNames());
                    hand.Set("findKind", 0); hand.Set("findText", "klint"); hand.Set("findReplace", "Bob");
                    hand.Call("PreviewReplace");
                    string one = Path.Combine(temp, "data", "text", "english", "dialog", "one.msg"), two = Path.Combine(Path.GetDirectoryName(one), "two.msg");
                    int seen = hand.Get<int>("findReplaceHits");
                    // Another word after the preview: nothing may be written.
                    hand.Set("findText", "bye"); hand.Call("ApplyReplace");
                    bool waits = !File.Exists(one);
                    hand.Set("findText", "klint"); hand.Call("OpenDialogue", "TWO.MSG"); hand.Call("ApplyReplace");
                    string first = File.Exists(one) ? File.ReadAllText(one) : "", open = hand.Get<DialogueDocument>("dialogueDoc").Entries[0].Text;
                    bool words = first.Contains("Hello Bob, Bob!") && first.Contains("Bye.");
                    Check(seen == 3 && waits && words && File.ReadAllText(two).Contains("Ask Bob.") && File.Exists(two + ".bak") && open == "Ask Bob.",
                        "Replace words: only what the preview showed is written, with a backup, and an open text follows (" + seen + " " + waits + " " + words + " " + open + ")");
                }
            }
            finally { try { Directory.Delete(temp, true); } catch (IOException) { } }
        }

        private static void TestFoundInside(GameFileSystem fs, ProtoDatabase db, GameArt art)
        {
            using (EditorHand hand = EmptyEditor(fs, db, art))
            {
                hand.Set("findKind", 3); hand.Set("findText", "Stimpak"); hand.Call("RunFind");
                var hit = hand.Get<List<(string where, string line, int tile, int elevation, int pid)>>("findHits").First(h => h.line.StartsWith("inside a container"));
                hand.Call("ShowFound", hit.where, hit.tile, hit.elevation, hit.pid);
                MapObject box = hand.Get<MapObject>("selectedObject");
                hand.Call("ShowFoundPlace", "location: Klamath");
                var places = hand.Get<WorldLocations>("worldLocations");
                int at = hand.Get<int>("selLocation");
                Check(box != null && box.Tile == hit.tile && box.Inventory.Count > 0 && hand.Get<bool>("worldMapOpen") && at >= 0 && places.Locations[at].Name == "Klamath",
                    "Find text: a thing in a box selects the box, and a place opens the world map there (" + hit.where + " " + hit.tile + " " + (box == null ? "no box" : box.Tile + "") + " place " + at + ")");
            }
        }

        private static void TestSnapshots(GameFileSystem fs, ProtoDatabase db, GameArt art)
        {
            string dir = MapSnapshots.Dir;
            foreach (MapSnapshots.Info old in MapSnapshots.List(dir).Where(i => i.Name.StartsWith("self test"))) MapSnapshots.Delete(dir, old.Name);
            using (EditorHand hand = EmptyEditor(fs, db, art))
            {
                hand.Map.Name = "SNAP.MAP"; hand.Map.EnteringTile = 4321;
                foreach (string typed in new[] { "self test: a/b. ", "self test: a/b" }) { hand.Set("snapshotName", typed); hand.Call("SaveSnapshot"); }
                string[] names = MapSnapshots.List(dir).Select(i => i.Name).Where(n => n.StartsWith("self test")).ToArray();
                hand.Map.EnteringTile = 1; hand.Set("dirty", true);
                hand.Call("OpenSnapshot", "self test_ a_b");
                var tabs = hand.Get<List<MapTab>>("mapTabs");
                bool opened = tabs.Count == 2 && tabs[0].Map.EnteringTile == 1 && hand.Map.EnteringTile == 4321 && hand.Map.Name == "SNAP.MAP";
                foreach (string n in names) MapSnapshots.Delete(dir, n);
                bool gone = !Directory.GetDirectories(dir, "self test*").Any();
                Check(names.SequenceEqual(new[] { "self test_ a_b 2", "self test_ a_b" }) && opened && gone,
                    "Snapshots: a copy opens in a new tab beside the changed map, two never share a name, and Delete removes them (" + string.Join(", ", names) + ")");
                foreach (MapTab t in tabs) t.Dirty = false;
            }
        }

        private static void TestMoveCheck(GameFileSystem fs, GameArt art)
        {
            var cutter = new SpriteSheet(art.PaletteArgb);
            string said = "";
            int faults = 0;
            foreach (string critter in new[] { "hmjmps", "maddog", "mascrp" })
            {
                string[] codes = new[] { "aa", "ab", "ao", "aq", "ba", "cj" }.Where(c => CritterPlace.ReadPlaced(fs, critter, c) != null).ToArray();
                CharacterProject p = FromOriginal(fs, art, cutter, critter, codes);
                CritterCheck.Result r = CritterCheck.Run(p, SetOf(p, cutter));
                faults += r.Errors;
                said += " " + critter + ": " + string.Join("; ", r.Lines.Select(l => l.Code + " " + l.Text));
            }
            Check(faults == 0, "Check moves: critters of the game itself have no faults." + said);
            CharacterProject bad = FromOriginal(fs, art, cutter, "hmjmps", "aa", "ba");
            CharacterSheet stand = bad.Sheets.First(s => s.Code == "aa");
            int half = stand.FootX;
            stand.GapX += stand.CellW - half; stand.CellW = half; stand.FootX = half - 1;
            CritterCheck.Result cut = CritterCheck.Run(bad, SetOf(bad, new SpriteSheet(art.PaletteArgb)));
            bad.Sheets.First(s => s.Code == "ba").Scale = 2;
            CritterCheck.Result broken = CritterCheck.Run(bad, SetOf(bad, new SpriteSheet(art.PaletteArgb)));
            Check(cut.Lines.Any(l => l.Code == "aa" && l.Text.Contains("edge of their cell")) && broken.HasError("ba"), "Check moves: a figure cut by its cell and a sheet that cannot be cut are found (" + string.Join("; ", cut.Lines.Concat(broken.Lines).Select(l => l.Code + " " + l.Text)) + ")");
        }
    }
}
