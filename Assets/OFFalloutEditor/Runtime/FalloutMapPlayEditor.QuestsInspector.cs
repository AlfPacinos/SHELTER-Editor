using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void DrawQuestInspector()
        {
            questEditScroll = GUILayout.BeginScrollView(questEditScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            if (selQuest < 0 || selQuest >= questBook.Quests.Count)
            {
                Bold("Quests");
                Box("Pick a quest from the list on the left. Each quest is a global variable that holds its stage. The Pip-Boy lists the quest under its place once the variable reaches the shown stage, and marks it done at the done stage.");
                List<string> issues = questBook.Validate(gameNames);
                Bold(issues.Count == 0 ? "No problems found." : issues.Count + " problem(s):");
                foreach (string issue in issues.Take(40)) Mini("- " + issue);
                GUILayout.EndScrollView();
                return;
            }
            Quest q = questBook.Quests[selQuest];
            if (Section("q.quest", "Quest")) {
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
            Mini("Shown from stage " + q.Display + ", done from stage " + q.Completed + ". Click the Shown and Done nodes to change them.");
            string comment = TextField("Note (comment)", q.Comment);
            if (comment != q.Comment) { q.Comment = comment; questsDirty = true; }
            string starter = TextField("Starter dialogue script", q.StarterDialogue);
            if (starter != q.StarterDialogue) { q.StarterDialogue = starter; questsDirty = true; }
            if (GUILayout.Button(Tip("Make dialogue for this quest"))) { MakeDialogueForQuest(q); GUIUtility.ExitGUI(); }
            Mini("Make dialogue starts a new dialogue that offers this quest, takes it and pays its rewards.");
            Mini("Text line " + q.DescriptionId + " in quests.msg.");

                        }
            GUILayout.Space(6);
            if (Section("q.named", "Named stages")) {
            foreach (int i in Enumerable.Range(0, q.Stages.Count).OrderBy(k => q.Stages[k].Value))
            {
                QuestStage st = q.Stages[i];
                GUILayout.BeginHorizontal();
                int v = IntField("Value", st.Value);
                string nm = TextField("Name", st.Name);
                if (v != st.Value || nm != st.Name) { st.Value = v; st.Name = nm; questsDirty = true; }
                if (GUILayout.Button(Tip("x", "Remove stage"), GUILayout.Width(24))) { q.Stages.RemoveAt(i); questsDirty = true; GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
            }
            var allGraphs = new List<DialogueGraph>();
            if (graph != null) allGraphs.Add(graph);
            DialogueGraph starter = LoadStarterDialogue(q);
            if (starter != null && !allGraphs.Contains(starter)) allGraphs.Add(starter);
            selStage = Mathf.Clamp(selStage, -1, QuestStages(q, allGraphs).Count - 1);
            if (GUILayout.Button(Tip("Add stage")))
            {
                q.Stages.Add(new QuestStage { Value = NextStageValue(q), Name = "Stage" });
                questsDirty = true;
                GUIUtility.ExitGUI();
            }

            }
            GUILayout.Space(6);
            if (Section("q.selected", "Selected stage")) {
            var graphs = new List<DialogueGraph>();
            if (graph != null) graphs.Add(graph);
            DialogueGraph starter2 = LoadStarterDialogue(q);
            if (starter2 != null && !graphs.Contains(starter2)) graphs.Add(starter2);
            var stages = QuestStages(q, graphs);
            if (selStage >= 0 && selStage < stages.Count)
            {
                StageInfo st = stages[selStage];
                Mini(st.Name + "  (stage " + st.Value + ")");
                if (st.IsPipBoy)
                {
                    if (st.Name == "Shown")
                    {
                        int v = IntField("Shown from stage", q.Display);
                        if (v != q.Display) { q.Display = v; questsDirty = true; }
                    }
                    else if (st.Name == "Failed")
                    {
                        int v = IntField("Failed from stage", q.Failed);
                        if (v != q.Failed) { q.Failed = v; questsDirty = true; }
                    }
                    else
                    {
                        int v = IntField("Done from stage", q.Completed);
                        if (v != q.Completed) { q.Completed = v; questsDirty = true; }
                    }
                }
                else if (st.NamedIndex >= 0 && st.NamedIndex < q.Stages.Count)
                {
                    QuestStage nst = q.Stages[st.NamedIndex];
                    int v = IntField("Value", nst.Value);
                    string nm = TextField("Name", nst.Name);
                    if (v != nst.Value || nm != nst.Name) { nst.Value = v; nst.Name = nm; questsDirty = true; }
                    if (GUILayout.Button(Tip("Remove"), GUILayout.Width(80)))
                    {
                        q.Stages.RemoveAt(st.NamedIndex);
                        selStage = -1;
                        questsDirty = true;
                        GUIUtility.ExitGUI();
                    }
                }
                if (graphs.Count == 0) Mini("No game dialogues are loaded.");
                else
                {
                    var links = QuestInsights.StageUses(q, graphs).Where(u => u.Stage == st.Value).ToList();
                    if (links.Count == 0) Mini("No node of the open dialogue uses this stage.");
                    else
                    {
                        Mini("Dialogue " + links[0].Dialogue + ":");
                        foreach (QuestStageUse u in links.Take(8)) Mini("- " + u.Node + (u.Sets ? " sets this stage." : " checks this stage."));
                    }
                }
            }
            else Mini("Click a stage node on the left to select it.");

            }
            GUILayout.Space(6);
            if (Section("q.failed", "Failed stage")) {
            int fv = IntField("Failed at stage (-1 = never)", q.Failed);
            if (fv != q.Failed) { q.Failed = fv; questsDirty = true; }
            Mini("A stage between shown and done where the quest fails. Use -1 for a quest that cannot fail. The game's Pip-Boy has no failed mark: this is a note for you and for Check story.");
            }
            GUILayout.Space(6);
            if (Section("q.prereq", "Prerequisites")) {
            string cur = string.Join(", ", q.Prerequisites);
            string nv = TextField("Quest vars (comma separated)", cur);
            if (nv != cur) {
                var list = new List<int>();
                foreach (string part in nv.Split(',')) { int v; if (int.TryParse(part.Trim(), out v)) list.Add(v); }
                q.Prerequisites = list; questsDirty = true;
            }
            Mini("Global variables of quests that must be done first. The game does not check this by itself: add the condition Quest stage to the reply that offers the quest.");
            }
            GUILayout.Space(6);
            if (Section("q.obj", "Objectives")) {
            for (int i = 0; i < q.Objectives.Count; i++)
            {
                QuestObjective o = q.Objectives[i];
                GUILayout.BeginHorizontal();
                string ot = TextField("Text", o.Text);
                int od = IntField("Done at", o.DoneAt);
                if (ot != o.Text || od != o.DoneAt) { o.Text = ot; o.DoneAt = od; questsDirty = true; }
                if (GUILayout.Button(Tip("x", "Remove"), GUILayout.Width(24))) { q.Objectives.RemoveAt(i); questsDirty = true; GUIUtility.ExitGUI(); break; }
                GUILayout.EndHorizontal();
            }
            if (GUILayout.Button(Tip("Add objective"))) { q.Objectives.Add(new QuestObjective()); questsDirty = true; GUIUtility.ExitGUI(); }
            Mini("Notes for you, kept with the project. The game's Pip-Boy shows only the Pip-Boy text. Done at -1: the goal counts from the start.");
            }
            GUILayout.Space(6);
            if (Section("q.rew", "Rewards")) {
            for (int i = 0; i < q.Rewards.Count; i++)
            {
                QuestReward r = q.Rewards[i];
                GUILayout.BeginVertical(boxStyle);
                string rt = TextField("Text", r.Text);
                int rxp = IntField("XP", r.Xp);
                int rcaps = IntField("Caps", r.Caps);
                int rit = IntField("Item PID (-1 none)", r.ItemPid);
                int ric = IntField("Item count", r.ItemCount);
                int rg = IntField("Global var (-1 none)", r.Gvar);
                int ra = IntField("Amount", r.Amount);
                if (rt != r.Text || rxp != r.Xp || rcaps != r.Caps || rit != r.ItemPid || ric != r.ItemCount || rg != r.Gvar || ra != r.Amount) { r.Text = rt; r.Xp = rxp; r.Caps = rcaps; r.ItemPid = rit; r.ItemCount = ric; r.Gvar = rg; r.Amount = ra; questsDirty = true; }
                if (GUILayout.Button(Tip("x", "Remove"), GUILayout.Width(24))) { q.Rewards.RemoveAt(i); questsDirty = true; GUIUtility.ExitGUI(); }
                GUILayout.EndVertical();
            }
            if (GUILayout.Button(Tip("Add reward"))) { q.Rewards.Add(new QuestReward()); questsDirty = true; GUIUtility.ExitGUI(); }
            Mini(QuestInsights.RewardSummary(q));
            }
            GUILayout.Space(6);
            if (Section("q.rewardscript", "Reward script (paste into dialogue)")) {
            string script = RewardScript(q);
            GUILayout.TextArea(script, GUILayout.MinHeight(60));
            if (GUILayout.Button(Tip("Copy reward script"))) { GUIUtility.systemCopyBuffer = script; statusMessage = "Reward script copied."; }
            Mini("Paste these lines into the result of the dialogue node that completes the quest.");
            }
            GUILayout.Space(6);
            if (Section("q.deps", "Dependencies")) {
            foreach (string line in QuestInsights.DependencyLines(questBook, q).Take(30)) Mini(line);
            }
            GUILayout.Space(6);
            if (Section("q.templates", "Quest templates")) {
            string tn = TextField("Template name", questTemplateName);
            if (tn != questTemplateName) questTemplateName = tn;
            if (GUILayout.Button(Tip("Save as template")))
            {
                string name = string.IsNullOrWhiteSpace(questTemplateName) ? "Template" : questTemplateName.Trim();
                QuestTemplates.SaveFrom(name, q);
                questTemplateName = "";
                statusMessage = "Saved quest template \"" + name + "\".";
                GUIUtility.ExitGUI();
            }
            foreach (QuestTemplate t in QuestTemplates.Templates.ToList())
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(t.Name, miniStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(Tip("Use template"), GUILayout.Width(44))) { t.ApplyTo(q); questsDirty = true; selStage = -1; GUIUtility.ExitGUI(); }
                if (GUILayout.Button(Tip("x", "Delete template"), GUILayout.Width(24))) { QuestTemplates.Remove(t.Name); GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
            }
            if (QuestTemplates.Templates.Count == 0) Mini("No saved templates yet. Save this quest to use its stages and rewards again.");
            Mini("Templates are kept on this computer, apart from the game. A template keeps this quest's text id, variable and place.");
            }
            GUILayout.Space(6);
            if (Section("q.journal", "Journal per stage")) {
            foreach (QuestStage st in q.Stages)
            {
                string jl = TextField(st.Name + " (" + st.Value + ")", st.Journal);
                if (jl != st.Journal) { st.Journal = jl; questsDirty = true; }
            }
            Mini("Notes for you about each stage, kept with the project. The game's Pip-Boy does not show them.");
            }
            DrawQuestPreview(q);
            DrawQuestPath(q);
            GUILayout.EndScrollView();
        }

        private string RewardScript(Quest q)
        {
            var sb = new System.Text.StringBuilder();
            foreach (QuestReward r in q.Rewards)
            {
                if (r.Xp > 0) sb.Append("give_exp_points(").Append(r.Xp).Append(");\r\n");
                if (r.Caps > 0)
                {
                    sb.Append("item_obj := create_object_sid(41, 0, 0, -1);\r\n");
                    if (r.Caps == 1) sb.Append("add_obj_to_inven(dude_obj, item_obj);\r\n");
                    else sb.Append("add_mult_objs_to_inven(dude_obj, item_obj, ").Append(r.Caps).Append(");\r\n");
                }
                if (r.ItemPid >= 0)
                {
                    sb.Append("item_obj := create_object_sid(").Append(r.ItemPid).Append(", 0, 0, -1);\r\n");
                    if (r.ItemCount <= 1) sb.Append("add_obj_to_inven(dude_obj, item_obj);\r\n");
                    else sb.Append("add_mult_objs_to_inven(dude_obj, item_obj, ").Append(r.ItemCount).Append(");\r\n");
                }
                if (r.Gvar >= 0 && r.Amount != 0)
                    sb.Append("set_global_var(").Append(r.Gvar).Append(", global_var(").Append(r.Gvar).Append(") + ").Append(r.Amount).Append(");\r\n");
                if (!string.IsNullOrWhiteSpace(r.Text))
                    sb.Append("display_msg(\"").Append(r.Text.Trim().Replace("\\", "").Replace('"', '\'')).Append("\");\r\n");
            }
            if (sb.Length == 0) sb.Append("// No rewards set yet.");
            else if (sb.ToString().IndexOf("item_obj", StringComparison.Ordinal) >= 0) sb.Insert(0, "variable item_obj;\r\n");
            return sb.ToString();
        }

    }
}
