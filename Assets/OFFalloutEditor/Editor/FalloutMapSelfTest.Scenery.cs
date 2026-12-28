using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>New scenery: changing a picture, where it stands, and adding it to a small game.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestNewScenery(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            const uint red = 0xFFC00000, white = 0xFFFFFFFF;
            // A red block with a white hole in it, on white paper.
            var px = Enumerable.Range(0, 20 * 10).Select(i => i % 20 >= 4 && i % 20 < 12 && i / 20 >= 2 && i / 20 < 8 && !(i % 20 == 6
                && i / 20 == 4) ? red : white).ToArray();
            PictureShape free = new PictureShape(px, 20, 10).WithoutBackground(10), cut = free.Trimmed(out int left, out int top);
            Check(cut.Width == 8 && cut.Height == 6 && left == 4 && top == 2 && cut.Pixels[2 * 8 + 2] == white, "New scenery: the background goes, and the same colour inside the thing stays");
            PictureShape half = cut.Sized(4, 3), back = cut.Mirrored().Mirrored();
            Check(half.Width == 4 && half.Pixels[0] == red && cut.Mirrored().Pixels[2 * 8 + 5] == white && back.Pixels.SequenceEqual(cut.Pixels), "New scenery: smaller and mirrored");
            string root = Path.Combine(Path.GetTempPath(), "of_scenery_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            ProtoInfo wall = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 3
                && art.GetObjectFrame(p.Fid, 0, 0) != null), box = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == 0 && p.Subtype == 1);
            ProtoInfo thing = db.Catalog.First(p => SprayBrush.IsScenery(p) && !BuildingTemplate.IsBlocker(db, p.Pid) && p.LightDistance == 0
                && art.GetObjectFrame(p.Fid, 0, 0) != null
                && art.GetObjectFrame(p.Fid, 0, 0).Width > 20);
            try
            {
                SmallGame(vfs, art, root, new[] { wall }, new[] { "w" }, new[] { thing }, new[] { box }, new[] { 200 }, 0);
                int pid;
                using (GameFileSystem game = GameFileSystem.Open(root))
                {
                    PieceImport.Side to = SideOf(game);
                    using (var hand = new EditorHand(FalloutMap.CreateNew("NEW.MAP", FalloutGame.Fallout2), to.Db, to.Art))
                    {
                        hand.Set("gameFs", game);
                        hand.Set("selectedProto", to.Db.ByPid[0x02000001]);
                        hand.Call("CopyChosenObject");
                        var at = new object[] { null };
                        var same = (PictureShape)typeof(FalloutMapPlayEditor).GetMethod("MakeScenery",
                            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(hand.Editor, at);
                        FrmFrame was = to.Art.GetObjectFrame(0x02000000, 0, 0);
                        PictureShape.Of(was, to.Art.PaletteArgb).Trimmed(out int l, out int t);
                        var stand = (Vector2Int)at[0];
                        // Left edge and lowest row on the screen must be those of the original.
                        Check(stand.x - same.Width / 2 == was.ArtOffsetX - was.Width / 2 + l && stand.y == was.ArtOffsetY - (was.Height - t - same.Height),
                            "New scenery: a copy stands exactly where the original does");
                        hand.Set("sceneryBlocks", true);
                        byte[] frm = (byte[])hand.Call("SceneryFrm", same, stand), raw = (byte[])hand.Call("SceneryProto");
                        pid = PieceImport.AddScenery(to, "scen0", frm, raw, "My {thing}", "About my thing");
                        hand.Set("gameFs", null);
                    }
                }
                using (GameFileSystem game = GameFileSystem.Open(root))
                {
                    PieceImport.Side now = SideOf(game);
                    ProtoInfo p = now.Db.ByPid[pid];
                    FrmFrame f = now.Art.GetObjectFrame(p.Fid, 0, 0);
                    Check(pid == 0x02000002 && p.Name == "My thing" && p.Description == "About my thing" && (p.Flags & 0x10) == 0 && f != null && now.Pictures.Names("scenery")[1] == "scen0_1.frm",
                        "New scenery: it is in the game at the end of the lists, with its name and a file of its own");
                }
            }
            finally { DeleteTestFolder(root); }
        }
    }
}
