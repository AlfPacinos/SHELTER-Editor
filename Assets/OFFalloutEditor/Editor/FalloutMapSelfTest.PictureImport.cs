using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self test for adding pictures to the game. It works on a small game folder of its own, never on the real one.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestPictureImport(GameFileSystem vfs, ProtoDatabase db, GameArt art, ArtNames names)
        {
            string root = Path.Combine(Path.GetTempPath(), "of_minigame");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            void Put(string file, byte[] data) { string p = Path.Combine(root, "data", file); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllBytes(p, data); }
            byte[] Text(string s) { return System.Text.Encoding.ASCII.GetBytes(s); }
            ProtoInfo wall = names.Walls["va1000"], door = names.Scenery.First(s => BuildingTemplate.IsDoor(db, s.Value.Pid)).Value;
            string doorArt = names.OfPid(door.Pid), tileArt = "edg5000";
            byte[] wallPro = vfs.ReadFile("proto/walls/" + wall.FileName), doorPro = vfs.ReadFile("proto/scenery/" + door.FileName);
            FrmPicture.Be(wallPro, 0, 0x03000001, 4); FrmPicture.Be(wallPro, 8, 0x03000000, 4);
            FrmPicture.Be(doorPro, 0, 0x02000001, 4); FrmPicture.Be(doorPro, 8, 0x02000000, 4);
            Put("color.pal", vfs.ReadFile("color.pal"));
            // The real lists of the game have no line end on their last line; one of these does.
            Put("art/walls/walls.lst", Text("va1000.frm")); Put("art/walls/va1000.frm", vfs.ReadFile("art/walls/va1000.frm"));
            Put("art/scenery/scenery.lst", Text(doorArt + ".frm\r\n")); Put("art/scenery/" + doorArt + ".frm", vfs.ReadFile("art/scenery/" + doorArt + ".frm"));
            Put("art/tiles/tiles.lst", Text("reserved.frm\r\ngrid000.frm\r\n" + tileArt + ".frm")); Put("art/tiles/" + tileArt + ".frm", vfs.ReadFile("art/tiles/" + tileArt + ".frm"));
            Put("proto/walls/walls.lst", Text("00000001.pro\r\n")); Put("proto/walls/00000001.pro", wallPro);
            Put("proto/scenery/scenery.lst", Text("00000001.pro")); Put("proto/scenery/00000001.pro", doorPro);
            using (GameFileSystem game = GameFileSystem.Open(root))
            {
                ProtoDatabase before = ProtoDatabase.Load(game);
                var gameArt = new GameArt(game);
                var mini = new ArtNames(before, gameArt);
                FrmFrame like = gameArt.GetObjectFrame(mini.Walls["va1000"].Fid, 0, 0), tileLike = gameArt.GetTileFrame(2);
                uint[] red = Enumerable.Range(0, 40 * 60).Select(i => i % 40 < 5 ? 0u : 0xFFC00000u).ToArray(), green = Enumerable.Repeat(0xFF00A000u, 80 * 36).ToArray();
                var pictures = new List<NewPicture>
                {
                    new NewPicture { Name = "mywall", Kind = Tileset.Wall, Like = "va1000", Frm = FrmPicture.Make(red, 40, 60, gameArt.PaletteArgb, like, false) },
                    new NewPicture { Name = "mytile", Kind = Tileset.Tile, Frm = FrmPicture.Make(green, 80, 36, gameArt.PaletteArgb, tileLike, true) },
                    new NewPicture { Name = "mydoor", Kind = NewPicture.Door, Like = doorArt, Frm = game.ReadFile("art/scenery/" + doorArt + ".frm") },
                };
                var bad = new List<NewPicture> { new NewPicture { Name = "va1000", Like = "va1000", Frm = pictures[0].Frm }, new NewPicture { Name = "Too long name", Like = "va1000", Frm = pictures[0].Frm }, new NewPicture { Name = "nolike", Frm = pictures[0].Frm }, new NewPicture { Name = "cut", Kind = Tileset.Tile, Frm = new byte[80] } };
                Check(ArtImport.Problems(game, mini, bad).Count == 4 && ArtImport.Problems(game, mini, pictures).Count == 0, "New pictures: a used name, a long name, no sprite to work like and a damaged file are refused");
                List<string> files = ArtImport.Write(game, mini, pictures);
                ProtoDatabase after = ProtoDatabase.Load(game);
                var now = new ArtNames(after, new GameArt(game));
                bool ok = now.Walls.TryGetValue("mywall", out ProtoInfo w) && w.Pid == 0x03000002 && now.Building.TryGetValue("mydoor", out ProtoInfo d) && d.Pid == 0x02000002 && BuildingTemplate.IsDoor(after, d.Pid) && now.Tile("mytile") == 3;
                Check(ok && now.Walls["va1000"].Pid == 0x03000001 && now.Tile(tileArt) == 2 && files.Count == 10, "New wall, door and tile stand at the end of the lists, and the old numbers did not move (" + files.Count + " files)");
                Check(File.Exists(Path.Combine(root, "data", "art", "walls", "walls.lst.bak")) && File.ReadAllText(Path.Combine(root, "data", "art", "walls", "walls.lst")) == "va1000.frm\r\nmywall.frm\r\n", "New pictures: the old list is kept as .bak, and a last line without an end gets one");
                byte[] pro = game.ReadFile("proto/walls/" + w.FileName);
                Check(pro.Length == wallPro.Length && pro.Skip(12).SequenceEqual(wallPro.Skip(12)), "New wall: blocks and lights like the wall it was made from");
                FrmFrame f = new GameArt(game).GetObjectFrame(w.Fid, 0, 0), tile = new GameArt(game).GetTileFrame(3);
                Check(f.Width == 40 && f.Height == 60 && f.ArtOffsetX == like.ArtOffsetX && f.ArtOffsetY == like.ArtOffsetY && f.Pixels[0] == 0 && f.Pixels[20] != 0 && f.Pixels[20] < 229, "New wall: size, see-through part and place on the hex are right");
                Check(Enumerable.Range(0, 80 * 36).All(i => (tile.Pixels[i] == 0) == (tileLike.Pixels[i] == 0)), "New tile: it has the outline of a floor tile");
                Check(ArtImport.Problems(game, now, pictures).Count(p => p.Contains("already has")) == 3, "The same pictures cannot be added twice");
            }
            Directory.Delete(root, true);
        }
    }
}
