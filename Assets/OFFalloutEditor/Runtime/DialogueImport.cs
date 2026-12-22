using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>
    /// Opens a dialogue of the game in the designer. The words are in text\english\dialog\NAME.MSG and how the talk goes is in the
    /// compiled scripts\NAME.int, so both are read. The rest of the NPC's script is kept as it is for the export.
    /// </summary>
    public sealed partial class DialogueImport
    {
        public const string HeadName = "DLG_HEAD", BackName = "DLG_BACK";
        private readonly ScriptCode code;
        private readonly ScriptEffects effects;
        private readonly ScriptText text = new ScriptText();
        private readonly Dictionary<int, DialogueEntry> lines = new Dictionary<int, DialogueEntry>();
        private readonly HashSet<string> speakers = new HashSet<string>(StringComparer.OrdinalIgnoreCase), entries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> newVariables = new List<string>();
        private readonly DialogueGraph graph;
        private readonly int own;
        private ScriptProcedure current;
        private int guardCount;

        /// <summary>Nodes kept as the game has them, with the reason.</summary>
        public readonly List<string> Whole = new List<string>();

        /// <summary>Scripts of scripts.lst that talk in the dialogue window, by their line (from 0).</summary>
        public static bool HasDialogue(GameFileSystem fs, string script)
        {
            string path = "scripts/" + Path.ChangeExtension(script, ".int");
            return fs.FileExists(path) && ScriptCode.Talks(fs.ReadFile(path));
        }

        public static string NameOf(string scriptsLine) { return Path.GetFileNameWithoutExtension(scriptsLine.Split(' ', ';', '\t', '#')[0].Trim()); }

        public static DialogueGraph Open(GameFileSystem fs, int index, string scriptsLine) { return Open(fs, index, scriptsLine, out _); }

        public static DialogueGraph Open(GameFileSystem fs, int index, string scriptsLine, out DialogueImport import)
        {
            string name = NameOf(scriptsLine);
            string script = "scripts/" + name + ".int", words = DialogueDocument.Folder + "/" + name + ".msg";
            if (!fs.FileExists(script)) throw new FileNotFoundException("The game has no compiled script " + name + ".int.");
            if (!fs.FileExists(words)) throw new FileNotFoundException("The game has no text file " + name + ".msg for this script.");
            return Open(fs.ReadFile(script), fs.ReadFile(words), index, scriptsLine, out import);
        }

        /// <summary>From the script and the text file themselves.</summary>
        public static DialogueGraph Open(byte[] script, byte[] words, int index, string scriptsLine, out DialogueImport import)
        {
            string name = NameOf(scriptsLine);
            import = new DialogueImport(ScriptCode.Read(script), DialogueDocument.Read(name + ".MSG", words), index);
            Match comment = Regex.Match(scriptsLine, @";([^#]*)"), locals = Regex.Match(scriptsLine, @"local_vars\s*=\s*(\d+)", RegexOptions.IgnoreCase);
            import.graph.ScriptName = name.ToUpperInvariant();
            import.graph.NpcName = comment.Success && comment.Groups[1].Value.Trim().Length > 0 ? comment.Groups[1].Value.Trim() : name;
            import.graph.GameLocals = locals.Success ? int.Parse(locals.Groups[1].Value) : 0;
            return import.graph;
        }

        private DialogueImport(ScriptCode script, DialogueDocument words, int index)
        {
            code = script;
            own = index + 1;
            graph = new DialogueGraph { ScriptIndex = index, RefuseText = "" };
            ScriptProcedure bad = code.Unread.FirstOrDefault();
            if (bad != null) throw new InvalidDataException("The procedure " + bad.Name + " of this script cannot be read: " + bad.Problem + ". The script is left as it is. You can still change its words in the Dialogue tab.");
            foreach (DialogueEntry e in words.Entries) if (!lines.ContainsKey(e.Id)) { lines[e.Id] = e; graph.Kept.Add(new DialogueKeptLine { Id = e.Id, Sound = e.Sound, Text = e.Text }); }
            effects = new ScriptEffects(code);
            text.OwnList = own;
            text.LocalName = e => current == null || e.Number >= 0 && inside ? e.Name : current.Name + "_" + e.Name;
            RenameHelpers();
            FindSpeakers();
            if (speakers.Count == 0) throw new InvalidDataException("This script has no dialogue window: the NPC only floats lines over its head. You can change those in the text file.");
            ReadHead();
            foreach (ScriptProcedure p in code.Procedures.Where(p => speakers.Contains(p.Name))) Add(p);
            LinkReplies();
            ReadStarts();
            Fold();
            graph.NodeProcedures = graph.Nodes.Select(n => n.Procedure).ToList();
            graph.Rest = WriteRest();
            graph.Arrange();
        }

        private bool inside;

        /// <summary>Variables of the script that are named like the export's own get another name.</summary>
        private void RenameHelpers()
        {
            text.GlobalName = e => e.Kind == ExprKind.Global && e.Number >= 0 && Regex.IsMatch(e.Name, "^" + DialogueExport.OwnNames + "$", RegexOptions.IgnoreCase) ? e.Name + "_game" : e.Name;
        }

        /// <summary>Every procedure that says or offers something, itself or through another. The ones that open the window are not nodes.</summary>
        private void FindSpeakers()
        {
            foreach (ScriptProcedure p in code.Procedures) if (OpensWindow(p) || AllSteps(p.Steps).Any(s => s.Kind == StepKind.Do && s.Value.Is("gsay_start"))) entries.Add(p.Name);
            var calls = code.Procedures.Where(p => p.HasBody && !entries.Contains(p.Name)).ToDictionary(p => p, p => AllSteps(p.Steps).Where(s => s.Kind == StepKind.Do && s.Value.Kind == ExprKind.Procedure).Select(s => s.Value.Name).ToList());
            foreach (ScriptProcedure p in calls.Keys) if (AllSteps(p.Steps).Any(IsSpeech)) speakers.Add(p.Name);
            for (bool more = true; more;)
            {
                more = false;
                foreach (var c in calls) if (!speakers.Contains(c.Key.Name) && c.Value.Any(speakers.Contains)) more |= speakers.Add(c.Key.Name);
            }
            // A part of the script that the game starts itself is never a node.
            speakers.RemoveWhere(n => n.EndsWith("_p_proc", StringComparison.OrdinalIgnoreCase) || n.Equals("start", StringComparison.OrdinalIgnoreCase) || code.Find(n).ArgCount > 0);
        }

        internal static bool OpensWindow(ScriptProcedure p) { return AllSteps(p.Steps).Any(s => s.Kind == StepKind.Do && s.Value.Is("start_gdialog")); }

        /// <summary>The talking head stands in the command that opens the window; there it becomes a name the designer can set.</summary>
        private void ReadHead()
        {
            List<ScriptExpr> opens = code.Procedures.SelectMany(p => AllSteps(p.Steps)).Where(s => s.Kind == StepKind.Do && s.Value.Is("start_gdialog")).Select(s => s.Value).ToList();
            if (opens.Count == 0) return;
            graph.HeadIsSet = OneNumber(opens, 3, HeadName, ref graph.Head);
            graph.BackgroundIsSet = OneNumber(opens, 4, BackName, ref graph.Background);
        }

        /// <summary>When every command that opens the window has the same number there, the name takes its place.</summary>
        private static bool OneNumber(List<ScriptExpr> opens, int part, string name, ref int value)
        {
            if (!opens[0].Args[part].IsNumber(out int first) || opens.Any(o => !o.Args[part].IsNumber(out int n) || n != first)) return false;
            foreach (ScriptExpr o in opens) o.Args[part] = new ScriptExpr { Kind = ExprKind.Shared, Name = name };
            value = first;
            return true;
        }

        /// <summary>Which node opens the talk. Only for the test and the START marks: the export keeps the script's own start.</summary>
        private void ReadStarts()
        {
            current = null;
            var all = new List<Atom>();
            foreach (ScriptProcedure p in code.Procedures.Where(p => p.Name.Equals("talk_p_proc", StringComparison.OrdinalIgnoreCase)).Concat(code.Procedures.Where(p => entries.Contains(p.Name))))
            {
                if (all.Any(a => a.Kind == AtomKind.Go)) break;
                current = p;
                StartsOf(p.Steps, new List<Guard>(), all, 0);
            }
            List<Atom> goes = all.Where(a => a.Kind == AtomKind.Go).ToList();
            for (int i = 0; i < goes.Count; i++)
            {
                DialogueNode n = NodeOf(goes[i].E.Name);
                if (n == null) continue;
                var s = new DialogueStart { Node = n.Id };
                foreach (Guard g in Reduce(goes[i], goes.Take(i).ToList())) AddConditions(s.Conditions, g.Test, g.No);
                graph.Starts.Add(s);
                if (s.Conditions.Count == 0) break;
            }
            current = null;
        }

        private void StartsOf(List<ScriptStep> steps, List<Guard> guards, List<Atom> to, int depth)
        {
            foreach (ScriptStep s in steps)
            {
                if (CallsNode(s)) to.Add(new Atom { Kind = AtomKind.Go, Step = s, Guards = guards });
                else if (s.Kind == StepKind.Do && s.Value.Kind == ExprKind.Procedure && depth < 4 && code.Find(s.Value.Name) is ScriptProcedure p && (entries.Contains(p.Name) || AllSteps(p.Steps).Any(CallsNode))) StartsOf(p.Steps, guards, to, depth + 1);
                else if (s.Kind == StepKind.If)
                {
                    int id = ++guardCount;
                    StartsOf(s.Then, new List<Guard>(guards) { new Guard { Id = id, Test = s.Value } }, to, depth);
                    StartsOf(s.Else, new List<Guard>(guards) { new Guard { Id = id, Test = s.Value, No = true } }, to, depth);
                }
            }
        }

        private DialogueNode NodeOf(string procedure) { return graph.Nodes.FirstOrDefault(n => string.Equals(n.Procedure, procedure, StringComparison.OrdinalIgnoreCase)); }

        /// <summary>Everything that is not a node, as source.</summary>
        private string WriteRest()
        {
            var nodes = new HashSet<string>(graph.NodeProcedures, StringComparer.OrdinalIgnoreCase);
            var keep = code.Procedures.Where(p => p.IsNamed && !speakers.Contains(p.Name)).ToList();
            // A node that became part of a reply is still needed when the rest of the script calls it.
            var called = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DialogueNode n in graph.Nodes.Where(n => n.Code.Length > 0)) foreach (Match m in Regex.Matches(n.Code, @"\w+")) called.Add(m.Value);
            for (int i = 0; i < keep.Count; i++)
            {
                foreach (string c in Mentions(keep[i].Steps).Concat(i == 0 ? called : Enumerable.Empty<string>()))
                    if (speakers.Contains(c) && !nodes.Contains(c) && keep.All(k => !k.Name.Equals(c, StringComparison.OrdinalIgnoreCase))) keep.Add(code.Find(c));
            }
            var sb = new StringBuilder();
            text.Variables(sb, code);
            foreach (string v in newVariables.Distinct()) sb.Append("variable ").Append(v).Append(";\r\n");
            foreach (ScriptProcedure p in keep) sb.Append(text.Head(p)).Append(";\r\n");
            foreach (ScriptProcedure p in keep.Where(p => p.HasBody)) text.Procedure(sb, p);
            return sb.ToString().Replace("\r\n", "\n");
        }

        private static IEnumerable<string> Mentions(IEnumerable<ScriptStep> steps)
        {
            return AllSteps(steps).SelectMany(s => new[] { s.Value, s.Target }).Where(e => e != null).SelectMany(Mentions);
        }

        private static IEnumerable<string> Mentions(ScriptExpr e) { return e.Args.SelectMany(Mentions).Concat(e.Kind == ExprKind.Procedure ? new[] { e.Name } : new string[0]); }
    }
}
