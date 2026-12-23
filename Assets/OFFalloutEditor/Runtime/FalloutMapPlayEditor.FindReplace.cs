using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Find text: a previewed replace in dialogue and text .MSG files, and more places to look in.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private string findReplace = "", findReplaceStatus = "";
        private bool findReplaceReady;
        private int findReplaceHits;
        private readonly List<(string folder, string name, int count)> findReplacePlan = new List<(string, string, int)>();

        private void ResetReplacePreview()
        {
            findReplaceReady = false;
            findReplaceHits = 0;
            findReplacePlan.Clear();
            findReplaceStatus = "";
        }

        private static int CountMatches(string text, string term)
        {
            int n = 0, at = 0;
            while ((at = (text ?? "").IndexOf(term, at, StringComparison.OrdinalIgnoreCase)) >= 0) { n++; at += term.Length; }
            return n;
        }

        private static string ReplaceIgnoreCase(string text, string term, string with)
        {
            var sb = new StringBuilder();
            int at = 0, last = 0;
            while ((at = (text ?? "").IndexOf(term, at, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                sb.Append(text, last, at - last).Append(with ?? "");
                at += term.Length;
                last = at;
            }
            return sb.Append(text, last, (text ?? "").Length - last).ToString();
        }

        private IEnumerable<(string folder, string name)> ReplaceFiles()
        {
            foreach (string name in dialogueNames) yield return ("dialog", name.ToLowerInvariant());
            foreach (string name in gameFs.NamesIn("text/english/game").Where(n => n.EndsWith(".msg", StringComparison.OrdinalIgnoreCase)).OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
                yield return ("game", name.ToLowerInvariant());
        }

        private DialogueDocument ReadTextFile(string folder, string name)
        {
            byte[] data = gameFs.ReadFile("text/english/" + folder + "/" + name);
            return data == null ? null : DialogueDocument.Read(name.ToUpperInvariant(), data);
        }

        private void PreviewReplace()
        {
            ResetReplacePreview();
            string term = (findText ?? "").Trim();
            if (term.Length < 2) { findReplaceStatus = "Type at least 2 characters to find."; return; }
            if (findReplace == term) { findReplaceStatus = "The new text is the same as the text to find."; return; }
            if (gameFs == null) { findReplaceStatus = "Load the game folder first."; return; }
            if (findKind != 0 && findKind != 2 && findKind != 4) { findReplaceStatus = "Replace works only in dialogues and text files. Choose Dialogues, Dialogues and scripts, or Dialogues, scripts and maps."; return; }
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (folder, name) in ReplaceFiles())
            {
                if (!seen.Add(folder + "/" + name)) continue;
                DialogueDocument doc = ReadTextFile(folder, name);
                if (doc == null) continue;
                int n = doc.Entries.Sum(e => CountMatches(e.Text, term));
                if (n > 0) { findReplacePlan.Add((folder, name, n)); findReplaceHits += n; }
            }
            if (findReplaceHits == 0) { findReplaceStatus = "No line has: " + term; return; }
            findReplaceReady = true;
            findReplaceStatus = "Will replace " + findReplaceHits + " place(s) in " + findReplacePlan.Count + " file(s). Click Replace all to write.";
        }

        private void AskReplaceAll()
        {
            if (!findReplaceReady || findReplaceHits == 0) { PreviewReplace(); return; }
            string list = string.Join("\n", findReplacePlan.Take(12).Select(p => "- text/english/" + p.folder + "/" + p.name + " (" + p.count + ")").ToArray());
            if (findReplacePlan.Count > 12) list += "\n...";
            ShowConfirm("Replace in " + findReplacePlan.Count + " file(s)?", "Writes " + findReplaceHits + " change(s) to " + WriteFolder + ":\n" + list + "\n\nThe old files are kept once as .bak. Close the game first.", ApplyReplace);
        }

        private void ApplyReplace()
        {
            ResetReplacePreview();
            string term = (findText ?? "").Trim();
            if (gameFs == null || term.Length < 2) return;
            int files = 0, changes = 0;
            try
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var (folder, name) in ReplaceFiles())
                {
                    if (!seen.Add(folder + "/" + name)) continue;
                    DialogueDocument doc = ReadTextFile(folder, name);
                    if (doc == null) continue;
                    int n = 0;
                    foreach (DialogueEntry e in doc.Entries)
                    {
                        int c = CountMatches(e.Text, term);
                        if (c == 0) continue;
                        n += c;
                        e.Text = ReplaceIgnoreCase(e.Text, term, findReplace);
                    }
                    if (n == 0) continue;
                    string rel = "text/english/" + folder + "/" + name;
                    gameFs.NeedVisible(rel);
                    string path = Path.Combine(WriteFolder, rel.Replace('/', Path.DirectorySeparatorChar));
                    SafeFile.Write(path, doc.WriteBytes(), true);
                    files++; changes += n;
                }
                statusMessage = "Replaced " + changes + " place(s) in " + files + " file(s).";
                findStatus = "Replaced " + changes + " place(s) in " + files + " file(s). The old files are .bak.";
            }
            catch (Exception ex) { ShowMessage("Could not replace", ex.Message); }
        }

        private void DrawFindReplaceBlock()
        {
            Section("Replace");
            findReplace = TextField("Replace with", findReplace);
            Mini("Works in dialogue and text .MSG files only. Scripts and maps are looked at, not changed.");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Preview replace"))) PreviewReplace();
            GUI.enabled = findReplaceReady;
            if (GUILayout.Button(Tip("Replace all"), accentStyleButton)) AskReplaceAll();
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            if (findReplaceStatus.Length > 0) Mini(findReplaceStatus);
            if (findReplaceReady && findReplacePlan.Count > 0)
            {
                foreach (var p in findReplacePlan.Take(8)) Mini("- " + p.name + " (" + p.count + ")");
                if (findReplacePlan.Count > 8) Mini("... and " + (findReplacePlan.Count - 8) + " more.");
            }
        }
    }
}
