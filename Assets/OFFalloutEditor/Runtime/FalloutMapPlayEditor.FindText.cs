using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Find text in every dialogue and script of the open game folder, including mods.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool findOpen;
        private string findText = "", findStatus = "";
        private int findKind;
        private bool findCut;
        private int findsDone;
        private List<(string where, string line)> findHits = new List<(string, string)>();
        private Vector2 findScroll;
        private const int FindMost = 200;

        private void OpenFindText()
        {
            if (gameFs == null) { ShowMessage("Find text", "Load the game folder first: the editor looks in its dialogues and scripts."); return; }
            findOpen = true;
        }

        private void RunFind()
        {
            string term = (findText ?? "").Trim();
            findHits.Clear(); findCut = false;
            if (term.Length < 2) { findStatus = "Type at least 2 characters."; return; }
            if (gameFs == null) { findStatus = "Load the game folder first."; return; }
            int hits = 0;
            findsDone++;
            if (findKind != 1)
                foreach (string name in dialogueNames)
                {
                    byte[] data = gameFs.ReadFile(DialogueDocument.Folder + "/" + name.ToLowerInvariant());
                    if (data == null) continue;
                    DialogueDocument doc = DialogueDocument.Read(name, data);
                    foreach (DialogueEntry e in doc.Entries)
                    {
                        string text = e.Text ?? "";
                        int at = text.IndexOf(term, StringComparison.OrdinalIgnoreCase);
                        if (at < 0) continue;
                        if (++hits > FindMost) { findCut = true; break; }
                        findHits.Add((doc.Name, "{" + e.Id + "} " + Around(text, at, term.Length)));
                    }
                    if (findCut) break;
                }
            if (findKind != 0 && !findCut && protos != null)
                foreach (string script in protos.ScriptNames)
                {
                    byte[] data = gameFs.ReadFile("scripts/" + script.ToLowerInvariant() + ".int");
                    if (data == null) continue;
                    foreach (string run in Words(data))
                    {
                        int at = run.IndexOf(term, StringComparison.OrdinalIgnoreCase);
                        if (at < 0) continue;
                        if (++hits > FindMost) { findCut = true; break; }
                        findHits.Add((script + ".int", Around(run, at, term.Length)));
                    }
                    if (findCut) break;
                }
            findStatus = hits == 0 ? "No line has: " + term : (findCut ? "The first " + FindMost + " lines that have: " : hits + (hits == 1 ? " line has: " : " lines have: ")) + term;
        }

        /// <summary>The match with a few words on each side.</summary>
        private static string Around(string text, int at, int length)
        {
            int from = Math.Max(0, at - 40), to = Math.Min(text.Length, at + length + 60);
            return (from > 0 ? "..." : "") + text.Substring(from, to - from).Replace("\r", " ").Replace("\n", " ").Trim() + (to < text.Length ? "..." : "");
        }

        /// <summary>The runs of plain words inside a compiled script.</summary>
        private static IEnumerable<string> Words(byte[] data)
        {
            var sb = new StringBuilder();
            foreach (byte b in data)
            {
                if (b >= 32 && b < 127) { sb.Append((char)b); continue; }
                if (sb.Length >= 4) { string run = sb.ToString(); yield return run.Length > 200 ? run.Substring(0, 200) : run; }
                sb.Length = 0;
            }
            if (sb.Length >= 4) yield return sb.ToString();
        }

        private void DrawFindText()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { findOpen = false; GUIUtility.ExitGUI(); }
            Divider();
            GUILayout.Label("Find text in dialogues and scripts", accentStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float sideW = Mathf.Clamp(UiWidth * 0.3f, 300f, 460f), top = TopBarHeight - 24f;
            GUILayout.BeginArea(new Rect(0, top, sideW, UiHeight - top), panelStyle);
            findText = TextField("Text to find", findText);
            findKind = Choice("findkind", "Look in", findKind, new[] { "Dialogues", "Scripts", "Dialogues and scripts" });
            if (GUILayout.Button(Tip("Find now"))) RunFind();
            Mini(findStatus);
            Wrap("Searches every dialogue .MSG and every script .INT of the open game folder and its mods. A dialogue line shows its number; click the file name to open its text. A script shows the words around the match.");
            KeepTip(); GUILayout.EndArea();

            GUILayout.BeginArea(new Rect(sideW + 4f, top, UiWidth - sideW - 4f, UiHeight - top), panelStyle);
            findScroll = GUILayout.BeginScrollView(findScroll);
            string picked = null;
            foreach (var hit in findHits)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(hit.where, GUILayout.Width(150))) picked = hit.where;
                GUILayout.Label(hit.line, wrapStyle);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            if (picked != null)
            {
                if (picked.EndsWith(".MSG", StringComparison.OrdinalIgnoreCase))
                {
                    findOpen = false;
                    pendingTab = SideTab.Dialogue; hasPendingTab = true; sideScroll = Vector2.zero;
                    // Text lines edited in the dialogue tab are not thrown away without a question.
                    ConfirmLose(TextLinesUnsaved(), "text lines have", () => { OpenDialogue(picked); statusMessage = dialogueStatus; });
                }
                GUIUtility.ExitGUI();
            }
        }
    }
}
