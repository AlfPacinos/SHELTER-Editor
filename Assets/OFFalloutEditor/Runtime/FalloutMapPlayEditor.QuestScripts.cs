using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>In the quest inspector: every dialogue that checks or sets the quest's variable, and opening one.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private Dictionary<string, int> dialogueIndexByName;

        private static bool UsesGvar(DialogueGraph g, int gvar)
        {
            bool cond(DialogueCondition c) => (c.Kind == CondKind.Quest || c.Kind == CondKind.GlobalVar) && c.Ref == gvar;
            bool act(DialogueAction a) => (a.Kind == ActionKind.SetQuest || a.Kind == ActionKind.SetGlobal || a.Kind == ActionKind.AddGlobal) && a.Ref == gvar;
            return g.Starts.Any(s => s.Conditions.Any(cond)) || g.Nodes.Any(n => n.OnEnter.Any(act) || n.Replies.Any(r => r.Conditions.Any(cond) || r.Actions.Any(act)));
        }
        private GameFileSystem dialogueIndexFor;

        private void StartQuestPaths()
        {
            if (gameFs == null) return;
            questPaths = new QuestPaths(gameFs);
            questPathsRun = questPaths.Run();
            questPathsStep = "Starting";
        }

        /// <summary>Game dialogues by script name: line in scripts.lst, counted from 0.</summary>
        private Dictionary<string, int> DialogueIndexByName()
        {
            if (dialogueIndexByName != null && dialogueIndexFor == gameFs) return dialogueIndexByName;
            dialogueIndexFor = gameFs;
            dialogueIndexByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (gameFs == null) return dialogueIndexByName;
            try
            {
                string[] lines = ScriptsLst();
                for (int i = 0; i < lines.Length; i++)
                {
                    string name = DialogueImport.NameOf(lines[i]);
                    if (name.Length == 0 || dialogueIndexByName.ContainsKey(name)) continue;
                    if (DialogueImport.HasDialogue(gameFs, name) && gameFs.FileExists(DialogueDocument.Folder + "/" + name + ".msg"))
                        dialogueIndexByName[name] = i;
                }
            }
            catch (Exception ex) { Debug.LogWarning(ex.Message); }
            return dialogueIndexByName;
        }

        /// <summary>Opens one of the game's dialogues in the story editor, in the Dialogues view.</summary>
        private void OpenQuestDialogue(int index)
        {
            ConfirmLose(graphDirty, "dialogue has", () => { gameDialogues = null; OpenDesigner(); LoadGameDialogue(index); });
            GUIUtility.ExitGUI();
        }

        /// <summary>In the quest inspector: every dialogue that checks or sets the quest's variable, and the problems found.</summary>
        private void DrawQuestPath(Quest q)
        {
            GUILayout.Space(8);
            Bold("Who uses this quest");
            if (gameFs == null) { Mini("Load the game folder to see the scripts that use this quest."); return; }
            if (questPaths == null) StartQuestPaths();
            StepRun(ref questPathsRun, ref questPathsStep);
            if (questPaths == null || !questPaths.Done)
            {
                if (questPathsRun != null) { Mini(questPathsStep); return; }
                Mini("The script check stopped" + (questPathsStep.Length > 0 ? ": " + questPathsStep : "."));
                if (GUILayout.Button(Tip("Find who uses it"))) { StartQuestPaths(); GUIUtility.ExitGUI(); }
                return;
            }
            QuestPaths.Report r = questPaths.Of(q, q.Gvar >= 0 && q.Gvar < gameNames.GlobalStarts.Count ? gameNames.GlobalStarts[q.Gvar] : 0);
            foreach (string p in r.Problems) Warn(p);
            Dictionary<string, int> canOpen = DialogueIndexByName();
            List<(string name, string what)> dialogues = r.Users.Where(u => canOpen.ContainsKey(u.name)).ToList();
            List<string> other = r.Users.Where(u => !canOpen.ContainsKey(u.name)).Select(u => u.name).ToList();
            if (dialogues.Count == 0) Mini("No dialogue script checks or sets this variable.");
            else
            {
                Mini("Click a dialogue to open it in the story editor.");
                foreach (var u in dialogues)
                {
                    int index = canOpen[u.name];
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button(Tip(u.name, "Quest script"))) OpenQuestDialogue(index);
                    if (u.what.Length > 0) GUILayout.Label(u.what, wrapStyle);
                    GUILayout.EndHorizontal();
                }
            }
            if (other.Count > 0) Mini("Other scripts: " + string.Join(", ", other));
            if (graph != null && UsesGvar(graph, q.Gvar)) Mini("The open dialogue (" + graph.ScriptName + ") also checks or sets it.");
            Mini("Changes that are not exported yet are not in this list.");
        }
    }
}
