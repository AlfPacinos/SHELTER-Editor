using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The squares of the world map painter: how they join, copied land, own grounds, and the mouse.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestLandSquares(GameFileSystem fs, uint[] palette, string folder)
        {
            WorldPainting painting = WorldPainting.Open(fs, palette, null, out _);
            WorldPaint p = painting.Paint;
            p.Clear();
            byte[] old = (byte[])p.Result.Clone();
            byte sea = p.NumberOf("sea"), plain = p.NumberOf("plain"), hills = p.NumberOf("hills"), river = p.NumberOf("river"), road = p.NumberOf("road");

            Put(p, plain, Block(8, 8, 12, 12));
            Put(p, sea, new[] { (12, 12), (13, 12), (14, 13) });
            // One lake: every water point is reached from the first, also across the corner.
            var lake = Reached(p, 13 * 50, 12 * 50 + 25);
            int water = Enumerable.Range(0, p.Wet.Length).Count(i => p.Wet[i] && InBlock(p, i, 9, 9, 10, 10));
            int straight = Straight(p, 8, 8, 12, 12);
            Check(water > 4000 && lake.Count >= water * 95 / 100 && straight < 25, "World squares: water squares grow into one lake with round edges (" + lake.Count + " of " + water + ", straightest side " + straight + ")");
            byte[] first = (byte[])p.Result.Clone();
            Put(p, river, new[] { (13, 13), (13, 14), (13, 15), (14, 15), (14, 16) });
            var flow = Reached(p, 13 * 50, 12 * 50 + 25);
            Check(flow.Any(i => i / p.Width / 50 == 16) && flow.Count > lake.Count, "World squares: a river finds its way through its squares into the lake");
            Put(p, road, new[] { (9, 14), (10, 14), (11, 14), (12, 14), (13, 14), (14, 14), (15, 14) });
            bool bridge = Enumerable.Range(13 * 50, 50).Any(x => Enumerable.Range(14 * 50, 50).Any(y => p.What(y * p.Width + x) == road));
            Check(bridge && p.Squares[14 * p.Across + 13].Line == road, "World squares: a road goes on over other squares");
            p.Undo(); p.Undo();
            Check(p.Result.SequenceEqual(first), "World squares: Undo gives every point back");

            // Order must not matter: what a square looks like comes only from what is beside it.
            var spots = new[] { (9, 9, hills), (10, 9, hills), (10, 10, sea), (11, 10, plain), (12, 11, hills) };
            p.Clear();
            foreach (var s in spots) Put(p, s.Item3, new[] { (s.Item1, s.Item2) });
            byte[] forward = (byte[])p.Result.Clone();
            p.Clear();
            foreach (var s in spots.Reverse()) Put(p, s.Item3, new[] { (s.Item1, s.Item2) });
            Check(p.Result.SequenceEqual(forward), "World squares: the same squares give the same land in every order");
            Put(p, 0, spots.Select(s => (s.Item1, s.Item2)));
            Check(p.Result.SequenceEqual(old), "World squares: taking them away gives the old map back, point for point");

            // A copied piece in the place it came from is the same land, and elsewhere it has no hard edge.
            LandPiece piece = p.CopyOf(9, 9, 4, 3), again = LandPiece.FromFile(piece.ToFile());
            LandPiece round = piece.Turned(false).Turned(false).Turned(false).Turned(false), twice = piece.Turned(true).Turned(true);
            Check(again.Rgb.SequenceEqual(piece.Rgb) && again.Words.SequenceEqual(piece.Words) && round.Rgb.SequenceEqual(piece.Rgb)
                && twice.Rgb.SequenceEqual(piece.Rgb) && piece.Turned(false).Across == 3, "World squares: a copied piece keeps its land in its file, turned and mirrored");
            p.Begin(); p.Place(piece, 16, 14); p.End();
            float seam = Seam(p, 16, 14, 4, 3), usual = Seam(p, 9, 9, 4, 3);
            Check(seam < usual * 1.6f && piece.Words.Contains(p.WordOf(17, 15)), "World squares: a copied piece goes over into its neighbours (" + seam.ToString("0.0") + ", inside the game's map " + usual.ToString("0.0") + ")");

            // A ground of one's own.
            var library = new LandLibrary<LandGround>(folder, LandGround.Extension, LandGround.FromFile, g => g.ToFile(), g => g.Name);
            LandGround swamp = p.Grounds[plain - 1].Copy();
            swamp.Id = "swamp-test"; swamp.Name = "Swamp"; swamp.Own = true; swamp.Green = 160; swamp.Walk = false; swamp.Word = "City";
            p.Cut(swamp, 500, 500, 120, 90);
            library.Save(swamp);
            LandGround read = new LandLibrary<LandGround>(folder, LandGround.Extension, LandGround.FromFile, g => g.ToFile(), g => g.Name).Items.Single();
            byte number = p.Use(read);
            Put(p, number, Block(8, 20, 3, 3));
            int middle = (21 * 50 + 25) * p.Width + 9 * 50 + 25;
            byte[] green = (byte[])p.Result.Clone();
            LandGround other = read.Copy();
            other.Green = 100; other.Red = 170;
            p.Use(other);
            Check(read.Picture.SequenceEqual(swamp.Picture) && number == 7 && p.Blocked(middle) && !p.Wet[middle] && p.WordOf(9, 21) == "City"
                && !green.SequenceEqual(p.Result), "World squares: a ground of one's own is kept, used, and changes on the map");
            library.Save(other, swamp);
            Check(Directory.GetFiles(folder).Length == 1, "World squares: a changed ground takes the place of the old file");
            string keep = Path.Combine(folder, "p.world");
            painting.Keep(keep);
            WorldPainting next = WorldPainting.Open(fs, palette, keep, out _);
            Check(next.Paint.Result.SequenceEqual(p.Result) && next.Paint.Grounds.Count == 7 && next.Paint.Pieces.Count == p.Pieces.Count, "World squares: a kept painting has its own grounds and copied land with it");
            byte[] file = File.ReadAllBytes(keep), part = read.ToFile();
            File.WriteAllBytes(keep, file.Take(file.Length / 2).ToArray());
            bool refused = false;
            try { LandGround.FromFile(part.Take(part.Length / 2).ToArray()); } catch (InvalidDataException) { refused = true; }
            Check(refused && !WorldPainting.Open(fs, palette, keep, out _).Paint.Changed, "World squares: damaged files are refused");
            TestPaintMouse(fs, painting, plain);
        }

        /// <summary>The mouse on the map: a drag over squares, a click with a copied piece, a box to copy.</summary>
        private static void TestPaintMouse(GameFileSystem fs, WorldPainting painting, byte plain)
        {
            var map = FalloutMap.CreateNew("PAINT.MAP", FalloutGame.Fallout2);
            using (var hand = new EditorHand(map, null, null))
            {
                WorldPaint p = painting.Paint;
                p.Clear();
                hand.Set("worldPainting", painting); hand.Set("worldPaintOpen", true); hand.Set("paintId", "sea");
                hand.Set("worldZoom", 0.5f); hand.Set("worldPan", Vector2.zero);
                var view = new Rect(0, 0, 800, 700);
                Mouse(hand, view, EventType.MouseDown, 10.5f, 10.5f); Mouse(hand, view, EventType.MouseDrag, 13.5f, 10.5f); Mouse(hand, view,
                    EventType.MouseUp, 13.5f, 10.5f);
                bool dragged = Enumerable.Range(10, 4).All(x => p.Squares[10 * p.Across + x].Ground == 1) && p.Squares.Count(s => s.Ground != 0) == 4;
                p.Undo();
                bool one = p.Squares.All(s => s.Ground == 0);
                p.Redo();
                // A stroke whose end got lost under a dialog must not eat the next one.
                Mouse(hand, view, EventType.MouseDown, 15.5f, 6.5f);
                Mouse(hand, view, EventType.MouseDown, 17.5f, 8.5f); Mouse(hand, view, EventType.MouseUp, 17.5f, 8.5f);
                p.Undo();
                one &= p.Squares[6 * p.Across + 15].Ground == 1 && p.Squares[8 * p.Across + 17].Ground == 0;
                p.Undo();
                hand.Set("paintMode", 2); hand.SetEnum("cutFor", "Piece");
                Mouse(hand, view, EventType.MouseDown, 9.5f, 9.5f); Mouse(hand, view, EventType.MouseUp, 11.5f, 10.5f);
                LandPiece piece = hand.Get<LandPiece>("landPiece");
                Mouse(hand, view, EventType.MouseDown, 18.5f, 16.9f);
                bool put = piece != null && piece.Across == 3 && piece.Down == 2 && p.Squares.Count(s => s.Ground == WorldPaint.CopiedLand) == 6;
                Check(dragged && one && put, "World squares: dragging, copying a box and clicking it down work with the mouse (" + dragged + " " + one + " " + put + ")");
                hand.Set("worldPainting", null);
            }
        }

        private static void Mouse(EditorHand hand, Rect view, EventType type, float x, float y)
        {
            hand.Call("PaintMouse", view, new Event { type = type, button = 0, mousePosition = new Vector2(x * 25f, y * 25f) }, type);
        }

        private static IEnumerable<(int, int)> Block(int x, int y, int w, int h) { return from j in Enumerable.Range(y,
            h) from i in Enumerable.Range(x, w) select (i, j); }
        private static void Put(WorldPaint p, byte number, IEnumerable<(int, int)> where) { p.Begin(); p.Place(where, number); p.End(); }
        private static bool InBlock(WorldPaint p, int i, int x, int y, int w, int h) { int sx = i % p.Width / 50,
            sy = i / p.Width / 50; return sx >= x && sy >= y && sx < x + w && sy < y + h; }

        private static HashSet<int> Reached(WorldPaint p, int x, int y)
        {
            var seen = new HashSet<int>();
            var open = new Stack<int>();
            int start = Enumerable.Range(0, 60).SelectMany(d => Enumerable.Range(-d, 2 * d + 1)
                .Select(i => (y + i) * p.Width + x + d - Math.Abs(i))).First(i => p.Wet[i]);
            open.Push(start);
            while (open.Count > 0)
            {
                int i = open.Pop();
                if (i < 0 || i >= p.Wet.Length || !p.Wet[i] || !seen.Add(i)) continue;
                foreach (int d in new[] { 1, -1, p.Width, -p.Width }) open.Push(i + d);
            }
            return seen;
        }

        /// <summary>The longest straight piece of an edge of the water, in points.</summary>
        private static int Straight(WorldPaint p, int x, int y, int w, int h)
        {
            int most = 0;
            for (int j = y * 50; j < (y + h) * 50; j++)
                for (int i = x * 50, run = 0; i < (x + w) * 50; i++) { run = p.Wet[j * p.Width + i] != p.Wet[(j - 1) * p.Width + i] ? run + 1
                    : 0; most = Math.Max(most, run); }
            return most;
        }

        /// <summary>How much the light jumps from point to point round a block of squares.</summary>
        private static float Seam(WorldPaint p, int x, int y, int w, int h)
        {
            double sum = 0;
            int n = 0;
            for (int i = x * 50; i < (x + w) * 50; i++) foreach (int at in new[] { y * 50 + 2, (y + h) * 50 + 2 }) { sum += Math.Abs(Light(p, i,
                at) - Light(p, i, at + 1)); n++; }
            for (int j = y * 50; j < (y + h) * 50; j++) foreach (int at in new[] { x * 50 + 2, (x + w) * 50 + 2 }) { sum += Math.Abs(Light(p, at,
                j) - Light(p, at + 1, j)); n++; }
            return (float)(sum / n);
        }

        private static float Light(WorldPaint p, int x, int y) { uint c = p.Palette[p.Result[y * p.Width + x]]; return ((c >> 16 & 255) * 3 + (c >>
            8 & 255) * 6 + (c & 255)) / 10f; }
    }
}
