using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self test for writing characters into the game. It works on a small game folder of its own, never on the real one.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestCharacterImport(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            string root = Path.Combine(Path.GetTempPath(), "of_minicritters"), data = Path.Combine(root, "data");
            DeleteGameFolder(root);
            void Put(string file, byte[] bytes) { string p = Path.Combine(data, file); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllBytes(p, bytes); }
            byte[] Text(string s) { return System.Text.Encoding.ASCII.GetBytes(s); }
            string Read(string file) { return File.ReadAllText(Path.Combine(data, file)); }
            foreach (CritterMove m in CritterCodes.All)
                foreach (string ext in new[] { ".frm", ".fr0", ".fr1", ".fr2", ".fr3", ".fr4", ".fr5" })
                {
                    byte[] f = vfs.ReadFile("art/critters/hmjmps" + m.Code + ext);
                    if (f != null) Put("art/critters/hmjmps" + m.Code + ext, f);
                }
            ProtoInfo man = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Critter && (art.ResolveObjectArt(p.Fid) ?? "").Contains("hmjmps"));
            byte[] pro = (byte[])vfs.ReadFile("proto/critters/" + man.FileName).Clone();
            FrmPicture.Be(pro, 0, 0x01000001, 4); FrmPicture.Be(pro, 4, 100, 4); FrmPicture.Be(pro, 8, 0x01000000, 4); FrmPicture.Be(pro, 0x1C, 0x04000005, 4);
            Put("color.pal", vfs.ReadFile("color.pal"));
            Put("art/critters/critters.lst", Text("hmjmps,0,1"));
            Put("art/tiles/tiles.lst", Text("reserved.frm\r\nreserved.frm\r\nedg5000.frm\r\n")); Put("art/tiles/edg5000.frm", vfs.ReadFile("art/tiles/edg5000.frm"));
            Put("proto/critters/critters.lst", Text("00000001.pro\r\n")); Put("proto/critters/00000001.pro", pro);
            Put("proto/critters/00000002.pro", Text("left over"));
            string oldMsg = "# names\r\n{100}{}{Man}\r\n{101}{}{A man.}\r\n{200}{}{Left over}\r\n";
            Put("text/english/game/pro_crit.msg", Text(oldMsg));
            using (GameFileSystem game = GameFileSystem.Open(root))
            {
                ProtoDatabase mini = ProtoDatabase.Load(game);
                var gameArt = new GameArt(game);
                var cutter = new SpriteSheet(gameArt.PaletteArgb);
                CharacterProject c = FromOriginal(vfs, art, cutter, "hmjmps", "aa", "ab", "ao");
                c.Name = "Old {Bob}"; c.Description = "He looks\ntired."; c.ArtName = "nmbob0"; c.Like = 0x01000001;
                CharacterSet set = SetOf(c, cutter);
                bool Refused(Action<CharacterProject> spoil) { CharacterProject bad = CharacterProject.FromState(c.State(), c); spoil(bad); return CharacterImport.Problems(game, mini, bad, set).Count == 1; }
                Check(CharacterImport.Problems(game, mini, c, set).Count == 0 && Refused(b => b.ArtName = "hmjmps") && Refused(b => b.ArtName = "nmbob") && Refused(b => b.Sort = 1) && Refused(b => b.Like = 5) && Refused(b => b.Name = " ") && Refused(b => b.Name = "\u0416uk"), "New character: a used, short or wrong file name, no critter to copy, no name or strange letters are refused");

                // The game holds its list open: everything before it is written, then it stops.
                string artList = Path.Combine(data, "art", "critters", "critters.lst");
                bool stopped = false;
                using (new FileStream(artList, FileMode.Open, FileAccess.Read, FileShare.Read)) { try { CharacterImport.Write(game, mini, c, set); } catch (Exception) { stopped = true; } }
                Check(stopped && Read("art/critters/critters.lst") == "hmjmps,0,1" && Read("proto/critters/critters.lst") == "00000001.pro\r\n" && c.Pid == 0, "New character: when writing stops half way, the lists did not change");
                string protoList = Path.Combine(data, "proto", "critters", "critters.lst");
                stopped = false;
                using (new FileStream(protoList, FileMode.Open, FileAccess.Read, FileShare.Read)) { try { CharacterImport.Write(game, mini, c, set); } catch (Exception) { stopped = true; } }
                List<string> files = CharacterImport.Write(game, mini, c, set);
                Check(stopped && Read("art/critters/critters.lst") == "hmjmps,0,1\r\nnmbob0,1,0\r\n" && Read("proto/critters/critters.lst") == "00000001.pro\r\n00000002.pro\r\n" && File.Exists(artList + ".bak"), "New character: the next try goes on, and each list has one new line at its end");
                string msg = Read("text/english/game/pro_crit.msg");
                Check(msg.StartsWith("# names\r\n{100}{}{Man}\r\n{101}{}{A man.}\r\n{200}{}{Old (Bob)}") && msg.Contains("{201}{}{He looks tired.}") && !msg.Contains("Left over"), "New character: its name takes the place of a left-over text; the others stay");
                byte[] now = File.ReadAllBytes(Path.Combine(data, "proto", "critters", "00000002.pro"));
                bool locked = (File.GetAttributes(Path.Combine(data, "proto", "critters", "00000002.pro")) & FileAttributes.ReadOnly) != 0;
                Check(locked && now.Length == pro.Length && now.Skip(12).Take(16).SequenceEqual(pro.Skip(12).Take(16)) && now.Skip(0x20).SequenceEqual(pro.Skip(0x20)) && now.Skip(0x1C).Take(4).All(b => b == 255), "New character: a read-only prototype with the strength and skills of the copied one, and no script");
                ProtoDatabase after = ProtoDatabase.Load(game);
                var artNow = new GameArt(game);
                ProtoInfo bob = after.ByPid[0x01000002];
                Check(bob.Name == "Old (Bob)" && bob.Fid == 0x01000001 && artNow.ResolveObjectArt(bob.Fid) == "art/critters/nmbob0aa.frm" && files.Count > 11 + 4 + 9
                    && CritterCodes.AliasCodes.All(k => game.FileExists("art/critters/nmbob0" + k + ".frm") || game.FileExists("art/critters/nmbob0" + k + ".fr0"))
                    && CharacterImport.Find(game, c) == CharacterImport.Standing.Here, "New character: the editor finds it by number, name and picture (" + files.Count + " files)");
                ShowCharacter(after, artNow, bob);

                // Changed later: a run is added, a name corrected, and the prototype was edited in between.
                CharacterProject more = FromOriginal(vfs, art, cutter, "hmjmps", "at");
                foreach (var d in more.Data) c.Data[d.Key] = d.Value;
                c.Sheets.Add(more.Sheets[0]);
                c.Name = "Young Bob";
                now[0x30] ^= 1;
                GameList.Write(game, "proto/critters/00000002.pro", now, false, true);
                CharacterImport.Write(game, after, c, SetOf(c, cutter));
                Check(Read("art/critters/critters.lst") == "hmjmps,0,1\r\nnmbob0,1,1\r\n" && Read("proto/critters/critters.lst").Length == 28 && game.ReadFile("proto/critters/00000002.pro").SequenceEqual(now)
                    && ProtoDatabase.Load(game).ByPid[0x01000002].Name == "Young Bob" && File.Exists(Path.Combine(data, "art", "critters", "nmbob0at.frm")), "Update in the game: new pictures and name, the run is noted in its line, its numbers and changed prototype stay");
                c.Sheets.RemoveAll(s => s.Code == "at");
                CharacterImport.Write(game, after, c, SetOf(c, cutter));
                Check(!File.Exists(Path.Combine(data, "art", "critters", "nmbob0at.frm")) && Directory.GetFiles(Path.Combine(data, "art", "critters"), "hmjmps*").Length > 60, "Update in the game: a move that was taken away goes from the game too, and nothing else");
                File.WriteAllText(artList, "hmjmps,0,1\r\n");
                bool gone = CharacterImport.Find(game, c) == CharacterImport.Standing.LinesGone;
                CharacterImport.Write(game, after, c, SetOf(c, cutter));
                bool again = Read("art/critters/critters.lst") == "hmjmps,0,1\r\nnmbob0,1,0\r\n";
                File.WriteAllText(artList, "hmjmps,0,1\r\nother0,0,0\r\n");
                Check(gone && again && CharacterImport.Find(game, c) == CharacterImport.Standing.ListsChanged && CharacterImport.Problems(game, after, c, SetOf(c, cutter)).Count == 1, "Update in the game: a lost line comes back at its number; a line that belongs to something else now is refused");
                File.WriteAllText(artList, "hmjmps,0,1\r\nnmbob0,1,0\r\n");
                TestCharacterPlaces(c, cutter, root);
                TestReloadKeepsEdits(after, game, root);
                TestFrmSet(game, after, cutter, data);
            }
            DeleteGameFolder(root);
        }

        private static void TestFrmSet(GameFileSystem game, ProtoDatabase db, SpriteSheet cutter, string data)
        {
            var c = new CharacterProject { Name = "Set", ArtName = "nmset0", Like = 0x01000001 };
            int files = CharacterSource.AddFrmSet(c, Path.Combine(data, "art", "critters", "hmjmpsaa.frm"));
            CharacterSet set = SetOf(c, cutter);
            CharacterImport.Write(game, db, c, set);
            string folder = Path.Combine(data, "art", "critters");
            int same = Directory.GetFiles(folder, "hmjmps*").Count(f => File.Exists(f.Replace("hmjmps", "nmset0")) && File.ReadAllBytes(f).SequenceEqual(File.ReadAllBytes(f.Replace("hmjmps", "nmset0"))));
            Check(files > 60 && same == files && set.HasWeapon && c.Pid == 0x01000003 && set.Moves.Values.All(m => m.Source != MoveSource.Made || m.Ready == null), "Ready FRM files: " + same + " of " + files + " are copied byte for byte, falls in six files and weapons too");
            int refused = 0;
            try { CharacterSource.AddFrmSet(c, Path.Combine(folder, "hmjmpsab.frm")); } catch (InvalidDataException) { refused++; }
            string broken = Path.Combine(folder, "brokenaa.frm");
            File.WriteAllBytes(broken, new byte[100]);
            try { CharacterSource.AddFrmSet(c, broken); } catch (InvalidDataException) { refused++; }
            Check(refused == 2, "Ready FRM files: a file that is not the standing pose, or damaged, is refused");
        }

        /// <summary>Draws the made character beside the original: standing, walking, made moves.</summary>
        private static void ShowCharacter(ProtoDatabase db, GameArt art, ProtoInfo made)
        {
            FalloutMap map = FalloutMap.CreateNew("SHOW.MAP", FalloutGame.Fallout2);
            for (int s = 0; s < MapConstants.SquareCount; s++) map.SetTileArtId(0, s, false, 2, 0, true);
            void Stand(ProtoInfo p, int hx, int hy, int rotation, int move, int frame)
            {
                MapObject o = MapObjectFactory.CreateFromProto(map, p, BuildingGeometry.Tile(hx, hy), 0, rotation, false);
                o.Fid |= move << 16;
                o.Frame = frame;
                map.Objects[0].Add(o);
            }
            ProtoInfo original = db.ByPid[0x01000001];
            for (int i = 0; i < 6; i++)
            {
                Stand(original, 112 - i * 5, 92, i, 0, 0); Stand(made, 112 - i * 5, 96, i, 0, 0);
                Stand(original, 112 - i * 5, 100, 1, 1, i); Stand(made, 112 - i * 5, 104, 1, 1, i);
                Stand(made, 112 - i * 5, 110, i, 20, Math.Min(4, i)); Stand(made, 112 - i * 5, 115, i, 48, 0);
            }
            SaveBuildingShot(map, art, "character", 100, 101, 1f, false);
        }
    }
}
