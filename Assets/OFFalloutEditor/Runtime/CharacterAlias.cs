using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Nine burned and shocked moves and the picture for aimed shots. The game takes all ten from one critter, so a character with one of its
    /// own needs the others too: they are copied from the critter that would have lent them.
    /// </summary>
    public static class CharacterAlias
    {
        private const string Aim = "na";

        public static void Complete(GameFileSystem fs, Dictionary<string, byte[]> files, string lender, CharacterSet set)
        {
            foreach (string code in CritterCodes.AliasCodes)
            {
                bool own = files.Keys.Any(k => k.StartsWith(code));
                // A picture for aimed shots with another size would come out as stripes.
                if (code == Aim && (!own || !AimPicture.Fits(set.Find(Aim))))
                {
                    byte[] made = Drawn(fs, set);
                    if (made != null)
                    {
                        foreach (string k in files.Keys.Where(k => k.StartsWith(Aim)).ToList()) files.Remove(k);
                        files[Aim + ".frm"] = made;
                        continue;
                    }
                }
                if (own) continue;
                foreach (string ext in new[] { ".frm", ".fr0", ".fr1", ".fr2", ".fr3", ".fr4", ".fr5" })
                {
                    byte[] theirs = fs.ReadFile("art/critters/" + lender + code + ext);
                    if (theirs != null) files[code + ext] = theirs;
                }
            }
        }

        /// <summary>Direction 2 looks at the player from the front, a little to the side.</summary>
        private static byte[] Drawn(GameFileSystem fs, CharacterSet set)
        {
            FrmAnimation stand = set.Find("aa");
            FrmFrame f = stand == null ? null : (stand.Dirs[2] ?? stand.Dirs[0])?.FirstOrDefault();
            uint[] palette = new GameArt(fs).PaletteArgb;
            return f == null || palette == null ? null : AimPicture.Make(f, palette);
        }
    }
}
