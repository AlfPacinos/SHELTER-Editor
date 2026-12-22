using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    public struct FixboyItem { public int Pid, Count; }

    /// <summary>The sum of some skills must reach a number.</summary>
    public sealed class FixboySkill { public List<int> Skills = new List<int>(); public int Least; }

    /// <summary>One recipe: its lines as they stand in the file. A change touches only the line of that value.</summary>
    public sealed class FixboyRecipe
    {
        private static readonly string[] Order = { "output", "pic_w", "pic_h", "gvar", "schema", "time", "undo", "category", "tool", "skill", "input" };
        private static readonly Regex Head = new Regex(@"^\[\s*Recipe\s+(.*?)\s*\]", RegexOptions.IgnoreCase);

        public string Name = "", Title = "[Recipe ]";
        public List<string> Before = new List<string>(), Lines = new List<string>();

        public static string NameIn(string line) { Match m = Head.Match(line); return m.Success ? m.Groups[1].Value : null; }

        public FixboyRecipe Clone() { return new FixboyRecipe { Name = Name, Title = Title, Before = Before.ToList(), Lines = Lines.ToList() }; }

        public void Rename(string name)
        {
            Name = name;
            int end = Title.IndexOf(']');
            Title = "[Recipe " + name + "]" + (end >= 0 ? Title.Substring(end + 1) : "");
        }

        /// <summary>Cuts off the lines after the last value.</summary>
        internal List<string> TakeEnd()
        {
            int last = Lines.FindLastIndex(l => KeyOf(l) != null);
            List<string> end = Lines.Skip(last + 1).ToList();
            Lines.RemoveRange(last + 1, Lines.Count - last - 1);
            return end;
        }

        private static string KeyOf(string line)
        {
            string t = line.TrimStart();
            int eq = t.IndexOf('=');
            return eq <= 0 || t[0] == ';' || t[0] == '#' || t[0] == '[' ? null : t.Substring(0, eq).Trim().ToLowerInvariant();
        }

        private static string ValueOf(string line) { return line.Substring(line.IndexOf('=') + 1).Split(';')[0].Trim(); }

        private int IndexOf(string key) { return Lines.FindIndex(l => KeyOf(l) == key); }

        public string Get(string key) { int i = IndexOf(key); return i < 0 ? "" : ValueOf(Lines[i]); }

        public int Number(string key) { return int.TryParse(Get(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0; }

        public void SetNumber(string key, int value) { Set(key, value.ToString(CultureInfo.InvariantCulture)); }

        /// <summary>Changes one value. The note behind the old value goes, since it told what that one was. Empty takes the line out.</summary>
        public void Set(string key, string value)
        {
            int i = IndexOf(key);
            if (i >= 0 && ValueOf(Lines[i]) == value) return;
            if (i >= 0 && value.Length == 0) Lines.RemoveAt(i);
            else if (i >= 0) Lines[i] = key + "=" + value;
            else if (value.Length > 0) Lines.Insert(PlaceOf(key), key + "=" + value);
        }

        private static int Rank(string key) { return Array.IndexOf(Order, key.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9')); }

        private int PlaceOf(string key)
        {
            int rank = Rank(key), last = Lines.FindLastIndex(l => KeyOf(l) != null && Rank(KeyOf(l)) <= rank);
            return last + 1;
        }

        /// <summary>The values of tool1, tool2... until one is missing, as the game reads them.</summary>
        private List<string> Row(string key)
        {
            var list = new List<string>();
            for (int n = 1; IndexOf(key + n) >= 0 && Get(key + n).Length > 0; n++) list.Add(Get(key + n));
            return list;
        }

        /// <summary>Writes tool1, tool2... anew. A value that stays keeps the note behind it.</summary>
        private void SetRow(string key, IEnumerable<string> values)
        {
            var old = Lines.Where(l => IsRow(l, key)).ToList();
            int at = Lines.FindIndex(l => IsRow(l, key));
            if (at < 0) at = PlaceOf(key + "1");
            Lines.RemoveAll(l => IsRow(l, key));
            int n = 0;
            foreach (string v in values.Where(v => v.Length > 0))
            {
                string was = old.Find(l => ValueOf(l) == v), start = key + ++n + "=";
                if (was != null) old.Remove(was);
                Lines.Insert(at++, was == null ? start + v : start + was.Substring(was.IndexOf('=') + 1).TrimStart());
            }
        }

        private static bool IsRow(string line, string key) { string k = KeyOf(line); return k != null && Regex.IsMatch(k, "^" + key + "[0-9]+$"); }

        private static FixboyItem ItemOf(string text)
        {
            string[] p = text.Split(':');
            int.TryParse(p[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int pid);
            return new FixboyItem { Pid = pid, Count = p.Length > 1 && int.TryParse(p[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 1 };
        }

        private static string TextOf(FixboyItem i, bool count) { return i.Pid.ToString(CultureInfo.InvariantCulture) + (count ? ":" + i.Count.ToString(CultureInfo.InvariantCulture) : ""); }

        public FixboyItem Output
        {
            get { return ItemOf(Get("output")); }
            set
            {
                if (value.Pid == Output.Pid && value.Count == Output.Count) return;
                Set("output", TextOf(value, value.Count != 1));
            }
        }

        /// <summary>"tool" or "input": each entry is a list of items of which one is enough.</summary>
        public List<List<FixboyItem>> Items(string key) { return Row(key).Select(v => v.Split('|').Select(ItemOf).ToList()).ToList(); }

        public void SetItems(string key, List<List<FixboyItem>> groups) { SetRow(key, groups.Select(g => string.Join("|", g.Select(i => TextOf(i, key == "input"))))); }

        public List<FixboySkill> Skills
        {
            get
            {
                return Row("skill").Select(v =>
                {
                    string[] p = v.Split(':');
                    var s = new FixboySkill { Skills = p[0].Split('+').Select(x => int.TryParse(x.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : -1).ToList() };
                    if (p.Length > 1) int.TryParse(p[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out s.Least);
                    return s;
                }).ToList();
            }
            set { SetRow("skill", value.Select(s => string.Join("+", s.Skills) + ":" + s.Least.ToString(CultureInfo.InvariantCulture))); }
        }
    }
}
