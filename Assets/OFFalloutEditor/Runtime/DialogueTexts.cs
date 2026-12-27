using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>
    /// Gives every line of a dialogue its number in the .MSG file. A line read from the game keeps the number it had.
    /// {player} in a line is the player's name; other braces hold a piece of script that gives a text.
    /// </summary>
    public sealed class DialogueTexts
    {
        public const string Player = "{player}";
        /// <summary>Finds a line in another text file of the game, by the number of the file and of the line. Only for showing it.</summary>
        public static Func<int, int, string> OtherLine;
        internal static readonly Regex Token = new Regex(@"\{(player|[a-z_][a-z_0-9]*\s*\([^{}]*\)|\([^{}]*\))\}", RegexOptions.IgnoreCase);

        public readonly DialogueDocument Doc;
        private readonly Dictionary<int, string> used = new Dictionary<int, string>();
        private readonly Dictionary<object, string> spoken = new Dictionary<object, string>();
        private readonly DialogueGraph graph;
        private int next;
        /// <summary>Lines that had no number of their own, by the number they get here.</summary>
        internal readonly Dictionary<int, string> Given = new Dictionary<int, string>();
        /// <summary>The line an NPC floats that does not talk any more.</summary>
        public readonly int Quiet = DialogueExport.QuietMsg;

        public DialogueTexts(DialogueGraph g)
        {
            graph = g;
            Doc = DialogueDocument.CreateNew(g.ScriptName.ToUpperInvariant() + ".MSG");
            Doc.Entries.Clear();
            next = 200 + g.Nodes.Count * 20;
            foreach (int id in g.Kept.Select(k => k.Id).Concat(g.Nodes.SelectMany(n => n.Lines.Select(l => l.Msg).Concat(n.Replies.Select(r => r.Msg)).Concat(n.Replies.SelectMany(r => r.Others.Select(o => o.Msg))).Concat(n.AllActions().Select(a => a.Msg)).Concat(new[] { n.Msg })))) next = Math.Max(next, id + 1);
            if (!g.IsFromGame) Add(DialogueExport.RefuseMsg, g.RefuseText);
            if (g.IsFromGame) Quiet = next++;

            if (g.UsesQuiet) Add(Quiet, g.QuietText);
            // A node kept whole names its lines by number, so it takes them first.
            foreach (DialogueNode n in g.Nodes.OrderBy(n => n.Code.Length > 0 ? 0 : 1))
            {
                if (n.Code.Length > 0) { Whole(n); continue; }
                spoken[n] = Say(n.NpcText, g.IsFromGame ? n.Msg : DialogueExport.NodeMsg(g, n));
                foreach (DialogueLine l in n.Lines) spoken[l] = Say(l.Text, l.Msg);
                for (int i = 0; i < n.Replies.Count; i++) spoken[n.Replies[i]] = Say(n.Replies[i].Text, g.IsFromGame ? n.Replies[i].Msg : i < 19 ? DialogueExport.ReplyMsg(g, n, i) : 0);
                foreach (DialogueLine o in n.Replies.SelectMany(r => r.Others)) spoken[o] = Say(o.Text, o.Msg);
            }
            foreach (DialogueAction a in g.AllActions().Where(a => a.HasWords)) spoken[a] = Say(a.Text, a.Msg);
            foreach (DialogueKeptLine k in g.Kept)
                if (!used.ContainsKey(k.Id)) { used[k.Id] = k.Text; Doc.Entries.Add(new DialogueEntry { Id = k.Id, Sound = k.Sound, Text = k.Text }); }
            Doc.Entries.Sort((a, b) => a.Id.CompareTo(b.Id));
        }

        /// <summary>Only lines with a number of their own can be changed in a node that is kept whole.</summary>
        private void Whole(DialogueNode n)
        {
            if (n.Msg > 0) Number(n.NpcText, n.Msg);
            foreach (DialogueLine l in n.Lines.Where(l => l.Msg > 0)) Number(l.Text, l.Msg);
            foreach (DialogueReply r in n.Replies.Where(r => r.Msg > 0)) Number(r.Text, r.Msg);
        }

        /// <summary>What the script gives to the game for a node, line or reply: a line number, or a text it puts together.</summary>
        public string Of(object part) { return spoken[part]; }

        private void Add(int id, string text)
        {
            used[id] = text = Clean(text);
            // A recorded voice goes with the words it says.
            DialogueKeptLine was = graph.Kept.FirstOrDefault(k => k.Id == id && k.Text == text);
            Doc.Entries.Add(new DialogueEntry { Id = id, Sound = was != null ? was.Sound : "", Text = text });
        }

        /// <summary>Braces end a message in the .MSG format, so they become brackets.</summary>
        public static string Clean(string s) { return (s ?? "").Replace('{', '(').Replace('}', ')').Replace("\r", "").Replace("\n", " "); }

        private int Number(string text, int wanted)
        {
            text = Clean(text);
            if (wanted <= 0 && graph.Kept.FirstOrDefault(k => Clean(k.Text) == text) is DialogueKeptLine old) wanted = old.Id;
            if (wanted <= 0 || used.TryGetValue(wanted, out string there) && there != text) { wanted = next++; Given[wanted] = text; }
            if (!used.ContainsKey(wanted)) Add(wanted, text);
            return wanted;
        }

        private string Say(string text, int wanted)
        {
            if (wanted <= 0 && graph.IsFromGame && string.IsNullOrEmpty(text)) return "0";
            MatchCollection tokens = Token.Matches(text ?? "");
            if (tokens.Count == 0) return Number(text, wanted).ToString();
            var parts = new List<string>();
            int at = 0;
            foreach (Match m in tokens)
            {
                if (m.Index > at) { parts.Add("message_str(NAME, " + Number(text.Substring(at, m.Index - at), wanted) + ")"); wanted = 0; }
                string inside = m.Groups[1].Value;
                parts.Add(m.Value.Equals(Player, StringComparison.OrdinalIgnoreCase) ? "obj_name(dude_obj)" : inside);
                at = m.Index + m.Length;
            }
            if (at < text.Length) parts.Add("message_str(NAME, " + Number(text.Substring(at), wanted) + ")");
            // A number on its own would be taken for the number of a line. A value of the script in brackets is left as it is.
            if (parts.Count > 1) return string.Join(" + ", parts);
            return Regex.IsMatch(parts[0], @"^(\(|(obj_name|message_str|sprintf|substr|critter_name|proto_data)\()") ? parts[0] : "(\"\" + " + parts[0] + ")";
        }

        /// <summary>The first part of a line that is not in braces.</summary>
        public static string FirstWords(string text) { return Token.Split(text).Where((s, i) => i % 2 == 0).FirstOrDefault(s => s.Length > 0) ?? ""; }

        /// <summary>A line as the player reads it in the test.</summary>
        public static string Shown(string text) { return Regex.Replace(text ?? "", Regex.Escape(Player), "Chosen One", RegexOptions.IgnoreCase); }

        /// <summary>The same, and where the script works out which line it takes, the first one it can take.</summary>
        public static string Shown(string text, DialogueGraph g)
        {
            if (text != null && text.Contains("{message_str(NAME,"))
                text = Regex.Replace(text, @"\{message_str\(NAME,\D*(\d+)[^{}]*\}", m => g.Kept.Find(k => k.Id == int.Parse(m.Groups[1].Value)) is DialogueKeptLine line ? "~" + line.Text : m.Value);
            // Lines of other text files, such as the replies all party members share.
            if (text != null) text = Regex.Replace(text, @"\{message_str\((?:(\d+), \D*(\d+))?[^{}]*\}", m => m.Groups[1].Success && OtherLine?.Invoke(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)) is string other ? "~" + other : "(a line the script picks)");
            return Shown(text);
        }
    }
}
