using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>One line of an encounter table: how likely, who is met, what they do, and when. Lines with more in them keep their text.</summary>
    public sealed class EncounterLine
    {
        public int Chance = 10, Min = 1, Max = 3, Min2 = 1, Max2 = 3;
        public string Group = "", With = "";
        /// <summary>The map it always happens on, by its lookup name in maps.txt; empty takes one of the terrain.</summary>
        public string Map = "";
        /// <summary>What the player reads after "You encounter:". It is in worldmap.msg, by the place of the line. Null: no text is there.</summary>
        public string Said;
        /// <summary>0: they do nothing; 1: they attack the player; 2: they fight the group in With.</summary>
        public int Does = 1;
        /// <summary>Levels of the player, 0 for no limit. From and to are both included.</summary>
        public int LevelFrom, LevelTo;
        /// <summary>A global variable that must be above the value, or below it, or -1.</summary>
        public int Global = -1, Above;
        public bool Below;
        /// <summary>The text when it says more than these fields can; then the fields do not count.</summary>
        public string Raw;

        private static readonly Regex Whole = new Regex(@"^chance:(\d+)%,\s*(?:map:\s*(?<map>[^,]+?)\s*,\s*)?enc:\s*(?:\((\d+)-(\d+)\)\s*)?(\S+?)(?:\s+(ambush)\s+player|\s+(fighting)\s+(?:\((\d+)-(\d+)\)\s*)?(\S+?))?\s*(?:,\s*(if\s*\(.*\)))?\s*,?\s*$", RegexOptions.IgnoreCase);
        private static readonly Regex When = new Regex(@"^if\s*\(\s*(player\(level\)|global\((\d+)\))\s*([<>])\s*(-?\d+)\s*\)$", RegexOptions.IgnoreCase);

        public static EncounterLine Read(string text)
        {
            var e = new EncounterLine { Raw = text };
            Match m = Whole.Match(text);
            if (!m.Success || m.Groups[9].Value.ToLowerInvariant() == "player") return e;
            var r = new EncounterLine { Chance = int.Parse(m.Groups[1].Value), Group = m.Groups[4].Value, Does = m.Groups[5].Success ? 1 : m.Groups[6].Success ? 2 : 0, With = m.Groups[9].Value, Map = m.Groups["map"].Value };
            void Count(Group a, Group b, out int least, out int most) { least = a.Success ? int.Parse(a.Value) : 1; most = b.Success ? int.Parse(b.Value) : 1; }
            Count(m.Groups[2], m.Groups[3], out r.Min, out r.Max);
            Count(m.Groups[7], m.Groups[8], out r.Min2, out r.Max2);
            if (!m.Groups[10].Success) return r;
            foreach (string part in Regex.Split(m.Groups[10].Value, @"\s+and\s+", RegexOptions.IgnoreCase))
            {
                Match c = When.Match(part.Trim());
                if (!c.Success) return e;
                int value = int.Parse(c.Groups[4].Value);
                bool more = c.Groups[3].Value == ">";
                if (c.Groups[2].Success) { if (r.Global >= 0) return e; r.Below = !more; r.Global = int.Parse(c.Groups[2].Value); r.Above = value; }
                else if (more) { if (r.LevelFrom > 0) return e; r.LevelFrom = value + 1; }
                else { if (r.LevelTo > 0) return e; r.LevelTo = value - 1; }
            }
            return r;
        }

        public string Write()
        {
            if (Raw != null) return Raw;
            string s = "Chance:" + Chance + "%," + (Map.Length > 0 ? "Map:" + Map + "," : "") + "Enc:(" + Min + "-" + Max + ") " + Group + (Does == 1 ? " AMBUSH Player" : Does == 2 ? " FIGHTING (" + Min2 + "-" + Max2 + ") " + With : "");
            var when = new List<string>();
            if (Global >= 0) when.Add("If(Global(" + Global + (Below ? ") < " : ") > ") + Above + ")");
            if (LevelFrom > 0) when.Add("If(Player(Level) > " + (LevelFrom - 1) + ")");
            if (LevelTo > 0) when.Add("If(Player(Level) < " + (LevelTo + 1) + ")");
            return when.Count == 0 ? s : s + ", " + string.Join(" And ", when);
        }

        public string Problem(ICollection<string> groups)
        {
            if (Raw != null) return Raw.Trim().Length == 0 ? "the text is empty" : Raw.Length > 240 ? "the text is too long for the game" : null;
            if (Chance < 0 || Chance > 100) return "the chance goes from 0 to 100";
            if (!groups.Contains(Group.ToLowerInvariant())) return Group.Length == 0 ? "choose who is met" : "there is no group " + Group;
            if (Does == 2 && !groups.Contains(With.ToLowerInvariant())) return With.Length == 0 ? "choose whom they fight" : "there is no group " + With;
            if (Min < 0 || Max < Min || Max < 1 || Does == 2 && (Min2 < 0 || Max2 < Min2 || Max2 < 1)) return "the most must be 1 or more, and not below the least";
            if (LevelTo > 0 && LevelTo < LevelFrom) return "the levels are the wrong way round";
            return null;
        }
    }

    /// <summary>One kind of critter in a group.</summary>
    public sealed class EncounterCritter
    {
        public int Pid = -1, Ratio, Script = -1;
        public bool Dead;
        public int Weapon = -1;
        public List<int> Items = new List<int>();
        public string Raw;

        public static EncounterCritter Read(string text)
        {
            var kept = new EncounterCritter { Raw = text };
            var c = new EncounterCritter();
            foreach (string part in text.Split(',').Select(p => p.Trim()).Where(p => p.Length > 0))
            {
                Match m;
                if (part.ToLowerInvariant() == "dead") c.Dead = true;
                else if ((m = Regex.Match(part, @"^(ratio|pid|script):\s*(\d+)%?$", RegexOptions.IgnoreCase)).Success)
                {
                    int v = int.Parse(m.Groups[2].Value);
                    string k = m.Groups[1].Value.ToLowerInvariant();
                    if (k == "ratio") c.Ratio = v; else if (k == "pid") c.Pid = v; else c.Script = v;
                }
                else if ((m = Regex.Match(part, @"^item:\s*(\d+)\s*([\(\{]wielded[\)\}])?$", RegexOptions.IgnoreCase)).Success)
                {
                    int v = int.Parse(m.Groups[1].Value);
                    if (!m.Groups[2].Success) c.Items.Add(v); else if (c.Weapon < 0) c.Weapon = v; else return kept;
                }
                else return kept;
            }
            return c.Pid < 0 ? kept : c;
        }

        public string Write()
        {
            if (Raw != null) return Raw;
            // The game looks for the words in this order.
            return (Ratio > 0 ? "ratio:" + Ratio + "%, " : "") + (Dead ? "dead, " : "") + "pid:" + Pid + (Weapon >= 0 ? ", Item:" + Weapon + "(wielded)" : "") + string.Concat(Items.Select(i => ", Item:" + i)) + (Script >= 0 ? ", Script:" + Script : "");
        }
    }
}
