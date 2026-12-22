using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>An NPC that joins the player: where the talk opens then, and the ready-made talk to manage it.</summary>
    public sealed partial class DialogueGraph
    {
        /// <summary>Hexes a follower keeps from the player, as the game's own companions do.</summary>
        public const int Near = 3, Middle = 6, Far = 9;

        /// <summary>The node that opens the talk while the NPC follows the player, and while it waits. -1: as always.</summary>
        public int FollowNode = -1, WaitNode = -1;

        public static bool IsFollowerResult(ActionKind k) { return k >= ActionKind.BecomeFollower && k <= ActionKind.FollowDistance; }

        public bool UsesFollower { get { return AllActions().Any(a => IsFollowerResult(a.Kind)); } }

        /// <summary>True when something in the talk makes the NPC join.</summary>
        public bool CanJoin { get { return AllActions().Any(a => a.Kind == ActionKind.BecomeFollower); } }

        /// <summary>A local variable: the distance while it follows, the same below zero while it waits, 0 when it does neither.</summary>
        public int FollowVar { get { return LocalVarCount() - 2; } }

        /// <summary>A local variable: the team it had before it joined, plus one.</summary>
        public int TeamVar { get { return LocalVarCount() - 1; } }

        /// <summary>Adds a reply that asks the NPC to join, and the nodes to answer, to wait, to keep a distance and to leave.</summary>
        public DialogueReply MakeFollower(DialogueNode from)
        {
            float x = from.X + 310f, y = Nodes.Max(n => n.Y) + 170f;
            DialogueNode Add(string title, string says, float dx, float dy) { DialogueNode n = AddNode(x + dx, y + dy); n.Title = title; n.NpcText = says; return n; }
            DialogueNode joins = Add("Joins you", "All right. Lead the way.", 0, 0), full = Add("Too many already", "You have enough people with you. Come back when there is room.", 0, 130f);
            DialogueNode menu = Add("As your follower", "Yes?", 310f, 0), waits = Add("Waiting for you", "Still here. Are we going?", 310f, 220f), bye = Add("Leaves you", "Then this is goodbye.", 620f, 0);
            DialogueCondition Room(bool yes) { return new DialogueCondition { Kind = CondKind.RoomForFollower, Op = yes ? CondOp.NotEqual : CondOp.Equal, Value = 0 }; }
            DialogueReply Reply(DialogueNode n, string text, int to, ActionKind? does = null, int value = 1)
            {
                var r = new DialogueReply { Text = text, Target = to, MinIq = 0 };
                if (does != null) r.Actions.Add(new DialogueAction { Kind = does.Value, Value = value });
                n.Replies.Add(r);
                return r;
            }
            DialogueReply ask = Reply(from, "Come with me.", joins.Id, ActionKind.BecomeFollower, Middle);
            ask.Conditions.Add(Room(true));
            Reply(from, "Come with me.", full.Id).Conditions.Add(Room(false));
            Reply(joins, "Let's go.", -1);
            Reply(full, "I'll be back.", -1);
            Reply(menu, "Wait here.", -1, ActionKind.FollowerWaits);
            Reply(menu, "Stay close to me.", -1, ActionKind.FollowDistance, Near);
            Reply(menu, "Give me some space.", -1, ActionKind.FollowDistance, Far);
            Reply(menu, "We should go separate ways.", bye.Id, ActionKind.FollowerLeaves);
            Reply(menu, "Nothing. Let's move.", -1);
            Reply(waits, "Yes, come on.", -1, ActionKind.BecomeFollower, Middle).Conditions.Add(Room(true));
            Reply(waits, "Not yet.", -1);
            Reply(waits, "You don't have to wait any more. Goodbye.", bye.Id, ActionKind.FollowerLeaves);
            Reply(bye, "Take care.", -1);
            FollowNode = menu.Id;
            WaitNode = waits.Id;
            return ask;
        }
    }
}
