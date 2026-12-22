using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the hex lookup, wall blockers and sprite thumbnails.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestSpritesAndWalls()
        {
            TestHexMath();
            TestWallBlockerRules();
            TestThumbnails();
            TestSpritesWithGameData(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
            TestBlockers(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
        }

        /// <summary>Fit must frame the shown elevation's tiles, centered, and ignore other elevations and markers.</summary>
        private static void TestFitOnContent()
        {
            var map = FalloutMap.CreateNew("FIT.MAP", FalloutGame.Fallout2);
            for (int sy = 70; sy < 80; sy++) for (int sx = 5; sx < 15; sx++) map.SetTileArtId(0, sy * MapConstants.SquareWidth + sx, false, 3, 0, false);
            map.EnteringTile = 15 * MapConstants.HexWidth + 150;
            map.EnsureElevation(1);
            map.EnteringElevation = 1;
            map.Objects[1].Add(new MapObject { Id = 1, Pid = 0x02000063, Tile = 100, Elevation = 1, Data = new int[1] });
            map.Objects[0].Add(new MapObject { Id = 2, Pid = 0x0500000C, Tile = 39999, Elevation = 0, Data = new int[0] });
            var canvas = new MapCanvasView();
            var rect = new Rect(0f, 0f, 800f, 600f);
            canvas.RequestFit();
            canvas.Redraw(rect, map, 0, -1, null, true);
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (int sy = 70; sy < 80; sy++) for (int sx = 5; sx < 15; sx++)
            {
                MapScenePainter.SquareTopLeft(sy * MapConstants.SquareWidth + sx, out float x, out float y);
                foreach (Vector2 p in new[] { canvas.WorldToGui(rect, x, y), canvas.WorldToGui(rect, x + 80f, y + 36f) })
                { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y); }
            }
            bool inside = minX >= 0f && maxX <= 800f && minY >= 0f && maxY <= 600f;
            bool fills = (maxX - minX) > 800f * 0.6f || (maxY - minY) > 600f * 0.6f;
            bool centered = Mathf.Abs((minX + maxX) * 0.5f - 400f) < 40f && Mathf.Abs((minY + maxY) * 0.5f - 300f) < 40f;
            Check(inside && fills && centered, "Fit frames the tiles of the shown elevation, centered, and ignores other elevations and scroll blockers (x " + minX.ToString("0") + "-" + maxX.ToString("0") + ", y " + minY.ToString("0") + "-" + maxY.ToString("0") + ")");
        }

        private static void TestHexMath()
        {
            var random = new System.Random(7);
            int wrong = 0;
            for (int i = 0; i < 400; i++)
            {
                int tile = random.Next(MapConstants.HexCount);
                MapScenePainter.HexCenter(tile, out float cx, out float cy);
                float x = cx + (float)(random.NextDouble() * 40 - 20), y = cy + (float)(random.NextDouble() * 20 - 10);
                int fast = HexMath.WorldToHex(x, y, out float fastD);
                float bestD = float.MaxValue;
                for (int t = 0; t < MapConstants.HexCount; t++)
                {
                    MapScenePainter.HexCenter(t, out float tx, out float ty);
                    bestD = Math.Min(bestD, (x - tx) * (x - tx) + (y - ty) * (y - ty));
                }
                if (fast < 0 || Math.Abs(fastD - bestD) > 0.001f) wrong++;
            }
            Check(wrong == 0, "Fast hex lookup finds the same nearest hex as a full search (" + wrong + " of 400 differ)");
        }

        private static FrmFrame BaseLineFrame(int width)
        {
            var frame = new FrmFrame { Width = width, Height = 40, Pixels = new byte[width * 40] };
            for (int x = 0; x < width; x++) for (int y = 20; y < 40; y++) frame.Pixels[y * width + x] = 5;
            return frame;
        }

        private static void TestWallBlockerRules()
        {
            var map = FalloutMap.CreateNew("WALLS.MAP", FalloutGame.Fallout2);
            var blocker = new ProtoInfo { Pid = 0x02000080, Fid = 0x02000015, Name = "Blocking Hex (NoLight)" };
            var narrow = WallBlockers.CoveredHexes(BaseLineFrame(28), 20100);
            Check(narrow.Count == 1 && narrow[0] == 20100, "A narrow wall sprite covers only its own hex (" + narrow.Count + ")");
            var wide = WallBlockers.CoveredHexes(BaseLineFrame(96), 20100);
            Check(wide.Count >= 2 && wide[0] == 20100, "A wide wall sprite covers more hexes (" + wide.Count + ")");

            var wall = new MapObject { Id = 1, Pid = 0x03000001, Tile = 20100, Elevation = 0, Data = new int[0] };
            map.Objects[0].Add(wall);
            var added = WallBlockers.AddFor(map, wall, BaseLineFrame(96), blocker);
            Check(added.Count == wide.Count - 1 && added.All(b => b.Pid == blocker.Pid && b.Tile != wall.Tile && b.ScriptIndex < 0),
                "Placing a wide wall adds a blocking hex on each other hex it covers (" + added.Count + ")");
            Check(WallBlockers.AddFor(map, wall, BaseLineFrame(96), blocker).Count == 0, "Blocking hexes are not added twice");
            Check(WallBlockers.AddFor(map, wall, null, blocker).Count == 0, "A wall without art gets no blocking hexes");
            Check(WallBlockers.WantsBlockers(new ProtoInfo { Pid = 0x03000001, Name = "Wall" }) && !WallBlockers.WantsBlockers(new ProtoInfo { Pid = 0x03000002, Name = "Doorway" })
                && !WallBlockers.WantsBlockers(new ProtoInfo { Pid = 0x03000003, Name = "Archway" }) && !WallBlockers.WantsBlockers(new ProtoInfo { Pid = 0x02000004, Name = "Wall" }),
                "Doorways and archways get no blocking hexes; only wall prototypes do");
        }

        private static void TestThumbnails()
        {
            var frame = new FrmFrame { Width = 2, Height = 2, Pixels = new byte[] { 0, 1, 2, 0 } };
            var palette = new uint[256];
            palette[1] = 0xFFFF0000u;
            palette[2] = 0xFF00FF00u;
            Texture2D tex = SpriteThumbnails.FromFrame(frame, palette);
            Color32[] px = tex.GetPixels32();
            // Row 0 of the frame is the top, so it lands in the last texture row.
            Check(px[2].a == 0 && px[3].r == 255 && px[0].g == 255 && px[1].a == 0, "Sprite thumbnails keep transparency and are not upside down");
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void TestSpritesWithGameData(string root)
        {
            if (!Directory.Exists(root)) { Lines.Add("SKIP Sprite checks with game data: no game folder at " + root); return; }
            using (var vfs = GameFileSystem.Open(root))
            {
                var db = ProtoDatabase.Load(vfs);
                var art = new GameArt(vfs);
                ProtoInfo blocker = WallBlockers.FindBlockerProto(db);
                Check(blocker != null && PidUtil.TypeOf(blocker.Pid) == (int)ObjectType.Scenery, "The game has a blocking hex prototype for walls (" + (blocker == null ? "none" : blocker.Name) + ")");
                var thumbs = new SpriteThumbnails();
                var walls = db.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Wall).Take(40).ToList();
                int shown = walls.Count(p => thumbs.ForObject(art, p.Fid, 0) != null);
                Check(walls.Count > 0 && shown >= walls.Count * 3 / 4, "Wall sprites load as thumbnails (" + shown + " of " + walls.Count + ")");
                int tiles = Enumerable.Range(2, Math.Min(40, Math.Max(0, db.TileNames.Length - 2))).Count(i => thumbs.ForTile(art, i) != null);
                Check(tiles > 20, "Tile sprites load as thumbnails (" + tiles + " of 40)");
                thumbs.Clear();
            }
        }
    }
}
