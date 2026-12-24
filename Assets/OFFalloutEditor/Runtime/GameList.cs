using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// Careful writing into the lists and texts of the game: new lines only go at the end, the old bytes stay as they are, the
    /// old copies are kept as .bak, .bak.2 and so on (up to 5 copies), and every file is read back the way the game finds it.
    /// </summary>
    public static class GameList
    {
        public static string PathOf(GameFileSystem fs, string relative) { return Path.Combine(fs.WriteFolder, relative.Replace('/', Path.DirectorySeparatorChar)); }

        /// <summary>Adds lines at the end of a list. A last line without a line end gets one first.</summary>
        public static void Append(GameFileSystem fs, string relative, IList<string> lines)
        {
            byte[] before = fs.ReadFile(relative);
            if (before == null) throw new FileNotFoundException("The game has no " + relative + ".");
            var text = new List<byte>(before);
            if (text.Count > 0 && text[text.Count - 1] != 10) text.AddRange(new byte[] { 13, 10 });
            text.AddRange(Encoding.ASCII.GetBytes(string.Concat(lines.Select(l => l + "\r\n"))));
            Write(fs, relative, text.ToArray(), true, false);
        }

        /// <summary>
        /// Writes one file into the data folder and reads it back. The game deletes item and critter prototypes in that folder
        /// when it starts, unless they are read-only, so those must be written with readOnly.
        /// </summary>
        public static void Write(GameFileSystem fs, string relative, byte[] data, bool keepBackup, bool readOnly)
        {
            fs.NeedVisible(relative);
            string path = PathOf(fs, relative);
            SafeFile.Write(path, data, keepBackup);
            if (readOnly) File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.ReadOnly);
            byte[] now = fs.ReadFile(relative);
            if (now == null || !now.SequenceEqual(data)) throw new IOException("The game reads another copy of " + relative + " than the one written in " + fs.WriteFolder + "." + (keepBackup ? " The old one is kept as .bak, .bak.2 and so on (up to 5 copies)." : ""));
        }

        /// <summary>True for prototypes the game deletes at its start when they are not read-only.</summary>
        public static bool MustBeReadOnly(string relative)
        {
            return relative.EndsWith(".pro", StringComparison.OrdinalIgnoreCase) && (relative.StartsWith("proto/items/", StringComparison.OrdinalIgnoreCase) || relative.StartsWith("proto/critters/", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>A file name for the prototype on a list line. Names need not match the line, and some lists have gaps, so a used name is stepped over.</summary>
        public static string FreeProtoName(GameFileSystem fs, string folder, IEnumerable<string> lines, int line)
        {
            var used = new HashSet<string>(lines.Select(l => l.Trim().Split(' ', '\t', ';', ',')[0]), StringComparer.OrdinalIgnoreCase);
            for (int n = line; ; n++)
            {
                string name = n.ToString("00000000") + ".pro";
                if (!used.Contains(name) && !fs.FileExists("proto/" + folder + "/" + name)) return name;
            }
        }

        /// <summary>Changes or adds numbered texts in a .msg file. Every other text, comment and line break stays as it is.</summary>
        public static void SetTexts(GameFileSystem fs, string relative, IDictionary<int, string> texts)
        {
            byte[] before = fs.ReadFile(relative);
            if (before == null) throw new FileNotFoundException("The game has no " + relative + ".");
            DialogueDocument doc = DialogueDocument.Read(Path.GetFileName(relative), before);
            foreach (var t in texts)
            {
                if (t.Value.Any(c => c > 255)) throw new InvalidOperationException("The game cannot show some letters of \"" + t.Value + "\".");
                List<DialogueEntry> old = doc.Entries.Where(e => e.Id == t.Key).ToList();
                foreach (DialogueEntry e in old) e.Text = t.Value;
                if (old.Count == 0) doc.Entries.Add(new DialogueEntry { Id = t.Key, Text = t.Value });
            }
            byte[] after = doc.WriteBytes();
            if (!after.SequenceEqual(before)) Write(fs, relative, after, true, false);
        }
    }
}
