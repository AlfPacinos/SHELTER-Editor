using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Cuts a sprite sheet into the frames of a move. Places are "placed": where the picture stands on a hex, see CritterPlace.</summary>
    public sealed class SpriteSheet
    {
        public const int MaxCell = 250, MaxFrames = 30, MaxFile = 3 * 1024 * 1024;
        public static readonly string[] DirectionNames = { "Up-right", "Right", "Down-right", "Down-left", "Left", "Up-left" };
        public static readonly string[] LayoutNames = { "6 rows, clockwise from up-right", "3 rows, the rest mirrored", "1 row for all directions", "4 rows: down, left, right, up", "8 rows, clockwise from down",
            "6 columns, clockwise from up-right", "8 columns, clockwise from down" };
        private static readonly int[][] LayoutRows = { new[] { 0, 1, 2, 3, 4, 5 }, new[] { 0, 1, 2, 2, 1, 0 }, new[] { 0, 0, 0, 0, 0, 0 },
            new[] { 3, 2, 0, 0, 1, 3 }, new[] { 5, 6, 7, 1, 2, 3 },
            new[] { 0, 1, 2, 3, 4, 5 }, new[] { 5, 6, 7, 1, 2, 3 } };
        private static readonly int[] LayoutCount = { 6, 3, 1, 4, 8, 6, 8 };
        /// <summary>From this one on the directions stand side by side.</summary>
        private const int FirstAcross = 5;

        private readonly GameColours colours;
        /// <summary>Cells already turned into the game's colours. Foot, speed and step length do not change them.</summary>
        private readonly Dictionary<string, byte[]> cells = new Dictionary<string, byte[]>();
        private long cellBytes;
        private readonly Dictionary<string, KeyValuePair<string, FrmAnimation>> cuts = new Dictionary<string, KeyValuePair<string, FrmAnimation>>();

        public SpriteSheet(uint[] palette) { colours = new GameColours(palette); }

        public static void UseLayout(CharacterSheet s, int layout)
        {
            s.RowOf = (int[])LayoutRows[layout].Clone();
            s.Mirror = Enumerable.Range(0, 6).Select(d => layout == 1 && d >= 3).ToArray();
            s.Across = layout >= FirstAcross;
        }

        /// <summary>The layout a picture with so many rows and columns of figures most likely has. "stand": one row of six is a
        /// figure from six sides, not a move.</summary>
        public static int LayoutFor(int rows, int columns, bool stand)
        {
            if (rows == 1 && stand && (columns == 6 || columns == 8)) return columns == 6 ? 5 : 6;
            int layout = Array.IndexOf(LayoutCount, rows);
            if (layout >= 0) return layout;
            return columns == 6 && rows > 1 ? 5 : columns == 8 && rows > 1 ? 6 : 2;
        }

        /// <summary>Which of the layouts the rows follow, -1 when set by hand.</summary>
        public static int LayoutOf(CharacterSheet s)
        {
            return Enumerable.Range(0, LayoutRows.Length).Where(l => s.Across == l >= FirstAcross && LayoutRows[l].SequenceEqual(s.RowOf)
                && Enumerable.Range(0, 6).All(d => s.Mirror[d] == (l == 1 && d >= 3))).DefaultIfEmpty(-1).First();
        }

        /// <summary>Makes the cells fill the picture, for the frames and rows now set.</summary>
        public static void FitCells(CharacterSheet s, int width, int height)
        {
            int layout = LayoutOf(s), rows = layout >= 0 ? LayoutCount[layout] : s.RowOf.Max() + 1, columns = Math.Max(1, s.FirstColumn + s.Frames);
            if (s.Across) { int turn = rows; rows = columns; columns = turn; }
            if (s.PartW > 0)
            {
                s.MarginX = s.PartX;
                s.MarginY = s.PartY;
                s.CellW = Math.Max(1, (s.PartW + s.GapX) / columns - s.GapX);
                s.CellH = Math.Max(1, (s.PartH + s.GapY) / rows - s.GapY);
                return;
            }
            s.CellW = Math.Max(1, (width - s.MarginX * 2 + s.GapX) / columns - s.GapX);
            s.CellH = Math.Max(1, (height - s.MarginY * 2 + s.GapY) / rows - s.GapY);
        }

        public static int ScaledW(CharacterSheet s) { return Math.Max(1, (int)Math.Round(s.CellW * s.Scale / 100.0)); }
        public static int ScaledH(CharacterSheet s) { return Math.Max(1, (int)Math.Round(s.CellH * s.Scale / 100.0)); }
        public static RectInt CellRect(CharacterSheet s, int row, int frame)
        {
            int column = s.FirstColumn + frame;
            if (s.Across) { int turn = row; row = column; column = turn; }
            return new RectInt(s.MarginX + column * (s.CellW + s.GapX), s.MarginY + row * (s.CellH + s.GapY), s.CellW, s.CellH);
        }

        /// <summary>What is wrong with the settings, in words; empty when the sheet can be cut.</summary>
        public static string Problem(CharacterSheet s, SheetPicture p)
        {
            if (p == null) return "its picture is missing.";
            if (s.CellW < 1 || s.CellH < 1 || s.MarginX < 0 || s.MarginY < 0 || s.GapX < 0 || s.GapY < 0 || s.FirstColumn < 0) return "a size is below zero.";
            if (s.Frames < 1 || s.Frames > MaxFrames) return "it needs 1 to " + MaxFrames + " frames.";
            if (s.Scale < 5 || s.Scale > 800) return "the scale must be 5 to 800 percent.";
            if (ScaledW(s) > MaxCell || ScaledH(s) > MaxCell) return "a frame is " + ScaledW(s) + " x " + ScaledH(s) + " pixels in the game. The limit is " + MaxCell + ". People of the game are about 65 pixels high: make the scale smaller.";
            if (s.Fps < 1 || s.Fps > 60) return "the speed must be 1 to 60 frames a second.";
            if (s.Action < 0 || s.Action >= s.Frames) return "the action frame must be 0 to " + (s.Frames - 1) + ".";
            RectInt last = CellRect(s, Math.Max(0, s.RowOf.Max()), s.Frames - 1);
            if (s.RowOf.Min() < 0 || last.xMax > p.Width || last.yMax > p.Height) return "the cells go past the edge of the picture (" + p.Width + " x " + p.Height + ").";
            if (CritterCodes.IsWalk(s.Code) && (s.Step < 0 || s.Step > s.Frames * 32)) return "the step is too long for " + s.Frames + " frames. The game moves one hex (32) in a frame at most.";
            return "";
        }

        /// <summary>The move with all its frames. Null and a problem when a direction has nothing to show. A sheet that did not change is not cut again.</summary>
        public FrmAnimation Cut(CharacterSheet s, SheetPicture p, out string problem)
        {
            problem = "";
            string key = JsonUtility.ToJson(s);
            if (p != null && cuts.TryGetValue(s.Code, out KeyValuePair<string, FrmAnimation> last) && last.Key == key) return last.Value;
            FrmAnimation a = CutNow(s, p, out problem);
            if (a != null) cuts[s.Code] = new KeyValuePair<string, FrmAnimation>(key, a);
            return a;
        }

        private FrmAnimation CutNow(CharacterSheet s, SheetPicture p, out string problem)
        {
            problem = Problem(s, p);
            if (problem.Length > 0) return null;
            int w = ScaledW(s), h = ScaledH(s);
            int footX = (int)Math.Floor((s.FootX + 0.5) * w / s.CellW), footY = (int)Math.Floor((s.FootY + 0.5) * h / s.CellH);
            var a = new FrmAnimation { Fps = s.Fps, Action = s.Action };
            bool walk = CritterCodes.IsWalk(s.Code), one = !walk && s.RowOf.All(r => r == s.RowOf[0]) && s.Mirror.All(m => m == s.Mirror[0]);
            for (int d = 0; d < 6; d++)
            {
                if (d > 0 && one) { a.Dirs[d] = a.Dirs[0]; continue; }
                bool mirror = s.Mirror[d];
                List<byte[]> frames = Enumerable.Range(0, s.Frames).Select(i => Cell(s, p, s.RowOf[d], i, w, h, mirror)).ToList();
                a.AtCellEdge += frames.Sum(c => AtEdge(c, w, h));
                a.Dirs[d] = Trim(frames, w, h, mirror ? w - 1 - footX : footX, footY);
                if (a.Dirs[d] == null) { problem = "nothing to see for " + DirectionNames[d].ToLowerInvariant() + (s.Across ? " (column " : " (row ") + (s.RowOf[d] + 1) + ")."; return null; }
                if (walk) SetMoves(a.Dirs[d], SheetTravel.Moves(d, s.Step, s.Frames));
            }
            return a;
        }

        private static int AtEdge(byte[] cell, int w, int h)
        {
            int n = 0;
            for (int i = 0; i < cell.Length; i++) if (cell[i] != 0 && (i < w || i >= cell.Length - w || i % w == 0 || i % w == w - 1)) n++;
            return n;
        }

        public static void SetMoves(FrmFrame[] frames, Vector2Int[] moves)
        {
            for (int i = 0; i < frames.Length; i++) { frames[i].OffsetX = moves[i].x; frames[i].OffsetY = moves[i].y; }
        }

        /// <summary>
        /// Cuts all frames of a direction to one box that holds every one of them, so the foot stays on its spot. The place follows
        /// from how the game draws: the middle of the lowest row stands on the middle of the hex.
        /// </summary>
        public static FrmFrame[] Trim(IList<byte[]> frames, int w, int h, int footX, int footY)
        {
            int x0 = w, y0 = h, x1 = -1, y1 = -1;
            foreach (byte[] f in frames)
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (f[y * w + x] != 0) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
            if (x1 < 0) return null;
            int bw = x1 - x0 + 1, bh = y1 - y0 + 1;
            return frames.Select(f =>
            {
                var cut = new FrmFrame { Width = bw, Height = bh, Pixels = new byte[bw * bh], ArtOffsetX = x0 - footX + bw / 2, ArtOffsetY = y1 - footY };
                for (int y = 0; y < bh; y++) Array.Copy(f, (y0 + y) * w + x0, cut.Pixels, y * bw, bw);
                return cut;
            }).ToArray();
        }

        private byte[] Cell(CharacterSheet s, SheetPicture p, int row, int frame, int w, int h, bool mirror)
        {
            RectInt r = CellRect(s, row, frame);
            string key = s.Picture + "|" + r.x + "," + r.y + "," + r.width + "," + r.height + "," + w + "," + h + "," + mirror + (s.UseKey ? "|" + s.Key + "," + s.Tolerance : "");
            if (cells.TryGetValue(key, out byte[] made)) return made;
            made = new byte[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    uint c = w >= r.width ? One(s, p, r.x + (int)((x + 0.5) * r.width / w), r.y + (int)((y + 0.5) * r.height / h)) : Mean(s, p, r, x, y, w, h);
                    if (c != 0) made[y * w + (mirror ? w - 1 - x : x)] = colours.Of(c);
                }
            if (cellBytes > 64L * 1024 * 1024) { cells.Clear(); cellBytes = 0; }
            cellBytes += made.Length;
            return cells[key] = made;
        }

        /// <summary>One pixel, or 0 where the picture is see-through or has the background colour.</summary>
        private static uint One(CharacterSheet s, SheetPicture p, int x, int y)
        {
            uint c = p.Pixels[y * p.Width + x];
            if (c >> 24 < 128) return 0;
            if (s.UseKey && Math.Abs((int)(c >> 16 & 255) - (s.Key >> 16 & 255)) <= s.Tolerance && Math.Abs((int)(c >> 8 & 255) - (s.Key >> 8 & 255)) <= s.Tolerance && Math.Abs((int)(c & 255) - (s.Key & 255)) <= s.Tolerance) return 0;
            return c | 0xFF000000u;
        }

        /// <summary>Smaller than the picture: the mean of the pixels under it, or 0 when most of them are empty.</summary>
        private static uint Mean(CharacterSheet s, SheetPicture p, RectInt r, int x, int y, int w, int h)
        {
            int x0 = x * r.width / w, x1 = Math.Max(x0 + 1, (x + 1) * r.width / w), y0 = y * r.height / h, y1 = Math.Max(y0 + 1, (y + 1) * r.height / h);
            int red = 0, green = 0, blue = 0, n = 0;
            for (int j = y0; j < y1; j++)
                for (int i = x0; i < x1; i++)
                {
                    uint c = One(s, p, r.x + i, r.y + j);
                    if (c == 0) continue;
                    red += (int)(c >> 16 & 255); green += (int)(c >> 8 & 255); blue += (int)(c & 255); n++;
                }
            return n * 2 < (x1 - x0) * (y1 - y0) ? 0 : 0xFF000000u | (uint)(red / n) << 16 | (uint)(green / n) << 8 | (uint)(blue / n);
        }

        /// <summary>A first guess for the foot point: the middle of the figure, a little above its lowest row, as in the game's own art.</summary>
        public void GuessFoot(CharacterSheet s, SheetPicture p)
        {
            if (Problem(s, p).Length > 0) return;
            byte[] c = Cell(s, p, s.RowOf[1], 0, s.CellW, s.CellH, false);
            FrmFrame[] f = Trim(new[] { c }, s.CellW, s.CellH, 0, 0);
            if (f == null) return;
            s.FootX = f[0].ArtOffsetX;
            s.FootY = Math.Max(0, f[0].ArtOffsetY - Math.Max(1, f[0].Height / 16));
        }
    }
}
