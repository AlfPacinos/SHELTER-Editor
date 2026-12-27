using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The other way round of MakeQuest: reads a selected dialogue node and its replies to create a quest entry,
    /// or to attach the node to the quest that already uses its variable.
    /// </summary>
    public static class QuestFromDialogue
    {
        public sealed class Result
        {
            public Quest Quest;
            public bool Created, Changed, NewVariable, AddedReplyAction;
            public int Gvar = -1;
            public string Message = "";
        }

        /// <summary>The quest variable of the node's replies. The selected reply wins; -1 when there is none.</summary>
        public static int QuestGvar(DialogueNode node, int replyIndex)
        {
            if (node == null) return -1;
            if (replyIndex >= 0 && replyIndex < node.Replies.Count)
            {
                int one = GvarInReply(node.Replies[replyIndex]);
                if (one >= 0) return one;
            }
            var count = new Dictionary<int, int>();
            var order = new List<int>();
            foreach (DialogueReply r in node.Replies)
                foreach (int g in GvarsInReply(r))
                {
                    if (!count.ContainsKey(g)) { count[g] = 0; order.Add(g); }
                    count[g]++;
                }
            int best = -1, top = 0;
            foreach (int g in order) if (count[g] > top) { best = g; top = count[g]; }
            if (best >= 0) return best;
            // Fall back to quest uses that live on the node itself, not on its replies.
            var nodeCount = new Dictionary<int, int>();
            var nodeOrder = new List<int>();
            Action<int> addNode = g =>
            {
                if (g < 0) return;
                if (!nodeCount.ContainsKey(g)) { nodeCount[g] = 0; nodeOrder.Add(g); }
                nodeCount[g]++;
            };
            foreach (DialogueAction a in node.OnEnter.Concat(node.Later)) if ((a.Kind == ActionKind.SetQuest || a.Kind == ActionKind.SetGlobal || a.Kind == ActionKind.AddGlobal) && a.Ref >= 0) addNode(a.Ref);
            foreach (DialogueLine l in node.Lines) foreach (DialogueCondition c in l.Conditions) if ((c.Kind == CondKind.Quest || c.Kind == CondKind.GlobalVar) && c.Ref >= 0) addNode(c.Ref);
            foreach (DialogueStart s in node.Routes) foreach (DialogueCondition c in s.Conditions) if ((c.Kind == CondKind.Quest || c.Kind == CondKind.GlobalVar) && c.Ref >= 0) addNode(c.Ref);
            best = -1; top = 0;
            foreach (int g in nodeOrder) if (nodeCount[g] > top) { best = g; top = nodeCount[g]; }
            return best;
        }

        private static int GvarInReply(DialogueReply r)
        {
            DialogueAction set = r.Actions.FirstOrDefault(a => a.Kind == ActionKind.SetQuest || a.Kind == ActionKind.SetGlobal || a.Kind == ActionKind.AddGlobal);
            if (set != null && set.Ref >= 0) return set.Ref;
            DialogueCondition c = r.Conditions.FirstOrDefault(x => x.Kind == CondKind.Quest || x.Kind == CondKind.GlobalVar);
            return c != null && c.Ref >= 0 ? c.Ref : -1;
        }

        private static IEnumerable<int> GvarsInReply(DialogueReply r)
        {
            foreach (DialogueAction a in r.Actions) if ((a.Kind == ActionKind.SetQuest || a.Kind == ActionKind.SetGlobal || a.Kind == ActionKind.AddGlobal) && a.Ref >= 0) yield return a.Ref;
            foreach (DialogueCondition c in r.Conditions) if ((c.Kind == CondKind.Quest || c.Kind == CondKind.GlobalVar) && c.Ref >= 0) yield return c.Ref;
        }

        /// <summary>The stage values the node's replies set for the variable, or check when none set it.</summary>
        public static List<int> StageValues(DialogueNode node, int gvar)
        {
            var values = new List<int>();
            if (node == null || gvar < 0) return values;
            foreach (DialogueReply r in node.Replies)
                foreach (DialogueAction a in r.Actions)
                    if ((a.Kind == ActionKind.SetQuest || a.Kind == ActionKind.SetGlobal || a.Kind == ActionKind.AddGlobal) && a.Ref == gvar && !values.Contains(a.Value)) values.Add(a.Value);
            if (values.Count == 0)
                foreach (DialogueReply r in node.Replies)
                    foreach (DialogueCondition c in r.Conditions)
                        if ((c.Kind == CondKind.Quest || c.Kind == CondKind.GlobalVar) && c.Ref == gvar && !values.Contains(c.Value)) values.Add(c.Value);
            if (values.Count == 0)
            {
                foreach (DialogueAction a in node.OnEnter.Concat(node.Later))
                    if ((a.Kind == ActionKind.SetQuest || a.Kind == ActionKind.SetGlobal || a.Kind == ActionKind.AddGlobal) && a.Ref == gvar && !values.Contains(a.Value)) values.Add(a.Value);
                foreach (DialogueLine l in node.Lines)
                    foreach (DialogueCondition c in l.Conditions)
                        if ((c.Kind == CondKind.Quest || c.Kind == CondKind.GlobalVar) && c.Ref == gvar && !values.Contains(c.Value)) values.Add(c.Value);
                foreach (DialogueStart s in node.Routes)
                    foreach (DialogueCondition c in s.Conditions)
                        if ((c.Kind == CondKind.Quest || c.Kind == CondKind.GlobalVar) && c.Ref == gvar && !values.Contains(c.Value)) values.Add(c.Value);
            }
            values.Sort();
            return values;
        }

        /// <summary>The rewards paid by the replies that finish the quest, and by the selected reply.</summary>
        public static List<QuestReward> RewardsOf(DialogueNode node, int replyIndex, int gvar, int completed)
        {
            var rows = new List<QuestReward>();
            if (node == null) return rows;
            for (int i = 0; i < node.Replies.Count; i++)
            {
                DialogueReply r = node.Replies[i];
                bool setsDone = r.Actions.Any(a => a.Kind == ActionKind.SetQuest && a.Ref == gvar && a.Value == completed);
                if (!setsDone && i != replyIndex) continue;
                int xp = 0, caps = 0;
                foreach (DialogueAction a in r.Actions)
                {
                    if (a.Kind == ActionKind.GiveXp && a.Value > 0) xp += a.Value;
                    else if (a.Kind == ActionKind.Caps && a.Value > 0) caps += a.Value;
                    else if (a.Kind == ActionKind.GiveItem && a.Ref >= 0 && a.Value > 0)
                        rows.Add(new QuestReward { ItemPid = a.Ref, ItemCount = a.Value });
                    else if (a.Kind == ActionKind.AddGlobal && a.Ref >= 0 && a.Value != 0)
                        rows.Add(new QuestReward { Gvar = a.Ref, Amount = a.Value });
                }
                if (xp > 0 || caps > 0) rows.Add(new QuestReward { Xp = xp, Caps = caps });
            }
            var unique = new List<QuestReward>();
            foreach (QuestReward w in rows) if (!unique.Any(u => SameReward(u, w))) unique.Add(w);
            return unique;
        }

        /// <summary>
        /// Creates a quest entry for the variable of the selected node, or attaches the node to the quest that
        /// already uses it. With no quest variable in the replies, a new variable is made and set on the selected reply.
        /// </summary>
        public static Result CreateOrAttach(QuestBook book, GameNames names, List<string> addedGlobals,
            DialogueGraph graph, DialogueNode node, int replyIndex, int location)
        {
            var result = new Result();
            if (book == null || names == null || graph == null || node == null)
            {
                result.Message = "Pick a dialogue node first.";
                return result;
            }
            int gvar = QuestGvar(node, replyIndex);
            if (gvar < 0)
            {
                string name = NextGlobalName(names, addedGlobals);
                gvar = names.Globals.Count;
                names.Globals.Add(name);
                names.GlobalStarts.Add(0);
                if (addedGlobals != null) addedGlobals.Add(name);
                result.NewVariable = true;
            }
            result.Gvar = gvar;
            List<int> stages = StageValues(node, gvar);
            int display = 1, completed = 2;
            if (stages.Count > 0)
            {
                display = stages.FirstOrDefault(v => v > 0);
                if (display == 0) display = stages[0];
                int top = stages.Max();
                completed = top > display ? top : display + 1;
            }
            DialogueReply chosen = replyIndex >= 0 && replyIndex < node.Replies.Count ? node.Replies[replyIndex] : null;
            bool hasSet = node.Replies.Any(r => r.Actions.Any(a => a.Kind == ActionKind.SetQuest && a.Ref == gvar));
            if (!hasSet && chosen != null)
            {
                chosen.Actions.Add(new DialogueAction { Kind = ActionKind.SetQuest, Ref = gvar, Value = completed });
                result.AddedReplyAction = true;
            }
            List<QuestReward> rewards = RewardsOf(node, replyIndex, gvar, completed);
            string description = DescriptionOf(node);
            int place = location >= 0 ? location : book.Places.Keys.FirstOrDefault();
            Quest q = book.ByGvar(gvar);
            if (q != null)
            {
                result.Quest = q;
                bool changed = result.AddedReplyAction;
                if (string.IsNullOrWhiteSpace(q.StarterDialogue)) { q.StarterDialogue = graph.ScriptName; changed = true; }
                if (string.IsNullOrWhiteSpace(q.Description)) { q.Description = description; changed = true; }
                if (q.Completed <= q.Display) { q.Display = display; q.Completed = completed; changed = true; }
                foreach (int st in stages)
                {
                    if (st <= q.Display || st >= q.Completed) continue;
                    if (q.Stages.Any(s => s.Value == st)) continue;
                    q.Stages.Add(new QuestStage { Value = st, Name = StageName(node, gvar, st) });
                    changed = true;
                }
                foreach (QuestReward w in rewards)
                {
                    if (q.Rewards.Any(x => SameReward(x, w))) continue;
                    q.Rewards.Add(w);
                    changed = true;
                }
                result.Changed = changed;
                result.Message = changed ? AttachedMessage(q, gvar, names, result.AddedReplyAction)
                    : "Quest \"" + Short(q.Description) + "\" already has the stages and rewards of this node.";
                return result;
            }
            var made = new Quest
            {
                Location = place, DescriptionId = book.NextDescriptionId(), Gvar = gvar, Display = display,
                Completed = completed, Description = description, StarterDialogue = graph.ScriptName
            };
            foreach (int st in stages)
                if (st > display && st < completed) made.Stages.Add(new QuestStage { Value = st, Name = StageName(node, gvar, st) });
            foreach (QuestReward w in rewards) made.Rewards.Add(w);
            book.Quests.Add(made);
            result.Quest = made;
            result.Created = true;
            result.Changed = true;
            result.Message = CreatedMessage(made, gvar, names, result.NewVariable, result.AddedReplyAction);
            return result;
        }

        private static string CreatedMessage(Quest q, int gvar, GameNames names, bool newVar, bool addedAction)
        {
            string s = "Created quest \"" + Short(q.Description) + "\" for variable " + gvar + " (" + names.Global(gvar) + ").";
            if (newVar) s += " The new variable is written to vault13.gam when quests are saved.";
            if (addedAction) s += " Added a Set quest stage result to the selected reply.";
            if (q.Rewards.Count > 0) s += " " + QuestInsights.RewardSummary(q);
            return s;
        }

        private static string AttachedMessage(Quest q, int gvar, GameNames names, bool addedAction)
        {
            string s = "Attached this node to quest \"" + Short(q.Description) + "\" (" + gvar + " " + names.Global(gvar) + ").";
            if (addedAction) s += " Added a Set quest stage result to the selected reply.";
            return s;
        }

        private static string Short(string text)
        {
            string d = (text ?? "").Trim();
            if (d.Length == 0) return "Quest";
            return d.Length > 40 ? d.Substring(0, 40) + "..." : d;
        }

        private static string NextGlobalName(GameNames names, List<string> addedGlobals)
        {
            int n = (addedGlobals != null ? addedGlobals.Count : 0) + 1;
            string name = "GVAR_NEW_QUEST_" + n;
            while (names.Globals.Contains(name)) name = "GVAR_NEW_QUEST_" + (++n);
            return name;
        }

        private static string StageName(DialogueNode node, int gvar, int stage)
        {
            foreach (DialogueReply r in node.Replies)
            {
                if (!r.Actions.Any(a => a.Kind == ActionKind.SetQuest && a.Ref == gvar && a.Value == stage)) continue;
                string t = OneLine(r.Text);
                if (t.Length > 40) t = t.Substring(0, 40).Trim();
                if (t.Length > 0) return t;
            }
            return "Stage " + stage;
        }

        private static string DescriptionOf(DialogueNode node)
        {
            string s = OneLine(node.Comment);
            if (s.Length == 0) s = OneLine(node.NpcText);
            if (s.Length == 0) s = OneLine(node.Title);
            if (s.Length == 0) return "New quest.";
            if (s.Length > 120) s = s.Substring(0, 120).Trim() + "...";
            return s.Replace("{player}", "the player");
        }

        private static string OneLine(string text)
        {
            return string.Join(" ", (text ?? "").Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)).Trim();
        }

        private static bool SameReward(QuestReward a, QuestReward b)
        {
            return a.Xp == b.Xp && a.Caps == b.Caps && a.ItemPid == b.ItemPid && a.ItemCount == b.ItemCount
                && a.Gvar == b.Gvar && a.Amount == b.Amount && (a.Text ?? "") == (b.Text ?? "");
        }
    }
}
