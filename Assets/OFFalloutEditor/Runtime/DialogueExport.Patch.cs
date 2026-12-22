using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>
    /// Changing single nodes of a game script. The dialogue is compiled as usual, but only the nodes that differ are taken from the
    /// result; the rest of the script keeps the code it has.
    /// </summary>
    public static partial class DialogueExport
    {
        /// <summary>What each node does, by its procedure. With words, also what is said in it.</summary>
        public static Dictionary<string, string> NodeTexts(DialogueGraph g, bool words)
        {
            var t = new DialogueTexts(g);
            var all = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (DialogueNode n in g.Nodes)
            {
                var sb = new StringBuilder();
                WriteNode(g, sb, t, n);
                // The first line of a node is its title, as a comment.
                string text = Regex.Replace(sb.ToString(), @"^\s*//[^\r\n]*", "");
                // Numbers and names that the export makes up can differ between two versions of a script. What they stand for counts.
                text = Regex.Replace(text, @"\bNAME, (random\()?(\d+)", m => t.Given.TryGetValue(int.Parse(m.Groups[2].Value), out string said) ? "NAME, \"" + said + "\"" : m.Value);
                for (int i = n.Replies.Count - 1; i >= 0; i--) text = Regex.Replace(text, @"\b" + ReplyProc(g, n, i) + @"\b", "reply " + i);
                text = Regex.Replace(text, @"\b" + EndName(g) + @"\b", "the end");
                foreach (string own in new[] { "GoBack", "RememberNode" }) text = text.Replace("call " + Own(g, own) + ";", "call " + own + ";");
                foreach (DialogueAction a in n.AllActions()) if (a.Kind == ActionKind.RunScript) text = text.Replace("call " + DialogueScript.ProcedureName(g, a) + ";", "") + "\n" + a.Text;
                if (words) text += "\n" + string.Join("\n", WordsOf(n));
                all[Proc(g, n.Id)] = text;
            }
            return all;
        }

        private static IEnumerable<string> WordsOf(DialogueNode n)
        {
            return new[] { n.NpcText }.Concat(n.Lines.Select(l => l.Text)).Concat(n.Replies.SelectMany(r => new[] { r.Text }.Concat(r.Others.Select(o => o.Text)))).Concat(n.AllActions().Where(a => a.HasWords).Select(a => a.Text));
        }

        public static string NodeName(DialogueGraph g, DialogueNode n) { return Proc(g, n.Id); }

        /// <summary>The nodes that are not as the game has them, and those that were deleted.</summary>
        internal static List<string> Changed(DialogueGraph g, DialogueGraph game, bool words, out List<string> gone)
        {
            Dictionary<string, string> now = NodeTexts(g, words), was = NodeTexts(game, words);
            gone = was.Keys.Where(k => !now.ContainsKey(k)).ToList();
            return now.Where(n => !was.TryGetValue(n.Key, out string old) || old != n.Value).Select(n => n.Key).ToList();
        }

        /// <summary>The game's script with only the changed nodes replaced. made is the whole dialogue, compiled without optimizing.</summary>
        public static byte[] Patch(byte[] script, byte[] made, DialogueGraph g, DialogueGraph game)
        {
            ScriptCode old = ScriptCode.Read(script), all = ScriptCode.Read(made);
            CheckVariables(g, all);
            var link = new ScriptLink(old, all);
            var changed = new List<string>(Changed(g, game, false, out List<string> gone));
            foreach (string p in changed.Concat(gone)) if (old.Find(p) != null) link.Replace(p, p);
            // What happens around the talk is only taken when the dialogue needs it.
            bool head = g.Head != game.Head || g.Background != game.Background;
            bool talk = g.UsesQuiet || g.UsesShop || g.UsesFollower || g.UsesGoBack || g.Nodes.Where(n => changed.Contains(Proc(g, n.Id))).SelectMany(n => n.AllActions()).Any(a => a.Kind == ActionKind.Combat);
            var opens = head ? old.Procedures.Where(p => DialogueImport.OpensWindow(p)).Select(p => p.Name).ToList() : new List<string>();
            foreach (string p in Wrapped)
            {
                bool wraps = Wraps(g, p) && (p != Wrapped[0] || talk);
                if (!wraps) continue;
                if (old.Find(p) == null) { link.Add(p); continue; }
                if (!opens.RemoveAll(o => Same(o, p)).Equals(1)) link.KeepAs(p, Own(g, GamePrefix + p));
                link.Replace(p, p);
            }
            foreach (string p in opens) link.Replace(p, Wrapped.Any(w => Same(w, p)) && Wraps(g, p) ? Own(g, GamePrefix + p) : p);
            byte[] result = link.Write();
            link.Check(result);
            return result;
        }

        /// <summary>Variables are found by name. A compiler that leaves some out makes the names useless.</summary>
        private static void CheckVariables(DialogueGraph g, ScriptCode made)
        {
            var names = new HashSet<string>(Regex.Matches(WriteSsl(g), @"^variable (\w+)", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value), StringComparer.OrdinalIgnoreCase);
            ScriptVariable odd = made.Globals.FirstOrDefault(v => !names.Contains(v.Name));
            if (odd != null || made.Globals.Count != names.Count) throw new InvalidDataException("The compiler did not keep the names of the script's variables, so single nodes cannot be replaced. Turn off \"Change only the nodes I edited\" to export the whole dialogue.");
        }

        /// <summary>The game's text file with only the changed and new lines written.</summary>
        public static byte[] PatchWords(byte[] words, DialogueGraph g, DialogueGraph game)
        {
            DialogueDocument doc = DialogueDocument.Read(g.ScriptName + ".MSG", words);
            var was = new Dictionary<int, DialogueEntry>();
            foreach (DialogueEntry e in WriteMsg(game).Entries) was[e.Id] = e;
            foreach (DialogueEntry e in WriteMsg(g).Entries)
            {
                DialogueEntry there = doc.Entries.Find(x => x.Id == e.Id);
                if (there != null && was.TryGetValue(e.Id, out DialogueEntry old) && old.Text == e.Text) continue;
                if (there != null) { there.Text = e.Text; there.Sound = e.Sound; continue; }
                int at = doc.Entries.FindLastIndex(x => x.Id < e.Id);
                doc.Entries.Insert(at + 1, new DialogueEntry { Id = e.Id, Text = e.Text, Sound = e.Sound });
            }
            return doc.WriteBytes();
        }

        /// <summary>Compiles the whole dialogue beside the sources and gives the result. log tells what went wrong when it is null.</summary>
        public static byte[] CompileWhole(DialogueGraph g, string folder, string compilerPath, out string log)
        {
            Directory.CreateDirectory(folder);
            string ssl = Path.Combine(folder, g.ScriptName.ToLowerInvariant() + ".whole.ssl"), made = Path.ChangeExtension(ssl, ".int");
            try
            {
                if (File.Exists(made)) File.Delete(made);
                File.WriteAllBytes(ssl, Encoding.GetEncoding(28591).GetBytes(WriteSsl(g)));
                log = RunCompiler(compilerPath, ssl, made, out bool ok, 30000, 0);
                return ok ? File.ReadAllBytes(made) : null;
            }
            finally
            {
                if (File.Exists(ssl)) File.Delete(ssl);
                if (File.Exists(made)) File.Delete(made);
            }
        }

        internal static void WritePatched(string path, byte[] data) { WriteOwn(path, data); }
        internal static bool WroteIt(string path) { return IsOwn(path); }
    }
}
