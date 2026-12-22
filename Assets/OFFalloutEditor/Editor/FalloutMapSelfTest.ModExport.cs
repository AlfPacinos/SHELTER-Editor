using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Self tests for Export as a mod, in small game folders of their own. The real game is only read.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static readonly Encoding ModLatin = Encoding.GetEncoding(28591);

        /// <summary>A Fallout 2 .dat with these files, not packed.</summary>
        private static void WriteModDat(string path, IDictionary<string, byte[]> files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var w = new BinaryWriter(File.Create(path), Encoding.ASCII))
            {
                var at = new List<int>();
                foreach (byte[] data in files.Values) { at.Add((int)w.BaseStream.Position); w.Write(data); }
                int tree = (int)w.BaseStream.Position, i = 0;
                w.Write(files.Count);
                foreach (var f in files) { w.Write(f.Key.Length); w.Write(Encoding.ASCII.GetBytes(f.Key)); w.Write((byte)0); w.Write(f.Value.Length); w.Write(f.Value.Length); w.Write(at[i++]); }
                int size = (int)w.BaseStream.Position - tree;
                w.Write(size);
                w.Write((int)w.BaseStream.Position + 4);
            }
        }

        private static byte[] ModMap(string name, ProtoDatabase db, int floor, params int[] walls)
        {
            FalloutMap map = FalloutMap.CreateNew(name, FalloutGame.Fallout2);
            for (int s = 0; s < 10000; s++) map.SetTileArtId(0, s, false, floor, 0, true);
            for (int i = 0; i < walls.Length; i++) map.Objects[0].Add(MapObjectFactory.CreateFromProto(map, db.ByPid[walls[i]], BuildingGeometry.Tile(100 + i * 2, 100), 0, 0, true));
            return FalloutMapIO.WriteBytes(map, db.SubtypeOf);
        }

        private static void PutModFile(string root, string rel, byte[] data)
        {
            string path = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, data);
        }

        private const int GameWall = 0x03000001, ModWall = 0x03000002, OwnWall = 0x03000003;

        /// <summary>The game and one mod in it: what a player of the exported mod has.</summary>
        private static void MakeModGame(string root, GameFileSystem real)
        {
            byte[] T(string s) { return ModLatin.GetBytes(s); }
            byte[] Wall(int line) { byte[] p = (byte[])real.ReadFile("proto/walls/00000001.pro").Clone(); FrmPicture.Be(p, 0, 3 << 24 | line, 4); FrmPicture.Be(p, 8, 3 << 24 | (line - 1), 4); return p; }
            string wallArt = "art/walls/" + ProtoDatabase.SplitLines(real.ReadFile("art/walls/walls.lst")).First(l => real.FileExists("art/walls/" + l.Trim())).Trim();
            byte[] frm = real.ReadFile(wallArt);
            WriteModDat(Path.Combine(root, "master.dat"), new Dictionary<string, byte[]>
            {
                ["color.pal"] = real.ReadFile("color.pal"), ["art/walls/walls.lst"] = T("gamewall.frm\r\n"), ["art/walls/gamewall.frm"] = frm, ["art/tiles/tiles.lst"] = T("reserved.frm\r\nnone.frm\r\nsand.frm\r\n"),
                ["art/tiles/sand.frm"] = frm, ["proto/walls/walls.lst"] = T("00000001.pro\r\n"), ["proto/walls/00000001.pro"] = Wall(1), ["proto/items/items.lst"] = T("00000001.pro\r\n"),
                ["scripts/scripts.lst"] = T("OLD.int ; old\r\n"), ["scripts/old.int"] = new byte[40], ["data/maps.txt"] = T("[Map 000]\r\nlookup_name=Town\r\nmap_name=town\r\nmusic=07desert\r\n"), ["data/quests.txt"] = T("quests")
            });
            WriteModDat(Path.Combine(root, "mods", "other.dat"), new Dictionary<string, byte[]>
            {
                ["art/walls/walls.lst"] = T("gamewall.frm\r\nmodwall.frm\r\n"), ["art/walls/modwall.frm"] = frm, ["proto/walls/walls.lst"] = T("00000001.pro\r\n00000002.pro\r\n"), ["proto/walls/00000002.pro"] = Wall(2), ["data/quests.txt"] = T("quests of the mod")
            });
            PutModFile(root, "mods/mods_order.txt", T("; mods\r\nother.dat\r\n"));
            using (GameFileSystem fs = GameFileSystem.Open(root)) PutModFile(root, "town.map", ModMap("TOWN.MAP", ProtoDatabase.Load(fs), 2, GameWall));
            // The original map belongs in the .dat: a second archive of the game holds it.
            WriteModDat(Path.Combine(root, "patch000.dat"), new Dictionary<string, byte[]> { ["maps/town.map"] = File.ReadAllBytes(Path.Combine(root, "town.map")) });
            File.Delete(Path.Combine(root, "town.map"));
        }

        /// <summary>What a user of the editor leaves in the data folder, and things that are not the user's.</summary>
        private static void MakeModWork(string root, GameFileSystem real)
        {
            byte[] T(string s) { return ModLatin.GetBytes(s); }
            using (GameFileSystem fs = GameFileSystem.Open(root))
            {
                byte[] own = (byte[])fs.ReadFile("proto/walls/00000001.pro").Clone();
                FrmPicture.Be(own, 0, OwnWall, 4); FrmPicture.Be(own, 8, 3 << 24 | 2, 4);
                PutModFile(root, "data/proto/walls/00000003.pro", own);
                PutModFile(root, "data/proto/walls/walls.lst", T("00000001.pro\r\n00000002.pro\r\n00000003.pro\r\n"));
                PutModFile(root, "data/art/walls/ownwall.frm", fs.ReadFile("art/walls/gamewall.frm"));
                PutModFile(root, "data/art/walls/walls.lst", T("gamewall.frm\r\nmodwall.frm\r\nownwall.frm\r\n"));
                PutModFile(root, "data/data/quests.txt", fs.ReadFile("data/quests.txt"));
            }
            PutModFile(root, "data/data/maps.txt", T("[Map 000]\r\nlookup_name=Town\r\nmap_name=town\r\nmusic=mysong\r\n"));
            PutModFile(root, "sound/music/mysong.acm", new byte[] { 1, 2, 3 });
            PutModFile(root, "data/sound/music/07desert.acm", new byte[] { 9 });
            PutModFile(root, "data/sound/music/unused.acm", new byte[] { 9 });
            PutModFile(root, "data/scripts/scripts.lst", T("OLD.int ; old\r\nMYGUY.int ; mine\r\n"));
            PutModFile(root, "data/scripts/myguy.int", new byte[50]);
            PutModFile(root, "scripts_src/myguy.ssl", T("procedure start begin end"));
            PutModFile(root, "data/scripts/gl_else.int", new byte[30]);
            PutModFile(root, "data/text/english/dialog/MYGUY.MSG", T("{100}{}{Hello.}\r\n"));
            PutModFile(root, "data/proto/items/00000009.pro", new byte[60]);
            foreach (string never in new[] { "SAVEGAME/SLOT01/SAVE.DAT", "maps/town.map.bak", "maps/TOWN.SAV", "maps/town.MAP.ofeditor.bak", "mod.ini", "old.dat" }) PutModFile(root, "data/" + never, new byte[] { 7 });
            using (GameFileSystem fs = GameFileSystem.Open(root))
            {
                ProtoDatabase db = ProtoDatabase.Load(fs);
                PutModFile(root, "data/maps/town.map", ModMap("TOWN.MAP", db, 2, GameWall, ModWall, OwnWall));
                PutModFile(root, "data/maps/town.edg", MapEdgeFile.Write(MapEdgeFile.CreateDefault(FalloutMap.CreateNew("TOWN.MAP", FalloutGame.Fallout2)), FalloutMap.CreateNew("TOWN.MAP", FalloutGame.Fallout2)));
                PutModFile(root, "data/maps/lost.map", ModMap("LOST.MAP", db, 2, GameWall));
                PutModFile(root, "data/maps/foreign.map", ModMap("FOREIGN.MAP", db, 2, GameWall).Concat(new byte[] { 0, 0, 0, 0 }).ToArray());
                PutModFile(root, "data/maps/tried.map", ModMap("TRIED.MAP", db, 2, GameWall));
            }
            File.WriteAllText(GameTestRunner.ManifestPath(root), Path.Combine(root, "data", "maps", "TRIED.MAP") + "|0|123");
        }

        private static ModScan ScanMod(GameFileSystem fs, string open = null)
        {
            var scan = new ModScan(fs, open);
            IEnumerator<string> run = scan.Run();
            while (run.MoveNext()) { }
            return scan;
        }

        private static void TestModExport(GameFileSystem real)
        {
            string at = Path.Combine(Path.GetTempPath(), "of_modexport"), root = Path.Combine(at, "game"), outside = Path.Combine(at, "share");
            DeleteGameFolder(at);
            Directory.CreateDirectory(outside);
            try
            {
                MakeModGame(root, real);
                MakeModWork(root, real);
                var before = ModPackage.ReadFolder(root);
                using (GameFileSystem fs = GameFileSystem.Open(root))
                {
                    TestModScan(fs, root);
                    TestModWrite(fs, real, at, outside);
                }
                TestModScreen(root, outside);
                TestModWork(Path.Combine(at, "game2"), real);
                var after = ModPackage.ReadFolder(root);
                Check(before.Count == after.Count && before.All(f => after.TryGetValue(f.Key, out byte[] now) && now.SequenceEqual(f.Value)), "Export as a mod changes nothing in the game folder (" + before.Count + " files)");
            }
            finally { DeleteGameFolder(at); }
        }

        private static void TestModScan(GameFileSystem fs, string root)
        {
            ModScan scan = ScanMod(fs);
            ModFile F(string rel) { return scan.Files.FirstOrDefault(f => f.Rel == rel); }
            string on = string.Join(" ", scan.Files.Where(f => f.On).Select(f => f.Rel).OrderBy(r => r, StringComparer.Ordinal));
            Check(on == "art/walls/ownwall.frm art/walls/walls.lst data/maps.txt maps/lost.map maps/town.edg maps/town.map proto/walls/00000003.pro proto/walls/walls.lst scripts/myguy.int scripts/scripts.lst sound/music/mysong.acm text/english/dialog/myguy.msg",
                "Mod: finds the user's files, and only those get a tick: " + on);
            string off = string.Join(" ", scan.Files.Where(f => !f.On).Select(f => f.Rel).OrderBy(r => r, StringComparer.Ordinal));
            Check(off == "art/walls/modwall.frm maps/foreign.map maps/tried.map proto/items/00000009.pro proto/walls/00000002.pro scripts/gl_else.int scripts_src/myguy.ssl sound/music/unused.acm", "Mod: files of others, test maps and sources are listed without a tick: " + off);
            Check(scan.Files.Where(f => !f.On).All(f => f.Warn.Length > 0) && scan.Files.All(f => f.Why.Length > 0) && scan.Same == 2 && scan.Skipped == 5 && scan.Problems.Count == 0, "Mod: every file says why it is there; the same files and backups stay out (" + scan.Same + " same, " + scan.Skipped + " never" + string.Concat(scan.Problems.Select(p => ", " + p)) + ")");
            ModFile wall = F("proto/walls/00000002.pro");
            Check(wall != null && wall.Foreign && wall.Mod == "other.dat" && wall.UsedBy.Contains("town.map") && !F("maps/town.map").New && F("maps/lost.map").New && F("proto/walls/walls.lst").Mod == "other.dat" && F("proto/walls/00000003.pro").UsedBy.Contains("town.map"), "Mod: knows which file belongs to an installed mod and which map uses it");
            string advice = string.Join("\n", ModAdvice.For(fs, scan));
            Check(advice.Contains("replace the whole list") && advice.Contains("scripts.lst") && advice.Contains("of the mod other.dat") && advice.Contains("does not have lost.map") && !advice.Contains("is not ticked, but"), "Mod: warns about whole lists, the mod that players need and a map without a number");
            F("proto/walls/walls.lst").On = false;
            wall.On = true;
            advice = string.Join("\n", ModAdvice.For(fs, scan));
            Check(advice.Contains("proto/walls/walls.lst is not ticked") && advice.Contains("belong to other mods (other.dat)"), "Mod: warns when a needed list has no tick, and when a file of another mod has one");

            string elsewhere = Path.Combine(Path.GetDirectoryName(root), "share", "HOME.MAP");
            File.Copy(Path.Combine(root, "data", "maps", "lost.map"), elsewhere);
            ModFile home = ScanMod(fs, elsewhere).Files.FirstOrDefault(f => f.Rel == "maps/home.map");
            File.Delete(elsewhere);
            Check(home != null && home.On && home.Path == elsewhere, "Mod: the open map is in the list when it was saved in another folder");
        }
    }
}
