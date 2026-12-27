using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>The talk for a whole quest: ask for work, take it, finish it, get paid.</summary>
    public sealed partial class DialogueGraph
    {
        /// <summary>
        /// Adds the talk for a quest entry to the graph and returns the offer node. The reply takes the job at the shown
        /// stage, and the quest is done and its rewards paid at the done stage.
        /// </summary>
        public DialogueNode MakeQuest(DialogueNode from, Quest quest)
        {
            if (from == null || quest == null) return null;
            string what = string.IsNullOrWhiteSpace(quest.Description) ? "the job" : quest.Description.Trim();
            if (what.Length > 60) what = what.Substring(0, 60) + "...";
            float x = from.X + 310f, y = Nodes.Max(n => n.Y) + 170f;
            DialogueNode Add(string title, string says, float dx, float dy)
            {
                DialogueNode n = AddNode(x + dx, y + dy);
                n.Title = title;
                n.NpcText = says;
                return n;
            }
            DialogueNode offer = Add("Offers the quest", "I need help: " + what, 0, 0);
            DialogueNode taken = Add("Quest taken", "Thank you. Come back when it is done.", 310f, 0);
            DialogueNode done = Add("Quest done", "Well done. Here is your reward.", 310f, 170f);
            int shown = quest.Display > 0 ? quest.Display : 1;
            int finished = quest.Completed > shown ? quest.Completed : shown + 1;
            DialogueCondition Stage(int at) => new DialogueCondition { Kind = CondKind.Quest, Ref = quest.Gvar, Op = CondOp.Equal, Value = at };
            DialogueReply Reply(DialogueNode n, string text, int to, params DialogueCondition[] when)
            {
                var r = new DialogueReply { Text = text, Target = to, MinIq = 0 };
                r.Conditions.AddRange(when);
                n.Replies.Add(r);
                return r;
            }
            void Pay(DialogueReply r)
            {
                foreach (QuestReward w in quest.Rewards)
                {
                    if (w.Xp > 0) r.Actions.Add(new DialogueAction { Kind = ActionKind.GiveXp, Value = w.Xp });
                    if (w.Caps > 0) r.Actions.Add(new DialogueAction { Kind = ActionKind.Caps, Value = w.Caps });
                    if (w.ItemPid >= 0 && w.ItemCount > 0)
                        r.Actions.Add(new DialogueAction { Kind = ActionKind.GiveItem, Ref = w.ItemPid, Value = w.ItemCount });
                    if (w.Gvar >= 0 && w.Amount != 0) r.Actions.Add(new DialogueAction { Kind = ActionKind.AddGlobal, Ref = w.Gvar, Value = w.Amount });
                }
                r.Actions.Add(new DialogueAction { Kind = ActionKind.SetQuest, Ref = quest.Gvar, Value = finished });
            }
            Reply(from, "Do you need anything?", offer.Id, Stage(0));
            Pay(Reply(from, "I finished the job.", done.Id, Stage(shown)));
            Reply(from, "What did you need again?", offer.Id, Stage(shown));
            Reply(from, "About that job...", done.Id, Stage(finished));
            var accept = Reply(offer, "I'll do it.", taken.Id, Stage(0));
            accept.Actions.Add(new DialogueAction { Kind = ActionKind.SetQuest, Ref = quest.Gvar, Value = shown });
            Reply(offer, "I'm still working on it.", -1, Stage(shown));
            Reply(offer, "Not now.", -1, Stage(0));
            Reply(taken, "See you.", -1);
            Reply(done, "Thanks.", -1);
            return offer;
        }
    }
}
