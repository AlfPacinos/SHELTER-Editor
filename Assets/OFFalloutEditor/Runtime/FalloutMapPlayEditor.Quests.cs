using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// The quest editor: pick a quest from the list on the left; its stages are drawn as nodes on a graph.
    /// The selected quest is edited in the panel on the right.
    /// </summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private bool questEditorOpen;
        private int selQuest = -1;
        private int selStage = -1;
        private bool questsDirty;
        private readonly List<string> addedGlobals = new List<string>();
        private Vector2 questEditScroll;
        private Vector2 questListScroll;
        private readonly HashSet<int> questGroupOpen = new HashSet<int>();
        private int questGroupFor = -1;
        private readonly Dictionary<string, DialogueGraph> starterGraphCache = new Dictionary<string, DialogueGraph>(StringComparer.OrdinalIgnoreCase);
        private GameFileSystem starterGraphsFor;
        private Vector2 questPan = new Vector2(20, 20);
        private float questZoom = 1f;
        private bool questPanning;
        private string questSearch = "";
        private QuestTemplateLibrary questTemplates;
        private string questTemplateName = "";

        private QuestTemplateLibrary QuestTemplates
        {
            get { return questTemplates ?? (questTemplates = QuestTemplateLibrary.Load()); }
        }

        private void OpenQuestEditor()
        {
            if (gameFs == null) { ShowMessage("Quest editor", "Load the game folder first: quests live in the game data."); return; }
            EnsureStoryData();
            questEditorOpen = true;
            designerOpen = false;
            int lastQ = PlayerPrefs.GetInt("OFFalloutEditor.Play.LastQuest", -1);
            if (selQuest < 0 && lastQ >= 0 && lastQ < questBook.Quests.Count) selQuest = lastQ;
        }

        private void DrawQuestEditor()
        {
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back to map"))) questEditorOpen = false;
            Divider();
            DrawStoryModeButtons();
            Divider();
            if (GUILayout.Button(Tip("New quest"))) { NewQuest(); GUIUtility.ExitGUI(); }
            GUI.enabled = selQuest >= 0 && selQuest < questBook.Quests.Count;
            if (GUILayout.Button(Tip("Delete quest")))
            {
                Quest target = questBook.Quests[selQuest];
                string name = questBook.NameOf(target.Gvar, gameNames);
                ShowConfirm("Delete quest?", "Remove \"" + name + "\" from the list? Save to game folder to write the change.", () =>
                {
                    int idx = questBook.Quests.IndexOf(target);
                    if (idx < 0) return;
                    questBook.Quests.RemoveAt(idx);
                    selQuest = -1;
                    selStage = -1;
                    questsDirty = true;
                });
            }
            GUI.enabled = true;
            Divider();
            if (GUILayout.Button(Tip("Save to game folder"))) SaveQuests();
            if (GUILayout.Button(Tip("Check story"))) CheckStory();
            if (GUILayout.Button(Tip("Find stages")))
            {
                FindQuestStages();
                GUIUtility.ExitGUI();
            }
            if (GUILayout.Button(Tip("Export all"))) { ExportAllStory(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Reload"))) ConfirmLose(questsDirty, "quests have", () => { questBook = QuestBook.Load(gameFs); gameNames = GameNames.Load(gameFs); addedGlobals.Clear(); selQuest = -1; selStage = -1; questsDirty = false; });
            GUILayout.FlexibleSpace();
            GUILayout.Label(questBook.Quests.Count + " quests", accentStyle);
            if (questsDirty) GUILayout.Label("unsaved", miniStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f;
            float listW = 200f;
            float inspectorW = Mathf.Clamp(UiWidth * 0.34f, 340f, 480f);
            Rect listArea = new Rect(0, top, listW, UiHeight - top);
            Rect graphArea = new Rect(listW + 4f, top, UiWidth - listW - inspectorW - 8f, UiHeight - top);
            Rect inspectorArea = new Rect(UiWidth - inspectorW, top, inspectorW, UiHeight - top);
            DrawQuestList(listArea);
            DrawStageGraph(graphArea);
            GUILayout.BeginArea(inspectorArea);
            DrawQuestInspector();
            KeepTip(); GUILayout.EndArea();
        }

        private void DrawQuestList(Rect area)
        {
            GUILayout.BeginArea(area);
            GUILayout.Label(Tip("Find quest"));
            questSearch = GUILayout.TextField(questSearch ?? "", GUILayout.MinWidth(50));
            questListScroll = GUILayout.BeginScrollView(questListScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            string filter = (questSearch ?? "").Trim();
            bool shownAny = false;
            // A newly picked quest opens its place once; after that the place can be folded.
            if (questGroupFor != selQuest)
            {
                questGroupFor = selQuest;
                if (selQuest >= 0 && selQuest < questBook.Quests.Count) questGroupOpen.Add(questBook.Quests[selQuest].Location);
            }
            // Group by place when not filtering, so long lists stay readable.
            var groups = new Dictionary<int, List<int>>();
            for (int i = 0; i < questBook.Quests.Count; i++)
            {
                Quest q = questBook.Quests[i];
                string full = string.IsNullOrWhiteSpace(q.Description) ? "(no text) GVAR " + q.Gvar : q.Description;
                string gvarName = gameNames != null ? gameNames.Global(q.Gvar) : "";
                if (filter.Length > 0 && !Contains(full, filter) && !Contains(q.Comment, filter) && !Contains(gvarName, filter)) continue;
                if (!groups.ContainsKey(q.Location)) groups[q.Location] = new List<int>();
                groups[q.Location].Add(i);
            }
            foreach (var kv in groups)
            {
                if (filter.Length == 0)
                {
                    bool open = questGroupOpen.Contains(kv.Key);
                    string arrow = open ? "v " : "> ";
                    if (GUILayout.Button(Tip(arrow + questBook.Place(kv.Key), open ? "Hide the quests of this place" : "Show the quests of this place"), open ? accentStyle : miniStyle))
                    {
                        if (open) questGroupOpen.Remove(kv.Key); else questGroupOpen.Add(kv.Key);
                        GUIUtility.ExitGUI();
                    }
                    if (!open) continue;
                }
                foreach (int i in kv.Value)
                {
                    Quest q = questBook.Quests[i];
                    string full = string.IsNullOrWhiteSpace(q.Description) ? "(no text) GVAR " + q.Gvar : q.Description;
                    shownAny = true;
                    bool sel = i == selQuest;
                    string label = full.Length > 26 ? full.Substring(0, 26) + "..." : full;
                    if (GUILayout.Button(Tip(label, "Open this quest's stages"), sel ? accentStyle : miniStyle)) { selQuest = i; selStage = -1; PlayerPrefs.SetInt("OFFalloutEditor.Play.LastQuest", i); }
                }
            }
            if (questBook.Quests.Count == 0) Mini("No quests yet. Click New quest.");
            else if (!shownAny) Mini("No quest matches.");
            GUILayout.EndScrollView(); MarkLast(GuideTarget.List, 0);
            KeepTip(); GUILayout.EndArea();
        }
        private static bool Contains(string text, string filter) => (text ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>Adds a named stage for every value the game's scripts set or ask between the shown and the done stage.</summary>
        private void FindQuestStages()
        {
            if (questPaths == null || !questPaths.Done)
            {
                StartQuestPaths();
                try { while (questPathsRun != null && questPathsRun.MoveNext()) questPathsStep = questPathsRun.Current; }
                catch (Exception ex) { questPathsStep = "It stopped: " + ex.Message; }
                questPathsRun = null;
            }
            if (questPaths == null || !questPaths.Done) { ShowMessage("Could not read the scripts", questPathsStep); return; }
            int added = questPaths.AddStages(questBook);
            if (added > 0) questsDirty = true;
            ShowMessage("Stages found", "Looked through " + questPaths.Scripts.Count + " scripts and added " + added + " stage(s).");
        }

        private void NewQuest()
        {
            string name = "GVAR_NEW_QUEST_" + (addedGlobals.Count + 1);
            gameNames.Globals.Add(name);
            gameNames.GlobalStarts.Add(0);
            addedGlobals.Add(name);
            int place = selQuest >= 0 && selQuest < questBook.Quests.Count
                ? questBook.Quests[selQuest].Location : questBook.Places.Keys.FirstOrDefault();
            var q = new Quest { Location = place, DescriptionId = questBook.NextDescriptionId(), Gvar = gameNames.Globals.Count - 1, Display = 1, Completed = 2, Description = "New quest.", Comment = name };
            questBook.Quests.Add(q);
            selQuest = questBook.Quests.Count - 1;
            selStage = -1;
            questsDirty = true;
        }

        private void MakeDialogueForQuest(Quest q)
        {
            string name = FreeQuestScriptName(q);
            ConfirmLose(graphDirty, "dialogue has", () =>
            {
                graph = QuestDialogue.CreateForQuest(q, name);
                gameDialogues = null;
                graphPath = "";
                graphDirty = true;
                graphZoom = 1f;
                graphPan = new Vector2(20, 20);
                selNode = graph.Nodes.Count > 0 ? graph.Nodes[0].Id : -1;
                selReply = -1;
                sim = null;
                q.StarterDialogue = graph.ScriptName;
                questsDirty = true;
                OpenDesigner();
            });
        }

        private string FreeQuestScriptName(Quest q)
        {
            string baseName = QuestDialogue.ScriptNameFor(q);
            string name = baseName;
            for (int n = 0; n < 36 && QuestScriptTaken(name); n++)
                name = baseName.Substring(0, Math.Min(baseName.Length, 7)) + (char)('A' + n % 26);
            return name;
        }

        private bool QuestScriptTaken(string name)
        {
            if (gameFs == null) return false;
            try { return DialogueSetup.LineOf(ScriptLines(), name) >= 0; }
            catch (Exception) { return false; }
        }

        /// <summary>Writes the quests. False when a problem stopped it; the message is already shown.</summary>
        private bool SaveQuests(bool quiet = false)
        {
            List<string> issues = questBook.Validate(gameNames, protos).Except(QuestBook.Load(gameFs).Validate(gameNames, protos)).ToList();
            if (issues.Count > 0) { ShowMessage("Fix these first", string.Join("\n", issues.Take(20))); return false; }
            try
            {
                string dataDir = Path.Combine(gameFs.WriteFolder, "data");
                string textDir = Path.Combine(gameFs.WriteFolder, "text", "english", "game");
                gameFs.NeedVisible(new[] { "data/quests.txt", "text/english/game/quests.msg", "data/vault13.gam" }.Take(addedGlobals.Count > 0 ? 3 : 2).ToArray());
                Directory.CreateDirectory(dataDir);
                Directory.CreateDirectory(textDir);
                questBook.SyncTexts();
                SafeFile.WriteText(Path.Combine(dataDir, "quests.txt"), questBook.WriteList(), true);
                SafeFile.WriteText(Path.Combine(dataDir, "quests.stages"), questBook.WriteStages(), true);
                SafeFile.Write(Path.Combine(textDir, "quests.msg"), questBook.QuestTexts.WriteBytes(), true);
                string report = "Wrote data\\quests.txt and text\\english\\game\\quests.msg in " + gameFs.WriteFolder + ". Files that were already there are kept as .bak, .bak.2 and so on (up to 5 copies).";
                if (addedGlobals.Count > 0)
                {
                    byte[] gam = gameFs.ReadFile("data/vault13.gam");
                    var sb = new StringBuilder(gam != null ? Encoding.GetEncoding(28591).GetString(gam).TrimEnd() : "GAME_GLOBAL_VARS:");
                    int first = gameNames.Globals.Count - addedGlobals.Count;
                    for (int i = 0; i < addedGlobals.Count; i++)
                        sb.Append("\r\n").Append(addedGlobals[i].PadRight(40)).Append(":=").Append(0).Append(";    //      (").Append(first + i).Append(")");
                    SafeFile.WriteText(Path.Combine(dataDir, "vault13.gam"), sb.Append("\r\n").ToString(), true);
                    report += "\nAdded " + addedGlobals.Count + " global variable(s) to data\\vault13.gam. Saved games made before this will not load the new variables: start a new game to test.";
                    addedGlobals.Clear();
                }
                questsDirty = false;
                if (quiet) statusMessage = "Quests saved to " + gameFs.WriteFolder;
                else ShowMessage("Quests saved", report);
                return true;
            }
            catch (Exception ex) { ShowMessage("Could not save quests", ex.Message); return false; }
        }
    }
}