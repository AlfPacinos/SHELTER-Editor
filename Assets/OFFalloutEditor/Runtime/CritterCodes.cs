using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>One move of a critter: the two letters its file name ends with, and what it shows.</summary>
    public sealed class CritterMove
    {
        public string Code, Name, Group;
        /// <summary>The game plays this move, so it must be there. The others are looked for first, or never asked for.</summary>
        public bool Needed;
    }

    /// <summary>
    /// The moves of a critter and their file names. The needed ones come from the game's source: without a hit, fall or punch file
    /// the game drops the whole attack, and nobody gets hurt.
    /// </summary>
    public static class CritterCodes
    {
        public const string Basic = "Needed", Useful = "Good to have", Deaths = "Bloody deaths", Weapon = "With a ";
        /// <summary>For these the game can use the files of another critter: the "alias" in its line of critters.lst.</summary>
        public static readonly string[] AliasCodes = { "be", "bh", "bj", "bk", "bn", "re", "rh", "rj", "rk", "na" };

        public static readonly List<CritterMove> All = Make();
        private static readonly Dictionary<string, CritterMove> byCode = All.ToDictionary(m => m.Code);
        public static readonly List<string> Groups = All.Select(m => m.Group).Distinct().ToList();

        public static CritterMove Find(string code) { return byCode.TryGetValue(code ?? "", out CritterMove m) ? m : null; }
        public static bool IsWalk(string code) { return code == "at" || (code.Length == 2 && code[1] == 'b' && code[0] != 'b' && code[0] != 'r'); }
        /// <summary>The run of a critter covers more ground than its walk.</summary>
        public static bool IsRun(string code) { return code == "at"; }
        public static bool IsWeapon(string code) { return code.Length == 2 && code[0] >= 'd' && code[0] <= 'm'; }

        private static List<CritterMove> Make()
        {
            var list = new List<CritterMove>();
            void Add(string group, bool needed, params string[] moves)
            {
                foreach (string m in moves) list.Add(new CritterMove { Code = m.Substring(0, 2), Name = m.Substring(3), Group = group, Needed = needed });
            }
            Add(Basic, true, "aa Stand", "ab Walk", "an Dodge", "ao Get hit", "aq Punch", "ba Fall on the back", "cj Get up from the back", "ra Dead on the back", "ro Dead, with blood", "ak Pick up from the ground", "al Use something");
            Add(Useful, false, "at Run", "ap Get hit from behind", "ar Kick", "as Throw", "ae Climb a ladder", "bb Fall on the face", "ch Get up from the face", "rb Dead on the face", "bo Bleed on the back", "bp Bleed on the face", "rp Dead on the face, with blood");
            Add(Deaths, false, "bc Bad landing", "rc Bad landing, dead", "bd Big hole", "rd Big hole, dead", "be Burned black", "re Burned black, dead", "bf Blown to pieces", "rf Blown to pieces, dead", "bg Shot by a burst", "rg Shot by a burst, dead",
                "bh Electric shock", "rh Electric shock, dead", "bi Cut in half", "ri Cut in half, dead", "bj Burned away", "rj Burned away, dead", "bk Turned to dust", "rk Turned to dust, dead", "bl Exploded", "rl Exploded, dead",
                "bm Melted", "rm Melted, dead", "bn Runs while burning", "na Picture for aimed shots");
            // The moves the critters of the original game have for each weapon.
            string[] weapons = { "d knife", "e club", "f sledgehammer", "g spear", "h pistol", "i submachine gun", "j rifle", "k big gun", "l minigun", "m rocket launcher" };
            string[] sets = { "abcdefgm", "abcdefg", "abcdefg", "abcdefm", "abcdehij", "abcdehijk", "abcdehijk", "abcdehijkl", "abcdehik", "abcdehij" };
            var names = new Dictionary<char, string> { ['a'] = "Stand", ['b'] = "Walk", ['c'] = "Take it out", ['d'] = "Put it away", ['e'] = "Dodge", ['f'] = "Stab", ['g'] = "Swing", ['h'] = "Aim", ['i'] = "Lower it", ['j'] = "One shot", ['k'] = "Burst", ['l'] = "Long fire", ['m'] = "Throw" };
            for (int w = 0; w < weapons.Length; w++)
                foreach (char c in sets[w]) Add(Weapon + weapons[w].Substring(2), false, weapons[w][0].ToString() + c + " " + names[c]);
            return list;
        }
    }
}
