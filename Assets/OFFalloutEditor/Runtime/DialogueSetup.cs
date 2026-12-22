using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>
    /// Makes a new dialogue known to the game. The game finds a script, and the text with the same name, by a line in
    /// scripts.lst. Each new script needs its line once; later changes only need the export.
    /// </summary>
    public static class DialogueSetup
    {
        public const string List = "scripts/scripts.lst";
        private const string Locals = @"local_vars\s*=\s*(\d+)";
        private static readonly Encoding Latin = Encoding.GetEncoding(28591);

        public static string[] Lines(GameFileSystem fs)
        {
            byte[] data = fs.ReadFile(List);
            if (data == null) throw new FileNotFoundException("The game has no " + List + ".");
            return ProtoDatabase.SplitLines(data);
        }

        /// <summary>The line, from 0, of the script with exactly this name; -1 when the game has none.</summary>
        public static int LineOf(IList<string> lines, string name)
        {
            for (int i = 0; i < lines.Count; i++) if (IsLineOf(lines, i, name)) return i;
            return -1;
        }

        public static bool IsLineOf(IList<string> lines, int index, string name)
        {
            return index >= 0 && index < lines.Count && !string.IsNullOrEmpty(name) && string.Equals(DialogueImport.NameOf(lines[index] ?? ""), name.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        public static int LocalsOf(string line)
        {
            Match m = Regex.Match(line, Locals, RegexOptions.IgnoreCase);
            return m.Success && line.Contains("#") ? int.Parse(m.Groups[1].Value) : 0;
        }

        /// <summary>The game reads ".int", "#" and "local_vars=" in small letters, and no more than 259 letters of a line.</summary>
        public static string NewLine(DialogueGraph g)
        {
            string about = new string((g.NpcName ?? "").Select(c => c < ' ' || c > '~' || c == '#' || c == ';' ? ' ' : c).ToArray()).Trim();
            if (about.Length > 60) about = about.Substring(0, 60).Trim();
            return (g.ScriptName.Trim().ToUpperInvariant() + ".int").PadRight(16) + "; " + about.PadRight(44) + " # local_vars=" + g.LocalVarCount();
        }

        private static string WithLocals(string line, int count)
        {
            string value = "local_vars=" + count;
            if (!line.Contains("#")) return Regex.Replace(line, Locals, "", RegexOptions.IgnoreCase).TrimEnd() + " # " + value;
            return Regex.IsMatch(line, Locals, RegexOptions.IgnoreCase) ? Regex.Replace(line, Locals, value, RegexOptions.IgnoreCase) : line.TrimEnd() + " " + value;
        }

        /// <summary>The list as it will be after Apply: with the script's line, and room for all its local variables.</summary>
        public static string Planned(IList<string> lines, DialogueGraph g)
        {
            var now = lines.ToList();
            if (!IsLineOf(now, g.ScriptIndex, g.ScriptName)) now.Add(NewLine(g));
            else if (LocalsOf(now[g.ScriptIndex]) < g.LocalVarCount()) now[g.ScriptIndex] = WithLocals(now[g.ScriptIndex], g.LocalVarCount());
            return string.Join("\n", now);
        }

        /// <summary>Adds the line of a new script at the end of the list and returns its number, from 0.</summary>
        public static int Add(GameFileSystem fs, DialogueGraph g)
        {
            string[] lines = Lines(fs);
            if (LineOf(lines, g.ScriptName) >= 0) throw new InvalidOperationException("The game already has a script named " + g.ScriptName + ".");
            GameList.Append(fs, List, new[] { NewLine(g) });
            return lines.Length;
        }

        /// <summary>Gives the script's line enough local variables. The number never goes down. All other bytes stay the same.</summary>
        public static bool RaiseLocals(GameFileSystem fs, DialogueGraph g)
        {
            string text = Latin.GetString(fs.ReadFile(List));
            string[] raw = text.Split('\n');
            if (!IsLineOf(raw, g.ScriptIndex, g.ScriptName) || LocalsOf(raw[g.ScriptIndex]) >= g.LocalVarCount()) return false;
            string line = raw[g.ScriptIndex], end = line.EndsWith("\r") ? "\r" : "";
            raw[g.ScriptIndex] = WithLocals(line.TrimEnd('\r'), g.LocalVarCount()) + end;
            GameList.Write(fs, List, Latin.GetBytes(string.Join("\n", raw)), true, false);
            return true;
        }

        /// <summary>
        /// Exports the dialogue and makes the game know it. A new script gets its line only after it compiled: a line with no
        /// script behind it can stop the game.
        /// </summary>
        public static string Export(GameFileSystem fs, DialogueGraph g, string gameRoot, string compilerPath) { return Export(fs, g, gameRoot, compilerPath, out _); }

        public static string Export(GameFileSystem fs, DialogueGraph g, string gameRoot, string compilerPath, out bool compiled)
        {
            string[] lines = Lines(fs);
            string planned = Planned(lines, g), name = g.ScriptName.ToLowerInvariant();
            var writes = new List<string> { "scripts/" + name + ".int", "text/english/dialog/" + name + ".msg" };
            if (planned != string.Join("\n", lines)) writes.Add(List);
            fs.NeedVisible(writes.ToArray());
            if (IsLineOf(lines, g.ScriptIndex, g.ScriptName))
            {
                bool raised = RaiseLocals(fs, g);
                return DialogueExport.Export(g, gameRoot, compilerPath, planned, out compiled, fs.WriteFolder) + (raised ? "\nGave line " + g.ScriptIndex + " of scripts.lst room for " + g.LocalVarCount() + " local variables." : "");
            }
            if (LineOf(lines, g.ScriptName) >= 0) throw new InvalidOperationException("The game already has a script named " + g.ScriptName + ".");
            int before = g.ScriptIndex;
            bool done = false;
            try
            {
                g.ScriptIndex = lines.Length;
                string report = DialogueExport.Export(g, gameRoot, compilerPath, planned, out compiled, fs.WriteFolder);
                if (!compiled) return report + "\n\nThe script was not added to the game's list, because it did not compile.";
                if (Add(fs, g) != g.ScriptIndex) throw new IOException("The game's script list changed meanwhile. Export again.");
                done = true;
                return report + "\nAdded " + g.ScriptName.ToUpperInvariant() + " to scripts.lst, line " + g.ScriptIndex + ". This was needed only once.";
            }
            finally { if (!done) g.ScriptIndex = before; }
        }
    }
}
