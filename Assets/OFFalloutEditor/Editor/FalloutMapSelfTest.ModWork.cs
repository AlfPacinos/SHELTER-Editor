using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Start, open and close mods in a small game folder of its own.</summary>
        private static void TestModWork(string root, GameFileSystem real)
        {
            MakeModGame(root, real);
            string order = Path.Combine(root, "mods", "mods_order.txt"), first = File.ReadAllText(order), data = Path.Combine(root, "data"), mine = Path.Combine(root, "mods", "mymod");
            Directory.CreateDirectory(data);
            File.WriteAllText(Path.Combine(data, "keep.txt"), "x");
            using (GameFileSystem fs = GameFileSystem.Open(root))
            using (var hand = new EditorHand(FalloutMap.CreateNew("CAMP.MAP", FalloutGame.Fallout2), ProtoDatabase.Load(fs), null))
            {
                // TryLoadGameFolder remembers the folder: the user's own one comes back afterwards.
                string folder = PlayerPrefs.GetString("OFFalloutEditor.Play.GameFolder", "");
                string Now() { return hand.Get<GameFileSystem>("gameFs").OpenModName; }
                string Said() { return hand.Get<string>("pendingModalTitle"); }
                try
                {
                    hand.Set("gameFolder", root);
                    hand.Call("TryLoadGameFolder", root, false);
                    hand.Call("OpenMods");
                    hand.Set("newModName", "My Mod!"); hand.Set("newModAuthor", "Me"); hand.Set("newModAbout", "Two\nlines");
                    hand.Call("StartNewMod");
                    ModWork made = ModWork.All(root).SingleOrDefault();
                    // A name with a space becomes my_mod; the second one is simply mymod.
                    Check(Now() == "my_mod" && made != null && made.On && made.Author == "Me" && made.About == "Two\nlines" && File.ReadAllText(order) == first + "my_mod\r\n", "Mods: a new mod gets its folder, its text and the last line of mods_order.txt, and opens");
                    hand.Call("StartNewMod");
                    bool empty = Said() == "Choose another name";
                    hand.Set("newModName", "other"); hand.Call("StartNewMod");
                    bool taken = Said() == "Choose another name";
                    hand.Set("newModName", "mymod"); hand.Call("StartNewMod");
                    Check(empty && taken && Now() == "mymod" && ModWork.All(root).Count == 2, "Mods: no empty name, and no name an installed mod has");

                    var g = hand.Get<GameFileSystem>("gameFs");
                    hand.Call("WriteCurrent", Path.Combine(mine, "maps", "camp.map"), "CAMP.MAP");
                    GameList.Append(g, "scripts/scripts.lst", new[] { "MYGUY.int ; mine" });
                    string tested = GameTestRunner.WriteTestMap(root, hand.Map, new byte[] { 1 }, null, g.WriteFolder);
                    GameTestRunner.WriteTestMap(root, hand.Map, File.ReadAllBytes(tested), null, g.WriteFolder);
                    Check(File.Exists(Path.Combine(mine, "maps", "camp.map")) && File.Exists(Path.Combine(mine, "scripts", "scripts.lst")) && ModPackage.Inside(tested, mine) && Directory.GetFiles(data, "*", SearchOption.AllDirectories).Length == 1, "Mods: maps, lists and test maps go into the open mod, and the data folder stays as it is");
                    hand.Call("WriteCurrent", Path.Combine(mine, "maps", "camp.map"), "CAMP.MAP");
                    ModScan scan = ScanMod(g);
                    Check(scan.Problems.Count == 0 && scan.Files.Count == 3 && scan.Files.All(f => f.On) && scan.Files.All(f => f.Rel == "maps/camp.map" || f.Rel == "scripts/scripts.lst" || f.Rel == "maps/camp.edg"), "Mods: export lists what the open mod holds (" + string.Join(", ", scan.Files.Select(f => f.Rel + (f.On ? "+" : "-"))) + ")");
                    hand.Set("modGame", ""); hand.Call("OpenModExport");
                    Check(hand.Get<string>("modName") == "mymod", "Mods: export takes the name of the open mod");
                    hand.Set("modExportOpen", false); hand.Set("modScanRun", null);

                    TestModInTheWay(hand, root, data, mine);
                    hand.Call("SwitchMod", (object)null);
                    bool closed = Now() == null && ModWork.IsOn(root, "mymod") && hand.Get<GameFileSystem>("gameFs").WriteFolder == data && hand.Get<string>("currentPath") == null;
                    hand.Call("SwitchMod", "my_mod");
                    bool other = Now() == "my_mod" && hand.Get<GameFileSystem>("gameFs").FileExists("maps/camp.map");
                    TestModMove(hand, root, data);
                    foreach (ModWork m in ModWork.All(root)) hand.Call("AskSwitchOn", m, false);
                    Check(closed && other && Now() == null && File.ReadAllText(order) == first && !hand.Get<GameFileSystem>("gameFs").FileExists("maps/camp.map"), "Mods: open, close and switch off; mods_order.txt is as before (" + closed + " " + other + ")");
                }
                finally
                {
                    foreach (string key in new[] { "OpenMod.", "GameExe." }) PlayerPrefs.DeleteKey("OFFalloutEditor.Play." + key + Path.GetFullPath(root).ToLowerInvariant());
                    if (folder.Length > 0) PlayerPrefs.SetString("OFFalloutEditor.Play.GameFolder", folder); else PlayerPrefs.DeleteKey("OFFalloutEditor.Play.GameFolder");
                    PlayerPrefs.Save();
                    var last = hand.Get<GameFileSystem>("gameFs");
                    if (last != null) last.Dispose();
                    var canvas = hand.Get<MapCanvasView>("canvas");
                    if (canvas.Art != null) { canvas.Art.Dispose(); canvas.Art = null; }
                }
            }
        }

        /// <summary>The data folder wins over every mod: a save that the game would not see must say so and lose nothing.</summary>
        private static void TestModInTheWay(EditorHand hand, string root, string data, string mine)
        {
            byte[] old = ModLatin.GetBytes("[Map 000]\r\nlookup_name=Town\r\nmap_name=town\r\n");
            string there = Path.Combine(data, "data", "maps.txt"), copy = Path.Combine(mine, "data", "maps.txt");
            PutModFile(root, "data/data/maps.txt", old);
            var g = hand.Get<GameFileSystem>("gameFs");
            string told = null;
            try { GameList.Append(g, "data/maps.txt", new[] { "; more" }); } catch (IOException ex) { told = ex.Message; }
            bool safe = told != null && told.Contains("Set aside") && File.ReadAllBytes(there).SequenceEqual(old) && File.Exists(copy) && File.ReadAllBytes(copy).SequenceEqual(old);
            List<KeyValuePair<string, string>> hidden = g.HiddenFiles();
            hand.Call("MoveAside", hidden.Select(h => h.Value).ToList(), new Func<string, bool>(ModWork.SetAside), "Set aside");
            g = hand.Get<GameFileSystem>("gameFs");
            GameList.Append(g, "data/maps.txt", new[] { "; more" });
            bool saved = !File.Exists(there) && g.OpenModName == "mymod" && ModLatin.GetString(g.ReadFile("data/maps.txt")).EndsWith("; more\r\n") && g.HiddenFiles().Count == 0;
            List<string> aside = ModWork.Aside(data);
            hand.Call("MoveAside", aside, new Func<string, bool>(ModWork.PutBack), "Put back");
            Check(safe && hidden.Count == 1 && saved && aside.Count == 1 && File.ReadAllBytes(there).SequenceEqual(old), "Mods: a file of the data folder in the way is told, set aside and put back (" + safe + " " + hidden.Count + " " + saved + " " + aside.Count + ")");
        }
    }
}
