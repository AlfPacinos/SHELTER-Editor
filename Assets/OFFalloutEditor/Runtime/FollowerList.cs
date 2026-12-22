using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>
    /// The game's list of companions, data/party.txt. An NPC can follow without it. A critter in the list also has the
    /// "combat control" screen, where the player says how it fights.
    /// </summary>
    public static class FollowerList
    {
        public const string List = "data/party.txt";
        private static readonly Encoding Latin = Encoding.GetEncoding(28591);
        private const string Entry = @"^[ \t]*\[Party Member (\d+)\]", PidLine = @"^[ \t]*party_member_pid[ \t]*=[ \t]*(\d+)";

        public static bool Has(GameFileSystem fs, int pid)
        {
            byte[] d = fs.ReadFile(List);
            return d != null && Regex.Matches(Latin.GetString(d), PidLine, RegexOptions.Multiline | RegexOptions.IgnoreCase).Cast<Match>().Any(m => m.Groups[1].Value == pid.ToString());
        }

        /// <summary>The game reads the entries by number from 0 and stops at the first gap, so a new one takes the first free number.</summary>
        public static int NextNumber(string text)
        {
            var used = new HashSet<int>(Regex.Matches(text, Entry, RegexOptions.Multiline | RegexOptions.IgnoreCase).Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)));
            int n = 0;
            while (used.Contains(n)) n++;
            return n;
        }

        /// <summary>Puts the critter in the list, or changes its entry. steps are the critters its strength comes from as it grows.</summary>
        public static int Put(GameFileSystem fs, int pid, string name, int from, int every, List<int> steps)
        {
            byte[] d = fs.ReadFile(List);
            if (d == null) throw new InvalidOperationException("The game has no " + List + ".");
            string text = Latin.GetString(d), about = new string((name ?? "").Where(c => c >= ' ' && c <= '~' && c != '[' && c != ']').ToArray());
            Match own = Regex.Matches(text, Entry + @"[^\[]*", RegexOptions.Multiline | RegexOptions.IgnoreCase).Cast<Match>().FirstOrDefault(m => Regex.IsMatch(m.Value, @"^[ \t]*party_member_pid[ \t]*=[ \t]*" + pid + @"\b", RegexOptions.Multiline | RegexOptions.IgnoreCase));
            int n = own != null ? int.Parse(own.Groups[1].Value) : NextNumber(text);
            bool grows = steps != null && steps.Count > 0;
            string entry = string.Join("\r\n", new[]
            {
                "[Party Member " + n + "]   ; " + about, "party_member_pid=" + pid,
                "area_attack_mode=always, sometimes, be_sure, be_careful, be_absolutely_sure",
                "attack_who=whomever_attacking_me, strongest, weakest, whomever, closest",
                "best_weapon=no_pref, melee, melee_over_ranged, ranged_over_melee, ranged, unarmed",
                "chem_use=clean, stims_when_hurt_little, stims_when_hurt_lots, sometimes, anytime, always",
                "distance=stay_close, charge, snipe, on_your_own, stay",
                "run_away_mode=none, coward, finger_hurts, bleeding, not_feeling_good, tourniquet, never",
                "disposition=none, custom, coward, defensive, aggressive, berserk",
                "level_minimum=" + (grows ? from : 0), "level_up_every=" + (grows ? every : 0), "level_pids=" + (grows ? string.Join(",", steps) : "-1"), ""
            });
            text = own != null ? text.Substring(0, own.Index) + entry + "\r\n" + text.Substring(own.Index + own.Length) : text + (text.EndsWith("\n") ? "\r\n" : "\r\n\r\n") + entry;
            GameList.Write(fs, List, Latin.GetBytes(text), true, false);
            return n;
        }
    }
}
