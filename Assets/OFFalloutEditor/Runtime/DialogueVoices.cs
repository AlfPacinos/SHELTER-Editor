using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Recorded voices belong to the words of a line. They stay with them when a dialogue is written again, also under another number.</summary>
    public static class DialogueVoices
    {
        /// <summary>Gives the lines without a sound the one the same words have in the old file. "lost": sounds whose words are gone.</summary>
        public static DialogueDocument Keep(DialogueDocument doc, DialogueDocument old, out List<string> lost)
        {
            lost = new List<string>();
            List<DialogueEntry> voiced = old.Entries.Where(o => !string.IsNullOrEmpty(o.Sound)).ToList();
            if (voiced.Count == 0) return doc;
            // The words as the file holds them: letters the game does not have are other ones there.
            List<DialogueEntry> plain = DialogueDocument.Read(doc.Name, doc.WriteBytes()).Entries;
            string Words(int i) { return i < plain.Count && plain[i].Id == doc.Entries[i].Id ? plain[i].Text : doc.Entries[i].Text; }
            string[] words = doc.Entries.Select((e, i) => Words(i)).ToArray();
            var free = new List<DialogueEntry>(voiced);
            for (int i = 0; i < words.Length; i++)
            {
                if (!string.IsNullOrEmpty(doc.Entries[i].Sound)) { free.RemoveAll(o => o.Sound == doc.Entries[i].Sound && o.Text == words[i]); continue; }
                DialogueEntry same = free.Find(o => o.Id == doc.Entries[i].Id && o.Text == words[i]);
                if (same == null) continue;
                doc.Entries[i].Sound = same.Sound;
                free.Remove(same);
            }
            // A deleted node moves the numbers of the later ones. Words that are there only once are found again.
            foreach (DialogueEntry o in free.ToList())
            {
                int[] here = Enumerable.Range(0, words.Length).Where(i => words[i] == o.Text).ToArray();
                if (here.Length != 1 || !string.IsNullOrEmpty(doc.Entries[here[0]].Sound) || old.Entries.Count(x => x.Text == o.Text) != 1) continue;
                doc.Entries[here[0]].Sound = o.Sound;
                free.Remove(o);
            }
            lost = free.Select(o => o.Sound).Distinct().ToList();
            return doc;
        }

        public static DialogueDocument Keep(DialogueDocument doc, string there, out List<string> lost)
        {
            lost = new List<string>();
            return File.Exists(there) ? Keep(doc, DialogueDocument.Read(doc.Name, File.ReadAllBytes(there)), out lost) : doc;
        }

        /// <summary>The line a recording belongs to: the one with its number and words, or else the only one with its words.</summary>
        public static DialogueEntry Find(DialogueDocument doc, int line, string text)
        {
            DialogueEntry same = doc.Entries.FirstOrDefault(e => e.Id == line);
            if (text.Length == 0 || same != null && same.Text == text) return same;
            DialogueEntry[] moved = doc.Entries.Where(e => e.Text == text).Take(2).ToArray();
            return moved.Length == 1 ? moved[0] : null;
        }
    }
}
