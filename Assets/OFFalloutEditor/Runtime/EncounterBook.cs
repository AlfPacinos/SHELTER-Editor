using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>
    /// The random encounters of the world map, data/worldmap.txt: the groups one can meet, the tables with who is met how often, and
    /// which table each square of the map uses. Lines that are not changed stay exactly as they are.
    /// </summary>
    public sealed partial class EncounterBook
    {
        public const string List = "data/worldmap.txt";
        public const int MostLines = 41, MostCritters = 10, SquareSize = 50, Across = 7, Down = 6;
        public static readonly string[] HowOften = { "None", "Rare", "Uncommon", "Common", "Frequent", "Forced" };
        public static readonly string[] Times = { "Morning", "Afternoon", "Night" };
        private static readonly Encoding Latin = Encoding.GetEncoding(28591);

        public sealed class Table { internal string Was, WasSaid, Maps; public string Name = "", About = "", Section = ""; public List<EncounterLine> Lines = new List<EncounterLine>(); }
        public sealed class Group { internal string Was; internal int Team = -1; internal string Section; public bool IsNew = true; public string Name = "", Position = ""; public List<EncounterCritter> Critters = new List<EncounterCritter>(); }
        /// <summary>One square of the world map, 50 pixels wide: its ground, how often something happens by time of day, and its table.</summary>
        public sealed class Square { public int Line, X, Y; public string Terrain = "", Fill = "", Table = ""; public string[] Often = { "None", "None", "None" }; }

        public readonly List<Table> Tables = new List<Table>();
        public readonly List<Group> Groups = new List<Group>();
        public readonly Dictionary<(int, int), Square> Squares = new Dictionary<(int, int), Square>();
        private List<string> lines;
        private HashSet<string> given, first;
        private string end = "\r\n";

        public static EncounterBook Load(GameFileSystem fs) { byte[] d = fs.ReadFile(List); if (d == null) return null; EncounterBook b = Read(Latin.GetString(d)); b.LoadSaid(fs); return b; }

        private static string Bare(string line) { int at = line.IndexOf(';'); return (at < 0 ? line : line.Substring(0, at)).Trim(); }

        /// <summary>Undo reads older text: from says how things were when the file was opened.</summary>
        public static EncounterBook Read(string text, EncounterBook from = null)
        {
            string[] parts = text.Split(SaidMark);
            text = parts[0];
            var b = new EncounterBook { end = text.Contains("\r\n") ? "\r\n" : "\n" };
            b.lines = text.Replace("\r\n", "\n").Split('\n').ToList();
            int across = 4, tile = -1;
            Table table = null;
            Group group = null;
            for (int i = 0; i < b.lines.Count; i++)
            {
                string line = Bare(b.lines[i]);
                if (line.StartsWith("["))
                {
                    table = null; group = null; tile = -1;
                    Match m = Regex.Match(line, @"^\[(Encounter Table \d+|Encounter:\s*(.+?)|Tile (\d+))\]", RegexOptions.IgnoreCase);
                    if (!m.Success) continue;
                    if (m.Groups[3].Success) tile = int.Parse(m.Groups[3].Value);
                    else if (m.Groups[2].Success) b.Groups.Add(group = new Group { Name = m.Groups[2].Value.Trim(), Section = m.Groups[2].Value.Trim() });
                    else b.Tables.Add(table = new Table { Section = m.Groups[1].Value });
                    continue;
                }
                int at = line.IndexOf('=');
                if (at < 0) continue;
                string key = line.Substring(0, at).Trim().ToLowerInvariant(), value = line.Substring(at + 1).Trim();
                if (key == "num_horizontal_tiles" && int.TryParse(value, out int n) && n > 0) across = n;
                else if (table != null && key == "lookup_name") { table.Name = value; int c = b.lines[i].IndexOf(';'); table.About = c < 0 ? "" : b.lines[i].Substring(c + 1).Trim(); }
                else if (table != null && key == "maps") table.Maps = Bare(b.lines[i]);
                else if (table != null && key.StartsWith("enc_")) table.Lines.Add(EncounterLine.Read(value));
                else if (group != null && key.StartsWith("type_")) group.Critters.Add(EncounterCritter.Read(value));
                else if (group != null && key == "team_num") { if (int.TryParse(value, out int team)) group.Team = team; }
                else if (group != null && key == "position") group.Position = value;
                else if (tile >= 0 && Regex.IsMatch(key, @"^\d+_\d+$"))
                {
                    string[] xy = key.Split('_'), p = value.Split(',').Select(s => s.Trim()).ToArray();
                    if (p.Length < 6) continue;
                    var s2 = new Square { Line = i, X = tile % across * Across + int.Parse(xy[0]), Y = tile / across * Down + int.Parse(xy[1]), Terrain = p[0], Fill = p[1], Often = new[] { p[2], p[3], p[4] }, Table = p[5] };
                    b.Squares[(s2.X, s2.Y)] = s2;
                }
            }
            foreach (Table t in b.Tables) t.Was = b.Text(t);
            b.ReadSaid(parts, from);
            b.given = from != null ? from.given : new HashSet<string>(b.Tables.Select(t => t.Name + "\n" + t.Was).Concat(b.Groups.Select(g => g.Name + "\n" + b.Text(g))));
            b.first = from != null ? from.first : new HashSet<string>(b.Groups.Select(g => g.Name));
            foreach (Group g in b.Groups) g.IsNew = !b.first.Contains(g.Name);
            foreach (Group g in b.Groups) g.Was = b.Text(g);
            return b;
        }

        public Square At(float x, float y) { return Squares.TryGetValue(((int)Math.Floor(x / SquareSize), (int)Math.Floor(y / SquareSize)), out Square s) ? s : null; }
        public Table TableOf(string name) { return Tables.Find(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase)); }
        public int SquaresOf(Table t) { return Squares.Values.Count(s => s.Table.Equals(t.Name, StringComparison.OrdinalIgnoreCase)); }

        private string Text(Table t) { return string.Join("\n", t.Lines.Select(l => l.Write())); }
        private string Text(Group g) { return g.Position + "\n" + string.Join("\n", g.Critters.Select(c => c.Write())); }

        /// <summary>A table of its own for a place, as a copy of the one it has.</summary>
        public Table CopyTable(Table from, string name)
        {
            var t = new Table { Name = name, About = "Copy of " + from.Name, Maps = from.Maps, Lines = from.Lines.Select(Copy).ToList() };
            Tables.Add(t);
            return t;
        }

        public string FreeName(string start, IEnumerable<string> used)
        {
            var all = new HashSet<string>(used, StringComparer.OrdinalIgnoreCase);
            for (int i = 1; ; i++) if (!all.Contains(start + i)) return start + i;
        }

        public List<string> Problems()
        {
            var list = new List<string>();
            var groups = new HashSet<string>(Groups.Select(g => g.Name.ToLowerInvariant()));
            foreach (Table t in Tables.Where(t => !given.Contains(t.Name + "\n" + Text(t))))
            {
                if (t.Lines.Count > MostLines) list.Add("Table " + t.Name + ": there is room for " + MostLines + " encounters.");
                for (int i = 0; i < t.Lines.Count; i++) if (t.Lines[i].Problem(groups) is string p) list.Add("Table " + t.Name + ", encounter " + (i + 1) + ": " + p + ".");
            }
            foreach (Group g in Groups.Where(g => !given.Contains(g.Name + "\n" + Text(g))))
            {
                if (!Regex.IsMatch(g.Name, @"^[A-Za-z0-9_]{1,28}$")) list.Add("Group " + g.Name + ": the name can have up to 28 letters, numbers and _, without spaces.");
                if (g.Critters.Count == 0) list.Add("Group " + g.Name + ": add a critter.");
                if (g.Critters.Count > MostCritters) list.Add("Group " + g.Name + ": there is room for " + MostCritters + " kinds of critters.");
                if (g.Critters.Any(c => c.Raw == null && c.Pid <= 0)) list.Add("Group " + g.Name + ": choose the critter for every row.");
            }
            foreach (string twice in Groups.GroupBy(g => g.Name.ToLowerInvariant()).Where(g => g.Count() > 1 && g.Any(x => x.IsNew)).Select(g => g.First().Name)) list.Add("There are two groups named " + twice + ".");
            foreach (Square s in Squares.Values.Where(s => TableOf(s.Table) == null).Take(3)) list.Add("A square uses the table " + s.Table + ", which is not there.");
            return list;
        }

        /// <summary>The whole file. Sections that did not change keep every letter.</summary>
        public string Write()
        {
            List<string> now = lines.ToList();
            foreach (Square s in Squares.Values)
            {
                string old = Bare(now[s.Line]), key = old.Substring(0, old.IndexOf('=')), text = key + "=" + string.Join(",", new[] { s.Terrain, s.Fill }.Concat(s.Often).Concat(new[] { s.Table }));
                if (Regex.Replace(old, @"\s", "") != text) now[s.Line] = text;
            }
            foreach (Table t in Tables.Where(t => t.Was != null && t.Was != Text(t))) Swap(now, "[" + t.Section + "]", "enc_", t.Lines.Select(l => l.Write()).ToList());
            foreach (Group g in Groups.Where(g => g.Was != null && (g.Was != Text(g) || g.Name != g.Section)))
            {
                string head = "[Encounter: " + g.Section + "]";
                Swap(now, head, "type_", g.Critters.Select(c => c.Write()).ToList());
                if (g.Name != g.Section) now[StartOf(now, head)] = "[Encounter: " + g.Name + "]";
            }
            // The game counts the tables and stops at the first gap. It looks a group up by its name.
            int next = Tables.Where(t => t.Section.Length > 0).Select(t => int.Parse(Regex.Match(t.Section, @"\d+").Value)).DefaultIfEmpty(-1).Max() + 1;
            foreach (Table t in Tables.Where(t => t.Was == null))
            {
                now.AddRange(new[] { "", "[Encounter Table " + next++ + "]", "lookup_name=" + t.Name });
                if (t.Maps != null) now.Add(t.Maps);
                now.AddRange(t.Lines.Select((l, i) => "enc_" + i.ToString("00") + "=" + l.Write()));
            }
            foreach (Group g in Groups.Where(g => g.Was == null))
            {
                now.AddRange(new[] { "", "[Encounter: " + g.Name + "]" });
                now.AddRange(g.Critters.Select((c, i) => "type_" + i.ToString("00") + "=" + c.Write()));
                now.Add("team_num=" + TeamOf(g));
                now.Add("position=" + (g.Position.Length == 0 ? "huddle, spacing:3" : g.Position));
            }
            return string.Join(end, now);
        }

        private static int StartOf(List<string> all, string section)
        {
            string s = section.Replace(" ", "");
            return all.FindIndex(l => Bare(l).Replace(" ", "").Equals(s, StringComparison.OrdinalIgnoreCase));
        }

        private static IEnumerable<string> SectionLines(List<string> all, string section) { int at = StartOf(all, section); return at < 0 ? new string[0] : all.Skip(at + 1).TakeWhile(l => !Bare(l).StartsWith("[")); }

        private static void Swap(List<string> all, string section, string key, List<string> values)
        {
            int at = StartOf(all, section), count = SectionLines(all, section).Count(), first = -1;
            if (at < 0) throw new InvalidDataException("The section " + section + " is gone from " + List + ".");
            for (int i = at + count; i > at; i--) if (Bare(all[i]).StartsWith(key, StringComparison.OrdinalIgnoreCase)) { all.RemoveAt(i); first = i; }
            if (first < 0) first = at + 1;
            all.InsertRange(first, values.Select((v, i) => key + i.ToString("00") + "=" + v));
        }

        public void Save(GameFileSystem fs)
        {
            List<string> bad = Problems();
            if (bad.Count > 0) throw new InvalidOperationException(string.Join("\n", bad.Take(20)));
            byte[] texts = SaidBytes(fs);
            GameList.Write(fs, List, Latin.GetBytes(Write()), true, false);
            if (texts != null) GameList.Write(fs, SaidList, texts, true, false);
        }
    }
}
