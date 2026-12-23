using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>
    /// What the player reads after "You encounter:". The game finds the text by the place of the encounter in its table, so a table
    /// that changed gets all its texts written again. Without a text the game shows "Error".
    /// </summary>
    public sealed partial class EncounterBook
    {
        public const string SaidList = "text/english/game/worldmap.msg";
        private const int SaidStart = 3000, SaidStep = 50;
        private const char SaidMark = '\u0001';
        public const string Somebody = "Somebody.";

        /// <summary>A text is only read by the game when its table has a number; new tables come after the last one.</summary>
        private Dictionary<Table, int> Numbers()
        {
            int next = Tables.Where(t => t.Section.Length > 0).Select(NumberOf).DefaultIfEmpty(-1).Max() + 1;
            return Tables.ToDictionary(t => t, t => t.Section.Length > 0 ? NumberOf(t) : next++);
        }

        private static int NumberOf(Table t) { return int.Parse(Regex.Match(t.Section, @"\d+").Value); }

        private static string SaidOf(Table t) { return string.Join("\n", t.Lines.Select(l => l.Said ?? "")); }

        private static EncounterLine Copy(EncounterLine l) { EncounterLine c = EncounterLine.Read(l.Write()); c.Said = l.Said; return c; }

        private void LoadSaid(GameFileSystem fs)
        {
            byte[] data = fs.ReadFile(SaidList);
            if (data == null) return;
            Dictionary<int, string> texts = MsgFile.Read(data);
            foreach (Table t in Tables)
            {
                for (int i = 0; i < t.Lines.Count; i++) t.Lines[i].Said = texts.TryGetValue(SaidStart + SaidStep * NumberOf(t) + i, out string s) ? s : null;
                t.WasSaid = SaidOf(t);
            }
        }

        /// <summary>The file and the texts, for undo.</summary>
        public string Snapshot() { return Write() + string.Concat(Tables.SelectMany(t => t.Lines).Select(l => SaidMark + (l.Said ?? "\u0002"))); }

        private void ReadSaid(string[] parts, EncounterBook from)
        {
            int n = 1;
            foreach (EncounterLine l in Tables.SelectMany(t => t.Lines)) if (n < parts.Length) { string s = parts[n++]; l.Said = s == "\u0002" ? null : s; }
            if (from != null) saidGiven = from.saidGiven ?? from.Tables.Where(t => t.WasSaid != null).ToDictionary(t => t.Name, t => t.Was + SaidMark + t.WasSaid);
        }

        /// <summary>After an undo: how the tables and their texts were when the file was opened.</summary>
        private Dictionary<string, string> saidGiven;

        private bool SaidChanged(Table t)
        {
            string now = Text(t) + SaidMark + SaidOf(t);
            if (saidGiven != null) return !saidGiven.TryGetValue(t.Name, out string was) || was != now;
            return t.Was == null || t.Was + SaidMark + (t.WasSaid ?? "") != now;
        }

        /// <summary>The texts with those of changed tables put right, or null when none changed.</summary>
        private byte[] SaidBytes(GameFileSystem fs)
        {
            Dictionary<Table, int> numbers = Numbers();
            List<Table> changed = Tables.Where(SaidChanged).ToList();
            byte[] data = fs.ReadFile(SaidList);
            if (changed.Count == 0 || data == null) return null;
            DialogueDocument doc = DialogueDocument.Read("WORLDMAP.MSG", data);
            foreach (Table t in changed)
                for (int i = 0; i < t.Lines.Count && i < SaidStep; i++)
                {
                    int id = SaidStart + SaidStep * numbers[t] + i;
                    string text = string.IsNullOrWhiteSpace(t.Lines[i].Said) ? Somebody : t.Lines[i].Said.Trim();
                    DialogueEntry e = doc.Entries.FirstOrDefault(x => x.Id == id);
                    if (e == null) doc.Entries.Add(new DialogueEntry { Id = id, Text = text }); else e.Text = text;
                }
            return doc.WriteBytes();
        }
    }
}
