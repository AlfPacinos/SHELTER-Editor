using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>What one compiled script does with numbers that belong to the rest of the game: quest variables, items, maps, text lines.</summary>
    public sealed class ScriptFacts
    {
        public string Name = "";
        /// <summary>Values it gives to global variables. A null value is worked out while it runs.</summary>
        public readonly List<(int gvar, int? value)> Sets = new List<(int, int?)>();
        /// <summary>Comparisons with a fixed number, such as "variable 5 is at least 2".</summary>
        public readonly List<(int gvar, string op, int value)> Asks = new List<(int, string, int)>();
        public readonly SortedSet<int> Globals = new SortedSet<int>(), Pids = new SortedSet<int>(), Maps = new SortedSet<int>();
        /// <summary>Text lines it shows: the script whose text file it is (counted from 1), and the line.</summary>
        public readonly HashSet<(int list, int line)> Lines = new HashSet<(int, int)>();

        /// <summary>Null when the file is not a script that can be read.</summary>
        public static ScriptFacts Of(string name, byte[] data)
        {
            ScriptCode code;
            try { code = ScriptCode.Read(data); } catch (InvalidDataException) { return null; }
            var f = new ScriptFacts { Name = name };
            foreach (ScriptProcedure p in code.Procedures) f.Look(p.Steps);
            return f;
        }

        private void Look(IEnumerable<ScriptStep> steps)
        {
            foreach (ScriptStep s in steps)
            {
                Look(s.Value);
                Look(s.Target);
                Look(s.Then);
                Look(s.Else);
            }
        }

        private void Look(ScriptExpr e)
        {
            if (e == null) return;
            foreach (ScriptExpr a in e.Args) Look(a);
            if (e.Kind != ExprKind.Command) return;
            if (e.Is("global_var", 1) && e.Args[0].IsNumber(out int g)) Globals.Add(g);
            else if (e.Is("set_global_var", 2) && e.Args[0].IsNumber(out g)) { Globals.Add(g); Sets.Add((g, e.Args[1].IsNumber(out int v) ? v : (int?)null)); }
            else if (e.Is("message_str", 2) && e.Args[0].IsNumber(out int list) && e.Args[1].IsNumber(out int line)) Lines.Add((list, line));
            else if ((e.Is("create_object_sid") || e.Is("create_object")) && e.Args[0].IsNumber(out int pid)) Pids.Add(pid);
            else if (e.Is("load_map") && e.Args[0].IsNumber(out int map)) Maps.Add(map);
            else if (e.Args.Count == 2 && (e.Name == "==" || e.Name == ">=" || e.Name == ">" || e.Name == "<" || e.Name == "<=" || e.Name == "!="))
            {
                bool turned = e.Args[1].Is("global_var", 1);
                ScriptExpr asked = e.Args[turned ? 1 : 0], number = e.Args[turned ? 0 : 1];
                if (!asked.Is("global_var", 1) || !asked.Args[0].IsNumber(out g) || !number.IsNumber(out int than)) return;
                string op = !turned ? e.Name : e.Name == ">=" ? "<=" : e.Name == "<=" ? ">=" : e.Name == ">" ? "<" : e.Name == "<" ? ">" : e.Name;
                Asks.Add((g, op, than));
            }
        }
    }

    /// <summary>Every script of the game, read once, to follow a quest through them.</summary>
    public sealed class QuestPaths
    {
        public readonly List<ScriptFacts> Scripts = new List<ScriptFacts>();
        public bool Done;
        private readonly GameFileSystem fs;

        public QuestPaths(GameFileSystem fs) { this.fs = fs; }

        public IEnumerator<string> Run()
        {
            string[] lines = DialogueSetup.Lines(fs);
            for (int i = 0; i < lines.Length; i++)
            {
                if (i % 10 == 0) yield return "Reading script " + (i + 1) + " of " + lines.Length;
                string name = DialogueImport.NameOf(lines[i]);
                byte[] data = name.Length == 0 ? null : fs.ReadFile("scripts/" + name + ".int");
                ScriptFacts f = data == null ? null : ScriptFacts.Of(name, data);
                if (f != null) Scripts.Add(f);
            }
            // Global scripts of sfall have no line in the list.
            foreach (string file in fs.NamesIn("scripts").Where(n => n.StartsWith("gl", StringComparison.OrdinalIgnoreCase) && n.EndsWith(".int", StringComparison.OrdinalIgnoreCase)).ToList())
            {
                yield return "Reading " + file;
                byte[] data = fs.ReadFile("scripts/" + file);
                ScriptFacts f = data == null ? null : ScriptFacts.Of(Path.GetFileNameWithoutExtension(file).ToLowerInvariant(), data);
                if (f != null && Scripts.All(s => !s.Name.Equals(f.Name, StringComparison.OrdinalIgnoreCase))) Scripts.Add(f);
            }
            Done = true;
        }

        /// <summary>Names every stage that the scripts use between shown and done and that has no name yet. Returns how many.</summary>
        public int AddStages(QuestBook book)
        {
            int added = 0;
            foreach (Quest q in book.Quests)
            {
                IEnumerable<int> used = Scripts.SelectMany(s => s.Sets.Where(x => x.gvar == q.Gvar && x.value != null).Select(x => x.value.Value)
                    .Concat(s.Asks.Where(a => a.gvar == q.Gvar).Select(a => a.value)));
                foreach (int v in used.Distinct().OrderBy(v => v).ToList())
                {
                    if (v <= q.Display || v >= q.Completed || v == q.Failed || q.Stages.Any(s => s.Value == v)) continue;
                    q.Stages.Add(new QuestStage { Value = v, Name = "Stage " + v });
                    added++;
                }
            }
            return added;
        }

        public sealed class Report
        {
            /// <summary>Every script that sets or checks the quest's variable, with what it does.</summary>
            public readonly List<(string name, string what)> Users = new List<(string, string)>();
            public readonly List<string> Problems = new List<string>();
        }

        public Report Of(Quest q, int start)
        {
            var r = new Report();
            var sets = Scripts.SelectMany(s => s.Sets.Where(x => x.gvar == q.Gvar).Select(x => (x.value, s.Name))).ToList();
            foreach (ScriptFacts s in Scripts.Where(x => x.Sets.Any(v => v.gvar == q.Gvar) || x.Asks.Any(a => a.gvar == q.Gvar))
                .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
            {
                var parts = new List<string>();
                List<int> values = s.Sets.Where(x => x.gvar == q.Gvar && x.value != null).Select(x => x.value.Value).Distinct().OrderBy(v => v).ToList();
                if (values.Count > 0) parts.Add("sets stage " + string.Join(", ", values));
                if (s.Sets.Any(x => x.gvar == q.Gvar && x.value == null)) parts.Add("sets the stage while it runs");
                List<string> asks = s.Asks.Where(a => a.gvar == q.Gvar).Select(a => a.op == "==" ? a.value.ToString() : a.op + " " + a.value)
                    .Distinct().OrderBy(a => a, StringComparer.Ordinal).ToList();
                if (asks.Count > 0) parts.Add("checks stage " + string.Join(", ", asks));
                r.Users.Add((s.Name, string.Join("; ", parts)));
            }
            if (sets.Count == 0) { r.Problems.Add("No script moves this quest forward."); return r; }
            // A stage that is worked out, such as "one more", can be any.
            if (sets.Any(x => x.value == null)) return r;
            int most = Math.Max(start, sets.Max(x => x.value.Value));
            if (most < q.Display) r.Problems.Add("The Pip-Boy never shows it: it appears at stage " + q.Display + ", and the highest stage a script sets is " + most + ".");
            else if (most < q.Completed) r.Problems.Add("It can never be done: that is stage " + q.Completed + ", and the highest stage a script sets is " + most + ".");
            var can = new HashSet<int>(sets.Select(x => x.value.Value)) { start };
            foreach (var g in Scripts.SelectMany(s => s.Asks.Where(a => a.gvar == q.Gvar && a.op == "==" && !can.Contains(a.value)).Select(a => (a.value, s.Name))).GroupBy(x => x.value).OrderBy(g => g.Key))
                r.Problems.Add(string.Join(", ", g.Select(x => x.Name).Distinct()) + " asks for stage " + g.Key + ", which no script sets.");
            return r;
        }
    }
}
