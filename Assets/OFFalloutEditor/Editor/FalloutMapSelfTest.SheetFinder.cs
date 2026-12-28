using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self tests for finding rows, frames and size in a sprite sheet, with critters of the game laid out in many ways.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestSheetFinder(GameFileSystem vfs, GameArt art)
        {
            string[] ways = { "six rows", "three rows with holes", "one row", "directions side by side", "an empty edge", "twice as large" };
            int good = 0, all = 0;
            var wrong = new List<string>();
            var cutter = new SpriteSheet(art.PaletteArgb);
            foreach (string who in new[] { "hmjmps", "hfprim", "maclaw", "mascrp", "maddog" })
                foreach (string code in new[] { "aa", "an" })
                {
                    FrmAnimation a = CritterPlace.ReadPlaced(vfs, who, code);
                    if (a == null) continue;
                    for (int way = 0; way < ways.Length; way++)
                    {
                        SheetPicture p = LayFound(a, art.PaletteArgb, way, out Vector2Int cells, out Vector2Int size);
                        var s = new CharacterSheet { Code = code, Picture = who + code + way };
                        var f = new SheetFinder(p, new RectInt(), 8);
                        f.Apply(s);
                        cutter.GuessFoot(s, p);
                        all++;
                        // Inside an empty edge the cells are laid round the figures; what counts is that they do not slide from frame to frame.
                        int off = way == 4 ? 12 : 1, slide = Math.Max(Math.Abs(s.CellW + s.GapX - size.x), Math.Abs(s.CellH + s.GapY - size.y));
                        bool fits = slide <= (way == 4 ? 1 : 0) && f.Columns == cells.x && f.Rows == cells.y && Math.Abs(s.CellW - size.x) <= off
                            && Math.Abs(s.CellH - size.y) <= off;
                        if (fits && s.Scale == (way == 5 ? 50 : 100) && cutter.Cut(s, p, out _) != null) good++;
                        else wrong.Add(who + code + ", " + ways[way] + ": " + f.Columns + " x " + f.Rows + ", " + s.CellW + "+" + s.GapX + " for " + size.x + ", " + s.CellH + "+" +
                            s.GapY + " for " + size.y);
                    }
                }
            Check(all >= 50 && good == all, "Sprite sheets: rows, frames and size are found in " + good + " of " + all + " sheets " + string.Join("; ", wrong.Take(4)));

            // One picture of one figure, as from a screenshot: it is shown from all sides, and never cut into strips.
            FrmAnimation stand = CritterPlace.ReadPlaced(vfs, "hmjmps", "aa");
            var alone = new FrmAnimation();
            for (int d = 0; d < 6; d++) alone.Dirs[d] = new[] { stand.Dirs[2][0] };
            SheetPicture one = LayFound(alone, art.PaletteArgb, 2, out _, out _);
            var single = new CharacterSheet { Code = "aa", Picture = "one" };
            CharacterSource.LookAt(single, one);
            cutter.GuessFoot(single, one);
            Check(single.Frames == 1 && single.RowOf.All(r => r == 0) && single.CellH == one.Height, "Sprite sheets: a single picture is taken whole");

            // Still figures with room round them, as in a box drawn by hand: no frame may slide.
            var room = new SheetPicture { Width = 302, Height = 70 };
            room.Pixels = Enumerable.Repeat(0xFF7A6448u, 302 * 70).ToArray();
            for (int i = 0; i < 4 * 30 * 40; i++) room.Pixels[(15 + i / 30 % 40) * 302 + 40 + 64 * (i / 1200) + i % 30] = 0xFF101010u;
            var still = new CharacterSheet { Code = "an" };
            CharacterSource.LookAt(still, room);
            // The same with a black line round the sheet.
            for (int i = 0; i < 302 * 70; i++) if (i % 302 == 0 || i % 302 == 301 || i / 302 == 0 || i / 302 == 69) room.Pixels[i] = 0xFF000000u;
            var framed = new CharacterSheet { Code = "an" };
            CharacterSource.LookAt(framed, room);
            Check(still.Frames == 4 && still.CellW + still.GapX == 64 && framed.Frames == 4 && framed.CellW + framed.GapX == 64 && framed.Key == 0x7A6448,
                "Sprite sheets: frames do not slide in a box with room, nor inside a drawn border (" + still.Frames + " " + (still.CellW + still.GapX) + ", " + framed.Frames + ")");
            var roomy = new SheetPicture { Width = 256, Height = 256, Pixels = Enumerable.Repeat(0xFF7A6448u, 256 * 256).ToArray() };
            for (int i = 0; i < 100 * 30; i++) roomy.Pixels[(101 + i / 30) * 256 + 111 + i % 30] = 0xFF101010u;
            var large = new CharacterSheet { Code = "aa" };
            CharacterSource.LookAt(large, roomy);
            Check(large.Scale > 90, "Sprite sheets: much room round a figure does not make it tiny (" + large.Scale + ")");

            // Wrong settings on purpose: slivers of the figure, with the foot far outside.
            var bad = new CharacterProject();
            bad.Sheets.Add(new CharacterSheet { Code = "aa", Picture = "one", CellW = Math.Max(1, one.Width / 4), CellH = Math.Max(1, one.Height / 6),
                Frames = 4, UseKey = true, Key = 0x7A6448 });
            string error = "";
            try { new CharacterSet(bad, new SpriteSheet(art.PaletteArgb), id => one,
                c => null).Problems(); } catch (Exception ex) { error = ex.GetType().Name; }
            Check(error == "", "Sprite sheets: a figure cut into slivers does not stop the screen " + error);

            // A part of a picture with two moves below each other.
            FrmAnimation hit = CritterPlace.ReadPlaced(vfs, "hmjmps", "ao");
            SheetPicture top = LayFound(stand, art.PaletteArgb, 0, out _, out _), low = LayFound(hit, art.PaletteArgb, 0, out Vector2Int lowCells,
                out Vector2Int lowSize);
            var both = new SheetPicture { Width = Math.Max(top.Width, low.Width), Height = top.Height + low.Height };
            both.Pixels = Enumerable.Repeat(0xFF7A6448u, both.Width * both.Height).ToArray();
            for (int y = 0; y < top.Height; y++) Array.Copy(top.Pixels, y * top.Width, both.Pixels, y * both.Width, top.Width);
            for (int y = 0; y < low.Height; y++) Array.Copy(low.Pixels, y * low.Width, both.Pixels, (top.Height + y) * both.Width, low.Width);
            var part = new CharacterSheet { Code = "ao", Picture = "both", PartY = top.Height, PartW = low.Width, PartH = low.Height };
            CharacterSource.LookAt(part, both);
            int cell = part.CellW;
            SpriteSheet.FitCells(part, both.Width, both.Height);
            Check(part.Frames == lowCells.x && part.CellH == lowSize.y && part.MarginY == top.Height && part.CellW == cell
                && cutter.Cut(part, both, out _) != null,
                "Sprite sheets: a marked part is cut for itself, and Fit cells stays inside it");
        }

        /// <summary>A move on a sheet: 0 six rows, 1 three rows on nothing, 2 one row, 3 a column for each direction, 4 six rows with an empty edge,
        /// 5 six rows, every pixel twice as large.</summary>
        private static SheetPicture LayFound(FrmAnimation a, uint[] palette, int way, out Vector2Int cells, out Vector2Int size)
        {
            RectInt box = new RectInt(0, 0, 1, 1);
            foreach (FrmFrame[] dir in a.Dirs)
            {
                Vector2Int[] at = CritterPlace.Places(dir);
                for (int i = 0; i < dir.Length; i++)
                {
                    int x = at[i].x - dir[i].Width / 2, y = at[i].y - dir[i].Height + 1;
                    box.SetMinMax(Vector2Int.Min(box.min, new Vector2Int(x, y)), Vector2Int.Max(box.max, new Vector2Int(x + dir[i].Width, y + dir[i].Height)));
                }
            }
            int n = Math.Min(a.Count, 10), edge = way == 4 ? 31 : 0, large = way == 5 ? 2 : 1;
            int[] dirs = way == 1 ? new[] { 0, 1, 2 } : way == 2 ? new[] { 2 } : new[] { 0, 1, 2, 3, 4, 5 };
            bool across = way == 3;
            cells = across ? new Vector2Int(6, n) : new Vector2Int(n, dirs.Length);
            size = new Vector2Int(box.width + 4, box.height + 4) * large;
            var p = new SheetPicture { Width = cells.x * size.x + 2 * edge, Height = cells.y * size.y + 2 * edge, HasHoles = way == 1 };
            p.Pixels = Enumerable.Repeat(way == 1 ? 0u : 0xFF7A6448u, p.Width * p.Height).ToArray();
            for (int d = 0; d < dirs.Length; d++)
            {
                FrmFrame[] dir = a.Dirs[dirs[d]];
                Vector2Int[] at = CritterPlace.Places(dir);
                for (int i = 0; i < n; i++)
                {
                    FrmFrame f = dir[i];
                    int left = edge + (across ? d : i) * size.x + (2 - box.x + at[i].x - f.Width / 2) * large;
                    int up = edge + (across ? i : d) * size.y + (2 - box.y + at[i].y - f.Height + 1) * large;
                    for (int y = 0; y < f.Height * large; y++)
                        for (int x = 0; x < f.Width * large; x++)
                        {
                            byte v = f.Pixels[y / large * f.Width + x / large];
                            if (v != 0) p.Pixels[(up + y) * p.Width + left + x] = palette[v] | 0xFF000000u;
                        }
                }
            }
            return p;
        }
    }
}
