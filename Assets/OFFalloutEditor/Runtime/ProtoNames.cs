using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Names for the numbers in a prototype: materials, calibers, stats, perks, sounds. They come from the texts of the loaded
    /// game, so mods show their own; the names here are used where the game has none.
    /// </summary>
    public sealed class ProtoNames
    {
        public sealed class Options
        {
            public string[] Names;
            public int[] Values;
            public int IndexOf(int value) { return Array.IndexOf(Values, value); }
            public string NameOf(int value) { int i = IndexOf(value); return i >= 0 ? Names[i] : "Other: " + value; }
        }

        private static readonly string[] Materials = { "Glass", "Metal", "Plastic", "Wood", "Dirt", "Stone", "Cement", "Leather" };
        private static readonly string[] DamageTypes = { "Normal", "Laser", "Fire", "Plasma", "Electrical", "EMP", "Explosion" };
        private static readonly string[] Calibers = { "None", "Rocket", "Flamethrower fuel", "Small energy cell", "Micro fusion cell", ".223", "5mm", ".40", "10mm", ".44", "14mm", "12-gauge", "9mm", "BB", ".45", "2mm", "4.7mm", "Needler", "7.62mm" };
        private static readonly string[] Attacks = { "None", "Punch", "Kick", "Swing", "Thrust", "Throw", "Single shot", "Burst", "Flame" };
        private static readonly string[] Holds = { "Nothing", "Knife", "Club", "Sledgehammer", "Spear", "Pistol", "Small machine gun", "Rifle", "Big gun", "Minigun", "Rocket launcher" };
        private static readonly string[] Misses = { "Bare hands", "Blade or club", "Gun", "Energy weapon", "Grenade", "Rocket launcher", "Flamethrower" };
        private const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789!@#$";

        private readonly GameFileSystem fs;
        private readonly ProtoDatabase db;
        private readonly Dictionary<string, Options> lists = new Dictionary<string, Options>();

        public ProtoNames(GameFileSystem fs, ProtoDatabase db) { this.fs = fs; this.db = db; }

        /// <summary>The values a drop-down offers. Made once, on first use.</summary>
        public Options List(string name)
        {
            if (lists.TryGetValue(name, out Options o)) return o;
            return lists[name] = Make(name);
        }

        private Options Make(string name)
        {
            switch (name)
            {
                case "material": return Named("proto", 100, Materials, (-1, "None"));
                // The items that need no power say 20.
                case "cell": return Named("proto", 300, Calibers, (20, "None"));
                case "damage": return Named("proto", -1, DamageTypes);
                case "caliber": return Named("proto", 300, Calibers);
                case "attack": return Named("proto", -1, Attacks);
                case "hold": return Named("proto", -1, Holds);
                case "miss": return Named("proto", -1, Misses);
                case "perk": return Named("perk", 101, new string[fs.IsFallout1 ? 64 : 119], (-1, "None"));
                case "stat": return Named("stat", 100, new string[38], (-1, "Nothing"));
                case "stat1": return Named("stat", 100, new string[38], (-1, "Nothing"), (-2, "Least of effect 2 (by chance)"));
                case "glass": return Of((0, "No rule of its own"), (2, "Never"), (4, "Like a wall"), (8, "Glass"), (16, "Steam"), (32, "Energy"), (1, "Red"), (63, "Never (all six set)"));
                case "direction": return Of((0, "Runs north to south"), (1, "Runs east to west"), (2, "North corner"), (4, "South corner"), (8, "East corner"), (16, "West corner"));
                case "container": return Sounds("Sound of ", c => "io" + "cntnr" + c, 1, 0x38);
                case "door": return Sounds("Sound of ", c => "so" + "doors" + c, 0, 0x28);
                case "weapon": return Sounds("Sound of ", c => "wa" + c + "1xxx1", 3, 0x79);
                case "any": return Of(Letters.Select(c => ((int)c, c.ToString())).ToArray());
                default: throw new ArgumentException("No list named " + name);
            }
        }

        private static Options Of(params (int, string)[] all) { return new Options { Values = all.Select(a => a.Item1).ToArray(), Names = all.Select(a => a.Item2).ToArray() }; }

        private Options Named(string file, int first, string[] fallback, params (int, string)[] before)
        {
            Dictionary<int, string> texts = first < 0 ? new Dictionary<int, string>() : MsgFile.Read(fs.ReadFile("text/english/game/" + file + ".msg"));
            var all = before.ToList();
            for (int i = 0; i < fallback.Length; i++)
                all.Add((i, texts.TryGetValue(first + i, out string t) && t.Trim().Length > 0 && !t.StartsWith("ERROR") ? t.Trim() : fallback[i] ?? "Number " + i));
            return Of(all.ToArray());
        }

        /// <summary>
        /// The sounds are files whose name holds one letter. Nobody knows them by letter, so each is named after the first things
        /// of the game that use it.
        /// </summary>
        private Options Sounds(string label, Func<char, string> file, int subtype, int at)
        {
            var users = new Dictionary<int, List<string>>();
            string folder = subtype == 0 ? "scenery" : "items";
            foreach (ProtoInfo p in db.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == (subtype == 0 ? 2 : 0) && p.Subtype == subtype))
            {
                byte[] raw = fs.ReadFile("proto/" + folder + "/" + p.FileName);
                if (raw == null || raw.Length <= at) continue;
                if (!users.TryGetValue(raw[at], out List<string> names)) users[raw[at]] = names = new List<string>();
                if (names.Count < 2 && !names.Contains(p.Name)) names.Add(p.Name);
            }
            IEnumerable<int> letters = Letters.Where(c => fs.FileExists("sound/sfx/" + file(char.ToLowerInvariant(c)) + ".acm")).Select(c => (int)c).Union(users.Keys).OrderBy(c => c);
            return Of(letters.Select(c => (c, (char)c + (users.TryGetValue(c, out List<string> n) ? ": " + string.Join(", ", n) : ""))).ToArray());
        }

        /// <summary>A value in words, for a line of text or a warning.</summary>
        public string Say(ProtoField f, int value)
        {
            switch (f.Kind)
            {
                case ProtoKind.Tick: return value != 0 ? "yes" : "no";
                case ProtoKind.Choice: case ProtoKind.Letter: return List(f.List).NameOf(value);
                case ProtoKind.Hex: return "0x" + ((uint)value).ToString("X8");
                case ProtoKind.Item: case ProtoKind.Shot: return value == -1 || value == 0 && f.Kind == ProtoKind.Item ? "None" : db.TryGet(value, out ProtoInfo p) ? p.Name : "Unknown: 0x" + ((uint)value).ToString("X8");
                case ProtoKind.Script: return value == -1 ? "None" : db.ScriptName(PidUtil.Low24(value)) ?? "Unknown: line " + PidUtil.Low24(value);
                case ProtoKind.Place: return value == -1 ? "Nowhere yet" : "hex " + (value & 0x03FFFFFF) + ", level " + ((value >> 29) & 7);
                default: return value.ToString();
            }
        }
    }
}
