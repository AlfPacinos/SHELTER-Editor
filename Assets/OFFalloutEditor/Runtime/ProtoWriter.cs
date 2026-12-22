using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// Reads, saves and copies item and scenery prototypes. The game finds a prototype by its line in a list, its file by the
    /// name on that line, and its name and description by a number in the file: one prototype is up to three files.
    /// </summary>
    public static class ProtoWriter
    {
        /// <summary>The game puts names into short lines of 80 letters, and stops reading a text file at a text that is too long.</summary>
        public const int LongestName = 60, LongestDescription = 850;

        public static bool CanEdit(int pid) { return PidUtil.TypeOf(pid) == (int)ObjectType.Item || PidUtil.TypeOf(pid) == (int)ObjectType.Scenery; }
        public static string FolderOf(int pid) { return PidUtil.TypeOf(pid) == (int)ObjectType.Item ? "items" : "scenery"; }
        public static string ListOf(int pid) { return "proto/" + FolderOf(pid) + "/" + FolderOf(pid) + ".lst"; }
        public static string FileOf(ProtoInfo p) { return "proto/" + FolderOf(p.Pid) + "/" + p.FileName; }
        public static string TextsOf(int pid) { return "text/english/game/" + (PidUtil.TypeOf(pid) == (int)ObjectType.Item ? "pro_item" : "pro_scen") + ".msg"; }

        private static ProtoRecord Make(int pid, byte[] raw, byte[] msg, bool fallout1)
        {
            ProtoRecord r = ProtoRecord.Read(PidUtil.TypeOf(pid), raw, fallout1);
            if (r == null) return null;
            List<DialogueEntry> texts = msg == null ? new List<DialogueEntry>() : DialogueDocument.Read("PROTO.MSG", msg).Entries;
            // A number can be there twice; the game uses the last one.
            string Text(int id) { return id < 0 ? "" : texts.LastOrDefault(e => e.Id == id)?.Text ?? ""; }
            r.Name = Text(r.Word(4));
            r.Description = r.Word(4) < 0 ? "" : Text(r.Word(4) + 1);
            return r;
        }

        /// <summary>The prototype as the game has it now. Null when its file is missing or has an unknown length.</summary>
        public static ProtoRecord Load(GameFileSystem fs, ProtoInfo p) { return Make(p.Pid, fs.ReadFile(FileOf(p)), fs.ReadFile(TextsOf(p.Pid)), fs.IsFallout1); }

        /// <summary>The prototype as the game and its mods brought it, or null for one the user made.</summary>
        public static ProtoRecord Original(GameFileSystem fs, ProtoInfo p) { return Make(p.Pid, fs.ReadUnderData(FileOf(p)), fs.ReadUnderData(TextsOf(p.Pid)), fs.IsFallout1); }

        /// <summary>Other list lines that use the same file: they are one thing with several numbers, and change together.</summary>
        public static List<ProtoInfo> SameFile(ProtoDatabase db, ProtoInfo p)
        {
            return db.Catalog.Where(o => o.Pid != p.Pid && PidUtil.TypeOf(o.Pid) == PidUtil.TypeOf(p.Pid) && string.Equals(o.FileName, p.FileName, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        /// <summary>Other prototypes, with files of their own, that show the same name and description.</summary>
        public static List<ProtoInfo> SameText(ProtoDatabase db, ProtoInfo p) { return SameText(db, p, p.MessageId); }

        private static List<ProtoInfo> SameText(ProtoDatabase db, ProtoInfo p, int id)
        {
            if (id < 0) return new List<ProtoInfo>();
            return db.Catalog.Where(o => PidUtil.TypeOf(o.Pid) == PidUtil.TypeOf(p.Pid) && Math.Abs((long)o.MessageId - id) <= 1 && !string.Equals(o.FileName, p.FileName, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        /// <summary>
        /// A text number of its own for a prototype. The game's rule is 100 times the list line; where a mod already uses that
        /// one for something else, the next free pair is taken.
        /// </summary>
        public static int FreeTextNumber(GameFileSystem fs, ProtoDatabase db, int pid, string ownFile)
        {
            var used = new HashSet<int>();
            foreach (ProtoInfo o in db.Catalog.Where(o => PidUtil.TypeOf(o.Pid) == PidUtil.TypeOf(pid) && !string.Equals(o.FileName, ownFile, StringComparison.OrdinalIgnoreCase))) { used.Add(o.MessageId); used.Add(o.MessageId + 1); }
            int id = 100 * PidUtil.Low24(pid);
            if (!used.Contains(id) && !used.Contains(id + 1)) return id;
            foreach (int text in MsgFile.Read(fs.ReadFile(TextsOf(pid))).Keys) used.Add(text);
            while (used.Contains(id) || used.Contains(id + 1)) id += 2;
            return id;
        }

        /// <summary>
        /// The number the texts of a saved prototype go to: its own, unless it is shared or missing and the texts changed. After
        /// Restore the original that is the old number, which may show another one's new name by now.
        /// </summary>
        private static int TextNumber(GameFileSystem fs, ProtoDatabase db, ProtoInfo p, ProtoRecord now, ProtoRecord saved)
        {
            int id = now.Word(4);
            if (now.SameText(saved) && id == saved.Word(4) || id >= 0 && SameText(db, p, id).Count == 0) return id;
            return FreeTextNumber(fs, db, p.Pid, p.FileName);
        }

        /// <summary>The files Save would write, for the question before it.</summary>
        public static List<string> Files(GameFileSystem fs, ProtoDatabase db, ProtoInfo p, ProtoRecord now, ProtoRecord saved)
        {
            var files = new List<string>();
            if (!now.SameBytes(saved) || TextNumber(fs, db, p, now, saved) != now.Word(4)) files.Add(FileOf(p));
            if (!now.SameText(saved) || TextNumber(fs, db, p, now, saved) != saved.Word(4)) files.Add(TextsOf(p.Pid));
            return files;
        }

        public static List<string> Save(GameFileSystem fs, ProtoDatabase db, GameArt art, ProtoInfo p, ProtoRecord now, ProtoRecord saved)
        {
            Refuse(ProtoCheck.Problems(fs, db, art, p, now, saved));
            List<string> files = Files(fs, db, p, now, saved);
            fs.NeedVisible(files.ToArray());
            var made = now.Clone();
            int id = TextNumber(fs, db, p, now, saved);
            FrmPicture.Be(made.Raw, 4, id, 4);
            // Texts first: one more text nobody uses does no harm, a prototype without its name does.
            if (files.Contains(TextsOf(p.Pid))) WriteTexts(fs, p.Pid, id, now);
            if (files.Contains(FileOf(p))) GameList.Write(fs, FileOf(p), made.Raw, true, GameList.MustBeReadOnly(FileOf(p)));
            now.Raw = made.Raw;
            return files;
        }

        private static void WriteTexts(GameFileSystem fs, int pid, int id, ProtoRecord r) { GameList.SetTexts(fs, TextsOf(pid), new Dictionary<int, string> { { id, r.Name }, { id + 1, r.Description } }); }

        /// <summary>Adds the record as a new prototype at the end of the list; "saved" is the one it was made from. No old number moves. Returns the new number.</summary>
        public static int Duplicate(GameFileSystem fs, ProtoDatabase db, GameArt art, ProtoInfo like, ProtoRecord record, ProtoRecord saved, List<string> written = null)
        {
            Refuse(ProtoCheck.Problems(fs, db, art, null, record, saved));
            byte[] now = fs.ReadFile(ListOf(like.Pid));
            if (now == null) throw new FileNotFoundException("The game has no " + ListOf(like.Pid) + ".");
            string[] lines = ProtoDatabase.SplitLines(now);
            int pid = PidUtil.TypeOf(like.Pid) << 24 | (lines.Length + 1);
            string name = GameList.FreeProtoName(fs, FolderOf(pid), lines, lines.Length + 1), file = "proto/" + FolderOf(pid) + "/" + name;
            byte[] raw = (byte[])record.Raw.Clone();
            int id = FreeTextNumber(fs, db, pid, name);
            FrmPicture.Be(raw, 0, pid, 4);
            FrmPicture.Be(raw, 4, id, 4);
            fs.NeedVisible(file, TextsOf(pid), ListOf(pid));
            // The list comes last: until it names the new file, nothing in the game has changed.
            GameList.Write(fs, file, raw, false, GameList.MustBeReadOnly(file));
            WriteTexts(fs, pid, id, record);
            GameList.Append(fs, ListOf(pid), new[] { name });
            if (written != null) written.AddRange(new[] { file, TextsOf(pid), ListOf(pid) });
            return pid;
        }

        private static void Refuse(List<string> problems) { if (problems.Count > 0) throw new InvalidOperationException(string.Join("\n", problems)); }
    }
}
