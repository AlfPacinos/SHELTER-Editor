using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Cross-checks quests against dialogues and the game data.</summary>
    public static class QuestCrossCheck
    {
        /// <summary>With wholeGame off, the dialogues are only some of the game's: a stage they never set is no problem then.</summary>
        public static List<string> Check(QuestBook book, IEnumerable<DialogueGraph> dialogues, ProtoDatabase protos = null, bool wholeGame = true)
        {
            var issues = new List<string>();
            if (book == null) return issues;
            var graphs = (dialogues ?? Enumerable.Empty<DialogueGraph>()).ToList();
            foreach (Quest q in book.Quests)
            {
                string label = string.IsNullOrWhiteSpace(q.Description) ? "Quest " + q.DescriptionId : q.Description;
                if (label.Length > 30) label = label.Substring(0, 30) + "...";
                // Prerequisites exist and do not loop.
                foreach (int pg in q.Prerequisites)
                {
                    if (book.Quests.All(o => o.Gvar != pg))
                        issues.Add(label + ": prerequisite global variable " + pg + " is not a quest.");
                }
                if (QuestInsights.HasDependencyCycle(book, q))
                    issues.Add(label + ": the prerequisites make a loop.");
                // Failed stage ordering.
                if (q.Failed >= 0 && (q.Failed <= q.Display || q.Failed >= q.Completed))
                    issues.Add(label + ": failed stage must lie between shown and done stages.");
                // Objectives doneAt.
                foreach (QuestObjective o in q.Objectives)
                {
                    if (o.DoneAt >= 0 && (o.DoneAt <= q.Display || o.DoneAt >= q.Completed))
                        issues.Add(label + ": objective done-at " + o.DoneAt + " must lie between shown and done stages.");
                }
                // Reward rows point at real items and sane amounts.
                foreach (QuestReward r in q.Rewards)
                {
                    if (r.Xp < 0 || r.Caps < 0) issues.Add(label + ": a reward has a negative amount.");
                    if (r.ItemPid < 0) continue;
                    if (r.ItemCount < 1) issues.Add(label + ": reward item " + r.ItemPid + " has a count below 1.");
                    else if (protos != null && !QuestInsights.IsRealItem(protos, r.ItemPid))
                        issues.Add(label + ": reward item " + r.ItemPid + " is not an item in the game data.");
                }
                // Any dialogue touches it?
                bool touched = graphs.Any(g => g.NodesReferencingQuest(q.Gvar).Count > 0);
                if (!touched && wholeGame)
                    issues.Add(label + ": no dialogue checks or sets this quest's variable (export dialogues first).");
                // Every named stage is reachable: some dialogue sets it.
                if (touched && wholeGame)
                {
                    bool shownSet = QuestInsights.SetsStage(graphs, q.Gvar, q.Display);
                    bool doneSet = QuestInsights.SetsStage(graphs, q.Gvar, q.Completed);
                    if (!shownSet && !doneSet) issues.Add(label + ": no dialogue sets the shown stage " + q.Display + ".");
                    foreach (QuestStage st in q.Stages)
                    {
                        if (QuestInsights.SetsStage(graphs, q.Gvar, st.Value)) continue;
                        string name = string.IsNullOrWhiteSpace(st.Name) ? "" : " (" + st.Name.Trim() + ")";
                        issues.Add(label + ": stage " + st.Value + name + " is never set by a dialogue.");
                    }
                    if (!doneSet) issues.Add(label + ": no dialogue sets the done stage " + q.Completed + ".");
                }
                // Stages referenced by dialogues exist.
                var namedValues = new HashSet<int>(q.Stages.Select(s => s.Value));
                namedValues.Add(0); // Not started yet.
                namedValues.Add(q.Display);
                namedValues.Add(q.Completed);
                if (q.Failed >= 0) namedValues.Add(q.Failed);
                foreach (DialogueGraph g in graphs)
                {
                    foreach (int nid in g.NodesReferencingQuest(q.Gvar))
                    {
                        DialogueNode n = g.Find(nid);
                        if (n == null) continue;
                        foreach (DialogueAction a in n.OnEnter.Concat(n.Later).Where(a => (a.Kind == ActionKind.SetQuest || a.Kind == ActionKind.SetGlobal) && a.Ref == q.Gvar))
                            if (!namedValues.Contains(a.Value)) issues.Add(g.ScriptName + " node " + n.Id + ": sets quest stage " + a.Value + " which is not a named stage.");
                        foreach (DialogueReply r in n.Replies)
                        {
                            foreach (DialogueCondition c in r.Conditions.Where(c => (c.Kind == CondKind.Quest || c.Kind == CondKind.GlobalVar) && c.Ref == q.Gvar
                                && (c.Op == CondOp.Equal || c.Op == CondOp.NotEqual)))
                                if (!namedValues.Contains(c.Value)) issues.Add(g.ScriptName + " node " + n.Id + ": checks quest stage " + c.Value + " which is not a named stage.");
                            foreach (DialogueAction a in r.Actions.Where(a => (a.Kind == ActionKind.SetQuest || a.Kind == ActionKind.SetGlobal) && a.Ref == q.Gvar))
                                if (!namedValues.Contains(a.Value)) issues.Add(g.ScriptName + " node " + n.Id + ": sets quest stage " + a.Value + " which is not a named stage.");
                        }
                    }
                }
            }
            // Duplicate quest variables.
            var seen = new HashSet<int>();
            foreach (Quest q in book.Quests)
            {
                if (!seen.Add(q.Gvar))
                {
                    string label = string.IsNullOrWhiteSpace(q.Description) ? "Quest " + q.DescriptionId : q.Description;
                    issues.Add(label + ": two quests share global variable " + q.Gvar + ".");
                }
            }
            return issues;
        }
    }
}
