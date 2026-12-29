using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The perks of a game: the rules in its program, the texts of perk.msg, and the changes and new perks in the Perks.ini of sfall.
    /// Only the .ini is written.
    /// </summary>
    public sealed partial class PerkBook
    {
        public const int FirstNew = PerkTable.Count, LastNew = 255, LongestName = 63, LongestText = 255;
        /// <summary>Set in a requirement when it asks for a global variable instead of a skill.</summary>
        public const int GlobalMark = 0x4000000;
        /// <summary>What only a new perk can do: raise two more stats and three skills.</summary>
        public static readonly string[] NewKeys =
        {
            "Stat1", "Stat1Mag", "Stat2", "Stat2Mag", "Skill3", "Skill3Mod", "Skill4", "Skill4Mod", "Skill5", "Skill5Mod"
        };
        private static readonly HashSet<string> NoneIsMinusOne = new HashSet<string> { "Image", "Level", "Stat", "Skill1", "Skill2", "Stat1", "Stat2", "Skill3", "Skill4", "Skill5" };

        private IniText ini;
        private readonly int[][] table;
        private readonly SortedDictionary<int, string> names, texts;

        public PerkBook(IniText ini, int[][] table, SortedDictionary<int, string> names, SortedDictionary<int, string> texts)
        {
            this.ini = ini;
            this.table = table;
            this.names = names;
            this.texts = texts;
        }

        public bool KnowsRules { get { return table != null; } }
        public PerkBook Clone() { return new PerkBook(ini.Clone(), table, names, texts) { Home = Home, File = File, SwitchedOn = SwitchedOn,
            TableFrom = TableFrom }; }
        public byte[] Write() { return ini.Write(); }
        /// <summary>sfall reads the part only when this is not 0.</summary>
        public bool Enabled { get { return (ini.Number("Perks", "Enable") ?? 1) != 0; } }

        private static string Part(int id) { return id.ToString(CultureInfo.InvariantCulture); }
        public static bool IsNew(int id) { return id >= FirstNew; }

        /// <summary>All perks: those of the game, then the new ones. sfall knows a new perk by its ranks.</summary>
        public List<int> Ids()
        {
            return Enumerable.Range(0, PerkTable.Count).Concat(Enumerable.Range(FirstNew, LastNew - FirstNew + 1).Where(i => (ini.Number(Part(i),
                "Ranks") ?? -1) != -1)).ToList();
        }

        /// <summary>The value the game has without the .ini; null when its program could not be read.</summary>
        public int? Original(int id, string key)
        {
            int k = Array.IndexOf(PerkTable.Keys, key);
            if (IsNew(id) || k < 0) return NoneIsMinusOne.Contains(key) ? -1 : 0;
            return table == null ? (int?)null : table[id][k];
        }

        public int? Value(int id, string key)
        {
            int? own = ini.Number(Part(id), key);
            return own == null || own == -99999 ? Original(id, key) : own;
        }

        public int Value(int id, string key, int unknown) { return Value(id, key) ?? unknown; }

        public string Name(int id) { return Text(id, "Name", names); }
        public string Description(int id) { return Text(id, "Desc", texts); }

        private string Text(int id, string key, SortedDictionary<int, string> game)
        {
            string own = ini.Get(Part(id), key);
            return !string.IsNullOrEmpty(own) ? own : game.TryGetValue(id, out string t) ? t : "";
        }

        /// <summary>True when the .ini says something about a perk of the game.</summary>
        public bool Changed(int id) { return !IsNew(id) && ini.Has(Part(id)) && !ini.IsEmpty(Part(id)); }
        public int ChangedCount { get { return Enumerable.Range(0, PerkTable.Count).Count(Changed); } }

        /// <summary>Whether the player can pick it when a level is gained. The others come from drugs, weapons, armour and scripts.</summary>
        public bool CanBePicked(int id) { return Value(id, "Ranks", 1) > 0 && Value(id, "Level", 1) <= 99; }
        /// <summary>A perk the program never offers: its ranks are -1 there.</summary>
        public bool FromTheGame(int id) { return !IsNew(id) && Original(id, "Ranks") == -1; }

        public void Set(int id, string key, int value)
        {
            // What the game has anyway needs no line. A new perk always says its ranks.
            if (value == Original(id, key) && !(IsNew(id) && key == "Ranks")) { Drop(id, key); return; }
            Put(id, key, value.ToString(CultureInfo.InvariantCulture));
        }

        public void SetName(int id, string text) { SetText(id, "Name", text, names, LongestName); }
        public void SetDescription(int id, string text) { SetText(id, "Desc", text, texts, LongestText); }

        private void SetText(int id, string key, string text, SortedDictionary<int, string> game, int longest)
        {
            text = (text ?? "").Replace("\r", "").Replace('\n', ' ');
            if (text.Length > longest) text = text.Substring(0, longest);
            if (!IsNew(id) && (text.Trim().Length == 0 || game.TryGetValue(id, out string was) && was == text)) Drop(id, key);
            else Put(id, key, text);
        }

        private void Put(int id, string key, string value)
        {
            if (!ini.Has(Part(id)))
                ini.Add(Part(id), s => s == "Perks" || int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n < id, IsNew(id)
                    ? "" : Name(id));
            ini.Set(Part(id), key, value);
        }

        private void Drop(int id, string key)
        {
            ini.Remove(Part(id), key);
            if (!IsNew(id) && ini.IsEmpty(Part(id))) ini.RemoveSection(Part(id));
        }

        /// <summary>Makes a new perk, empty or like another one. Returns its number, or -1 when all numbers are used.</summary>
        public int Add(int like)
        {
            int id = Enumerable.Range(FirstNew, LastNew - FirstNew + 1).Where(i => !ini.Has(Part(i))).DefaultIfEmpty(-1).First();
            if (id < 0) return -1;
            bool copy = like >= 0;
            string name = copy ? Name(like) + " 2" : "New perk";
            Put(id, "Name", name.Length > LongestName ? name.Substring(0, LongestName) : name);
            string text = copy ? Description(like) : "What this perk does.";
            Put(id, "Desc", text.Length > LongestText ? text.Substring(0, LongestText) : text);
            Put(id, "Ranks", Math.Max(1, copy ? Value(like, "Ranks", 1) : 1).ToString(CultureInfo.InvariantCulture));
            Set(id, "Image", copy ? Value(like, "Image", 72) : 72);
            Set(id, "Level", copy ? Math.Max(1, Value(like, "Level", 3)) : 3);
            if (copy) foreach (string key in PerkTable.Keys.Skip(3).Concat(NewKeys)) Set(id, key, Value(like, key) ?? Original(id, key).Value);
            return id;
        }

        /// <summary>Takes a new perk away, or gives a perk of the game its own rules back.</summary>
        public void Remove(int id) { ini.RemoveSection(Part(id)); }

        public void SwitchOn()
        {
            if (!ini.Has("Perks")) ini.Add("Perks", s => s == "PerksTweak", "");
            if (!Enabled) ini.Set("Perks", "Enable", "1");
        }
    }
}
