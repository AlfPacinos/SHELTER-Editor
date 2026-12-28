using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self tests for new characters: the rules of the game on its own critters, and sheets made of original frames.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestCharacters(GameFileSystem vfs, ProtoDatabase db, GameArt art)
        {
            TestCritterRules(vfs);
            TestCharacterSheets(vfs, art);
            TestCharacterCells(art);
            TestSheetFinder(vfs, art);
            TestCharacterFill(vfs, art);
            TestCharacterImport(vfs, db, art);
            TestModels(vfs, art);
            TestTalkingHeads(vfs, art);
        }

        /// <summary>What the editor believes about moves, measured on every critter of the game.</summary>
        private static void TestCritterRules(GameFileSystem vfs)
        {
            string[] list = ProtoDatabase.SplitLines(vfs.ReadFile(CharacterImport.ArtList));
            var names = list.Select(l => l.Split(',')[0].Trim()).Distinct().Where(n => vfs.FileExists("art/critters/" + n + "aa.frm") && !n.StartsWith("reserv")).ToList();
            FrmAnimation File(string n, string c) { return CritterPlace.ReadFile(e => vfs.ReadFile("art/critters/" + n + c + e)); }
            double with = 0, without = 0, limit = 0;
            int walks = 0, good = 0, count = 0, strays = 0, dead = 0, sameDead = 0;
            var odd = new List<string>();
            foreach (string n in names)
            {
                FrmAnimation stand = File(n, "aa"), walk = File(n, "ab"), fall = CritterPlace.ReadPlaced(vfs, n, "ba"), body = File(n, "ra");
                foreach (string c in new[] { "an", "ao", "aq" })
                {
                    FrmAnimation file = File(n, c);
                    if (file == null || stand == null) continue;
                    FrmAnimation placed = CritterPlace.ToPlaced(c, file, x => x == "aa" ? stand : null);
                    // The feet of a critter that starts to dodge or punch stand where they stood before.
                    for (int d = 0; d < 6; d++)
                    {
                        int feet = stand.Dirs[d][0].ArtOffsetY;
                        with += Math.Abs(CritterPlace.Places(placed.Dirs[d])[0].y - feet); without += Math.Abs(CritterPlace.Places(file.Dirs[d])[0].y - feet); count++;
                    }
                }
                if (walk != null && walk.Dirs[0] != walk.Dirs[1])
                {
                    int step = walk.Dirs[1].Sum(f => f.OffsetX);
                    walks++;
                    bool ok = Enumerable.Range(0, 6).All(d => { Vector2Int all = SheetTravel.Moves(d, step, walk.Count).Aggregate(Vector2Int.zero, (a, b) => a + b); return Math.Abs(walk.Dirs[d].Sum(f => f.OffsetX) - all.x) <= 3 && Math.Abs(walk.Dirs[d].Sum(f => f.OffsetY) - all.y) <= 3; });
                    if (ok && step > 0) good++; else odd.Add(n);
                }
                if (fall == null || body == null) continue;
                for (int d = 0; d < 6; d++) { dead++; if (fall.Dirs[d].Last().Pixels.SequenceEqual(body.Dirs[d][0].Pixels)) sameDead++; }
            }
            limit = without * 0.6;
            Check(count > 1500 && with < limit, "Critters of the game: a move starts at the feet of the one before when both places are added (" + (with / count).ToString("0.0") + " pixels off, " + (without / count).ToString("0.0") + " without)");
            Check(walks > 80 && good >= walks * 0.95, "Critters of the game: " + good + " of " + walks + " walks go along the line to the next hex, as Step length does. Others: " + string.Join(" ", odd.Take(8)));
            Check(sameDead > dead * 0.8, "Critters of the game: the dead body is the last picture of the fall (" + sameDead + " of " + dead + ")");
            foreach (int step in new[] { 32, 40, 64, 72 })
                foreach (int frames in new[] { 6, 8, 11 })
                    for (int d = 0; d < 6; d++)
                    {
                        var way = new WalkSim();
                        Vector2Int[] moves = SheetTravel.Moves(d, step, frames);
                        for (int i = 0; i < frames * 32; i++) way.Step(d, moves[i % frames].x, moves[i % frames].y);
                        if (way.X != 0 || way.Y != 0 || way.Hexes != step) strays++;
                    }
            Check(strays == 0, "Walking 32 steps ends exactly on a hex, as many hexes away as the step has pixels (" + strays + " wrong)");
            Check(names.Count(n => n.Length == 6) == names.Count && CharacterImport.AliasLine(vfs, Array.FindIndex(list, l => l.StartsWith("hfjmps", StringComparison.OrdinalIgnoreCase))) >= 0
                && vfs.FileExists("sound/sfx/hmxxxxaq.acm") && vfs.FileExists("sound/sfx/hfxxxxba.acm"), "Critters of the game: 6 letters each, and shared sounds for men and women");
        }

        /// <summary>
        /// Lays the frames of a critter out as a sheet, each where the game shows it when the foot stands on the foot point. A
        /// walk loses the way it goes, as a painter would draw it.
        /// </summary>
        private static byte[] MakeSheet(FrmAnimation placed, GameArt art, CharacterSheet s, int step)
        {
            int w = s.MarginX * 2 + s.Frames * (s.CellW + s.GapX) - s.GapX, h = s.MarginY * 2 + 6 * (s.CellH + s.GapY) - s.GapY;
            var px = new Color32[w * h];
            for (int d = 0; d < 6; d++)
            {
                Vector2Int[] at = CritterPlace.Places(placed.Dirs[d]), way = SheetTravel.Moves(d, step, placed.Count);
                Vector2Int gone = Vector2Int.zero;
                for (int i = 0; i < placed.Count; i++)
                {
                    FrmFrame f = placed.Dirs[d][i];
                    gone += way[i];
                    RectInt cell = SpriteSheet.CellRect(s, s.RowOf[d], i);
                    int left = cell.x + s.FootX + at[i].x - gone.x - f.Width / 2, top = cell.y + s.FootY + at[i].y - gone.y - f.Height + 1;
                    for (int y = 0; y < f.Height; y++)
                        for (int x = 0; x < f.Width; x++)
                        {
                            if (f.Pixels[y * f.Width + x] == 0) continue;
                            uint c = art.PaletteArgb[f.Pixels[y * f.Width + x]];
                            px[(h - 1 - top - y) * w + left + x] = new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
                        }
                }
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            return png;
        }

        /// <summary>The settings of a sheet that has room for the whole critter, with margins and gaps to make it harder.</summary>
        private static CharacterSheet SheetFor(string code, FrmAnimation a, int step)
        {
            return new CharacterSheet { Code = code, CellW = 238, CellH = 200, MarginX = 3, MarginY = 5, GapX = 2, GapY = 1, FootX = 119, FootY = 130, Frames = a.Count, Fps = a.Fps, Action = a.Action, Step = step };
        }

        /// <summary>Every pixel of a frame by its place on the hex, in the colours of the game.</summary>
        private static Dictionary<int, uint> OnHex(FrmFrame f, Vector2Int at, uint[] palette)
        {
            var on = new Dictionary<int, uint>();
            for (int y = 0; y < f.Height; y++)
                for (int x = 0; x < f.Width; x++)
                    if (f.Pixels[y * f.Width + x] != 0) on[(at.y - f.Height + 1 + y + 1000) * 4096 + at.x - f.Width / 2 + x + 1000] = palette[f.Pixels[y * f.Width + x]];
            return on;
        }

        private static CharacterProject FromOriginal(GameFileSystem vfs, GameArt art, SpriteSheet cutter, string critter, params string[] codes)
        {
            var p = new CharacterProject { Name = "Copy of " + critter, ArtName = "nmcopy" };
            foreach (string code in codes)
            {
                FrmAnimation a = CritterPlace.ReadPlaced(vfs, critter, code);
                CharacterSheet s = SheetFor(code, a, CritterCodes.IsWalk(code) ? a.Dirs[1].Sum(f => f.OffsetX) : 0);
                s.Picture = p.Keep(MakeSheet(a, art, s, s.Step));
                p.Sheets.Add(s);
            }
            return p;
        }

        private static CharacterSet SetOf(CharacterProject p, SpriteSheet cutter, Func<string, FrmAnimation> borrow = null)
        {
            return new CharacterSet(p, cutter, id => p.Bytes(id) == null ? null : SheetPicture.Decode(p.Bytes(id)), borrow ?? (c => null));
        }

        /// <summary>The main test: original critters laid out as sheets and cut again must look, stand and walk as in the game.</summary>
        private static void TestCharacterSheets(GameFileSystem vfs, GameArt art)
        {
            var cutter = new SpriteSheet(art.PaletteArgb);
            foreach (string critter in new[] { "hmjmps", "maddog", "mascrp" })
            {
                string[] codes = { "aa", "ab", "at", "ao", "aq", "ba", "cj" };
                codes = codes.Where(c => CritterPlace.ReadPlaced(vfs, critter, c) != null).ToArray();
                CharacterProject project = FromOriginal(vfs, art, cutter, critter, codes);
                CharacterSet set = SetOf(project, cutter);
                Dictionary<string, SheetPicture> read = project.Data.ToDictionary(q => q.Key, q => SheetPicture.Decode(q.Value));
                var watch = System.Diagnostics.Stopwatch.StartNew();
                new CharacterSet(project, cutter, id => read[id], c => null);
                long again = watch.ElapsedMilliseconds;
                int frames = 0, bad = 0, speed = 0;
                foreach (string code in codes)
                {
                    FrmAnimation was = CritterPlace.ReadPlaced(vfs, critter, code), written = FrmAnimation.Read(set.Files()[code + ".frm"]);
                    // Read back from the file with the rules of the game, not from what the cutter thinks.
                    FrmAnimation now = CritterPlace.Placed(code, c => FrmAnimation.Read(set.Files()[c + ".frm"]));
                    if (written.Fps != was.Fps || written.Action != was.Action || written.Count != was.Count) speed++;
                    for (int d = 0; d < 6; d++)
                        for (int i = 0; i < was.Count; i++)
                        {
                            frames++;
                            Dictionary<int, uint> a = OnHex(was.Dirs[d][i], CritterPlace.Places(was.Dirs[d])[i], art.PaletteArgb), b = OnHex(now.Dirs[d][i], CritterPlace.Places(now.Dirs[d])[i], art.PaletteArgb);
                            if (a.Count != b.Count || a.Any(q => !b.TryGetValue(q.Key, out uint c) || (c != q.Value && was.Dirs[d][i].Pixels.All(v => v < 229)))) bad++;
                        }
                }
                Check(frames > 200 && bad == 0 && speed == 0, critter + " laid out as sprite sheets and cut again: " + (frames - bad) + " of " + frames + " frames have the same pixels at the same place of the hex (" + string.Join(" ", codes) + "). Made again in " + again + " ms");
            }
        }
    }
}
