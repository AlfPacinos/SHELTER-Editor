using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>One place in a dialogue that checks or sets a quest stage.</summary>
    public sealed class QuestStageUse
    {
        public int Stage;
        public string Dialogue = "";
        public int NodeId;
        public string Node = "";
        public bool Sets;
    }

    /// <summary>The sums of a quest's rewards.</summary>
    public struct QuestRewardTotal
    {
        public int Xp, Caps, Items, Rows;
    }

    /// <summary>One stage of a quest as the Pip-Boy shows it.</summary>
    public sealed class QuestJournalEntry
    {
        public string Head = "";
        public string Text = "";
    }

    /// <summary>Read-only helpers for the quest editor: dialogue links, reward sums, dependencies, journal text.</summary>
    public static class QuestInsights
    {
        public static bool IsRealItem(ProtoDatabase protos, int pid)
        {
            return protos != null && PidUtil.TypeOf(pid) == (int)ObjectType.Item && protos.TryGet(pid, out ProtoInfo p);
        }

        /// <summary>Every dialogue node that checks or sets one of the quest's stages.</summary>
        public static List<QuestStageUse> StageUses(Quest q, IEnumerable<DialogueGraph> graphs)
        {
            var uses = new List<QuestStageUse>();
            if (q == null || graphs == null) return uses;
            foreach (DialogueGraph g in graphs)
            {
                if (g == null) continue;
                foreach (DialogueStart s in g.Starts)
                {
                    DialogueNode sn = g.Find(s.Node);
                    if (sn != null) AddChecks(uses, g, sn, s.Conditions, q.Gvar);
                }
                foreach (DialogueNode n in g.Nodes)
                {
                    foreach (DialogueAction a in n.OnEnter.Concat(n.Later))
                        if ((a.Kind == ActionKind.SetQuest || a.Kind == ActionKind.SetGlobal || a.Kind == ActionKind.AddGlobal) && a.Ref == q.Gvar) uses.Add(Use(g, n, a.Value, true));
                    foreach (DialogueStart s in n.Routes) AddChecks(uses, g, n, s.Conditions, q.Gvar);
                    foreach (DialogueLine l in n.Lines) AddChecks(uses, g, n, l.Conditions, q.Gvar);
                    foreach (DialogueReply r in n.Replies)
                    {
                        AddChecks(uses, g, n, r.Conditions, q.Gvar);
                        foreach (DialogueAction a in r.Actions)
                            if ((a.Kind == ActionKind.SetQuest || a.Kind == ActionKind.SetGlobal || a.Kind == ActionKind.AddGlobal) && a.Ref == q.Gvar) uses.Add(Use(g, n, a.Value, true));
                    }
                }
            }
            return uses;
        }

        private static QuestStageUse Use(DialogueGraph g, DialogueNode n, int stage, bool sets)
        {
            return new QuestStageUse { Stage = stage, Dialogue = g.ScriptName, NodeId = n.Id, Node = n.Title, Sets = sets };
        }

        private static void AddChecks(List<QuestStageUse> uses, DialogueGraph g, DialogueNode n, List<DialogueCondition> list, int gvar)
        {
            foreach (DialogueCondition c in list)
                if ((c.Kind == CondKind.Quest || c.Kind == CondKind.GlobalVar) && c.Ref == gvar) uses.Add(Use(g, n, c.Value, false));
        }

        /// <summary>True when some dialogue node sets the quest variable to this stage.</summary>
        public static bool SetsStage(IEnumerable<DialogueGraph> graphs, int gvar, int stage)
        {
            if (graphs == null) return false;
            foreach (DialogueGraph g in graphs)
            {
                if (g == null) continue;
                foreach (DialogueNode n in g.Nodes)
                {
                    foreach (DialogueAction a in n.OnEnter.Concat(n.Later))
                        if ((a.Kind == ActionKind.SetQuest || a.Kind == ActionKind.SetGlobal || a.Kind == ActionKind.AddGlobal) && a.Ref == gvar && a.Value == stage) return true;
                    foreach (DialogueReply r in n.Replies)
                        foreach (DialogueAction a in r.Actions)
                            if ((a.Kind == ActionKind.SetQuest || a.Kind == ActionKind.SetGlobal || a.Kind == ActionKind.AddGlobal) && a.Ref == gvar && a.Value == stage) return true;
                }
            }
            return false;
        }

        public static QuestRewardTotal TotalRewards(Quest q)
        {
            var t = new QuestRewardTotal();
            if (q == null) return t;
            foreach (QuestReward r in q.Rewards)
            {
                t.Rows++;
                if (r.Xp > 0) t.Xp += r.Xp;
                if (r.Caps > 0) t.Caps += r.Caps;
                if (r.ItemPid >= 0 && r.ItemCount > 0) t.Items += r.ItemCount;
            }
            return t;
        }

        /// <summary>A one-line sum of all XP, caps and items the quest pays.</summary>
        public static string RewardSummary(Quest q)
        {
            QuestRewardTotal t = TotalRewards(q);
            if (t.Rows == 0) return "No rewards yet.";
            string text = "Total: " + t.Xp + " XP, " + t.Caps + " caps";
            if (t.Items > 0) text += ", " + t.Items + " item(s)";
            return text + " in " + t.Rows + " row(s).";
        }

        /// <summary>The prerequisite tree of a quest, then the quests that need it.</summary>
        public static List<string> DependencyLines(QuestBook book, Quest q)
        {
            var lines = new List<string>();
            if (book == null || q == null) return lines;
            var path = new HashSet<int> { q.Gvar };
            foreach (int p in q.Prerequisites) AddPrerequisite(book, p, 0, lines, path);
            if (lines.Count == 0) lines.Add("No prerequisites.");
            List<Quest> need = book.Quests.Where(o => o != q && o.Prerequisites.Contains(q.Gvar)).ToList();
            if (need.Count > 0)
            {
                lines.Add("Needed by:");
                foreach (Quest o in need) lines.Add("- " + Label(o));
            }
            return lines;
        }

        private static void AddPrerequisite(QuestBook book, int gvar, int depth, List<string> lines, HashSet<int> path)
        {
            string pad = new string(' ', depth * 2) + "- ";
            if (!path.Add(gvar)) { lines.Add(pad + "GVAR " + gvar + " (loop)"); return; }
            Quest q = book.ByGvar(gvar);
            if (q == null) { lines.Add(pad + "GVAR " + gvar + " (not a quest)"); path.Remove(gvar); return; }
            lines.Add(pad + Label(q));
            foreach (int p in q.Prerequisites) AddPrerequisite(book, p, depth + 1, lines, path);
            path.Remove(gvar);
        }

        public static bool HasDependencyCycle(QuestBook book, Quest q)
        {
            return book != null && q != null && CycleFrom(book, q.Gvar, new HashSet<int>());
        }

        private static bool CycleFrom(QuestBook book, int gvar, HashSet<int> path)
        {
            if (!path.Add(gvar)) return true;
            Quest q = book.ByGvar(gvar);
            if (q != null)
                foreach (int p in q.Prerequisites)
                    if (CycleFrom(book, p, new HashSet<int>(path))) return true;
            return false;
        }

        public static string Label(Quest q)
        {
            if (q == null) return "(no quest)";
            string d = (q.Description ?? "").Trim();
            if (d.Length > 40) d = d.Substring(0, 40) + "...";
            return (d.Length > 0 ? d : "Quest " + q.DescriptionId) + " (GVAR " + q.Gvar + ")";
        }

        /// <summary>The quest text at each stage, as the Pip-Boy shows it.</summary>
        public static List<QuestJournalEntry> JournalEntries(Quest q)
        {
            var list = new List<QuestJournalEntry>();
            if (q == null) return list;
            string desc = string.IsNullOrWhiteSpace(q.Description) ? "(no quest text)" : q.Description.Trim();
            list.Add(new QuestJournalEntry { Head = "Shown, from stage " + q.Display, Text = "- " + desc + GoalsAt(q, -1) });
            foreach (QuestStage st in q.Stages.OrderBy(s => s.Value))
            {
                string name = string.IsNullOrWhiteSpace(st.Name) ? "Stage " + st.Value : st.Name.Trim();
                string journal = (st.Journal ?? "").Trim();
                string text = journal.Length > 0 ? journal : desc;
                list.Add(new QuestJournalEntry { Head = name + " (stage " + st.Value + ")", Text = "- " + text + GoalsAt(q, st.Value) });
            }
            if (q.Failed >= 0 && q.Failed != q.Completed)
                list.Add(new QuestJournalEntry { Head = "Failed, from stage " + q.Failed, Text = "- " + desc + "  (Failed)" });
            list.Add(new QuestJournalEntry { Head = "Done, from stage " + q.Completed, Text = "- " + desc + "  (Done)" });
            return list;
        }

        private static string GoalsAt(Quest q, int stage)
        {
            var sb = new StringBuilder();
            foreach (QuestObjective o in q.Objectives)
            {
                if (string.IsNullOrWhiteSpace(o.Text)) continue;
                if (stage < 0 ? o.DoneAt < 0 : o.DoneAt == stage) sb.Append("\n  * ").Append(o.Text.Trim());
            }
            return sb.ToString();
        }
    }
}
