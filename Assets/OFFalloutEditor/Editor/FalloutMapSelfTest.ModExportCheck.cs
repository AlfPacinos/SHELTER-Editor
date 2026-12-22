using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Self tests for Export as a mod: saved and tested maps, changed heads, unsafe targets, and Fallout 1.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>A Fallout 1 .dat with these files, not packed.</summary>
        private static void WriteModDat1(string path, IDictionary<string, byte[]> files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            byte[] U(int v) { return new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v }; }
            var folders = files.GroupBy(f => f.Key.Contains("/") ? f.Key.Substring(0, f.Key.LastIndexOf('/')) : ".").ToList();
            int at = 16 + folders.Sum(g => 1 + g.Key.Length + 16 + g.Sum(f => 1 + Path.GetFileName(f.Key).Length + 16));
            using (var w = new BinaryWriter(File.Create(path), Encoding.ASCII))
            {
                void Text(string s) { w.Write((byte)s.Length); w.Write(Encoding.ASCII.GetBytes(s)); }
                w.Write(U(folders.Count)); w.Write(U(94)); w.Write(U(0)); w.Write(U(0));
                foreach (var g in folders) Text(g.Key.Replace('/', '\\'));
                foreach (var g in folders)
                {
                    w.Write(U(g.Count())); w.Write(new byte[12]);
                    foreach (var f in g) { Text(Path.GetFileName(f.Key)); w.Write(U(0x20)); w.Write(U(at)); w.Write(U(f.Value.Length)); w.Write(U(0)); at += f.Value.Length; }
                }
                foreach (var g in folders) foreach (var f in g) w.Write(f.Value);
            }
        }

        private static void TestModOwnWork(GameFileSystem real)
        {
            string at = Path.Combine(Path.GetTempPath(), "of_modown"), root = Path.Combine(at, "game"), outside = Path.Combine(at, "share");
            DeleteGameFolder(at);
            Directory.CreateDirectory(outside);
            try
            {
                MakeModGame(root, real);
                byte[] script = null;
                foreach (string name in real.ListDialogueNames())
                    if ((script = real.ReadFile("scripts/" + Path.GetFileNameWithoutExtension(name).ToLowerInvariant() + ".int")) != null && ScriptHead.Find(script).Any(c => c.HeadFixed)) break;
                WriteModDat(Path.Combine(root, "patch001.dat"), new Dictionary<string, byte[]> { ["scripts/old.int"] = script, ["scripts/scripts.lst"] = ModLatin.GetBytes("OLD.int ; old\r\n") });
                using (GameFileSystem fs = GameFileSystem.Open(root))
                {
                    ProtoDatabase db = ProtoDatabase.Load(fs);
                    PutModFile(root, "data/scripts/old.int", ScriptHead.Set(script, 5, 2));
                    FalloutMap mine = FalloutMap.CreateNew("MINE.MAP", FalloutGame.Fallout2);
                    byte[] saved = FalloutMapIO.WriteBytes(mine, db.SubtypeOf);
                    PutModFile(root, "data/maps/mine.map", saved);
                    GameTestRunner.WriteTestMap(root, mine, saved, null);
                    PutModFile(root, "mymaps/home.map", ModMap("HOME.MAP", db, 2, GameWall));
                    ModScan scan = ScanMod(fs, Path.Combine(root, "mymaps", "home.map"));
                    bool On(string rel) { return scan.Files.Any(f => f.Rel == rel && f.On); }
                    Check(On("maps/mine.map"), "Mod: a saved map stays the user's after Test in Game wrote the same map");
                    Check(On("scripts/old.int"), "Mod: a script of the game with another talking head is the user's work");
                    Check(On("maps/home.map"), "Mod: the open map is listed when it lies in the game folder but not in data");
                    mine.SetTileArtId(0, 5, false, 2, 0, true);
                    GameTestRunner.WriteTestMap(root, mine, FalloutMapIO.WriteBytes(mine, db.SubtypeOf), null);
                    scan = ScanMod(fs);
                    Check(!On("maps/mine.map") && scan.Files.Any(f => f.Rel == "maps/mine.map" && f.Warn.Contains("Test in Game")), "Mod: a map that only the test wrote has no tick");

                    // A mod named like the folder of a game must not rename that game.
                    PutModFile(outside, "othergame/master.dat", new byte[] { 1 });
                    foreach (ModFile f in scan.Files) f.On = f.Rel == "scripts/old.int";
                    bool Refused(string name, string target)
                    {
                        try { new ModPackage(fs, scan.Files) { Name = name, AsZip = false }.Write(target, db.SubtypeOf); return false; }
                        catch (System.InvalidOperationException) { return true; }
                    }
                    Check(Refused("game", at) && Refused("othergame", outside) && Refused("of_modown", Path.GetTempPath()) && File.Exists(Path.Combine(outside, "othergame", "master.dat")), "Mod: never renames a folder that holds a game");
                }
            }
            finally { DeleteGameFolder(at); }
        }

        private static void TestModFallout1(GameFileSystem real)
        {
            string at = Path.Combine(Path.GetTempPath(), "of_modfo1"), root = Path.Combine(at, "game"), outside = Path.Combine(at, "share");
            DeleteGameFolder(at);
            Directory.CreateDirectory(outside);
            try
            {
                byte[] T(string s) { return ModLatin.GetBytes(s); }
                byte[] frm = real.ReadFile("art/tiles/" + ProtoDatabase.SplitLines(real.ReadFile("art/tiles/tiles.lst")).Select(l => l.Trim()).First(l => real.FileExists("art/tiles/" + l)));
                WriteModDat1(Path.Combine(root, "master.dat"), new Dictionary<string, byte[]>
                {
                    ["color.pal"] = real.ReadFile("color.pal"), ["art/tiles/tiles.lst"] = T("reserved.frm\r\nnone.frm\r\nsand.frm\r\n"), ["art/tiles/sand.frm"] = frm, ["scripts/scripts.lst"] = T("OLD.int ; old\r\n")
                });
                using (GameFileSystem fs = GameFileSystem.Open(root))
                {
                    ProtoDatabase db = ProtoDatabase.Load(fs);
                    // Only the first level, so the other two have no tiles.
                    FalloutMap map = FalloutMap.CreateNew("OLDONE.MAP", FalloutGame.Fallout1);
                    for (int s = 0; s < 10000; s++) map.SetTileArtId(0, s, false, 2, 0, true);
                    byte[] saved = FalloutMapIO.WriteBytes(map, db.SubtypeOf);
                    PutModFile(root, "data/maps/oldone.map", saved);
                    ModScan scan = ScanMod(fs);
                    string advice = string.Join("\n", ModAdvice.For(fs, scan));
                    Check(fs.IsFallout1 && map.Version == 19 && scan.Files.Count == 1 && scan.Files[0].On && scan.Missing.Count == 0 && !advice.Contains("maps.txt"), "Mod, Fallout 1: finds the changed map (" + scan.Files.Count + " file(s))" + string.Concat(scan.Problems.Concat(scan.Missing.Keys).Select(p => " " + p)));
                    using (var hand = new EditorHand(map, db, new GameArt(fs)))
                    {
                        hand.Get<Dictionary<string, bool>>("modTicks")["maps/oldone.map"] = false;
                        hand.Set("gameFs", fs);
                        hand.Call("OpenModExport");
                        hand.Call("StepModScan", 60f);
                        var p = (ModPackage)hand.Call("MakeModPackage");
                        p.Name = "old_one";
                        Check(p.Layout == ModLayout.Loose && p.Files.Count == 1, "Mod, Fallout 1: loose files only, and ticks of another game are forgotten");
                        List<string> problems = p.Write(outside, db.SubtypeOf);
                        byte[] got = ModPackage.ReadZip(p.ZipIn(outside))["data/maps/oldone.map"];
                        Check(problems.Count == 0 && got.SequenceEqual(saved) && !ModReadme.Text(p).Contains("mods_order"), "Mod, Fallout 1: the map is written, read back and the same " + string.Join(" ", problems));
                    }
                }
            }
            finally { DeleteGameFolder(at); }
        }
    }
}
