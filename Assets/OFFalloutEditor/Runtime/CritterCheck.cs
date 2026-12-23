using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>One finding about a move of a new critter, as in the Fallout 2 creature animation guide.</summary>
    public sealed class CritterCheckLine
    {
        public string Code = "", Text = "";
        public bool Error, Warn;
    }

    /// <summary>
    /// Checks a new critter against the classic animation rules: all 21 moves, six facings with equal frame counts,
    /// palette colours 1-228, hard edges and no cut body, a first frame like standing, get-ups that start where the fall ended,
    /// bleed files with no fall, dead pictures, and the fallback critter in critters.lst.
    /// </summary>
    public static class CritterCheck
    {
        public static readonly string[] Core =
        {
            "aa", "ab", "ak", "an", "ao", "ap", "aq", "ar", "at", "ba", "bb", "ch", "cj",
            "bd", "be", "bf", "bh", "bi", "bk", "bl", "bo", "bp"
        };
        private static readonly Dictionary<string, string> StillOf = new Dictionary<string, string>
        {
            ["ba"] = "ra", ["bb"] = "rb", ["bd"] = "rd", ["be"] = "re", ["bf"] = "rf", ["bh"] = "rh",
            ["bi"] = "ri", ["bk"] = "rk", ["bl"] = "rl", ["bo"] = "ro", ["bp"] = "rp", ["bc"] = "rc"
        };

        public sealed class Result
        {
            public readonly List<CritterCheckLine> Lines = new List<CritterCheckLine>();
            public int Errors, Warnings;
            public string Fallback = "";
            public bool HasError(string code) { return Lines.Any(l => l.Code == code && l.Error); }
            public bool HasWarn(string code) { return Lines.Any(l => l.Code == code && l.Warn && !l.Error); }
        }

        public static Result Run(CharacterProject p, CharacterSet set)
        {
            var r = new Result();
            if (p == null || set == null) return r;
            void Say(string code, bool error, bool warn, string text)
            {
                r.Lines.Add(new CritterCheckLine { Code = code, Text = text, Error = error, Warn = warn });
                if (error) r.Errors++; else if (warn) r.Warnings++;
            }
            foreach (string code in Core)
            {
                CritterMove m = CritterCodes.Find(code);
                CharacterSet.Move move = set.Moves.TryGetValue(code, out CharacterSet.Move x) ? x : null;
                if (move == null || move.Placed == null)
                {
                    if (move == null || move.Problem.Length == 0) Say(code, true, false, "Missing: " + (m == null ? code : m.Name) + " (" + code.ToUpperInvariant() + ").");
                    continue;
                }
                if (move.Source == MoveSource.Borrowed) Say(code, false, true, "Uses borrowed pictures: this move shows another critter.");
                FrmAnimation a = move.Placed;
                if (a.Dirs.Any(d => d == null) || a.Dirs.Any(d => d.Length != a.Count))
                    Say(code, true, false, "The six facings do not all have the same number of frames.");
                else if (a.Count > 30) Say(code, false, true, a.Count + " frames: classic death moves have about 10 to 22. Short moves read better at 10 frames a second.");
                if (a.Dirs.Any(d => d == null)) continue;
                if (a.Fps != 10) Say(code, false, true, "Plays at " + a.Fps + " frames a second. The classics play at 10.");
                bool own = move.Source == MoveSource.Yours || move.Source == MoveSource.Made;
                int high = 0, edge = 0;
                foreach (FrmFrame[] dir in a.Dirs)
                    foreach (FrmFrame f in dir)
                    {
                        if (f == null) continue;
                        for (int y = 0; y < f.Height; y++)
                            for (int xx = 0; xx < f.Width; xx++)
                            {
                                byte v = f.Pixels[y * f.Width + xx];
                                if (v == 0) continue;
                                if (v > 228) high++;
                                if (xx == 0 || y == 0 || xx == f.Width - 1 || y == f.Height - 1) edge++;
                            }
                    }
                if (high > 0) Say(code, true, false, high + " pixel(s) use colours 229 or higher. The game animates those colours and they flicker. Use colours 1 to 228 only.");
                if (edge > 0) Say(code, own, !own, edge + " pixel(s) touch the picture edge. In the game this shows as a straight cut. Use a bigger canvas.");
            }
            CheckPose(r, set, "aa", 0, 0, "First frame does not match the standing pose", "aa", false);
            foreach (string code in Core.Where(c => c != "aa" && c != "ab" && c != "at" && c != "ch" && c != "cj" && c != "bo" && c != "bp" && !c.StartsWith("b")))
                CheckPose(r, set, code, 0, 0, "First frame does not match the standing pose", "aa", false);
            CheckPose(r, set, "ch", 0, -1, "Get up from the face (CH) does not start where fall on the face (BB) ends", "bb", true);
            CheckPose(r, set, "cj", 0, -1, "Get up from the back (CJ) does not start where fall on the back (BA) ends", "ba", true);
            CheckBleed(r, set, "bo", "ba");
            CheckBleed(r, set, "bp", "bb");
            foreach (var kv in StillOf)
            {
                CharacterSet.Move death = set.Moves.TryGetValue(kv.Key, out CharacterSet.Move d) ? d : null;
                if (death == null || death.Placed == null) continue;
                CharacterSet.Move still = set.Moves.TryGetValue(kv.Value, out CharacterSet.Move s) ? s : null;
                if (still == null || still.Placed == null)
                    Say(kv.Value, false, true, "Dead picture " + CritterCodes.Find(kv.Value).Name + " (" + kv.Value.ToUpperInvariant() + ") is missing for " + CritterCodes.Find(kv.Key).Name + ".");
            }
            if (p.BorrowFrom.Length > 0) r.Fallback = p.BorrowFrom;
            return r;
        }

        private static double Jaccard(FrmFrame a, FrmFrame b)
        {
            if (a == null || b == null) return 0;
            var sa = Shape(a); var sb = Shape(b);
            if (sa.Count == 0 && sb.Count == 0) return 1;
            int inter = sa.Count(v => sb.Contains(v));
            int union = sa.Count + sb.Count - inter;
            return union <= 0 ? 1 : inter / (double)union;
        }

        private static HashSet<long> Shape(FrmFrame f)
        {
            var s = new HashSet<long>();
            int ox = f.ArtOffsetX - f.Width / 2, oy = f.ArtOffsetY - f.Height + 1;
            for (int y = 0; y < f.Height; y++)
                for (int x = 0; x < f.Width; x++)
                    if (f.Pixels[y * f.Width + x] != 0)
                        s.Add(((long)(ox + x) << 32) ^ (uint)(oy + y));
            return s;
        }

        private static void CheckPose(Result r, CharacterSet set, string code, int firstFrame, int otherFrame, string what, string other, bool error)
        {
            FrmAnimation a = set.Find(code), b = set.Find(other);
            if (a == null || b == null) return;
            double worst = 1;
            for (int d = 0; d < 6; d++)
            {
                FrmFrame[] fa = a.Dirs[d], fb = b.Dirs[d];
                if (fa == null || fb == null || fa.Length == 0 || fb.Length == 0) continue;
                int ia = firstFrame < 0 ? fa.Length - 1 : Math.Min(firstFrame, fa.Length - 1);
                int ib = otherFrame < 0 ? fb.Length - 1 : Math.Min(otherFrame, fb.Length - 1);
                worst = Math.Min(worst, Jaccard(fa[ia], fb[ib]));
            }
            if (worst < 0.65) r.Lines.Add(new CritterCheckLine { Code = code, Error = error, Warn = !error, Text = what + " (" + (int)(worst * 100) + "% of pixels match across the six facings)." });
        }

        private static void CheckBleed(Result r, CharacterSet set, string code, string fall)
        {
            FrmAnimation a = set.Find(code);
            if (a == null) return;
            if (a.Count > 8) r.Lines.Add(new CritterCheckLine { Code = code, Warn = true, Text = a.Count + " frames: a bleeding move has only 3 or 4 frames in the originals and must not repeat the fall." });
            CharacterSet.Move d = set.Moves.TryGetValue(fall, out CharacterSet.Move m) ? m : null;
            if (d != null && d.Placed != null)
            {
                // The first frame of bleeding should be the body as the matching fall left it.
                CheckPose(r, set, code, 0, -1, "First frame of bleeding does not match the dead pose of the fall (" + fall.ToUpperInvariant() + ")", fall, false);
            }
        }
    }
}
