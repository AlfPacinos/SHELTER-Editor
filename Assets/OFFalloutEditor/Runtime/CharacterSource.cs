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
            bool fits = like != null && pic.Width >= like.MarginX * 2 + like.CellW && pic.Height == HeightOf(p, like);
            if (fits)
            {
                s = like.Copy();
                s.FirstColumn = 0;
                s.Frames = Math.Max(1, Math.Min(SpriteSheet.MaxFrames, (pic.Width - s.MarginX * 2 + s.GapX) / (s.CellW + s.GapX)));
                s.Action = 0;
                s.Fps = 10;
            }
            else
            {
                s = new CharacterSheet { UseKey = !pic.HasHoles, Key = (int)(pic.Pixels[0] & 0xFFFFFF) };
                // Six rows of cells that are about as wide as they are high; the user sets the rest.
                s.Frames = Math.Max(1, Math.Min(SpriteSheet.MaxFrames, (int)Math.Round(pic.Width * 6.0 / pic.Height)));
                SpriteSheet.FitCells(s, pic.Width, pic.Height);
                if (SpriteSheet.ScaledH(s) > SpriteSheet.MaxCell || SpriteSheet.ScaledW(s) > SpriteSheet.MaxCell) s.Scale = Math.Max(5, 80 * 100 / Math.Max(s.CellW, s.CellH));
            }
            s.Code = code;
            s.Source = source;
            s.Picture = p.Keep(png);
            if (CritterCodes.IsRun(code)) { s.Step = 128; s.Fps = 20; s.Step = Math.Min(s.Step, s.Frames * 32); }
            else if (CritterCodes.IsWalk(code)) s.Step = Math.Min(40, s.Frames * 32);
            if (!fits) cutter.GuessFoot(s, pic);
            p.Sheets.RemoveAll(o => o.Code == code);
            p.Sheets.Add(s);
            return s;
        }

        private static int HeightOf(CharacterProject p, CharacterSheet s)
        {
            // Width and height stand in the first bytes of a PNG.
            byte[] b = p.Bytes(s.Picture);
            return b == null || b.Length < 24 ? -1 : b[20] << 24 | b[21] << 16 | b[22] << 8 | b[23];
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
