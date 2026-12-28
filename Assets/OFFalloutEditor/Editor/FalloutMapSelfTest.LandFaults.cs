using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Faults of the world map painter that a review found: they must not come back.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestLandFaults(GameFileSystem fs, uint[] palette, string root)
        {
            string keep = Path.Combine(root, "faults.world");
            WorldPainting w = WorldPainting.Open(fs, palette, keep, out _);
            WorldPaint p = w.Paint;
            byte sea = p.NumberOf("sea"), plain = p.NumberOf("plain"), hills = p.NumberOf("hills"), river = p.NumberOf("river"), road = p.NumberOf("road");

            // Plain land in the middle of its squares is the art of the game, not a mixture.
            Put(p, hills, Block(10, 10, 6, 6));
            byte[] game = p.Base.Distinct().ToArray();
            Check(Block(12, 12, 2, 2).All(s => Enumerable.Range(1, 48).All(k => game.Contains(p.Result[(s.Item2 * 50 + k) * p.Width + s.Item1 * 50 + k]))), "World ground: new land has only colours of the game's map");
            p.Undo();

            // A road leads over a river everywhere, also when it is copied.
            int closed = 0, copies = 0;
            for (int n = 0; n < 6; n++)
            {
                int x = 9 + n * 3, y = 12 + n % 3;
                p.Clear();
                Put(p, plain, Block(x - 3, y - 3, 7, 7));
                Put(p, river, Block(x - 3, y, 7, 1));
                Put(p, road, Block(x, y - 3, 1, 7));
                if (!Crossed(w, p, x, y - 1, y + 1)) closed++;
                LandPiece bridge = p.CopyOf(x - 1, y - 1, 3, 3);
                p.Clear();
                p.Begin(); p.Place(bridge, x - 1, y - 1); p.End();
                if (!Crossed(w, p, x, y - 1, y + 1)) copies++;
            }
            Check(closed == 0 && copies == 0, "World ground: every road can be walked over a river (" + closed + " and " + copies + " closed)");

            // Roads leave a picture alone, a later picture covers them, and Undo knows the difference.
            p.Clear();
            var blue = Enumerable.Repeat(0xFF304060u, p.Result.Length).ToArray();
            p.Lay(blue);
            byte[] laid = (byte[])p.Result.Clone();
            Put(p, road, Block(8, 8, 5, 1));
            int changed = Enumerable.Range(0, laid.Length).Count(i => laid[i] != p.Result[i]);
            byte[] lined = (byte[])p.Result.Clone();
            p.Begin(); p.Unline(Block(8, 8, 5, 1)); p.End();
            bool gone = p.Result.SequenceEqual(laid);
            p.Undo();
            bool again = p.Result.SequenceEqual(lined);
            p.Lay((uint[])blue.Clone());
            Check(changed > 100 && changed < 4000 && gone && again && p.Result.SequenceEqual(laid), "World ground: a road lies on a picture and comes off again (" + changed + " points)");

            // What one cannot see still counts as a change, and a cleared painting is kept as cleared.
            p.Clear();
            LandGround own = p.Grounds[plain - 1].Copy();
            own.Id = "faults"; own.Own = true;
            Put(p, p.Use(own), Block(9, 9, 2, 2));
            w.Save(fs);
            bool quiet = !w.Unsaved;
            LandGround shut = own.Copy();
            shut.Walk = false;
            p.Use(shut);
            bool told = w.Unsaved && w.Unkept;
            w.Keep(keep);
            Check(quiet && told && !w.Unkept, "World ground: closing a ground to walkers counts as a change");
            p.Clear();
            bool open = w.Unkept;
            w.Keep(keep);
            Check(open && !WorldPainting.Open(fs, palette, keep, out _).Paint.Changed, "World ground: a cleared painting stays cleared");

            // Encounters that were changed after the painting began.
            EncounterBook book = EncounterBook.Load(fs);
            EncounterBook.Square there = book.Squares[(12, 9)];
            string[] often = { "Rare", "Rare", "Rare" };
            there.Often = often;
            File.WriteAllBytes(GameList.PathOf(fs, EncounterBook.List), System.Text.Encoding.GetEncoding(28591).GetBytes(book.Write()));
            Put(p, hills, new[] { (12, 9), (13, 9) });
            Put(p, sea, new[] { (12, 9), (13, 9), (12, 10), (13, 10) });
            w.Save(fs);
            string during = EncounterBook.Load(fs).Squares[(12, 9)].Terrain;
            w.TakeOut(fs);
            EncounterBook.Square after = EncounterBook.Load(fs).Squares[(12, 9)];
            Check(during.Equals("Ocean", StringComparison.OrdinalIgnoreCase) && after.Often.SequenceEqual(often) && !w.InGame, "World ground: the old map comes back with the encounters as they were just before (" + during + ", " + after.Often[0] + ")");

            SharedPictures(fs, palette, root);

            // A painting that does not fit any more is put aside, not written over.
            File.WriteAllBytes(keep, new byte[] { 1, 2, 3 });
            WorldPainting fresh = WorldPainting.Open(fs, palette, keep, out _);
            Check(fresh.Notice != null && File.ReadAllBytes(keep + ".old").Length == 3 && !File.Exists(keep), "World ground: a painting that cannot be used is put aside");

            var strip = p.Grounds[plain - 1].Copy();
            strip.Id = "strip";
            strip.TakePicture(new uint[4000 * 31], 4000, 31);
            LandGround read = LandGround.FromFile(strip.ToFile());
            bool refused = false;
            byte[] liar = LandGround.Pack(o => { o.Write("SHELTER land 1"); o.Write(new string('a', 100000)); });
            try { LandPiece.FromFile(liar); } catch (InvalidDataException) { refused = true; }
            Check(read.PictureHeight >= 8 && refused, "World ground: a long strip can be a ground, and endless texts are refused");
        }

        /// <summary>Some mods show one picture at several places of their map.</summary>
        private static void SharedPictures(GameFileSystem fs, uint[] palette, string root)
        {
            string list = GameList.PathOf(fs, EncounterBook.List);
            string text = File.ReadAllText(list, System.Text.Encoding.GetEncoding(28591));
            var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
            int five = lines.FindIndex(l => l.StartsWith("[Tile 5]", StringComparison.OrdinalIgnoreCase)), six = lines.FindIndex(l => l.StartsWith("[Tile 6]",
                StringComparison.OrdinalIgnoreCase));
            string art = lines.Skip(five).First(l => l.StartsWith("art_idx", StringComparison.OrdinalIgnoreCase));
            lines[lines.FindIndex(six, l => l.StartsWith("art_idx", StringComparison.OrdinalIgnoreCase))] = art;
            File.WriteAllText(list, string.Join("\r\n", lines), System.Text.Encoding.GetEncoding(28591));
            WorldPainting w = WorldPainting.Open(fs, palette, null, out _);
            WorldTiles t = w.Tiles;
            bool shared = t.Tiles[5].Picture == t.Tiles[6].Picture;
            byte[] old = (byte[])t.Map.Clone(), names = fs.ReadFile(WorldTiles.PictureList);
            Put(w.Paint, 1, new[] { (t.TileWidth * 1 / 50 + 2, t.TileHeight / 50 + 2), (t.TileWidth * 1 / 50 + 3, t.TileHeight / 50 + 2) });
            w.Save(fs);
            WorldTiles now = WorldTiles.Load(fs, out _);
            bool right = now.Map.SequenceEqual(w.Paint.Result) && now.Tiles[5].Picture != now.Tiles[6].Picture;
            bool grown = fs.ReadFile(WorldTiles.PictureList).Length > names.Length;
            w.TakeOut(fs);
            Check(shared && right && grown && WorldTiles.Load(fs, out _).Map.SequenceEqual(old), "World ground: tiles that share a picture get their own when one is painted, and go back (" + shared + " " + right + " " + grown + ")");
        }

        /// <summary>Walks through the masks as the game has them, from one square to another.</summary>
        private static bool Crossed(WorldPainting w, WorldPaint p, int sx, int from, int to)
        {
            WorldTiles t = w.Tiles;
            int row = t.MaskRow, across = row * t.Across, down = p.Height;
            var shut = new bool[across * down];
            for (int i = 0; i < t.Tiles.Count; i++)
            {
                byte[] m = t.MaskOf(i, null, p);
                if (m != null) for (int k = 0; k < m.Length; k++) shut[(i / t.Across * t.TileHeight + k / row) * across + i % t.Across * row + k %
                    row] = m[k] != 0;
            }
            var seen = new bool[shut.Length];
            var open = new System.Collections.Generic.Queue<int>();
            int left = sx * 50 / 8 - 8, right = left + 22, top = from * 50, bottom = to * 50 + 49;
            for (int x = left; x <= right; x++) { int i = top * across + x; if (!shut[i]) { seen[i] = true; open.Enqueue(i); } }
            while (open.Count > 0)
            {
                int i = open.Dequeue(), x = i % across, y = i / across;
                if (y == bottom) return true;
                foreach (int n in new[] { i - 1, i + 1, i - across, i + across })
                {
                    int nx = n % across, ny = n / across;
                    if (nx < left || nx > right || ny < top || ny > bottom || seen[n] || shut[n]) continue;
                    seen[n] = true;
                    open.Enqueue(n);
                }
            }
            return false;
        }
    }
}
