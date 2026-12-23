using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>One person or animal of a group, to put on a map: with the weapon, the things, the script and the team of the group.</summary>
    public sealed class EncounterFoe
    {
        public int Pid = -1, Script = -1, Team = -1, Weapon = -1;
        public readonly List<(int pid, int count)> Items = new List<(int, int)>();
        public string Group = "";

        private static readonly Regex Item = new Regex(@"item:\s*(?:\((\d+)-(\d+)\))?\s*(\d+)\s*([\(\{]wielded[\)\}])?", RegexOptions.IgnoreCase);

        private static int Number(string text, string key) { Match m = Regex.Match(text, @"\b" + key + @":\s*(\d+)", RegexOptions.IgnoreCase); return m.Success ? int.Parse(m.Groups[1].Value) : -1; }

        /// <summary>Reads any line of a group, also one with more in it than the editor shows. Null for things and for the dead.</summary>
        public static EncounterFoe Of(string line, string group, int team)
        {
            var f = new EncounterFoe { Pid = Number(line, "pid"), Script = Number(line, "script"), Group = group, Team = team };
            if (f.Pid < 0 || PidUtil.TypeOf(f.Pid) != (int)ObjectType.Critter || Regex.IsMatch(line, @"(^|,)\s*dead\s*,", RegexOptions.IgnoreCase)) return null;
            foreach (Match m in Item.Matches(line))
            {
                int pid = int.Parse(m.Groups[3].Value);
                if (m.Groups[4].Success && f.Weapon < 0) f.Weapon = pid;
                // "0 to 10 of it" is a chance in the game; here it is one certain number.
                else f.Items.Add((pid, m.Groups[1].Success ? Math.Max(1, (int.Parse(m.Groups[1].Value) + int.Parse(m.Groups[2].Value)) / 2) : 1));
            }
            return f;
        }

        /// <summary>Everyone alive in a group, each kind once.</summary>
        public static List<EncounterFoe> In(EncounterBook book, EncounterBook.Group g)
        {
            return g.Critters.Select(c => Of(c.Write(), g.Name, book.TeamOf(g))).Where(f => f != null).ToList();
        }

        /// <summary>Puts the critter on the map. Null when the game does not know it.</summary>
        public MapObject Put(FalloutMap map, ProtoDatabase db, int level, int tile, int rotation, Func<int, bool> hasPicture)
        {
            if (!db.TryGet(Pid, out ProtoInfo proto)) return null;
            MapObject o = MapObjectFactory.CreateFromProto(map, proto, tile, level, rotation, Script <= 0);
            map.Objects[level].Add(o);
            // Groups count the scripts from 1, a map from 0.
            if (Script > 0) map.AttachObjectScript(o, Script - 1, (int)ScriptType.Critter);
            if (Team >= 0 && o.Data.Length > 6) o.Data[6] = Team;
            if (Weapon >= 0 && db.TryGet(Weapon, out ProtoInfo weapon))
            {
                MapObjectFactory.AddInventoryItem(map, o, weapon, 1, 2);
                int armed = (o.Fid & ~0xF000) | (weapon.WeaponLook & 15) << 12;
                if (hasPicture(armed)) o.Fid = armed;
            }
            foreach (var i in Items) if (db.TryGet(i.pid, out ProtoInfo item)) MapObjectFactory.AddInventoryItem(map, o, item, i.count);
            return o;
        }

        /// <summary>The direction from one hex to another, as the game counts them: 0 is up and right, then clockwise.</summary>
        public static int Facing(int from, int to)
        {
            MapScenePainter.HexCenter(from, out float x, out float y);
            MapScenePainter.HexCenter(to, out float tx, out float ty);
            if (from == to) return 0;
            double a = Math.Atan2(tx - x, -(ty - y) * 1.33) * 180 / Math.PI;
            return ((int)Math.Floor((a + 360) / 60)) % 6;
        }
    }
}
