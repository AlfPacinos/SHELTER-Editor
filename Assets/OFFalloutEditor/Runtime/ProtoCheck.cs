using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>What is wrong with an edited prototype (it is not saved), and what the user should know about it (it can be saved).</summary>
    public static class ProtoCheck
    {
        /// <summary>Numbers the engine looks for in its own code. The special thing they do is not in their file.</summary>
        private static readonly HashSet<int> Known = new HashSet<int>(new[]
        {
            3, 38, 39, 40, 41, 47, 48, 51, 52, 53, 54, 59, 73, 76, 79, 80, 85, 86, 87, 91, 102, 106, 110, 124, 125, 144, 159, 205, 206, 207, 209, 210, 232, 259,
            260, 273, 304, 331, 348, 349, 383, 390, 399, 407, 408, 409, 431, 433, 444, 455, 467, 499, 516, 523
        }.Concat(new[] { 49, 153, 344, 421, 470, 491, 985, 986, 987, 988, 1009, 1293 }.Select(s => (int)ObjectType.Scenery << 24 | s)));

        public static bool IsKnownByNumber(int pid) { return Known.Contains(pid); }

        /// <summary>
        /// Items a saved game keeps a copy of: the car's trunk travels like a party member. Loading writes that copy back into
        /// the data folder, and fails when a read-only file is there. A file that is not read-only is deleted instead.
        /// </summary>
        public static bool TravelsWithSaves(GameFileSystem fs, int pid)
        {
            byte[] party = fs.ReadFile("data/party.txt");
            return party != null && Regex.Matches(System.Text.Encoding.GetEncoding(28591).GetString(party), @"(?im)^\s*party_member_pid\s*=\s*(\d+)").Cast<Match>().Any(m => m.Groups[1].Value == pid.ToString());
        }

        /// <summary>Reasons not to write. "p" is null for a new prototype, and "saved" is then the one it is made from. Odd values the game already had are left alone.</summary>
        public static List<string> Problems(GameFileSystem fs, ProtoDatabase db, GameArt art, ProtoInfo p, ProtoRecord now, ProtoRecord saved)
        {
            var list = new List<string>();
            if (fs.IsFallout1) { list.Add("Fallout 1 prototypes can only be looked at here."); return list; }
            if (now.Raw.Length != ProtoLayout.Length(now.Type, unchecked((int)ProtoField.Read(now.Raw, 0x20, 4))) || now.Subtype != saved.Subtype) { list.Add("The kind cannot change: maps would be read wrong. To get a drug, duplicate a drug."); return list; }
            if (p != null && TravelsWithSaves(fs, p.Pid)) list.Add("Saved games keep their own copy of this one, because it travels with the player. A changed file would stop them from loading. Duplicate it instead.");
            if (p == null || !now.SameText(saved))
            {
                if (now.Name.Trim().Length == 0) list.Add("Give it a name.");
                if (now.Name.Length > ProtoWriter.LongestName) list.Add("The name is too long: " + now.Name.Length + " letters. The game has room for " + ProtoWriter.LongestName + ".");
                if (now.Description.Length > ProtoWriter.LongestDescription) list.Add("The description is too long: " + now.Description.Length + " letters. The game has room for " + ProtoWriter.LongestDescription + ".");
                foreach (char c in (now.Name + now.Description).Where(c => c > 255).Distinct().Take(5)) list.Add("The game has no letter " + c + ".");
            }
            foreach (ProtoField f in now.Fields)
            {
                int v = f.Get(now.Raw);
                if (v == f.Get(saved.Raw)) continue;
                string bad = Problem(fs, db, art, f, v);
                if (bad != null) list.Add(f.Key + ": " + bad);
            }
            bool Changed(params string[] keys) { return keys.Any(k => now.Get(k) != saved.Get(k)); }
            if (now.Type != (int)ObjectType.Item) return list;
            if (now.Subtype == 3 && Changed("Damage, least", "Damage, most") && now.Get("Damage, least") > now.Get("Damage, most")) list.Add("Damage: the least is more than the most.");
            if (now.Subtype == 4 && now.Get("Damage divided by") == 0) list.Add("Damage divided by: 0 would crash the game.");
            return list;
        }

        private static string Problem(GameFileSystem fs, ProtoDatabase db, GameArt art, ProtoField f, int v)
        {
            switch (f.Kind)
            {
                case ProtoKind.Number: return v < f.Min || v > f.Max ? v + " is outside " + f.Min + " to " + f.Max + "." : null;
                case ProtoKind.Art:
                    if (v == -1 && f.Type == GameArt.InventoryArt) return null;
                    return ((v >> 24) & 0xF) != f.Type || art.NameOf(v).Length == 0 ? "the game has no such picture." : null;
                case ProtoKind.Item: return v != -1 && !(db.TryGet(v, out ProtoInfo i) && PidUtil.TypeOf(v) == (int)ObjectType.Item) ? "the game has no such item." : null;
                case ProtoKind.Shot: return v != -1 && !(db.TryGet(v, out ProtoInfo s) && PidUtil.TypeOf(v) == (int)ObjectType.Misc) ? "the game has no such shot." : null;
                case ProtoKind.Script: return v != -1 && db.ScriptName(PidUtil.Low24(v)) == null ? "the game has no such script." : null;
                case ProtoKind.Place: return v != -1 && (v & 0x03FFFFFF) >= MapConstants.HexCount ? "a map has " + MapConstants.HexCount + " hexes." : null;
                default: return null;
            }
        }

        /// <summary>Things to know before saving; none of them stops it.</summary>
        public static List<string> Notes(ProtoDatabase db, ProtoInfo p, ProtoRecord now, ProtoRecord saved, bool copy)
        {
            var list = new List<string>();
            if (IsKnownByNumber(p.Pid)) list.Add(copy ? "The game knows " + p.Name + " by its number. The copy gets its values, but not the special things only that number does." : "The game knows this one by its number. Some of what it does is not in these values.");
            if (copy) return list;
            List<ProtoInfo> file = ProtoWriter.SameFile(db, p), text = ProtoWriter.SameText(db, p);
            if (file.Count > 0) list.Add(Count(file.Count, "other number uses", "other numbers use") + " the same file and will change too: " + Names(file) + ".");
            if (text.Count > 0) list.Add("It shares its name with " + Names(text) + ". A new name here gets its own text; the others keep theirs.");
            if (now.Type == (int)ObjectType.Scenery && Role(now.Name) != Role(saved.Name))
                list.Add("This editor finds blocking hexes, windows, wall lamps and pictures by their name. With this new name it counts " + (Role(now.Name).Length > 0 ? "as a " + Role(now.Name) : "no longer as a " + Role(saved.Name)) + ".");
            return list;
        }

        /// <summary>What the drawing tools take a piece of scenery for, going by its name (see BuildingTemplate).</summary>
        private static string Role(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            return n.Contains("block") && n.Contains("hex") ? "blocking hex" : n.Contains("window") ? "window" : n.Contains("wall lamp") ? "wall lamp" : n.Contains("picture") ? "picture" : "";
        }

        private static string Count(int n, string one, string more) { return n + " " + (n == 1 ? one : more); }
        private static string Names(List<ProtoInfo> all) { return string.Join(", ", all.Take(4).Select(o => o.Name + " (no. " + PidUtil.Low24(o.Pid) + ")")) + (all.Count > 4 ? " and " + (all.Count - 4) + " more" : ""); }
    }
}
