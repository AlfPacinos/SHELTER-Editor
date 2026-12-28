using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Painting the world map: the strokes, the files of the game, and the way back.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestWorldPaint(GameFileSystem real, GameArt art)
        {
            WorldTiles tiles = WorldTiles.Load(real, out string why);
            Check(tiles != null && tiles.Width == 1400 && tiles.Height % tiles.TileHeight == 0
                && tiles.Tiles.Count(t => t.Mask != null) > 0, "World painter: the tiles of the game are read (" + (why ?? tiles.Width + " x " + tiles.Height + ", " + tiles.Tiles.Count(t => t.Mask != null) + " masks") + ")");
            if (tiles == null) return;
            string root = Path.Combine(Path.GetTempPath(), "of_world_" + Guid.NewGuid().ToString("N")), keep = Path.Combine(root, "painting.world");
            try
            {
                var had = new Dictionary<string, byte[]>();
                foreach (string file in new[] { EncounterBook.List, WorldTiles.PictureList }.Concat(tiles.Tiles.Select(t => t.Picture))
                    .Concat(tiles.Tiles.Where(t => t.Mask != null).Select(t => t.MaskFile)).Distinct())
                {
                    string to = Path.Combine(root, "data", file.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    File.WriteAllBytes(to, had[file] = real.ReadFile(file));
                }
                using (GameFileSystem fs = GameFileSystem.Open(root)) { PaintInGame(fs, art.PaletteArgb, keep, had); TestLandSquares(fs,
                    art.PaletteArgb, Path.Combine(root, "own")); TestLandFaults(fs, art.PaletteArgb, root); }
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        private static void PaintInGame(GameFileSystem fs, uint[] palette, string keep, Dictionary<string, byte[]> had)
        {
            WorldPainting w = WorldPainting.Open(fs, palette, keep, out _);
            WorldPaint p = w.Paint;
            byte[] old = (byte[])p.Result.Clone();
            Check(!w.Unsaved && !p.CanUndo && w.Save(fs) == 0, "World painter: an untouched map writes nothing");

            // A lake in the middle of the land, hills beside it, a road, and land in the sea.
            int lx = -1, ly = -1;
            for (int y = 500; y < p.Height - 200 && lx < 0; y += 50)
                for (int x = 700; x < p.Width - 200 && lx < 0; x += 50) if (!p.Wet[y * p.Width + x]) { lx = x + 25; ly = y + 25; }
            Paint(p, "sea", 160, lx, ly, lx + 60, ly);
            byte[] lake = (byte[])p.Result.Clone();
            int far = Enumerable.Range(0, old.Length).Count(i => old[i] != lake[i] && (Math.Abs(i % p.Width - lx - 30) > 330
                || Math.Abs(i / p.Width - ly) > 300));
            Paint(p, "hills", 120, lx, ly + 220, lx + 120, ly + 220);
            Paint(p, "road", 5, lx - 200, ly - 150, lx + 200, ly - 140);
            byte[] all = (byte[])p.Result.Clone();
            p.Undo(); p.Undo();
            bool back = p.Result.SequenceEqual(lake);
            p.Undo();
            back &= p.Result.SequenceEqual(old) && !p.CanUndo && !w.Unsaved;
            p.Redo(); p.Redo(); p.Redo();
            Check(far == 0 && back && p.Result.SequenceEqual(all), "World painter: a stroke changes only what is near it, and Undo and Redo give every point back (" + far + " " + back + ")");
            Check(p.Result.All(c => c > 0 && c <= 228 || old.Contains(c)), "World painter: only steady colours of the game are used");

            int files = w.Save(fs);
            WorldTiles now = WorldTiles.Load(fs, out _);
            bool[] sea = now.Sea((x, y) => null);
            EncounterBook book = EncounterBook.Load(fs), first = EncounterBook.Read(System.Text.Encoding.GetEncoding(28591).GetString(had[EncounterBook.List]));
            EncounterBook.Square lakeSquare = book.At(lx + 30, ly), hillSquare = book.At(lx + 60, ly + 220);
            int changed = book.Squares.Count(s => s.Value.Terrain != first.Squares[s.Key].Terrain);
            Check(files > 2 && now.Map.SequenceEqual(all) && !w.Unsaved && w.InGame, "World painter: the game reads the map as it was painted (" + files + " files)");
            Check(sea[ly * p.Width + lx] && !sea[(ly + 220) * p.Width + lx]
                && Enumerable.Range(0, sea.Length).Count(i => sea[i] != p.Blocked(i)) < sea.Length / 200, "World painter: nobody can walk on the new water, and only there");
            Check(lakeSquare.Terrain == "Ocean" && lakeSquare.Fill == "No_Fill" && hillSquare.Terrain == "Mountain" && changed > 2 && changed < 30 && book.Problems().Count == 0
                && book.Tables.Count == first.Tables.Count && book.Groups.Count == first.Groups.Count, "World painter: the painted squares have their new ground (" + changed + " squares)");

            // Next time: the painting goes on, and the old land is still under it.
            w.Keep(keep);
            WorldPainting next = WorldPainting.Open(fs, palette, keep, out _);
            Check(next.InGame && !next.Unsaved && next.Paint.Result.SequenceEqual(all) && next.Paint.Base.SequenceEqual(old), "World painter: a kept painting opens again, with the old map under it");
            next.Paint.Clear();
            next.Save(fs);
            Check(WorldTiles.Load(fs, out _).Map.SequenceEqual(old)
                && EncounterBook.Load(fs).Squares.All(s => s.Value.Terrain == first.Squares[s.Key].Terrain && s.Value.Table == first.Squares[s.Key].Table)
                && !WorldTiles.Load(fs, out _).Sea((x, y) => null)[ly * p.Width + lx], "World painter: a cleared painting gives the game its old map and squares");
            next.Paint.Undo();
            next.Save(fs);
            next.TakeOut(fs);
            WorldTiles last = WorldTiles.Load(fs, out _);
            Check(last.Map.SequenceEqual(old) && !last.Sea((x, y) => null)[ly * p.Width + lx] && next.Unsaved
                && had.Where(h => h.Key != EncounterBook.List).All(h => fs.ReadFile(h.Key).SequenceEqual(h.Value))
                && EncounterBook.Load(fs).Squares.All(s => s.Value.Terrain == first.Squares[s.Key].Terrain), "World painter: taken out, the game has its old files, and the painting stays");

            // Another program changed the map: the old painting does not fit any more.
            next.Keep(keep);
            string tile = GameList.PathOf(fs, last.Tiles[0].Picture);
            byte[] other = File.ReadAllBytes(tile);
            other[0x4A] = (byte)(other[0x4A] == 5 ? 6 : 5);
            File.WriteAllBytes(tile, other);
            WorldPainting fresh = WorldPainting.Open(fs, palette, keep, out _);
            Check(!fresh.Paint.Changed && fresh.Paint.Base[0] == other[0x4A], "World painter: a map that another program changed starts a new painting");

            fresh.Paint.NewLand(7, 25, 40, 3, 1, 2, 3);
            byte[] land = (byte[])fresh.Paint.Result.Clone();
            float water = Enumerable.Range(0, land.Length).Count(i => fresh.Paint.Wet[i]) / (float)land.Length;
            fresh.Paint.Undo();
            fresh.Paint.NewLand(7, 25, 40, 3, 1, 2, 3);
            fresh.Save(fs);
            Check(water > 0.12f && water < 0.4f && land.SequenceEqual(fresh.Paint.Result) && WorldTiles.Load(fs, out _).Map.SequenceEqual(land)
                && EncounterBook.Load(fs).Problems().Count == 0,
                "World painter: a whole new land has sea, and goes into the game (" + water.ToString("0.00") + ")");
            string half = WorldTiles.WithLines("[Tile 0]\r\nart_idx=5\r\n0_0=x\r\n[Tile 1]\r\nart_idx=6\r\nwalk_mask_name=a\r\n", "walk_mask_name", new Dictionary<int, string> { [0] = "n0", [1] = "n1" });
            Check(half == "[Tile 0]\r\nart_idx=5\r\nwalk_mask_name=n0\r\n0_0=x\r\n[Tile 1]\r\nart_idx=6\r\nwalk_mask_name=n1\r\n", "World painter: a tile without a mask gets one in the list");
        }

        private static void Paint(WorldPaint p, string id, int size, float x0, float y0, float x1, float y1)
        {
            p.Begin();
            p.Stroke(x0, y0, x1, y1, size, p.NumberOf(id));
            p.End();
        }
    }
}
