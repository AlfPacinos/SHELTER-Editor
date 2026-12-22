using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>The user's own script lines in a dialogue (the result "Run script"): checks before export, and how they are written.</summary>
    public static class DialogueScript
    {
        public const string Example = "display_msg(\"Something happens.\");";

        /// <summary>Straight quotes, plain line ends and no empty lines at the ends.</summary>
        public static string Tidy(string code)
        {
            return (code ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Replace('\u201C', '"').Replace('\u201D', '"').Replace('\u2018', '\'').Replace('\u2019', '\'').Trim('\n', ' ', '\t', '\uFEFF');
        }

        /// <summary>The code without comments, and with every text emptied, so words in them do not count.</summary>
        private static string Bare(string code, out string problem)
        {
            problem = null;
            var sb = new StringBuilder();
            for (int i = 0; i < code.Length; i++)
            {
                string two = i + 1 < code.Length ? code.Substring(i, 2) : "";
                if (two == "//") { while (i < code.Length && code[i] != '\n') i++; sb.Append('\n'); }
                else if (two == "/*")
                {
                    int end = code.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    if (end < 0) { problem = "a comment opened with /* is not closed"; return sb.ToString(); }
                    i = end + 1;
                    sb.Append(' ');
                }
                else if (code[i] == '"')
                {
                    int end = i + 1;
                    while (end < code.Length && code[end] != '"' && code[end] != '\n') end += code[end] == '\\' ? 2 : 1;
                    if (end >= code.Length || code[end] != '"') { problem = "a text in quotes is not closed"; return sb.ToString(); }
                    i = end;
                    sb.Append("\"\"");
                }
                else sb.Append(code[i]);
            }
            return sb.ToString();
        }

        private static int Words(string bare, string word) { return Regex.Matches(bare, @"\b" + word + @"\b", RegexOptions.IgnoreCase).Count; }

        /// <summary>What would stop the whole dialogue from compiling, or null. The compiler still has the last word.</summary>
        public static string Problem(string code)
        {
            string bare = Bare(Tidy(code), out string problem);
            if (problem != null) return problem;
            // Lines for the preprocessor (#define) are not statements.
            string body = string.Join("\n", bare.Split('\n').Where(l => !l.TrimStart().StartsWith("#"))).Trim();
            if (body.Length == 0) return "there is no code in it";
            if (Words(body, "procedure") > 0) return "write only the lines to run, without \"procedure\"";
            int begins = Words(body, "begin"), ends = Words(body, "end");
            if (begins != ends) return begins + " \"begin\" but " + ends + " \"end\"";
            int open = body.Count(c => c == '('), close = body.Count(c => c == ')');
            if (open != close) return open + " \"(\" but " + close + " \")\"";
            if (!body.EndsWith(";") && !Regex.IsMatch(body, @"\bend$", RegexOptions.IgnoreCase)) return "the last line does not end with ;";
            return null;
        }

        /// <summary>What would stop a test (a script condition) from compiling, or null.</summary>
        public static string TestProblem(string test)
        {
            string body = Bare(Tidy(test), out string problem).Trim();
            if (problem != null) return problem;
            if (body.Length == 0) return "there is no test in it";
            if (body.Contains(";") || body.Contains(":=")) return "write only a test, such as local_var(3) == 1";
            int open = body.Count(c => c == '('), close = body.Count(c => c == ')');
            return open != close ? open + " \"(\" but " + close + " \")\"" : null;
        }

        /// <summary>The highest local variable number the code uses, or -1.</summary>
        public static int HighestLocal(string code)
        {
            return Regex.Matches(Bare(Tidy(code), out _), @"\blocal_var\s*\(\s*(\d{1,4})\b|\bset_local_var\s*\(\s*(\d{1,4})\b", RegexOptions.IgnoreCase).Cast<Match>()
                .Select(m => int.Parse(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value)).DefaultIfEmpty(-1).Max();
        }

        /// <summary>True when the code names a local variable instead of giving its number, so the editor cannot count it.</summary>
        public static bool NamesLocal(string code) { return Regex.IsMatch(Bare(Tidy(code), out _), @"\b(set_)?local_var\s*\(\s*[A-Za-z_]", RegexOptions.IgnoreCase); }

        public static string FirstLine(string code)
        {
            string line = Tidy(code).Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0 && !l.StartsWith("//")) ?? "(empty)";
            return line.Length > 40 ? line.Substring(0, 37) + "..." : line;
        }

        /// <summary>Every script of a dialogue, with the node it is in, in the order they are numbered.</summary>
        public static List<KeyValuePair<DialogueNode, DialogueAction>> All(DialogueGraph g)
        {
            return g.Nodes.SelectMany(n => n.AllActions().Where(a => a.Kind == ActionKind.RunScript).Select(a => new KeyValuePair<DialogueNode, DialogueAction>(n, a))).ToList();
        }

        public static string ProcedureName(DialogueGraph g, DialogueAction a) { return DialogueExport.Own(g, "OwnScript" + (All(g).FindIndex(p => ReferenceEquals(p.Value, a)) + 1)); }

        /// <summary>One procedure for each script, so the variables of one do not mix with another's.</summary>
        public static void WriteBodies(DialogueGraph g, StringBuilder sb)
        {
            foreach (KeyValuePair<DialogueNode, DialogueAction> p in All(g))
                sb.Append("\r\n// Own script\r\nprocedure ").Append(ProcedureName(g, p.Value)).Append(" begin\r\n").Append(string.Join("\r\n", Tidy(p.Value.Text).Split('\n').Select(l => l.TrimStart().StartsWith("#") ? l.TrimStart() : "   " + l.TrimEnd()))).Append("\r\nend\r\n");
        }
    }
}
