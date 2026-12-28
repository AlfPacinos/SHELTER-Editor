using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>
    /// Writes a talking head into the game: 16 pictures, its line at the end of heads.lst, and its recorded lines. The list comes
    /// after the pictures, so the game never knows a head without them.
    /// </summary>
    public static class HeadImport
    {
        public const string List = "art/heads/heads.lst", Folder = "art/heads/", Speech = "sound/speech/";

        private static string[] Lines(GameFileSystem fs) { return ProtoDatabase.SplitLines(fs.ReadFile(List)); }
        private static string First(string line) { return line.Trim().Split(' ', '\t', ';', ',')[0]; }
        private static int LineOf(string[] lines, string name) { return Array.FindIndex(lines, l => string.Equals(First(l), name,
            StringComparison.OrdinalIgnoreCase)); }

        private static HeadStand StandIn(GameFileSystem fs, HeadProject p) { return p.Stands
            .FirstOrDefault(s => GameFileSystem.SameFolder(s.GameFolder, fs.GameRoot)); }

        /// <summary>The name it has in this game, or would get.</summary>
        public static string NameIn(GameFileSystem fs, HeadProject p) { return StandIn(fs, p)?.FileName ?? p.FileName; }

        /// <summary>The number of this head in the open game; -1 when it is not in there.</summary>
        public static int NumberIn(GameFileSystem fs, HeadProject p)
        {
            HeadStand s = StandIn(fs, p);
            return s == null ? -1 : LineOf(Lines(fs), s.FileName);
        }

        /// <summary>Everything that would go wrong, before anything is written.</summary>
        public static List<string> Problems(GameFileSystem fs, HeadProject p)
        {
            var list = new List<string>();
            HeadStand here = StandIn(fs, p);
            string name = here != null ? here.FileName : p.FileName;
            if (fs.ReadFile(List) == null) { list.Add("The game has no " + List + "."); return list; }
            if (name.Length == 0) list.Add("Give the head a file name of up to " + HeadProject.LongestName + " letters.");
            else if (here == null && LineOf(Lines(fs), name) >= 0)
                list.Add("The game already has a head with the file name " + name + ". Choose another one.");
            else if (here != null && LineOf(Lines(fs), name) < 0 && Lines(fs).Length != here.Line)
                list.Add("The list of heads changed since this head was added, and its number " + here.Line + " belongs to something else now. "
                    + "Click Duplicate, give the copy another file name, add it, and choose it again in your dialogues.");
            if (here == null && Lines(fs).Length >= MapConstants.ArtLimit) list.Add("The game has no room for more heads.");
            foreach (HeadSpeech s in p.Speeches)
            {
                if (s.Name.Length == 0) list.Add("A recorded line has no sound name.");
                else if (p.Speeches.Count(x => x.Name == s.Name) > 1) list.Add("Two recorded lines have the sound name " + s.Name + ".");
                if (s.Dialogue.Length == 0) continue;
                DialogueEntry line = Entry(fs, s);
                if (line == null) list.Add(s.Name + ": line " + s.Line + " of " + s.Dialogue + " is gone or has other words now. Choose its line again.");
                else if (p.Speeches.Any(x => x != s && x.Dialogue == s.Dialogue && Entry(fs, x)?.Id == line.Id))
                    list.Add("Two recordings belong to line " + line.Id + " of " + s.Dialogue + ".");
            }
            return list.Distinct().ToList();
        }

        private static string FileOf(HeadSpeech s) { return DialogueDocument.Folder + "/" + s.Dialogue.ToLowerInvariant(); }

        private static DialogueEntry Entry(GameFileSystem fs, HeadSpeech s)
        {
            byte[] data = fs.ReadFile(FileOf(s));
            return data == null ? null : DialogueVoices.Find(DialogueDocument.Read(s.Dialogue, data), s.Line, s.Text);
        }

        /// <summary>Writes everything and gives the number of the head. "lips" makes the movements of the mouth for one line.</summary>
        public static int Write(GameFileSystem fs, HeadProject p, Dictionary<string, byte[]> frms, Func<HeadSpeech, LipFile> lips)
        {
            List<string> problems = Problems(fs, p);
            if (problems.Count > 0) throw new InvalidOperationException(string.Join("\n", problems));
            HeadStand here = StandIn(fs, p);
            string name = here != null ? here.FileName : p.FileName;
            // What can go wrong goes wrong before the first file is written.
            var spoken = p.Speeches.ToDictionary(s => s, s => { LipFile lip = lips(s); lip.Name = s.Name; return lip.Write(); });
            // A dialogue that named a sound before may have to forget it.
            string[] had = here == null ? new string[0] : here.Voices.Select(v => v.Split(' ')[0]).ToArray();
            string[] talks = p.Speeches.Where(s => s.Dialogue.Length > 0).Select(FileOf).Concat(had).Distinct().Where(fs.FileExists).ToArray();
            fs.NeedVisible(new[] { List }.Concat(talks).Concat(frms.Keys.Select(f => Folder + name + f + ".frm"))
                .Concat(p.Speeches.SelectMany(s => new[] { ".acm", ".lip" }.Select(e => Speech + name + "/" + s.Name + e))).ToArray());
            // Pictures nobody lists are left from a try that failed, or hide in a mod: they are kept as .bak.
            foreach (var f in frms) Put(fs, Folder + name + f.Key + ".frm", f.Value, here == null);
            // The sounds first, then the lines that name them.
            foreach (HeadSpeech s in p.Speeches)
            {
                Put(fs, Speech + name + "/" + s.Name + ".acm", p.Bytes(s.Sound), here == null);
                Put(fs, Speech + name + "/" + s.Name + ".lip", spoken[s], here == null);
            }
            int at = LineOf(Lines(fs), name);
            if (at < 0)
            {
                at = Lines(fs).Length;
                GameList.Append(fs, List, new[] { name + ",3,3,3" });
            }
            if (here == null) p.Stands.Add(here = new HeadStand { GameFolder = fs.GameRoot, FileName = name });
            here.Line = at;
            foreach (string file in talks) Name(fs, file, p.Speeches.Where(s => s.Dialogue.Length > 0 && FileOf(s) == file).ToList(), here);
            return at;
        }

        /// <summary>Puts the names of the sounds into a dialogue file and takes out those from before. Its words stay as they are.</summary>
        private static void Name(GameFileSystem fs, string file, List<HeadSpeech> speeches, HeadStand here)
        {
            byte[] before = fs.ReadFile(file);
            DialogueDocument doc = DialogueDocument.Read(Path.GetFileName(file), before);
            var old = new HashSet<string>(here.Voices.Where(v => v.StartsWith(file + " "))
                .Select(v => v.Substring(file.Length + 1)), StringComparer.OrdinalIgnoreCase);
            foreach (HeadSpeech s in speeches)
            {
                DialogueEntry line = DialogueVoices.Find(doc, s.Line, s.Text);
                s.Line = line.Id;
                s.Text = line.Text;
            }
            foreach (DialogueEntry e in doc.Entries.Where(e => old.Contains(e.Sound ?? ""))) e.Sound = "";
            foreach (HeadSpeech s in speeches) foreach (DialogueEntry e in doc.Entries.Where(e => e.Id == s.Line)) e.Sound = s.Name;
            byte[] after = doc.WriteBytes();
            if (!after.SequenceEqual(before))
            {
                GameList.Write(fs, file, after, true, false);
                DialoguePatch.Voiced(fs, file, before, after);
            }
            here.Voices.RemoveAll(v => v.StartsWith(file + " "));
            here.Voices.AddRange(speeches.Select(s => file + " " + s.Name));
        }

        /// <summary>Writes a file, unless the same one is there already.</summary>
        private static void Put(GameFileSystem fs, string file, byte[] data, bool keepBackup)
        {
            byte[] old = fs.ReadFile(file);
            if (old != null && old.SequenceEqual(data) && File.Exists(GameList.PathOf(fs, file))) return;
            GameList.Write(fs, file, data, keepBackup, false);
        }
    }
}
