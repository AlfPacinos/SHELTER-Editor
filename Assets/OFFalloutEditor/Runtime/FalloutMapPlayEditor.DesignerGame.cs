using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Opening the dialogues of the game itself: a list of every script that talks in the dialogue window.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private sealed class GameDialogue { public int Index; public string Name, About, Line; }

        /// <summary>The list on screen, or null when the graph is shown.</summary>
        private List<GameDialogue> gameDialogues;
        private string gameDialogueSearch = "";
        private Vector2 gameDialogueScroll;

        private string[] ScriptsLst() { return Encoding.GetEncoding(28591).GetString(gameFs.ReadFile("scripts/scripts.lst")).Replace("\r", "").Split('\n'); }

        private void OpenGameDialogues()
        {
            if (gameFs == null) { ShowMessage("Open a game dialogue", "Load the game folder first."); return; }
            if (gameDialogues != null) { gameDialogues = null; return; }
            ReadGameDialogues();
        }

        private void ReadGameDialogues()
        {
            try
            {
                string[] lines = ScriptsLst();
                gameDialogues = new List<GameDialogue>();
                for (int i = 0; i < lines.Length; i++)
                {
                    string name = DialogueImport.NameOf(lines[i]);
                    if (name.Length == 0 || !DialogueImport.HasDialogue(gameFs, name) || !gameFs.FileExists(DialogueDocument.Folder + "/" + name + ".msg")) continue;
                    int at = lines[i].IndexOf(';');
                    gameDialogues.Add(new GameDialogue { Index = i, Name = name, Line = lines[i], About = at < 0 ? "" : lines[i].Substring(at + 1).Split('#')[0].Trim() });
                }
                gameDialogues = gameDialogues.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToList();
            }
            catch (Exception ex) { gameDialogues = null; ShowMessage("Could not read the game's scripts", ex.Message); }
        }

        private void DrawGameDialogues(Rect area)
        {
            GUILayout.BeginArea(area, panelStyle);
            GUILayout.BeginHorizontal();
            OneLine("Dialogues of the game", boldStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("Cancel"))) { gameDialogues = null; GUILayout.EndHorizontal(); GUILayout.EndArea(); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            gameDialogueSearch = TextField("Find dialogue", gameDialogueSearch);
            string s = gameDialogueSearch.Trim();
            List<GameDialogue> found = gameDialogues.Where(d => s.Length == 0 || (d.Name + " " + d.About).IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            Mini(found.Count + " of " + gameDialogues.Count + " scripts. The name is the script; the text after it is the note in scripts.lst.");
            gameDialogueScroll = GUILayout.BeginScrollView(gameDialogueScroll, false, true, GUIStyle.none, theme.verticalScrollbar);
            if (gameDialogues.Count == 0) DrawStoryImport("dialogues");
            var left = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, wordWrap = false };
            foreach (GameDialogue d in found)
                if (GUILayout.Button(Tip(d.Name + (d.About.Length > 0 ? "   " + d.About : ""), "Game dialogue"), left, GUILayout.MinWidth(60f)))
                {
                    ConfirmLose(graphDirty, "dialogue has", () => LoadGameDialogue(d.Index));
                    break;
                }
            GUILayout.EndScrollView();
            MarkLast(GuideTarget.List, 0);
            KeepTip(); GUILayout.EndArea();
        }

        private void LoadGameDialogue(int index)
        {
            try
            {
                graph = OpenWithPatch(index, ScriptsLst()[index], out DialogueImport import, out string note);
                otherTexts.Clear();
                DialogueTexts.OtherLine = OtherLine;
                graphPath = "";
                graphDirty = false;
                selNode = selReply = -1;
                sim = null;
                gameDialogues = null;
                inspectorScroll = Vector2.zero;
                if (!hasPatch) graph.Arrange(NodeHeight); // Your own places of the boxes stay.
                FitGraph();
                MarkExported();
                statusMessage = "Opened " + graph.ScriptName + ": " + graph.Nodes.Count + " nodes" + (import.Whole.Count > 0 ? ", " + import.Whole.Count + " kept whole" : "") + (hasPatch ? ", with your changes" : "") + ".";
                if (note != null) { graphDirty = true; ShowMessage("A newer script", note); }
            }
            catch (Exception ex) { ShowMessage("Could not open this dialogue", ex.Message); }
        }

        private readonly Dictionary<int, DialogueDocument> otherTexts = new Dictionary<int, DialogueDocument>();

        /// <summary>A line of the text file that belongs to another script; the game counts scripts from 1.</summary>
        private string OtherLine(int list, int line)
        {
            if (!otherTexts.TryGetValue(list, out DialogueDocument d))
            {
                string[] scripts = ScriptsLst();
                string path = list > 0 && list <= scripts.Length ? DialogueDocument.Folder + "/" + DialogueImport.NameOf(scripts[list - 1]) + ".msg" : "";
                try { if (path.Length > 0 && gameFs != null && gameFs.FileExists(path)) d = DialogueDocument.Read(path, gameFs.ReadFile(path)); }
                catch (InvalidDataException ex) { Debug.LogWarning(ex.Message); }
                otherTexts[list] = d;
            }
            return d?.Entries.Find(e => e.Id == line)?.Text;
        }

        private int talksFor = -1;
        private bool talks;

        private bool DialogueNamed(int index, string name)
        {
            if (talksFor == index) return talks;
            talksFor = index;
            return talks = DialogueImport.HasDialogue(gameFs, name) && gameFs.FileExists(DialogueDocument.Folder + "/" + name + ".msg");
        }

        /// <summary>For a critter on the map: its dialogue in the designer.</summary>
        private void DrawOpenDialogue(MapObject critter)
        {
            if (!GUILayout.Button(Tip("Open its dialogue"))) return;
            int index = critter.ScriptIndex;
            ConfirmLose(graphDirty, "dialogue has", () => { OpenDesigner(); LoadGameDialogue(index); });
        }

        private void DrawGameNotes()
        {
            if (!Section("dlg.gamenotes", "When the NPC talks")) return;
            int whole = graph.Nodes.Count(n => n.Code.Length > 0);
            Mini("This dialogue comes from the game. Its script keeps deciding itself which node opens the dialogue, and all it does outside the dialogue stays as it is. Green boxes can open it; the test uses the same rules.");
            if (whole > 0) Mini(whole + " brown box(es) do something the designer has no words for. They are kept as the game has them: you can change what is said, not how it goes.");
            Mini("Blue boxes say nothing: they decide where the dialogue goes on.");
        }

        // The problems of a big dialogue take a moment to find, so not at every redraw.
        private List<string> graphIssues = new List<string>(), graphWarnings = new List<string>();
        private float graphIssuesNext;
        private DialogueGraph graphIssuesFor;
        private List<int> unreachableNodeIds = new List<int>();
        private List<int> trappedNodeIds = new List<int>();
        private readonly HashSet<int> changedNodeIds = new HashSet<int>();

        private void FindGraphIssues()
        {
            if (Event.current.type != EventType.Layout || graphIssuesFor == graph && Time.realtimeSinceStartup < graphIssuesNext) return;
            graphIssuesFor = graph;
            graphIssues = graph.Validate();
            graphWarnings = graph.Warnings(gameFs != null ? string.Join("\n", ScriptLines()) : null);
            unreachableNodeIds = graph.UnreachableNodes().Select(n => n.Id).ToList();
            trappedNodeIds = graph.TrappedNodes().Select(n => n.Id).ToList();
            changedNodeIds.Clear();
            foreach (DialogueNode n in graph.Nodes) if (NodeChangedSinceExport(n)) changedNodeIds.Add(n.Id);
            graphIssuesNext = Time.realtimeSinceStartup + 0.5f;
        }
    }
}
