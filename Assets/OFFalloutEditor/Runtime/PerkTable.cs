using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The rules of the 119 perks as the game's program holds them. No data file has them, so they are read out of the .exe.</summary>
    public static class PerkTable
    {
        public const int Count = 119;
        /// <summary>The names sfall gives the values, in the order of the program.</summary>
        public static readonly string[] Keys =
        {
            "Image", "Ranks", "Level", "Stat", "StatMag", "Skill1", "Skill1Mag", "Type", "Skill2", "Skill2Mag", "STR", "PER", "END", "CHR", "INT", "AGL", "LCK"
        };
        private const int Words = 19, Size = Words * 4;

        /// <summary>The table of the first program in these folders that has one, or null.</summary>
        public static int[][] Find(IEnumerable<string> folders, out string from)
        {
            from = "";
            foreach (string folder in folders.Where(f => !string.IsNullOrEmpty(f) && Directory.Exists(f)))
                foreach (string exe in Directory.GetFiles(folder, "*.exe").OrderBy(Rank))
                {
                    int[][] found = null;
                    // A program that is in use or cannot be read is no reason to stop.
                    try { if (new FileInfo(exe).Length < 20000000) found = Read(File.ReadAllBytes(exe)); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    if (found == null) continue;
                    from = exe;
                    return found;
                }
            return null;
        }

        /// <summary>The program of the game first, then others of its kind; Fallout 2 CE keeps its table in another way.</summary>
        private static int Rank(string exe)
        {
            string name = Path.GetFileNameWithoutExtension(exe).ToLowerInvariant();
            return name == "fallout2" ? 0 : name.Contains("-ce") ? 3 : name.StartsWith("fallout2", StringComparison.Ordinal) ? 1 : 2;
        }

        /// <summary>Looks for 119 rows that can only be perks: two empty places for the texts, then values in their limits.</summary>
        public static int[][] Read(byte[] exe)
        {
            for (int at = 0; at + Size * Count <= exe.Length; at += 4)
            {
                if (BitConverter.ToInt32(exe, at) != 0 || BitConverter.ToInt32(exe, at + 4) != 0) continue;
                // Empty parts of the program would fit as well: the first perk has a picture and a level.
                if (BitConverter.ToInt32(exe, at + 8) < 1 || BitConverter.ToInt32(exe, at + 16) < 1 || !Fits(exe, at)) continue;
                int n = 1;
                while (n < Count && Fits(exe, at + n * Size)) n++;
                if (n < Count || Enumerable.Range(0, Count).Select(i => BitConverter.ToInt32(exe, at + i * Size + 8)).Distinct().Count() < Count / 2) continue;
                return Enumerable.Range(0, Count).Select(i => Enumerable.Range(0, Keys.Length)
                    .Select(k => BitConverter.ToInt32(exe, at + i * Size + 8 + k * 4)).ToArray()).ToArray();
            }
            return null;
        }

        private static bool Fits(byte[] b, int at)
        {
            int V(int i) { return BitConverter.ToInt32(b, at + i * 4); }
            if (V(0) != 0 || V(1) != 0 || V(2) < 0 || V(2) > 2000 || V(3) < -1 || V(3) > 100 || V(4) < -1 || V(4) > 1000) return false;
            if (V(5) < -1 || V(5) > 40 || V(9) < 0 || V(9) > 2 || V(7) < -1 || V(10) < -1) return false;
            for (int i = 12; i < Words; i++) if (V(i) < -10 || V(i) > 10) return false;
            return true;
        }
    }
}
