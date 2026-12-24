using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// The quest editor: the game's Pip-Boy quest list. Each quest is a global variable whose value is its stage;
    /// the Pip-Boy shows it from one stage and marks it done from another. Dialogues check and set these stages.
    /// </summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool questEditorOpen;
        private int selQuest = -1;
        private bool questsDirty;
        private string questSearch = "";
        private readonly List<string> addedGlobals = new List<string>();
        private Vector2 questListScroll, questEditScroll;

        private void OpenQuestEditor()
        {
            if (gameFs == null) { ShowMessage("Quest editor", "Load the game folder first: quests live in the game data."); return; }
            if (gameNames == null) gameNames = GameNames.Load(gameFs);
            if (questBook == null) questBook = QuestBook.Load(gameFs);
            questEditorOpen = true;
        }

        private void DrawQuestEditor()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) questEditorOpen = false;
            Divider();
            if (GUILayout.Button(Tip("New quest"))) NewQuest();
            GUI.enabled = selQuest >= 0 && selQuest < questBook.Quests.Count;
            if (GUILayout.Button(Tip("Delete quest"))) { questBook.Quests.RemoveAt(selQuest); selQuest = -1; questsDirty = true; GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            Divider();
            if (GUILayout.Button(Tip("Save to game folder"))) SaveQuests();
            if (GUILayout.Button(Tip("Reload"))) ConfirmLose(questsDirty, "quests have", () => { questBook = QuestBook.Load(gameFs); gameNames = GameNames.Load(gameFs); addedGlobals.Clear(); selQuest = -1; questsDirty = false; });
            if (GUILayout.Button(Tip("Export as a mod..."))) { OpenModExport(); GUIUtility.ExitGUI(); }
            GUILayout.FlexibleSpace();
            GUILayout.Label(questBook.Quests.Count + " quests", accentStyle);
            if (questsDirty) GUILayout.Label("unsaved", miniStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, listW = Mathf.Clamp(UiWidth * 0.38f, 300f, 520f);
            GUILayout.BeginArea(new Rect(0, top, listW, UiHeight - top));
            DrawQuestList();
            KeepTip(); GUILayout.EndArea();
            GUILayout.BeginArea(new Rect(listW + 4f, top, UiWidth - listW - 4f, UiHeight - top));
            DrawQuestEdit();
            KeepTip(); GUILayout.EndArea();
        }

        private void DrawQuestList()
        {
            questListScroll = GUILayout.BeginScrollView(questListScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            questSearch = TextField("Find", questSearch);
            string s = (questSearch ?? "").Trim().ToLowerInvariant();
            foreach (var group in questBook.Quests.Select((q, i) => (q, i)).GroupBy(p => p.q.Location))
            {
                var shown = group.Where(p => s.Length == 0 || (p.q.Description + " " + gameNames.Global(p.q.Gvar)).ToLowerInvariant().Contains(s)).ToList();
                if (shown.Count == 0) continue;
                GUILayout.Label(questBook.Place(group.Key), accentStyle);
                foreach (var (q, i) in shown)
                {
                    string text = string.IsNullOrWhiteSpace(q.Description) ? "(no text) " + gameNames.Global(q.Gvar) : q.Description;
                    if (GUILayout.Button(text.Length > 70 ? text.Substring(0, 70) + "..." : text, i == selQuest ? accentStyleButton : GUI.skin.button)) { selQuest = i; GUIUtility.ExitGUI(); }
                }
            }
            GUILayout.EndScrollView();
        }

        private void DrawQuestEdit()
        {
            questEditScroll = GUILayout.BeginScrollView(questEditScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            if (selQuest < 0 || selQuest >= questBook.Quests.Count)
            {
                Bold("Quests");
                Box("Each quest is a global variable that holds its stage. The Pip-Boy lists the quest under its place once the variable reaches the shown stage, and marks it done at the done stage. In the dialogue designer, use the conditions \"Quest stage\" and the result \"Set quest stage\" to move a quest on.");
                List<string> issues = questBook.Validate(gameNames);
                Bold(issues.Count == 0 ? "No problems found." : issues.Count + " problem(s):");
                foreach (string issue in issues.Take(40)) Mini("- " + issue);
                GUILayout.EndScrollView();
                return;
            }
            Quest q = questBook.Quests[selQuest];
            Bold("Quest");
            GUILayout.Label("Pip-Boy text");
            string d = TextBox("quest", q.Description, 54f);
            if (d != q.Description) { q.Description = d; questsDirty = true; }
            int[] places = questBook.Places.Keys.ToArray();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Listed under", GUILayout.Width(fieldLabelWidth));
            string[] placeNames = questBook.Places.Values.ToArray();
            int at = Math.Max(0, Array.IndexOf(places, q.Location));
            if (places.Length > 0) PickRow("qplace", placeNames[at], 0); else GUILayout.Label("(none)", miniStyle);
            GUILayout.EndHorizontal();
            at = PickList("qplace", at, placeNames);
            if (places.Length > 0 && places[at] != q.Location) { q.Location = places[at]; questsDirty = true; }
            GUILayout.Label("Variable: " + q.Gvar + "  " + gameNames.Global(q.Gvar), boldStyle);
            int gvar = RefEditor(CondKind.GlobalVar, q.Gvar, "qgvar");
            if (gvar != q.Gvar) { q.Gvar = gvar; questsDirty = true; }
            int shownAt = IntField("Shown from stage", q.Display);
            int doneAt = IntField("Done from stage", q.Completed);
            if (shownAt != q.Display || doneAt != q.Completed) { q.Display = shownAt; q.Completed = doneAt; questsDirty = true; }
            string comment = TextField("Note (comment)", q.Comment);
            if (comment != q.Comment) { q.Comment = comment; questsDirty = true; }
            Mini("Text line " + q.DescriptionId + " in quests.msg.");

            DrawQuestPath(q);
            if (graph != null) Mini(graph != null && UsesGvar(graph, q.Gvar) ? "The open dialogue (" + graph.ScriptName + ") checks or sets it." : "The open dialogue does not use it.");
            GUILayout.EndScrollView();
        }

        private static bool UsesGvar(DialogueGraph g, int gvar)
        {
            bool cond(DialogueCondition c) => (c.Kind == CondKind.Quest || c.Kind == CondKind.GlobalVar) && c.Ref == gvar;
            bool act(DialogueAction a) => (a.Kind == ActionKind.SetQuest || a.Kind == ActionKind.SetGlobal || a.Kind == ActionKind.AddGlobal) && a.Ref == gvar;
            return g.Starts.Any(s => s.Conditions.Any(cond)) || g.Nodes.Any(n => n.OnEnter.Any(act) || n.Replies.Any(r => r.Conditions.Any(cond) || r.Actions.Any(act)));
        }

        /// <summary>A new quest with a new global variable, listed under the place of the selected quest.</summary>
        private void NewQuest()
        {
            string name = "GVAR_NEW_QUEST_" + (addedGlobals.Count + 1);
            gameNames.Globals.Add(name);
            gameNames.GlobalStarts.Add(0);
            addedGlobals.Add(name);
            int place = selQuest >= 0 && selQuest < questBook.Quests.Count ? questBook.Quests[selQuest].Location : questBook.Places.Keys.FirstOrDefault();
            var q = new Quest { Location = place, DescriptionId = questBook.NextDescriptionId(), Gvar = gameNames.Globals.Count - 1, Display = 1, Completed = 2, Description = "New quest.", Comment = name };
            questBook.Quests.Add(q);
            selQuest = questBook.Quests.Count - 1;
            questsDirty = true;
        }

        /// <summary>Writes quests.txt and quests.msg as loose files in the game folder, and vault13.gam when quests added variables.</summary>
        private void SaveQuests()
        {
            // Some games ship quests that look wrong here. Only new problems stop a save.
            List<string> issues = questBook.Validate(gameNames).Except(QuestBook.Load(gameFs).Validate(gameNames)).ToList();
            if (issues.Count > 0) { ShowMessage("Fix these first", string.Join("\n", issues.Take(20))); return; }
            try
            {
                string dataDir = Path.Combine(gameFs.WriteFolder, "data");
                string textDir = Path.Combine(gameFs.WriteFolder, "text", "english", "game");
                gameFs.NeedVisible(new[] { "data/quests.txt", "text/english/game/quests.msg", "data/vault13.gam" }.Take(addedGlobals.Count > 0 ? 3 : 2).ToArray());
                Directory.CreateDirectory(dataDir);
                Directory.CreateDirectory(textDir);
                questBook.SyncTexts();
                SafeFile.WriteText(Path.Combine(dataDir, "quests.txt"), questBook.WriteList(), true);
                SafeFile.Write(Path.Combine(textDir, "quests.msg"), questBook.QuestTexts.WriteBytes(), true);
                string report = "Wrote data\\quests.txt and text\\english\\game\\quests.msg in " + gameFs.WriteFolder + ". Files that were already there are kept as .bak, .bak.2 and so on (up to 5 copies).";
                if (addedGlobals.Count > 0)
                {
                    byte[] gam = gameFs.ReadFile("data/vault13.gam");
                    var sb = new StringBuilder(gam != null ? Encoding.GetEncoding(28591).GetString(gam).TrimEnd() : "GAME_GLOBAL_VARS:");
                    int first = gameNames.Globals.Count - addedGlobals.Count;
                    for (int i = 0; i < addedGlobals.Count; i++) sb.Append("\r\n").Append(addedGlobals[i].PadRight(40)).Append(":=0;    //      (").Append(first + i).Append(")");
                    SafeFile.WriteText(Path.Combine(dataDir, "vault13.gam"), sb.Append("\r\n").ToString(), true);
                    report += "\nAdded " + addedGlobals.Count + " global variable(s) to data\\vault13.gam. Saved games made before this will not load the new variables: start a new game to test.";
                    addedGlobals.Clear();
                }
                questsDirty = false;
                ShowMessage("Quests saved", report);
            }
            catch (Exception ex) { ShowMessage("Could not save quests", ex.Message); }
        }
    }
}
