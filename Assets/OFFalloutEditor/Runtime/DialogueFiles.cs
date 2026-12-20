using System;
using System.Collections.Generic;
using System.Text;

namespace OFFalloutEditor
{
    public sealed class DialogueEntry
    {
        public int Id;
        public string Sound = "";
        public string Text = "";
    }

    /// <summary>One Fallout dialogue .MSG file: numbered text lines {id}{sound}{text}.</summary>
    public sealed class DialogueDocument
    {
        public const string Folder = "text/english/dialog";

        public string Name = "NEWDIAL.MSG";
        public readonly List<DialogueEntry> Entries = new List<DialogueEntry>();

        public static DialogueDocument CreateNew(string name)
        {
            return new DialogueDocument { Name = NormalizeName(name) };
        }

        public static DialogueDocument Read(string name, byte[] data)
        {
            var doc = new DialogueDocument { Name = NormalizeName(name) };
            string text = Encoding.GetEncoding(28591).GetString(data ?? new byte[0]).Replace("\r\n", "\n").Replace('\r', '\n');
            foreach (string rawLine in text.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                int closeId = line.StartsWith("{", StringComparison.Ordinal) ? line.IndexOf('}') : -1;
                int id;
                if (closeId > 1 && int.TryParse(line.Substring(1, closeId - 1).Trim(), out id))
                {
                    int openSound = line.IndexOf('{', closeId + 1);
                    int closeSound = openSound >= 0 ? line.IndexOf('}', openSound + 1) : -1;
                    string sound = closeSound > openSound ? line.Substring(openSound + 1, closeSound - openSound - 1) : "";
                    int openText = closeSound >= 0 ? line.IndexOf('{', closeSound + 1) : -1;
                    int closeText = line.LastIndexOf('}');
                    // The closing brace can sit on a later line (multi-line message).
                    string body = openText < 0 ? "" : closeText > openText ? line.Substring(openText + 1, closeText - openText - 1) : line.Substring(openText + 1);
                    doc.Entries.Add(new DialogueEntry { Id = id, Sound = sound, Text = body });
                    continue;
                }
                // A line without an ID continues the previous message.
                if (doc.Entries.Count > 0)
                {
                    string part = line.EndsWith("}", StringComparison.Ordinal) ? line.Substring(0, line.Length - 1).TrimEnd() : line;
                    DialogueEntry last = doc.Entries[doc.Entries.Count - 1];
                    last.Text = last.Text.Length == 0 ? part : last.Text + " " + part;
                }
            }
            return doc;
        }

        public byte[] WriteBytes()
        {
            var sb = new StringBuilder();
            foreach (DialogueEntry entry in Entries)
            {
                string body = OneLine(entry.Text);
                string sound = OneLine(entry.Sound);
                sb.Append('{').Append(entry.Id).Append("}{").Append(sound).Append("}{").Append(body).Append("}\r\n");
            }
            return Encoding.GetEncoding(28591).GetBytes(sb.ToString());
        }

        public List<string> Validate()
        {
            var problems = new List<string>();
            string nameError;
            if (!IsValidName(Name, out nameError)) problems.Add(nameError);
            var seen = new HashSet<int>();
            foreach (DialogueEntry entry in Entries)
            {
                if (entry.Id < 0) problems.Add("Message ID " + entry.Id + " cannot be negative.");
                else if (!seen.Add(entry.Id)) problems.Add("Message ID " + entry.Id + " is used more than once.");
                if (string.IsNullOrEmpty(OneLine(entry.Text))) problems.Add("Message " + entry.Id + " has no text.");
            }
            return problems;
        }

        public static string NormalizeName(string name)
        {
            string value = (name ?? "").Trim().ToUpperInvariant();
            if (!value.EndsWith(".MSG", StringComparison.Ordinal)) value += ".MSG";
            return value;
        }

        public static bool IsValidName(string name, out string error)
        {
            error = null;
            string value = (name ?? "").Trim().ToUpperInvariant();
            if (!value.EndsWith(".MSG", StringComparison.Ordinal))
            {
                error = "The dialogue file name must end with .MSG.";
                return false;
            }
            string stem = value.Substring(0, value.Length - 4);
            if (stem.Length < 1 || stem.Length > 8)
            {
                error = "The name before .MSG must have 1 to 8 characters (DOS 8.3 limit).";
                return false;
            }
            foreach (char c in stem)
            {
                bool ok = (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
                if (!ok)
                {
                    error = "The name may only use A-Z, 0-9, _ and -.";
                    return false;
                }
            }
            return true;
        }

        private static string OneLine(string text)
        {
            string value = (text ?? "").Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
            return value.Trim();
        }
    }
}
