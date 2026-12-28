using System;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Takes pictures of the user into a character: a set of ready FRM files, or a PNG sheet for one move.</summary>
    public static class CharacterSource
    {
        /// <summary>
        /// Takes every move of a ready set. "stand" is its file that ends with AA; the others stand beside it. Returns how many
        /// files came in.
        /// </summary>
        public static int AddFrmSet(CharacterProject p, string stand)
        {
            string file = Path.GetFileName(stand).ToLowerInvariant();
            if (!file.EndsWith("aa.frm") || file.Length < 7) throw new InvalidDataException("Choose the standing picture of the critter: its name ends with AA.FRM.");
            string name = file.Substring(0, file.Length - 6);
            int n = 0;
            foreach (string path in Directory.GetFiles(Path.GetDirectoryName(stand), "*.fr?").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                string f = Path.GetFileName(path).ToLowerInvariant();
                if (f.Length != file.Length || !f.StartsWith(name) || !CharacterProject.IsMoveFile(f.Substring(name.Length))) continue;
                byte[] bytes = File.ReadAllBytes(path);
                if (FrmAnimation.Read(bytes) == null) throw new InvalidDataException(Path.GetFileName(path) + " is damaged or is not an FRM picture.");
                if (bytes.Length > SpriteSheet.MaxFile) throw new InvalidDataException(Path.GetFileName(path) + " is " + bytes.Length / 1024 + " KB. The game cannot load much more than " + SpriteSheet.MaxFile / 1024 + " KB for one move.");
                string move = f.Substring(name.Length);
                p.Files.RemoveAll(c => c.Name == move);
                p.Files.Add(new CharacterFile { Name = move, Picture = p.Keep(bytes) });
                n++;
            }
            return n;
        }

        /// <summary>Adds a sheet for a move. It starts with the settings of a sheet that is already there when its cells fit this picture too.</summary>
        public static CharacterSheet AddSheet(CharacterProject p, string code, byte[] png, string source, SpriteSheet cutter)
        {
            SheetPicture pic = SheetPicture.Decode(png);
            CharacterSheet like = p.Sheet(code) ?? p.Sheet("aa") ?? p.Sheets.LastOrDefault(), s;
            // The same picture again, or one of the same height with other frames.
            bool same = like != null && p.Bytes(like.Picture) != null && p.Bytes(like.Picture).SequenceEqual(png);
            bool fits = like != null && like.PartW == 0 && (same || !like.Across || LooksAcross(like, code, pic))
                && (like.Across ? pic.Width == SideOf(p, like, 16) && pic.Height >= like.MarginY + like.CellH
                : pic.Width >= like.MarginX + like.CellW && pic.Height == SideOf(p, like, 20));
            if (fits)
            {
                s = like.Copy();
                s.FirstColumn = 0;
                int most = s.Across ? (pic.Height - s.MarginY + s.GapY) / Math.Max(1, s.CellH + s.GapY)
                    : (pic.Width - s.MarginX + s.GapX) / Math.Max(1, s.CellW + s.GapX);
                s.Frames = Math.Max(1, Math.Min(SpriteSheet.MaxFrames, most));
                s.Action = 0;
                s.Fps = 10;
            }
            else
            {
                s = new CharacterSheet { Code = code, Tolerance = SheetFinder.ToleranceFor(pic) };
                LookAt(s, pic);
            }
            s.Code = code;
            s.Source = source;
            s.Picture = p.Keep(png);
            if (CritterCodes.IsRun(code)) s.Fps = 20;
            SetTime(s);
            if (!fits) cutter.GuessFoot(s, pic);
            p.Sheets.RemoveAll(o => o.Code == code);
            p.Sheets.Add(s);
            return s;
        }

        /// <summary>A picture as wide as a row of six sides may still be a walk with its sides below each other.</summary>
        private static bool LooksAcross(CharacterSheet like, string code, SheetPicture pic)
        {
            var s = new CharacterSheet { Code = code, Tolerance = like.Tolerance };
            LookAt(s, pic);
            return s.Across && Math.Abs(s.CellW - like.CellW) < 3;
        }

        /// <summary>The usual length of a step and an action frame that exists, once the number of frames is known.</summary>
        public static void SetTime(CharacterSheet s)
        {
            s.Action = Math.Max(0, Math.Min(s.Action, s.Frames - 1));
            if (CritterCodes.IsWalk(s.Code)) s.Step = Math.Min(CritterCodes.IsRun(s.Code) ? 128 : 40, s.Frames * 32);
        }

        /// <summary>Finds rows, frames, background and size in the picture, or in the part of it that belongs to the move.</summary>
        public static void LookAt(CharacterSheet s, SheetPicture pic)
        {
            new SheetFinder(pic, new UnityEngine.RectInt(s.PartX, s.PartY, s.PartW, s.PartH), s.Tolerance, s.OwnKey ? s.Key : -1).Apply(s);
            int side = Math.Max(s.CellW, s.CellH);
            if (side * s.Scale / 100 > SpriteSheet.MaxCell) s.Scale = Math.Max(5, SpriteSheet.MaxCell * 100 / side);
        }

        /// <summary>Width (at 16) or height (at 20) from the first bytes of a PNG.</summary>
        private static int SideOf(CharacterProject p, CharacterSheet s, int at)
        {
            byte[] b = p.Bytes(s.Picture);
            return b == null || b.Length < 24 ? -1 : b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3];
        }

        /// <summary>Takes the pictures of the user away from a move.</summary>
        public static void Remove(CharacterProject p, string code)
        {
            // Under a sheet the move of the 3D model is still there.
            if (p.Sheets.RemoveAll(s => s.Code == code) > 0 && p.Model.Made.Contains(code)) return;
            p.Files.RemoveAll(f => f.Name.StartsWith(code));
            p.Model.Made.Remove(code);
        }
    }
}
