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

        // Source text kept so an unchanged file saves byte for byte, with its comments and line wrapping.
        internal string Leading;
        internal string Raw;
        internal int RawId;
        internal string RawSound;
        internal string RawText;

        internal bool IsUnchanged
        {
            get { return Raw != null && Id == RawId && Sound == RawSound && Text == RawText; }
        }
    }

    /// <summary>One Fallout dialogue .MSG file: numbered text lines {id}{sound}{text}.</summary>
    public sealed class DialogueDocument
    {
        public const string Folder = "text/english/dialog";

        public string Name = "NEWDIAL.MSG";
        public readonly List<DialogueEntry> Entries = new List<DialogueEntry>();
        private string trailing;

        public static DialogueDocument CreateNew(string name)
        {
            return new DialogueDocument { Name = NormalizeName(name) };
        }

        /// <summary>Reads {id}{sound}{text} entries. Comment lines (#) and other text outside entries are kept for saving.</summary>
        public static DialogueDocument Read(string name, byte[] data)
        {
            var doc = new DialogueDocument { Name = NormalizeName(name) };
            string s = Encoding.GetEncoding(28591).GetString(data ?? new byte[0]);
            int pos = 0, leadStart = 0;
            while (pos < s.Length)
            {
                bool lineStart = pos == 0 || s[pos - 1] == '\n';
                if (lineStart && s[pos] == '#')
                {
                    int eol = s.IndexOf('\n', pos);
                    pos = eol < 0 ? s.Length : eol + 1;
                    continue;
                }
                if (s[pos] != '{') { pos++; continue; }
                DialogueEntry entry;
                int end;
                if (!TryParseEntry(s, pos, out entry, out end)) { pos++; continue; }
                entry.Leading = s.Substring(leadStart, pos - leadStart);
                entry.Raw = s.Substring(pos, end - pos);
                doc.Entries.Add(entry);
                pos = end;
                leadStart = end;
            }
            doc.trailing = s.Substring(leadStart);
            return doc;
        }

        private static bool TryParseEntry(string s, int start, out DialogueEntry entry, out int end)
        {
            entry = null;
            end = start;
            int closeId = s.IndexOf('}', start + 1);
            int id;
            if (closeId < 0 || !int.TryParse(s.Substring(start + 1, closeId - start - 1).Trim(), out id)) return false;
            int openSound = s.IndexOf('{', closeId + 1);
            int closeSound = openSound >= 0 ? s.IndexOf('}', openSound + 1) : -1;
            int openText = closeSound >= 0 ? s.IndexOf('{', closeSound + 1) : -1;
            if (openText < 0) return false;
            int closeText = s.IndexOf('}', openText + 1);
            if (closeText < 0) closeText = s.Length;
            string sound = s.Substring(openSound + 1, closeSound - openSound - 1);
            string body = JoinLines(s.Substring(openText + 1, closeText - openText - 1));
            entry = new DialogueEntry { Id = id, Sound = sound, Text = body, RawId = id, RawSound = sound, RawText = body };
            end = Math.Min(s.Length, closeText + 1);
            return true;
        }

        /// <summary>
        /// A message can be wrapped over several lines; the game joins them. Spaces at its ends stay:
        /// scripts put lines together, as in "My name is " and the player's name.
        /// </summary>
        private static string JoinLines(string text)
        {
            if (text.IndexOf('\n') < 0 && text.IndexOf('\r') < 0) return text;
            string joined = System.Text.RegularExpressions.Regex.Replace(text, @"[ \t]*[\r\n]+[ \t]*", " ");
            if (text[0] == '\r' || text[0] == '\n') joined = joined.TrimStart();
            return text[text.Length - 1] == '\r' || text[text.Length - 1] == '\n' ? joined.TrimEnd() : joined;
        }

        public byte[] WriteBytes()
        {
            var sb = new StringBuilder();
            foreach (DialogueEntry entry in Entries)
            {
                if (entry.Leading != null) sb.Append(entry.Leading);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '\n') sb.Append("\r\n");
                if (entry.IsUnchanged)
                {
                    sb.Append(entry.Raw);
                    continue;
                }
                string body = NoBraces((entry.Text ?? "").Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' '));
                string sound = NoBraces(OneLine(entry.Sound));
                sb.Append('{').Append(entry.Id).Append("}{").Append(sound).Append("}{").Append(body).Append('}');
            }
            if (trailing != null) sb.Append(trailing);
            else if (sb.Length > 0) sb.Append("\r\n");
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
                if (HasBraces(entry.Text) || HasBraces(entry.Sound))
                    problems.Add("Message " + entry.Id + " uses { or }. The game cannot read them, so they are saved as ( and ).");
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

        private static bool HasBraces(string text)
        {
            return text != null && (text.IndexOf('{') >= 0 || text.IndexOf('}') >= 0);
        }

        // { and } end a .MSG field, so they would break the file.
        private static string NoBraces(string text)
        {
            return text.Replace('{', '(').Replace('}', ')');
        }

        private static string OneLine(string text)
        {
            string value = (text ?? "").Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
            return value.Trim();
        }
    }
}
