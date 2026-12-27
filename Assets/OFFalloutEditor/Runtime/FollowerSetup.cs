using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// How a follower grows, fights and what it says in a fight. In this game that is five combat packets in ai.txt, one for each
    /// mood the player can choose, its lines in combatai.msg, a stronger copy of the critter for each step it grows, and its entry in party.txt.
    /// </summary>
    [Serializable]
    public sealed class FollowerSetup
    {
        public const string Packets = "data/ai.txt", Lines = "text/english/game/combatai.msg", CritterList = "proto/critters/critters.lst";
        /// <summary>In the order of the packet numbers: the game counts down from the mood it has to the one the player wants.</summary>
        public static readonly string[] Moods = { "berserk", "aggressive", "defensive", "coward", "custom" };
        public static readonly string[] Flee = { "coward", "finger_hurts", "bleeding", "not_feeling_good", "tourniquet", "never" };
        public static readonly string[] Weapon = { "no_pref", "melee", "melee_over_ranged", "ranged_over_melee", "ranged", "unarmed" };
        public static readonly string[] Distance = { "stay_close", "charge", "snipe", "on_your_own", "stay" };
        public static readonly string[] Attack = { "whomever_attacking_me", "strongest", "weakest", "whomever", "closest" };
        public static readonly string[] Chems = { "clean", "stims_when_hurt_little", "stims_when_hurt_lots", "sometimes", "anytime", "always" };
        /// <summary>Moments of a fight that have lines, as ai.txt names them.</summary>
        public static readonly string[] Moments = { "hit", "run", "attack", "miss", "move" };
        private const int LinesEach = 10, MostSteps = 6;
        private static readonly Encoding Latin = Encoding.GetEncoding(28591);

        public int Pid;
        public string Name = "";
        public int Steps, Every = 3, From = 1, Hp = 10, Skill = 10, Armor = 2, Damage = 1;
        public int FleeAt = 4, BestWeapon, Keeps, Targets, Drugs = 2, Mood = 4;
        public int Chance = 35;
        /// <summary>For each moment: what it can say, one on each line.</summary>
        public string[] Says = { "", "", "", "", "" };
        /// <summary>What was written before, so that changing it uses the same numbers again.</summary>
        public int FirstPacket = -1, FirstLine = -1;
        public List<int> StepPids = new List<int>();

        public static List<string> Split(string text) { return (text ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList(); }
        public static string PathOf(GameFileSystem fs, int pid) { return Path.Combine(DialoguePatch.Folder(fs), "critter" + (pid & 0xFFFFFF) + ".follower.json"); }

        public static FollowerSetup Load(GameFileSystem fs, int pid, string name)
        {
            string path = PathOf(fs, pid);
            FollowerSetup f = null;
            if (File.Exists(path)) try { f = JsonUtility.FromJson<FollowerSetup>(File.ReadAllText(path, Encoding.UTF8)); }
            catch (ArgumentException ex) { Debug.LogWarning(ex.Message); }
            if (f != null && f.Pid == pid && f.Says?.Length == Moments.Length) return f;
            return new FollowerSetup { Pid = pid, Name = name };
        }

        public List<string> Problems()
        {
            var list = new List<string>();
            if (PidUtil.TypeOf(Pid) != (int)ObjectType.Critter) list.Add("Select an NPC on the map first.");
            if (Steps < 0 || Steps > MostSteps) list.Add("It can grow 0 to " + MostSteps + " times.");
            if (Steps > 0 && (Every < 1 || From < 1)) list.Add("The levels of the player must be 1 or more.");
            if (Chance < 0 || Chance > 100) list.Add("The chance to speak goes from 0 to 100.");
            for (int i = 0; i < Says.Length; i++)
            {
                if (Split(Says[i]).Count > LinesEach) list.Add("There is room for " + LinesEach + " lines for each moment.");
                if (Says[i].Any(c => c == '{' || c == '}' || c > 255)) list.Add("The lines cannot have { or }, or letters the game does not know.");
            }
            return list.Distinct().ToList();
        }

        private static int Highest(string text, string pattern) { return Regex.Matches(text, pattern, RegexOptions.Multiline | RegexOptions.IgnoreCase).Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)).DefaultIfEmpty(0).Max(); }

        private static string Read(GameFileSystem fs, string file) { byte[] d = fs.ReadFile(file); if (d == null) throw new FileNotFoundException("The game has no " + file + "."); return Latin.GetString(d); }

        private string Section(int mood) { return "SHELTER " + (Pid & 0xFFFFFF) + " " + Moods[mood].ToUpperInvariant(); }

        /// <summary>One packet. The four moods the player can pick are like those of the game's own companions; "custom" is as the user set it.</summary>
        internal string Packet(int mood)
        {
            bool own = mood == 4;
            string[] weapon = { "melee_over_ranged", "no_pref", "no_pref", "ranged_over_melee" }, keeps = { "charge", "on_your_own", "stay_close", "snipe" }, who = { "closest", "closest", "whomever_attacking_me", "closest" },
                chem = { "anytime", "stims_when_hurt_lots", "stims_when_hurt_lots", "stims_when_hurt_little" }, area = { "always", "sometimes", "be_careful", "be_careful", "be_careful" }, run = { "never", "tourniquet", "not_feeling_good", "bleeding" };
            var sb = new StringBuilder("[" + Section(mood) + "]\r\n");
            void Add(string key, object value) { sb.Append(key).Append('=').Append(value).Append("\r\n"); }
            Add("packet_num", FirstPacket + mood);
            Add("max_dist", 12); Add("min_to_hit", 10); Add("min_hp", 10); Add("aggression", 45);
            Add("hurt_too_much", "crippled, blind"); Add("secondary_freq", 5); Add("called_freq", 10);
            Add("font", 101); Add("color", 58); Add("outline_color", 55); Add("chance", Chance);
            foreach (string part in new[] { "run", "move", "attack", "miss" }) Range(Add, part, part);
            foreach (string part in new[] { "head", "left_arm", "right_arm", "torso", "right_leg", "left_leg", "eyes", "groin" }) Range(Add, "hit_" + part, "hit");
            Add("area_attack_mode", area[mood]);
            Add("run_away_mode", own ? Flee[FleeAt] : run[mood]);
            Add("best_weapon", own || BestWeapon > 0 ? Weapon[BestWeapon] : weapon[mood]);
            Add("distance", own ? Distance[Keeps] : keeps[mood]);
            Add("attack_who", own ? Attack[Targets] : who[mood]);
            Add("chem_use", own ? Chems[Drugs] : chem[mood]);
            Add("chem_primary_desire", -1);
            Add("disposition", Moods[mood]);
            return sb.ToString();
        }

        /// <summary>The game says nothing when the last line comes before the first. It adds one to the end of the groin range itself.</summary>
        private void Range(Action<string, object> add, string key, string moment)
        {
            int at = Array.IndexOf(Moments, moment), count = Split(Says[at]).Count, first = FirstLine + at * LinesEach;
            add(key + "_start", count == 0 ? 2 : first);
            add(key + "_end", count == 0 ? 0 : first + count - 1 - (key == "hit_groin" && count > 1 ? 1 : 0));
        }

        private static string WithSection(string text, string name, string section)
        {
            Match m = Regex.Match(text, @"^\[" + Regex.Escape(name) + @"\][^\[]*", RegexOptions.Multiline);
            if (m.Success) return text.Substring(0, m.Index) + section + "\r\n" + text.Substring(m.Index + m.Length);
            return text + (text.EndsWith("\n") ? "" : "\r\n") + "\r\n" + section;
        }

        /// <summary>Writes all of it. Everything is worked out first, so that a problem leaves the game as it was.</summary>
        public string Save(GameFileSystem fs, ProtoDatabase db)
        {
            List<string> bad = Problems();
            if (bad.Count > 0) throw new InvalidOperationException(string.Join("\n", bad));
            if (!db.TryGet(Pid, out ProtoInfo proto)) throw new InvalidOperationException("The game does not know this kind of critter.");
            string file = "proto/critters/" + proto.FileName, ai = Read(fs, Packets), said = Read(fs, Lines);
            byte[] raw = fs.ReadFile(file);
            if (raw == null || raw.Length < 400) throw new InvalidDataException("The prototype " + file + " cannot be read.");
            if (FirstPacket < 0 || !ai.Contains("[" + Section(0) + "]")) FirstPacket = Highest(ai, @"^[ \t]*packet_num[ \t]*=[ \t]*(\d+)") + 1;
            if (FirstLine < 0) FirstLine = (Highest(said, @"^[ \t]*\{(\d+)\}") / 100 + 1) * 100;
            string[] critters = ProtoDatabase.SplitLines(fs.ReadFile(CritterList));
            fs.NeedVisible(file, Packets, Lines, CritterList, FollowerList.List);

            for (int i = 0; i < 5; i++) ai = WithSection(ai, Section(i), Packet(i));
            GameList.Write(fs, Packets, Latin.GetBytes(ai), true, false);
            var words = new Dictionary<int, string>();
            for (int i = 0; i < Moments.Length; i++) { List<string> own = Split(Says[i]); for (int n = 0; n < own.Count; n++) words[FirstLine + i * LinesEach + n] = own[n]; }
            if (words.Count > 0) GameList.SetTexts(fs, Lines, words);
            for (int i = 0; i < Steps; i++) WriteStep(fs, raw, i, critters);
            byte[] now = (byte[])raw.Clone();
            FrmPicture.Be(now, 0x24, FirstPacket + Mood, 4);
            if (!now.SequenceEqual(raw)) GameList.Write(fs, file, now, true, GameList.MustBeReadOnly(file));
            FollowerList.Put(fs, Pid, Name, From, Every, StepPids.Take(Steps).ToList());
            SafeFile.Write(PathOf(fs, Pid), new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(this, true)), false);
            return Name + " fights with packet " + (FirstPacket + Mood) + (Steps > 0 ? " and grows " + Steps + " time(s), about every " + Every + " levels of the player" : " and keeps its strength") + ".";
        }

        /// <summary>A stronger copy of the critter. The game takes the numbers from it when the follower grows.</summary>
        private void WriteStep(GameFileSystem fs, byte[] from, int step, string[] critters)
        {
            byte[] raw = (byte[])from.Clone();
            void More(int at, int by) { FrmPicture.Be(raw, at, (raw[at] << 24 | raw[at + 1] << 16 | raw[at + 2] << 8 | raw[at + 3]) + by * (step + 1), 4); }
            const int bonus = 0x30 + 35 * 4;
            More(bonus + 7 * 4, Hp); More(bonus + 9 * 4, Armor); More(bonus + 11 * 4, Damage);
            for (int i = 0; i < 18; i++) More(bonus + 35 * 4 + i * 4, Skill);
            if (step < StepPids.Count)
            {
                int line = (StepPids[step] & 0xFFFFFF) - 1;
                string old = "proto/critters/" + critters[line].Trim().Split(' ', '\t', ';', ',')[0];
                FrmPicture.Be(raw, 0, StepPids[step], 4);
                GameList.Write(fs, old, raw, false, GameList.MustBeReadOnly(old));
                return;
            }
            string[] lines = ProtoDatabase.SplitLines(fs.ReadFile(CritterList));
            int pid = (int)ObjectType.Critter << 24 | (lines.Length + 1);
            string name = GameList.FreeProtoName(fs, "critters", lines, lines.Length + 1), file = "proto/critters/" + name;
            FrmPicture.Be(raw, 0, pid, 4);
            GameList.Write(fs, file, raw, false, GameList.MustBeReadOnly(file));
            GameList.Append(fs, CritterList, new[] { name });
            StepPids.Add(pid);
        }
    }
}
