using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Which folder is a game, a mod that borrows the game above it, or loose files.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestGameFolders()
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_folders_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            string game = Path.Combine(temp, "Fallout 2"), mod = Path.Combine(game, "Rising"), files = Path.Combine(mod, "mods", "mr");
            try
            {
                foreach (string d in new[] { files, Path.Combine(mod, "data"), Path.Combine(temp, "empty") }) Directory.CreateDirectory(d);
                WriteTestDat(Path.Combine(game, "master.dat"), "maps/old.map", "OLD");
                WriteTestDat(Path.Combine(game, "critter.dat"), "art/critters/a.frm", "A");
                const string settings = "[system]\r\ncritter_dat=..\\critter.dat\r\nmaster_dat=..\\master.dat\r\nmaster_patches=data\r\n";
                WriteTestText(Path.Combine(mod, "fallout2.cfg"), settings);
                WriteTestText(Path.Combine(mod, "mods", "mods_order.txt"), "mr");
                WriteTestText(Path.Combine(files, "maps", "new.map"), "NEW");
                WriteTestText(Path.Combine(files, "data", "ai.txt"), "x");
                using (GameFileSystem fs = GameFileSystem.Open(mod))
                    Check(GameFileSystem.SameFolder(fs.GameRoot, mod) && fs.HasMaster && fs.HasCritters && fs.FileExists("maps/new.map") && fs.FileExists("maps/old.map"),
                        "Game folder: a mod in a folder of its own is opened with the game its settings name");
                bool Leads(string from, bool filesToo, string to) { return GameFileSystem.SameFolder(GameFolder.Meant(from, filesToo, out _), to); }
                Check(Leads(files, false, mod) && Leads(Path.Combine(mod, "data"), true, mod) && Leads(Path.Combine(mod, "mods"), true, mod)
                    && Leads(Path.Combine(files, "maps"), false, mod), "Game folder: a folder inside a game or mod leads to it");
                string kinds = GameFolder.KindOf(files) + ", " + GameFolder.KindOf(mod) + ", " + GameFolder.KindOf(game);
                Check(Leads(files, true, files) && kinds == "files of a mod, Fallout 2 mod, Fallout 2", "Game folder: loose files of a mod can be a source (" + kinds + ")");
                bool two = GameFolder.Meant(temp, true, out string which) == null && which.Contains("more than one game") && which.Contains(mod);
                WriteTestText(Path.Combine(mod, "fallout2.cfg"), "[system]\r\nmaster_dat=master.dat\r\n");
                Check(two && GameFolder.IsModOfAnother(mod), "Game folder: two games below are named, and a mod with plain settings finds the game above it");
                Check(GameFileSystem.SameFolder(GameFileSystem.FindGameRootOf(Path.Combine(files, "maps", "new.map")), mod),
                    "Game folder: a map of such a mod is opened with the mod");
                Check(GameFolder.Meant(Path.Combine(temp, "empty"), true, out string why) == null && why.Contains("No game and no mod"),
                    "Game folder: an empty folder is refused with a reason");
                using (GameFileSystem fs = GameFileSystem.OpenProject(Path.Combine(temp, "project"), new[] { files, game }))
                    Check(fs.HasMaster && fs.FileExists("maps/new.map") && fs.FileExists("maps/old.map"), "Project: loose files of a mod go over the game below them");
                TestAddSource(mod, files);
            }
            finally { try { Directory.Delete(temp, true); } catch (IOException) { } }
            TestModsWithoutGame();
        }

        private static void TestAddSource(string mod, string files)
        {
            using (var hand = new EditorHand(FalloutMap.CreateNew("SOURCE.MAP", FalloutGame.Fallout2), null, null))
            {
                var list = new List<string>();
                foreach (string pick in new[] { mod, files, Path.Combine(mod, "data"), mod + "\\" }) hand.Call("AddSource", list, pick);
                string got = string.Join(", ", list.Select(Path.GetFileName));
                Check(list.Count == 2 && got == "Rising, mr", "Project: a mod and its files are added as sources, each once (" + got + ")");
            }
        }
    }
}
