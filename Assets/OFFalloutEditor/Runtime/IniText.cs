using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>A settings file that keeps every line, comment and letter as it is, except for the value that is changed.</summary>
    public sealed class IniText
    {
        private static readonly Encoding Latin = Encoding.GetEncoding(28591);
        private readonly List<string> lines;
        private readonly string newLine;

        public IniText(string text)
        {
            newLine = text.Contains("\r\n") || !text.Contains("\n") ? "\r\n" : "\n";
            lines = text.Replace("\r\n", "\n").Split('\n').ToList();
        }

        private IniText(IniText from) { lines = from.lines.ToList(); newLine = from.newLine; }

        public static IniText Read(byte[] data) { return new IniText(Latin.GetString(data)); }
        public byte[] Write() { return Latin.GetBytes(string.Join(newLine, lines)); }
        public IniText Clone() { return new IniText(this); }

        private static string SectionOf(string line)
        {
            string t = line.Trim();
            int end = t.IndexOf(']');
            return t.StartsWith("[", StringComparison.Ordinal) && end > 0 ? t.Substring(1, end - 1).Trim() : null;
        }

        /// <summary>The first line of a section, or -1. The game reads only the first of two with the same name.</summary>
        private int Start(string section)
        {
            return lines.FindIndex(l => string.Equals(SectionOf(l), section, StringComparison.OrdinalIgnoreCase));
        }

        private int End(int start)
        {
            int i = start + 1;
            while (i < lines.Count && SectionOf(lines[i]) == null) i++;
            return i;
        }

        private int Find(string section, string key)
        {
            int at = Start(section);
            if (at < 0) return -1;
            for (int i = at + 1; i < End(at); i++)
            {
                int eq = lines[i].IndexOf('=');
                if (eq > 0 && string.Equals(lines[i].Substring(0, eq).Trim(), key, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        public bool Has(string section) { return Start(section) >= 0; }
        public IEnumerable<string> Sections() { return lines.Select(SectionOf).Where(s => s != null); }

        /// <summary>The value as it stands in the file, or null.</summary>
        public string Get(string section, string key)
        {
            int i = Find(section, key);
            return i < 0 ? null : lines[i].Substring(lines[i].IndexOf('=') + 1).Trim();
        }

        /// <summary>A number, read as the game reads it: digits at the start count, a comment behind them does not.</summary>
        public int? Number(string section, string key)
        {
            string text = Get(section, key);
            if (text == null) return null;
            int n = 0;
            while (n < text.Length && (char.IsDigit(text[n]) || n == 0 && (text[n] == '-' || text[n] == '+'))) n++;
            if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                string hex = new string(text.Skip(2).TakeWhile(Uri.IsHexDigit).ToArray());
                return int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int h) ? h : 0;
            }
            return int.TryParse(text.Substring(0, n), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;
        }

        /// <summary>Changes a value, or adds it at the end of its section. A comment behind a number stays.</summary>
        public void Set(string section, string key, string value)
        {
            int i = Find(section, key);
            if (i >= 0)
            {
                int eq = lines[i].IndexOf('=');
                string was = lines[i].Substring(eq + 1);
                int note = was.IndexOf(';');
                bool number = int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
                string tail = number && note >= 0 ? was.Substring(was.Substring(0, note).TrimEnd().Length) : "";
                lines[i] = lines[i].Substring(0, eq + 1) + value + tail;
                return;
            }
            int at = Start(section);
            if (at < 0) throw new InvalidOperationException("There is no part [" + section + "].");
            // Behind the last filled line, so the empty lines and comments before the next section stay where they are.
            int to = at + 1;
            for (int n = at + 1; n < End(at); n++) if (lines[n].Trim().Length > 0 && !lines[n].TrimStart().StartsWith(";", StringComparison.Ordinal)) to = n + 1;
            // A line that only shows the setting, switched off with a semicolon, tells where it belongs.
            int shown = lines.FindIndex(at, End(at) - at, l => l.TrimStart().StartsWith(";" + key + "=", StringComparison.OrdinalIgnoreCase));
            lines.Insert(shown >= 0 ? shown + 1 : to, key + "=" + value);
        }

        public void Remove(string section, string key)
        {
            int i = Find(section, key);
            if (i >= 0) lines.RemoveAt(i);
        }

        /// <summary>Adds an empty section behind the last one of the given names, or at the end of the file.</summary>
        public void Add(string section, Func<string, bool> behind, string comment)
        {
            int last = lines.FindLastIndex(l => SectionOf(l) != null && behind(SectionOf(l)));
            int to = last < 0 ? lines.Count : last + 1;
            if (last >= 0) for (int n = last + 1; n < End(last); n++) if (lines[n].Trim().Length > 0 && !lines[n].TrimStart().StartsWith(";",
                StringComparison.Ordinal)) to = n + 1;
            while (last < 0 && to > 0 && lines[to - 1].Trim().Length == 0) to--;
            lines.InsertRange(to, new[] { "", "[" + section + "]" + (comment.Length > 0 ? " ; " + comment : "") });
            if (to + 2 == lines.Count) lines.Add("");
        }

        /// <summary>Takes a section away with its values. Comments that lead to the next section stay.</summary>
        public void RemoveSection(string section)
        {
            int at = Start(section);
            if (at < 0) return;
            int last = at;
            for (int n = at + 1; n < End(at); n++) if (lines[n].Trim().Length > 0 && !lines[n].TrimStart().StartsWith(";", StringComparison.Ordinal)) last = n;
            lines.RemoveRange(at, last - at + 1);
            if (at > 0 && at < lines.Count && lines[at].Trim().Length == 0 && lines[at - 1].Trim().Length == 0) lines.RemoveAt(at);
        }

        /// <summary>True when a section holds no values any more.</summary>
        public bool IsEmpty(string section)
        {
            int at = Start(section);
            return at >= 0 && !lines.GetRange(at + 1, End(at) - at - 1).Any(l => l.IndexOf('=') > 0 && !l.TrimStart().StartsWith(";", StringComparison.Ordinal));
        }
    }
}
