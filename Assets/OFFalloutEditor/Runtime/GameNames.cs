using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Names of skills, stats, perks, traits, global variables and quests, read from the game data when it is loaded.</summary>
    public sealed class GameNames
    {
        public static readonly string[] Skills =
        {
            "Small Guns", "Big Guns", "Energy Weapons", "Unarmed", "Melee Weapons", "Throwing", "First Aid", "Doctor", "Sneak",
            "Lockpick", "Steal", "Traps", "Science", "Repair", "Speech", "Barter", "Gambling", "Outdoorsman"
        };
        public static readonly string[] Special = { "Strength", "Perception", "Endurance", "Charisma", "Intelligence", "Agility", "Luck" };

        public readonly SortedDictionary<int, string> Perks = new SortedDictionary<int, string>();
        public readonly SortedDictionary<int, string> Traits = new SortedDictionary<int, string>();
        /// <summary>All stats a perk can change, from Strength to Poison Resistance.</summary>
        public readonly SortedDictionary<int, string> Stats = new SortedDictionary<int, string>();
        /// <summary>Global variable names from vault13.gam, by number, with their start values.</summary>
        public readonly List<string> Globals = new List<string>();
        public readonly List<int> GlobalStarts = new List<int>();
        /// <summary>Places on the world map, by number.</summary>
        public readonly SortedDictionary<int, string> Areas = new SortedDictionary<int, string>();

        public static GameNames Load(GameFileSystem vfs)
        {
            var names = new GameNames();
            if (vfs == null) return names;
            ReadMsg(vfs, "text/english/game/perk.msg", 101, 200, names.Perks);
            try { PerkBook.AddNames(vfs, names.Perks); }
            catch (Exception ex) { Debug.LogWarning("S.H.E.L.T.E.R.: could not read the names of Perks.ini: " + ex.Message); }
            ReadMsg(vfs, "text/english/game/trait.msg", 100, 120, names.Traits);
            ReadMsg(vfs, "text/english/game/stat.msg", 100, 133, names.Stats);
            ReadMsg(vfs, "text/english/game/map.msg", 1500, 1600, names.Areas);
            byte[] gam = vfs.ReadFile("data/vault13.gam");
            if (gam != null) names.ReadGlobals(Encoding.GetEncoding(28591).GetString(gam));
            return names;
        }

        internal static void ReadMsg(GameFileSystem vfs, string path, int first, int last, SortedDictionary<int, string> into)
        {
            byte[] data = vfs.ReadFile(path);
            if (data == null) return;
            try
            {
                foreach (DialogueEntry e in DialogueDocument.Read(path, data).Entries)
                    if (e.Id >= first && e.Id < last && !string.IsNullOrWhiteSpace(e.Text)) into[e.Id - first] = e.Text.Trim();
            }
            catch (Exception ex) { Debug.LogWarning(ex.Message); }
        }

        /// <summary>Reads "GVAR_NAME := value;" lines after GAME_GLOBAL_VARS:, numbered in order.</summary>
        public void ReadGlobals(string text)
        {
            Globals.Clear();
            GlobalStarts.Clear();
            bool inside = false;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                int comment = line.IndexOf("//", StringComparison.Ordinal);
                if (comment >= 0) line = line.Substring(0, comment).Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("GAME_GLOBAL_VARS", StringComparison.OrdinalIgnoreCase)) { inside = true; continue; }
                if (!inside) continue;
                int assign = line.IndexOf(":=", StringComparison.Ordinal);
                if (assign <= 0) continue;
                string value = line.Substring(assign + 2).Trim().TrimEnd(';').Trim();
                Globals.Add(line.Substring(0, assign).Trim());
                GlobalStarts.Add(int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0);
            }
        }

        public string Global(int index) { return index >= 0 && index < Globals.Count ? Globals[index] : "GVAR " + index; }
        public string Skill(int index) { return index >= 0 && index < Skills.Length ? Skills[index] : "Skill " + index; }
        public string Stat(int index) { return index >= 0 && index < Special.Length ? Special[index] : "Stat " + index; }
        public string Perk(int index) { return Perks.TryGetValue(index, out string n) ? n : "Perk " + index; }
        public string Trait(int index) { return Traits.TryGetValue(index, out string n) ? n : "Trait " + index; }

        /// <summary>Global variables whose name contains the text, for pickers.</summary>
        public List<int> FindGlobals(string text, int max = 40)
        {
            string s = (text ?? "").Trim().ToUpperInvariant();
            var found = new List<int>();
            for (int i = 0; i < Globals.Count && found.Count < max; i++)
                if (s.Length == 0 || Globals[i].ToUpperInvariant().Contains(s) || i.ToString(CultureInfo.InvariantCulture) == s) found.Add(i);
            return found;
        }

        public string[] SkillChoices() { return Skills.ToArray(); }
    }
}
