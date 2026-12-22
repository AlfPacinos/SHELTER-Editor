using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self tests for new characters: rows, foot point, colours, made moves and the saved file.</summary>
    public static partial class FalloutMapSelfTest
    {
        /// <summary>A sheet of cells with a red foot pixel and a body whose colour names its row.</summary>
        private static SheetPicture DotSheet(int rows, int frames, int cw, int ch, int footX, int footY, uint background)
        {
            var p = new SheetPicture { Width = cw * frames, Height = ch * rows, Pixels = Enumerable.Repeat(background, cw * frames * ch * rows).ToArray() };
            for (int r = 0; r < rows; r++)
                for (int f = 0; f < frames; f++)
                {
                    // The body leans to the right and changes its width, so a wrong anchor shows.
                    for (int y = 4; y < footY; y++) for (int x = footX - 2; x < footX + 3 + f * 2 + r; x++) p.Pixels[(r * ch + y) * p.Width + f * cw + x] = 0xFF000000u | (uint)(40 + r * 24) << 8;
                    p.Pixels[(r * ch + footY) * p.Width + f * cw + footX] = 0xFFFC0000;
                }
            return p;
        }

        private static void TestCharacterCells(GameArt art)
        {
            var cutter = new SpriteSheet(art.PaletteArgb);
            uint[] pal = art.PaletteArgb;
            var colours = new GameColours(pal);
            int[] rows = { 6, 3, 1, 4, 8 };
            var wrong = new List<string>();
            for (int layout = 0; layout < rows.Length; layout++)
                foreach (int scale in new[] { 100, 200 })
                {
                    var s = new CharacterSheet { Code = "aa", Frames = 3, FootX = 13, FootY = 35, Scale = scale, Picture = "p" + layout, UseKey = true, Key = 0x4040C0 };
                    SheetPicture p = DotSheet(rows[layout], 3, 31, 40, 13, 35, 0xFF4040C0);
                    SpriteSheet.UseLayout(s, layout);
                    SpriteSheet.FitCells(s, p.Width, p.Height);
                    if (s.CellW != 31 || s.CellH != 40 || SpriteSheet.LayoutOf(s) != layout) wrong.Add("cells of " + layout);
                    FrmAnimation a = cutter.Cut(s, p, out string problem);
                    if (a == null) { wrong.Add(problem); continue; }
                    a = FrmAnimation.Read(a.Write());
                    for (int d = 0; d < 6; d++)
                        for (int f = 0; f < 3; f++)
                        {
                            Dictionary<int, uint> on = OnHex(a.Dirs[d][f], CritterPlace.Places(a.Dirs[d])[f], pal);
                            // The red pixel is the middle of the hex; doubled it is four pixels, one of them there.
                            uint body = pal[colours.Of(0xFF000000u | (uint)(40 + s.RowOf[d] * 24) << 8)], red = pal[colours.Of(0xFFFC0000)];
                            bool foot = on.TryGetValue(1000 * 4096 + 1000, out uint c) && c == red;
                            if (!foot || on.Count(q => q.Value == red) != scale * scale / 10000 || on.Values.Any(v => v != red && v != body)) wrong.Add(SpriteSheet.LayoutNames[layout].Substring(0, 6) + " " + SpriteSheet.DirectionNames[d] + " " + scale + "%");
                        }
                }
            Check(wrong.Count == 0, "Sprite sheets: rows for 1, 3, 4, 6 and 8 directions, mirrored or not, stand with the foot on the middle of the hex " + string.Join("; ", wrong.Distinct().Take(4)));

            // 90,000 different colours in one cell of a noisy painting: fast, and never a colour that blinks in the game.
            var random = new System.Random(3);
            var noise = new SheetPicture { Width = 1200, Height = 1200, Pixels = Enumerable.Range(0, 1200 * 1200).Select(i => 0xFF000000u | (uint)random.Next(1 << 24)).ToArray() };
            var n = new CharacterSheet { Code = "aa", Frames = 6, CellW = 200, CellH = 200, Picture = "noise", FootX = 100, FootY = 190 };
            var watch = System.Diagnostics.Stopwatch.StartNew();
            FrmAnimation painted = cutter.Cut(n, noise, out _);
            long first = watch.ElapsedMilliseconds;
            watch.Restart();
            n.FootX = 90; n.Fps = 12;
            cutter.Cut(n, noise, out _);
            Check(painted.Dirs.All(d => d.All(f => f.Pixels.All(v => v > 0 && v < 229))) && first < 4000, "A sheet with a million colours is cut in " + first + " ms, a moved foot point in " + watch.ElapsedMilliseconds + " ms, and gets no blinking colour");
            bool Refused(Action<CharacterSheet> spoil, string word) { CharacterSheet s = n.Copy(); spoil(s); return cutter.Cut(s, noise, out string why) == null && why.Contains(word); }
            Check(Refused(s => s.CellW = 230, "edge") && Refused(s => s.Scale = 200, "limit") && Refused(s => s.Frames = 40, "frames") && Refused(s => s.Action = 6, "action") && Refused(s => { s.Code = "ab"; s.Step = 400; }, "step") && Refused(s => { s.UseKey = true; s.Tolerance = 255; }, "nothing to see"),
                "Sheets with cells past the edge, frames too large, a wrong action frame, a step too long or nothing in them are refused");
            // 150 x 250 pixels x 20 frames x 6 directions is 4 MB, which the game cannot load.
            var big = new CharacterProject();
            var huge = new CharacterSheet { Code = "aa", Frames = 20, CellW = 60, CellH = 100, Scale = 250, Picture = "noise" };
            big.Sheets.Add(huge);
            Check(new CharacterSet(big, cutter, id => noise, c => null).Problems().Any(p => p.Contains("KB")), "A move of more than 3 MB is refused");
        }

        private static void TestCharacterFill(GameFileSystem vfs, GameArt art)
        {
            var cutter = new SpriteSheet(art.PaletteArgb);
            CharacterProject p = FromOriginal(vfs, art, cutter, "hmjmps", "aa");
            CharacterSet set = SetOf(p, cutter);
            string made = string.Join(" ", set.Files().Keys.Select(k => k.Substring(0, 2)).OrderBy(k => k));
            Check(made == "aa ab ak al an ao aq ba cj ra ro" && set.Problems().Count == 0, "From the standing pose alone every move the game needs is made: " + made);
            FrmAnimation fall = set.Find("ba"), body = set.Find("ra"), up = set.Find("cj");
            Vector2Int lie = CritterPlace.Places(fall.Dirs[1]).Last();
            Check(Enumerable.Range(0, 6).All(d => body.Dirs[d][0].Pixels.SequenceEqual(fall.Dirs[d].Last().Pixels) && CritterPlace.Places(body.Dirs[d])[0] == CritterPlace.Places(fall.Dirs[d]).Last() && CritterPlace.Places(up.Dirs[d])[0] == CritterPlace.Places(fall.Dirs[d]).Last())
                && Math.Abs(lie.x) < 14 && new[] { "an", "ao", "aq", "cj" }.All(c => Enumerable.Range(0, 6).All(d => { Vector2Int[] at = CritterPlace.Places(set.Find(c).Dirs[d]); return (at.Last() - at[0]).sqrMagnitude < 400; })),
                "Made moves: the body lies where the fall ended, getting up starts there, and nobody wanders off by dodging");
            CharacterSet lent = SetOf(p, cutter, c => CritterPlace.ReadPlaced(vfs, "nmpeas", c));
            p.BorrowFrom = "nmpeas";
            p.Borrowed.AddRange(new[] { "ao", "at", "bb" });
            lent = SetOf(p, cutter, c => CritterPlace.ReadPlaced(vfs, "nmpeas", c));
            FrmAnimation hit = CritterPlace.Placed("ao", c => FrmAnimation.Read(lent.Files()[c + ".frm"])), theirs = CritterPlace.ReadPlaced(vfs, "nmpeas", "ao");
            Check(lent.Moves["ao"].Source == MoveSource.Borrowed && SameAnimation(hit, theirs) && lent.Files().ContainsKey("at.frm") && lent.Files().ContainsKey("ch.frm") && lent.Files().ContainsKey("rb.frm"),
                "Borrowed moves stand where that critter stood, and a borrowed fall brings its body and getting up");
            CharacterSet none = SetOf(new CharacterProject(), cutter);
            Check(none.Files().Count == 0 && none.Problems().Count == 1, "Without a standing pose nothing is made: " + string.Join("", none.Problems()));

            // The way the screen adds sheets: the first is measured, the next one follows it.
            byte[] Plain(string code) { FrmAnimation a = CritterPlace.ReadPlaced(vfs, "hmjmps", code); return MakeSheet(a, art, new CharacterSheet { CellW = 100, CellH = 100, FootX = 48, FootY = 80, Frames = a.Count }, CritterCodes.IsWalk(code) ? a.Dirs[1].Sum(f => f.OffsetX) : 0); }
            var fresh = new CharacterProject();
            CharacterSheet one = CharacterSource.AddSheet(fresh, "aa", Plain("aa"), "a.png", cutter);
            int guessX = one.FootX, guessY = one.FootY;
            one.FootX = 48; one.FootY = 80;
            CharacterSheet two = CharacterSource.AddSheet(fresh, "ab", Plain("ab"), "b.png", cutter);
            Check(one.Frames == CritterPlace.ReadPlaced(vfs, "hmjmps", "aa").Count && one.CellW == 100 && one.CellH == 100 && !one.UseKey && Math.Abs(guessX - 48) < 10 && Math.Abs(guessY - 80) < 8 && two.Frames == 8 && two.FootX == 48 && two.FootY == 80 && two.Step == 40 && SetOf(fresh, cutter).Problems().Count == 0,
                "A new sheet: frames and cells are found, the foot point is guessed (" + (guessX - 48) + ", " + (guessY - 80) + " pixels off), and the next sheet starts with the same settings");
            string earlier = fresh.State();
            fresh.Pid = 0x01000009; fresh.ArtLine = 7; fresh.ArtName = "nmnew0"; fresh.Name = "Later";
            CharacterProject undone = CharacterProject.FromState(earlier, fresh);
            undone.KeepPlace(fresh);
            Check(undone.Name != "Later" && undone.Pid == 0x01000009 && undone.ArtLine == 7 && undone.ArtName == "nmnew0", "Undo after adding a character keeps its numbers in the game, so it is never added twice");

            CharacterProject back = CharacterProject.FromJson(p.ToJson());
            Check(back.State() == p.State() && back.Bytes(back.Sheets[0].Picture).SequenceEqual(p.Bytes(p.Sheets[0].Picture)) && p.State().Length < 6000, "A character file keeps its settings and pictures; an undo step is " + p.State().Length + " letters long, without pictures");
            int refused = 0;
            foreach (string text in new[] { "", "{", "{}", "{\"Name\":\"x\"}", p.ToJson().Replace("\"Version\":1", "\"Version\":9") }) try { CharacterProject.FromJson(text); } catch (InvalidDataException) { refused++; }
            Check(refused == 5 && !CharacterProject.IsMoveFile("..\\a.f") && !CharacterProject.IsMoveFile("zz.frm") && CharacterProject.IsMoveFile("ba.fr3"), "Files that are no characters are refused (" + refused + " of 5)");
            string folder = Path.Combine(Path.GetTempPath(), "of_characters");
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            var lib = new CharacterLibrary(folder);
            lib.Save(p, null);
            string old = p.Path;
            p.Name = "Other name";
            lib.Save(p, p);
            lib.Import(p.Path);
            Check(!File.Exists(old) && new CharacterLibrary(folder).Items.Count == 2 && lib.Items.Count == 2, "Saved characters: a new name moves the file, a loaded copy gets a file of its own");
            Directory.Delete(folder, true);
        }
    }
}
