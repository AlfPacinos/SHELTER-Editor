using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Pieces and stamps of another game. It works on two small games of its own, never on the real one.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestPieces(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            string root = Path.Combine(Path.GetTempPath(), "of_pieces_" + Guid.NewGuid().ToString("N").Substring(0, 8)), mine = Path.Combine(root, "mine"),
                theirs = Path.Combine(root, "theirs");
            ProtoInfo[] walls = db.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == 3 && art.GetObjectFrame(p.Fid, 0, 0) != null)
                .GroupBy(p => PictureIndex.Sign(vfs.ReadFile(art.ResolveObjectArt(p.Fid)))).Select(g => g.First()).Take(3).ToArray();
            ProtoInfo stairs = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 2 && p.Subtype == 5 && art.GetObjectFrame(p.Fid, 0, 0) != null);
            ProtoInfo box = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 0
                && p.Subtype == 1), gun = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 0 && p.Subtype == 3);
            int[] floor = Enumerable.Range(200, 400).Where(i => vfs.ReadFile(art.ResolveTileArt(i) ?? "none") != null)
                .GroupBy(i => PictureIndex.Sign(vfs.ReadFile(art.ResolveTileArt(i)))).Select(g => g.First()).Take(3).ToArray();
            try
            {
                // The second wall of mine is the first one of theirs, and the name of their second one is taken here by another picture.
                SmallGame(vfs, art, mine, new[] { walls[0], walls[1] }, new[] { "same", "taken" }, new[] { stairs }, new[] { box }, new[] { floor[0] }, 0);
                SmallGame(vfs, art, theirs, new[] { walls[1], walls[2] }, new[] { "other", "taken" }, new[] { stairs }, new[] { gun, box }, new[] { floor[1],
                    floor[0], floor[2] }, 900);
                int wall1 = 3 << 24 | 1, wall2 = 3 << 24 | 2, item2 = 2;
                PieceImport.Plan plan;
                List<string> files;
                using (GameFileSystem a = GameFileSystem.Open(mine))
                using (GameFileSystem b = GameFileSystem.Open(theirs))
                {
                    var import = new PieceImport(SideOf(b), SideOf(a));
                    plan = import.Make(new[] { wall1, wall2, 1, item2, 0x02000001 }, new[] { 2, 3, 4 }, true);
                    Check(plan.Pids[wall1] == wall2 && plan.Tiles[3] == 2, "Other games: a piece or tile this game has too is found by its picture, under its own number");
                    Check(plan.Refused.Count == 1 && plan.Refused.ContainsKey(1) && !plan.Pids.ContainsKey(1), "Other games: a weapon is refused with a reason");
                    PieceImport.Plan near = import.Make(new int[0], new[] { 2, 3 }, false);
                    Check(near.Empty && near.Nearest.Count == 1 && near.Tiles[2] == 2, "Other games: without new tiles the closest one of this game is used");
                    files = import.Write(plan);
                }
                using (GameFileSystem a = GameFileSystem.Open(mine))
                using (GameFileSystem b = GameFileSystem.Open(theirs))
                {
                    PieceImport.Side now = SideOf(a), from = SideOf(b);
                    bool same = plan.Pids.All(p => PictureIndex.Sign(a.ReadFile(now.Art.ResolveObjectArt(now.Db.ByPid[p.Value].Fid))) ==
                        PictureIndex.Sign(b.ReadFile(from.Art.ResolveObjectArt(from.Db.ByPid[p.Key].Fid))));
                    bool tiles = plan.Tiles.All(t => PictureIndex.Sign(now.Pictures.File("tiles", t.Value)) == PictureIndex.Sign(from.Pictures.File("tiles", t.Key)));
                    Check(same && tiles && plan.Tiles.Count == 3, "Other games: every piece and tile brought over shows the same picture");
                    ProtoInfo w = now.Db.ByPid[plan.Pids[wall2]];
                    Check(w.Pid == (3 << 24 | 3) && w.Sid == -1 && w.Name == from.Db.ByPid[wall2].Name && now.Pictures.Names("walls")[2] == "taken_1.frm",
                        "Other games: a new wall stands at the end, keeps its name, loses its script, and does not take the file of another picture");
                    byte[] raw = a.ReadFile("proto/walls/" + w.FileName), was = b.ReadFile("proto/walls/" + from.Db.ByPid[wall2].FileName);
                    Check(raw.Skip(12).Take(16).SequenceEqual(was.Skip(12).Take(16)), "Other games: it blocks, lights and stands like it did there");
                    PieceImport.Plan again = new PieceImport(from, now).Make(plan.Pids.Keys, plan.Tiles.Keys, true);
                    Check(again.Empty && again.Pids.All(p => plan.Pids[p.Key] == p.Value), "Other games: the second time the same copies are used and nothing is written");
                    TestOtherStamp(plan, now);
                }
                Check(files.Contains("art/walls/walls.lst") && files.IndexOf("art/walls/walls.lst") < files.IndexOf("proto/walls/walls.lst") && files.All(f => File.Exists(Path.Combine(mine, "data", f))),
                    "Other games: the lists are written last, and every file named is there (" + files.Count + ")");
            }
            finally { DeleteTestFolder(root); }
        }

        private static void TestOtherStamp(PieceImport.Plan plan, PieceImport.Side now)
        {
            var v = new StampFile.Variant { anchorHex = BuildingGeometry.Tile(100, 100) };
            foreach (int pid in new[] { 3 << 24 | 1, 3 << 24 | 2, 1 }) v.objects.Add(new StampFile.Thing { dxHex = v.objects.Count,
                proPid = (uint)pid, frmPid = 7 });
            v.floor.Add(new StampFile.Tile { dxTile = 0, dyTile = 0, tileId = 4 });
            StampFile made = new StampFile { name = "x", variants = new List<StampFile.Variant> { v } }.Converted(plan, now.Db);
            FalloutMap map = made.ToMap(FalloutGame.Fallout2, now.Db);
            Check(map.Objects[0].Count == 2 && map.Objects[0].All(o => now.Db.ByPid[o.Pid].Fid == o.Fid) && map.Tiles[0].Any(t => (t & 0xFFF) == plan.Tiles[4]),
                "Other games: a stamp gets the numbers of this game, and leaves out what could not come along");
        }

        private static PieceImport.Side SideOf(GameFileSystem fs) { return new PieceImport.Side(fs, ProtoDatabase.Load(fs), new GameArt(fs)); }

        private static void DeleteTestFolder(string root)
        {
            if (!Directory.Exists(root)) return;
            foreach (string f in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
            Directory.Delete(root, true);
        }

        /// <summary>A game folder with only these pieces, numbered from 1.</summary>
        private static void SmallGame(GameFileSystem fs, GameArt art, string root, ProtoInfo[] walls, string[] wallNames, ProtoInfo[] scenery,
            ProtoInfo[] items, int[] tiles, int script)
        {
            void Put(string file, byte[] data) { string p = Path.Combine(root, "data",
                file); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllBytes(p, data); }
            byte[] Text(string s) { return System.Text.Encoding.ASCII.GetBytes(s); }
            void Kind(string folder, string msg, ProtoInfo[] all, string[] names)
            {
                var texts = new List<string>();
                for (int i = 0; i < all.Length; i++)
                {
                    byte[] raw = fs.ReadFile("proto/" + folder + "/" + all[i].FileName);
                    int type = PidUtil.TypeOf(all[i].Pid), id = (i + 1) * 100;
                    FrmPicture.Be(raw, 0, type << 24 | (i + 1), 4);
                    FrmPicture.Be(raw, 4, id, 4);
                    FrmPicture.Be(raw, 8, type << 24 | i, 4);
                    if (type != 0) FrmPicture.Be(raw, 0x1C, script > 0 ? script : -1, 4);
                    Put("proto/" + folder + "/" + (i + 1).ToString("00000000") + ".pro", raw);
                    Put("art/" + folder + "/" + names[i] + ".frm", fs.ReadFile(art.ResolveObjectArt(all[i].Fid)));
                    texts.Add("{" + id + "}{}{" + folder + i + " of " + script + "}\r\n{" + (id + 1) + "}{}{About it}");
                }
                Put("proto/" + folder + "/" + folder + ".lst", Text(string.Join("\r\n", all.Select((p, i) => (i + 1).ToString("00000000") + ".pro"))));
                Put("art/" + folder + "/" + folder + ".lst", Text(string.Join("\r\n", names.Select(n => n + ".frm"))));
                Put("text/english/game/" + msg + ".msg", Text(string.Join("\r\n", texts) + "\r\n"));
            }
            Put("color.pal", fs.ReadFile("color.pal"));
            Kind("walls", "pro_wall", walls, wallNames);
            Kind("scenery", "pro_scen", scenery, scenery.Select((p, i) => "scen" + i).ToArray());
            Kind("items", "pro_item", items, items.Select((p, i) => "item" + i + "_" + (script > 0 ? "b" : "a")).ToArray());
            foreach (int t in tiles) Put("art/tiles/t" + t + ".frm", fs.ReadFile(art.ResolveTileArt(t)));
            Put("art/tiles/tiles.lst", Text("reserved.frm\r\ngrid000.frm\r\n" + string.Join("\r\n", tiles.Select(t => "t" + t + ".frm"))));
        }
    }
}
