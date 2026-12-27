using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        /// <summary>One row of a quest's stage flow chart.</summary>
        /// <remarks>Value, display name, whether it is a Pip-Boy stage, and its index in Quest.Stages (-1 for Pip-Boy stages).</remarks>
        private struct StageInfo
        {
            public int Value;
            public string Name;
            public bool IsPipBoy;
            public int NamedIndex;
        }

        private DialogueGraph LoadStarterDialogue(Quest q)
        {
            if (q == null || string.IsNullOrWhiteSpace(q.StarterDialogue) || gameFs == null) return null;
            if (!ReferenceEquals(starterGraphsFor, gameFs)) { starterGraphCache.Clear(); starterGraphsFor = gameFs; }
            string key = q.StarterDialogue.Trim();
            if (starterGraphCache.TryGetValue(key, out DialogueGraph cached)) return cached;
            DialogueGraph result = null;
            try
            {
                string[] lines = ScriptsLst();
                for (int i = 0; i < lines.Length; i++)
                {
                    if (DialogueImport.NameOf(lines[i]).Equals(key, StringComparison.OrdinalIgnoreCase))
                    {
                        result = DialogueImport.Open(gameFs, i, lines[i], out _);
                        break;
                    }
                }
            }
            catch { result = null; }
            starterGraphCache[key] = result;
            return result;
        }

        private List<StageInfo> QuestStages(Quest q, IEnumerable<DialogueGraph> graphs = null)
        {
            var stages = new List<StageInfo>();
            // Pip-Boy stages.
            stages.Add(new StageInfo { Value = q.Display, Name = "Shown", IsPipBoy = true, NamedIndex = -1 });
            stages.Add(new StageInfo { Value = q.Completed, Name = "Done", IsPipBoy = true, NamedIndex = -1 });
            if (q.Failed >= 0 && (q == failedInHand || q.Failed != q.Display && q.Failed != q.Completed))
                stages.Add(new StageInfo { Value = q.Failed, Name = "Failed", IsPipBoy = true, NamedIndex = -1 });
            // Every named stage, even if its value is outside the shown/done range.
            int ni = 0;
            foreach (QuestStage st in q.Stages)
            {
                // One that is being changed stays, also while its number is that of another stage for a moment.
                if (st != stageInHand && stages.Any(s => s.Value == st.Value)) { ni++; continue; }
                string nm = string.IsNullOrWhiteSpace(st.Name) ? "Stage " + st.Value : st.Name;
                stages.Add(new StageInfo { Value = st.Value, Name = nm, IsPipBoy = false, NamedIndex = ni });
                ni++;
            }
            // Stages referenced by the open or starter dialogue.
            if (graphs != null)
            {
                foreach (int v in QuestInsights.StageUses(q, graphs).Select(u => u.Stage).Distinct())
                {
                    if (stages.Any(s => s.Value == v)) continue;
                    QuestStage st = q.Stages.FirstOrDefault(x => x.Value == v);
                    string nm = (st != null && !string.IsNullOrWhiteSpace(st.Name)) ? st.Name : "Stage " + v;
                    int idx = st != null ? q.Stages.IndexOf(st) : -1;
                    stages.Add(new StageInfo { Value = v, Name = nm, IsPipBoy = false, NamedIndex = idx });
                }
            }
            stages.Sort((a, b) => a.Value.CompareTo(b.Value));
            return stages;
        }

        private Rect StageNodeRect(int index)
        {
            float w = 200f;
            float x = questPan.x + 40f;
            float y = questPan.y + 40f + index * 150f;
            return new Rect(x, y, w, 130f);
        }

        private void DrawStageGraph(Rect area)
        {
            MarkArea(GuideTarget.Boxes, area);
            Event e = Event.current;
            if (e.type == EventType.Repaint) DrawRect(area, ThemeBg);
            if (selQuest < 0 || selQuest >= questBook.Quests.Count)
            {
                GUI.BeginGroup(area);
                GUI.Label(new Rect(12, 12, area.width - 24, 40), "Pick a quest from the list on the left to see its stages.", miniStyle);
                GUI.EndGroup();
                return;
            }
            Quest q = questBook.Quests[selQuest];
            var graphs = new List<DialogueGraph>();
            if (graph != null) graphs.Add(graph);
            DialogueGraph starter = LoadStarterDialogue(q);
            if (starter != null && !graphs.Contains(starter)) graphs.Add(starter);
            var stages = QuestStages(q, graphs);
            var uses = QuestInsights.StageUses(q, graphs);
            Matrix4x4 plain = GUI.matrix;
            GUI.matrix = plain * Matrix4x4.Scale(new Vector3(questZoom, questZoom, 1f));
            GUI.BeginGroup(new Rect(area.x / questZoom, area.y / questZoom, area.width / questZoom, area.height / questZoom));
            Vector2 m = e.mousePosition;
            var view = new Rect(0, 0, area.width / questZoom, area.height / questZoom);
            bool inside = view.Contains(m);
            Rect fitButton = new Rect(area.width - 96f, 8f, 88f, 22f);
            bool onFit = fitButton.Contains(m * questZoom);

            // Arrows first.
            if (e.type == EventType.Repaint)
            {
                for (int i = 1; i < stages.Count; i++)
                {
                    Rect prev = StageNodeRect(i - 1);
                    Rect cur = StageNodeRect(i);
                    Vector2 from = new Vector2(prev.x + prev.width * 0.5f, prev.yMax);
                    Vector2 to = new Vector2(cur.x + cur.width * 0.5f, cur.y);
                    DrawArrow(from, to, ThemeAccent);
                }
            }
            // Nodes.
            for (int i = 0; i < stages.Count; i++)
            {
                Rect r = StageNodeRect(i);
                bool selected = i == selStage;
                if (e.type == EventType.Repaint)
                {
                    Color headerColor = ThemeRaised;
                    if (stages[i].IsPipBoy)
                    {
                        if (stages[i].Name == "Shown") headerColor = new Color32(70, 92, 60, 255);
                        else if (stages[i].Name == "Done") headerColor = new Color32(58, 70, 92, 255);
                        else if (stages[i].Name == "Failed") headerColor = new Color32(92, 48, 48, 255);
                    }
                    else headerColor = new Color32(92, 74, 48, 255);
                    if (selected) headerColor = ThemeAccent;
                    DrawRect(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), selected ? ThemeAccent : ThemeEdge);
                    DrawRect(r, ThemePanel);
                    DrawRect(new Rect(r.x, r.y, r.width, 24f), headerColor);
                }
                string title = stages[i].Name + "  (" + stages[i].Value + ")";
                if (title.Length > 28) title = title.Substring(0, 28);
                GUI.Label(new Rect(r.x + 6, r.y + 2, r.width - 12, 22), title, boldStyle);
                string sub = stages[i].IsPipBoy
                    ? (stages[i].Name == "Shown" ? "Shown in Pip-Boy" : stages[i].Name == "Done" ? "Done in Pip-Boy" : stages[i].Name == "Failed" ? "Your note" : "Pip-Boy stage")
                    : "Named stage";
                GUI.Label(new Rect(r.x + 6, r.y + 25, r.width - 12, 22), sub, miniStyle);
                string detail = StageDetail(q, stages[i], uses);
                GUI.Label(new Rect(r.x + 6, r.y + 46, r.width - 12, 82), detail, miniWrap);
            }

            // Input.
            if (e.type == EventType.ScrollWheel && inside)
            {
                float before = questZoom;
                questZoom = Mathf.Clamp(questZoom * (e.delta.y > 0 ? 0.9f : 1.1f), 0.5f, 2f);
                questPan += (m - questPan) * (1f - questZoom / before);
                e.Use();
            }
            else if (e.type == EventType.MouseDown && inside && !onFit && e.button == 0)
            {
                selStage = -1;
                failedInHand = null;
                for (int i = 0; i < stages.Count; i++) if (StageNodeRect(i).Contains(m)) selStage = i;
                e.Use();
            }
            else if (e.type == EventType.MouseDown && inside && !onFit && (e.button == 1 || e.button == 2))
            {
                questPanning = true;
                e.Use();
            }
            else if (e.type == EventType.MouseDrag)
            {
                if (questPanning) { questPan += e.delta; e.Use(); }
            }
            else if (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp)
            {
                questPanning = false;
            }

            GUI.EndGroup();
            GUI.matrix = plain;
            GUI.BeginGroup(area);
            if (GUI.Button(fitButton, Tip("Fit view"))) { questZoom = 1f; questPan = new Vector2(20f, 20f); }
            const string hint = "Quest stages, in order. Wheel zooms, right drag moves the view. Click a stage to highlight it. Fit view puts it back. A stage also names the nodes of the open dialogue that check or set it.";
            float hh = miniWrap.CalcHeight(new GUIContent(hint), area.width - 16f);
            DrawRect(new Rect(0, area.height - hh - 8f, area.width, hh + 8f), new Color(0.07f, 0.07f, 0.09f, 0.9f));
            GUI.Label(new Rect(8, area.height - hh - 4f, area.width - 16, hh), hint, miniWrap);
            GUI.EndGroup();
        }

        private static int NextStageValue(Quest q)
        {
            int v = q.Display + 1;
            while (v < q.Completed && q.Stages.Any(s => s.Value == v)) v++;
            while (q.Stages.Any(s => s.Value == v)) v++;
            return v;
        }

        private string StageDetail(Quest q, StageInfo stage, List<QuestStageUse> uses)
        {
            var lines = new List<string>();
            string su = StageUsesShort(uses, stage.Value);
            if (!string.IsNullOrWhiteSpace(su)) lines.Add(su);
            string extra = "";
            if (stage.IsPipBoy)
            {
                if (stage.Name == "Shown")
                {
                    extra = "Quest becomes visible.";
                    if (questBook != null) lines.Add("Place: " + questBook.Place(q.Location));
                    if (!string.IsNullOrWhiteSpace(q.Description)) lines.Add(q.Description.Trim().Length > 46 ? q.Description.Trim().Substring(0, 46) + "..." : q.Description.Trim());
                }
                else if (stage.Name == "Done") extra = q.Rewards.Count > 0 ? ("Rewards: " + q.Rewards.Count) : "Quest marked done.";
                else if (stage.Name == "Failed") extra = "Quest marked failed.";
                if (stage.Name == "Done" && q.Failed >= 0) extra += "  Fails at " + q.Failed + ".";
            }
            else if (q.Stages.Count > stage.NamedIndex && stage.NamedIndex >= 0)
                extra = q.Stages[stage.NamedIndex].Journal ?? "";
            if (!string.IsNullOrWhiteSpace(extra)) lines.Add(extra);
            var objs = q.Objectives.Where(o => !string.IsNullOrWhiteSpace(o.Text) && (stage.Value == q.Display ? o.DoneAt < 0 : o.DoneAt == stage.Value)).Select(o => o.Text.Trim()).ToList();
            if (objs.Count > 0) lines.Add("Objectives: " + string.Join("; ", objs));
            var nodes = uses.Where(u => u.Stage == stage.Value).Select(u => u.Node).Distinct().Take(3).ToList();
            if (nodes.Count > 0) lines.Add("Nodes: " + string.Join(", ", nodes));
            if (lines.Count == 0)
            {
                if (questBook != null) lines.Add("Place: " + questBook.Place(q.Location));
                if (!string.IsNullOrWhiteSpace(q.Description)) lines.Add(q.Description.Trim().Length > 46 ? q.Description.Trim().Substring(0, 46) + "..." : q.Description.Trim());
            }
            return string.Join("\n", lines);
        }

        private static string StageUsesShort(List<QuestStageUse> uses, int value)
        {
            int sets = uses.Where(u => u.Stage == value && u.Sets).Select(u => u.NodeId).Distinct().Count();
            int checks = uses.Where(u => u.Stage == value && !u.Sets).Select(u => u.NodeId).Distinct().Count();
            if (sets <= 0 && checks <= 0) return "";
            if (sets > 0 && checks > 0) return "Dialogue: " + sets + " set, " + checks + " check";
            return sets > 0 ? "Dialogue: " + sets + " set" : "Dialogue: " + checks + " check" + (checks == 1 ? "" : "s");
        }
    }
}