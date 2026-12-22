using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the written mod: read back, installed in another game folder, and through the screen.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>A clean game with the zip unpacked into it. The line for mods_order.txt only when given.</summary>
        private static GameFileSystem InstallMod(GameFileSystem real, string root, string zip, string line)
        {
            DeleteGameFolder(root);
            MakeModGame(root, real);
            foreach (var f in ModPackage.ReadZip(zip)) PutModFile(root, f.Key, f.Value);
            if (line != null) File.AppendAllText(Path.Combine(root, "mods", "mods_order.txt"), line + "\r\n");
            return GameFileSystem.Open(root);
        }

        private static void TestModWrite(GameFileSystem fs, GameFileSystem real, string at, string outside)
        {
            ModScan scan = ScanMod(fs);
            ProtoDatabase db = ProtoDatabase.Load(fs);
            string clean = Path.Combine(at, "player");
            foreach (ModLayout layout in new[] { ModLayout.Sfall, ModLayout.Loose })
            {
                var p = new ModPackage(fs, scan.Files) { Name = layout == ModLayout.Sfall ? "my_town" : "loose_town", Layout = layout, About = "A better town." };
                List<string> problems = p.Write(outside, db.SubtypeOf);
                Dictionary<string, byte[]> folder = ModPackage.ReadFolder(p.FolderIn(outside)), zip = ModPackage.ReadZip(p.ZipIn(outside));
                Check(problems.Count == 0 && folder.Count == p.Files.Count + 1 && zip.Count == folder.Count && folder.All(f => zip[f.Key].SequenceEqual(f.Value)), layout + ": the folder and the .zip hold the same " + folder.Count + " files " + string.Join(" ", problems));
                string readme = System.Text.Encoding.ASCII.GetString(folder[p.ReadmeName]), prefix = layout == ModLayout.Sfall ? "mods/my_town/" : "data/";
                Check(zip.ContainsKey(prefix + "maps/town.map") && zip.ContainsKey("sound/music/mysong.acm") && readme.Contains("INSTALL") && readme.Contains("REMOVE") && readme.Contains("A better town.") && readme.Contains("other.dat") && !readme.Contains("by ") && !readme.Contains(":\\") && readme.Contains("mods_order.txt") == (layout == ModLayout.Sfall), layout + ": files are in their places and the readme tells how to install and remove");
                byte[] mine = File.ReadAllBytes(Path.Combine(fs.DataFolder, "maps", "town.map"));
                using (GameFileSystem player = InstallMod(real, clean, p.ZipIn(outside), layout == ModLayout.Sfall ? p.Name : null))
                {
                    ProtoDatabase there = ProtoDatabase.Load(player);
                    byte[] got = player.ReadMapForEdit("TOWN.MAP");
                    FalloutMap map = FalloutMapIO.ReadBytes(got, there.SubtypeOf);
                    FileOwner owner = player.OwnerOf("maps/town.map", out string name);
                    var lacks = new HashSet<string>();
                    var uses = new ModRefs(player, there, new GameArt(player)).Of(map, lacks);
                    Check(got.SequenceEqual(mine) && map.Objects[0].Count == 3 && owner == (layout == ModLayout.Sfall ? FileOwner.Mod : FileOwner.Data) && (layout == ModLayout.Loose || name == "my_town") && lacks.Count == 0 && uses.All(player.FileExists),
                        layout + ": installed in a clean game, the changed map loads from the mod with all it uses (" + uses.Count + " files, from " + name + ")");
                    Check(p.Files.Where(f => !f.AtRoot).All(f => player.ReadFile(f.Rel).SequenceEqual(f.Read(fs))) && MapMusic.Load(player).Of("TOWN.MAP") == "mysong" && MapMusic.Files(clean).Contains("mysong"), layout + ": the game gets every file of the mod, and the music plays");
                }
                if (layout == ModLayout.Loose) continue;
                using (GameFileSystem player = InstallMod(real, clean, p.ZipIn(outside), null))
                    Check(!player.ReadMapForEdit("TOWN.MAP").SequenceEqual(mine), "Sfall: without its line in mods_order.txt the mod does nothing");
                // Damage must be found.
                string victim = Path.Combine(p.FolderIn(outside), "mods", "my_town", "maps", "town.map");
                byte[] bad = File.ReadAllBytes(victim);
                bad[bad.Length / 2] ^= 1;
                File.WriteAllBytes(victim, bad);
                File.WriteAllText(Path.Combine(p.FolderIn(outside), "extra.txt"), "x");
                File.Delete(Path.Combine(p.FolderIn(outside), "sound", "music", "mysong.acm"));
                Check(p.Check("folder", ModPackage.ReadFolder(p.FolderIn(outside)), db.SubtypeOf).Count == 3, "Mod: reading back finds a changed, a missing and an extra file");
                List<string> way = p.InTheWay(outside);
                p.Write(outside, db.SubtypeOf);
                Check(way.Count == 2 && File.Exists(Path.Combine(outside, "my_town_old", "extra.txt")) && !File.Exists(Path.Combine(outside, "my_town", "extra.txt")) && File.Exists(p.ZipIn(outside) + ".bak"), "Mod: a folder with files is asked about, and kept as _old");
            }
            var item = new ModFile { Rel = "proto/items/00000009.pro", Path = Path.Combine(fs.DataFolder, "proto", "items", "00000009.pro"), Kind = ModKind.Proto, On = true, Size = 60 };
            var guard = new ModPackage(fs, new[] { item }) { Name = "guard", Layout = ModLayout.Loose };
            guard.Write(outside, db.SubtypeOf);
            int marks;
            using (var z = System.IO.Compression.ZipFile.OpenRead(guard.ZipIn(outside))) marks = z.Entries.Count(e => (e.ExternalAttributes & 1) != 0);
            Check((File.GetAttributes(Path.Combine(outside, "guard", "data", "proto", "items", "00000009.pro")) & FileAttributes.ReadOnly) != 0 && marks == 1 && ModReadme.Text(guard).Contains("read-only"), "Loose: new items are read-only, so the game does not delete them");
            string deep = Path.Combine(outside, "guard", "fallout 2");
            Directory.CreateDirectory(deep);
            bool free = guard.WrongPlace(outside) == null;
            File.WriteAllText(Path.Combine(deep, "master.dat"), "");
            Check(free && guard.WrongPlace(outside) != null, "Mod: a folder with a game deeper inside is not renamed");
            Directory.Delete(deep, true);
            string[] wrong = { fs.GameRoot, fs.DataFolder, Path.Combine(fs.GameRoot, "mods"), Path.Combine(at, "nothere") };
            Check(wrong.All(w => ModPackage.WrongPlace(w, fs.GameRoot) != null) && ModPackage.WrongPlace(outside, fs.GameRoot) == null && !ModPackage.Inside(fs.GameRoot + "2", fs.GameRoot), "Mod: refuses the game folder and everything in it");
            Check(ModPackage.CleanName(" My Mod: 2!") == "my_mod_2" && ModPackage.CleanName("con") == "con_mod" && ModPackage.CleanName("../..") == "", "Mod: names are safe for folders and for mods_order.txt");
        }

        /// <summary>The same through the screen's own methods.</summary>
        private static void TestModScreen(string root, string outside)
        {
            using (GameFileSystem fs = GameFileSystem.Open(root))
            using (var hand = new EditorHand(FalloutMap.CreateNew("TOWN.MAP", FalloutGame.Fallout2), ProtoDatabase.Load(fs), new GameArt(fs)))
            {
                hand.Set("gameFs", fs);
                hand.Set("modName", "");
                hand.Call("OpenModExport");
                for (int i = 0; i < 2000 && hand.Get<IEnumerator<string>>("modScanRun") != null; i++) hand.Call("StepModScan", 0.01f);
                ModScan scan = hand.Get<ModScan>("modScan");
                Check(hand.Get<bool>("modExportOpen") && scan != null && scan.Done && hand.Get<string>("modName") == "town" && scan.Files.Count(f => f.On) == 12, "Mod screen: opens, looks through the game step by step and proposes a name");
                hand.Set("dirty", true);
                bool told = ((string)hand.Call("ModUnsaved")).Contains("the map TOWN.MAP");
                hand.Set("dirty", false);
                ModFile lost = scan.Files.First(f => f.Rel == "maps/lost.map");
                hand.Call("TickModFile", lost, false);
                hand.Call("StartModScan");
                hand.Call("StepModScan", 60f);
                Check(told && !hand.Get<ModScan>("modScan").Files.First(f => f.Rel == "maps/lost.map").On, "Mod screen: says what is not saved, and keeps the ticks when looking again");
                object p = hand.Call("MakeModPackage");
                hand.Call("PickModFolder", p, Path.Combine(root, "data"));
                bool refused = hand.Get<string>("pendingModalTitle") == "Choose another folder" && !Directory.Exists(Path.Combine(root, "data", "town"));
                hand.Call("PickModFolder", p, outside);
                bool wrote = hand.Get<string>("pendingModalTitle") == "The mod is ready" && File.Exists(Path.Combine(outside, "town.zip"));
                DateTime time = File.GetLastWriteTimeUtc(Path.Combine(outside, "town.zip"));
                hand.Call("PickModFolder", p, outside);
                bool asked = hand.Get<bool>("pendingModalHasCancel") && !Directory.Exists(Path.Combine(outside, "town_old")) && File.GetLastWriteTimeUtc(Path.Combine(outside, "town.zip")) == time;
                Check(refused && wrote && asked, "Mod screen: refuses the game folder, writes the mod, and asks before it writes over one (" + refused + " " + wrote + " " + asked + ")");
            }
        }
    }
}
