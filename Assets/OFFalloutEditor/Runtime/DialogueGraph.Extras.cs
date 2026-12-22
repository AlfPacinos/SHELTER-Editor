using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Dialogue settings beyond the nodes: the talking head, and when the NPC stops talking to the player.</summary>
    public sealed partial class DialogueGraph
    {
        /// <summary>Line of heads.lst for the talking head, or -1 for none.</summary>
        public int Head = -1;
        /// <summary>Line of backgrnd.lst for the picture behind the head, or -1 to leave it as it is.</summary>
        public int Background = -1;

        /// <summary>Floats over the NPC when it stops talking to the player, and each time the player tries again.</summary>
        public string QuietText = "I'm done talking to you.";
        public bool QuietWhenAttacked, QuietWhenRobbed;
        /// <summary>The NPC also stops talking once all of these pass. Empty: not used.</summary>
        public List<DialogueCondition> QuietConditions = new List<DialogueCondition>();

        /// <summary>Set when this is not a talk but the script of an object that items are used on.</summary>
        [System.NonSerialized] public SceneryScript Uses;
        /// <summary>The local variable where such a script remembers what has happened.</summary>
        public int DoneVar { get { return LocalVarCount() - 1; } }

        private IEnumerable<DialogueReply> AllReplies { get { return Nodes.SelectMany(n => n.Replies); } }

        /// <summary>True when something can make the NPC stop talking for good.</summary>
        public bool UsesQuiet
        {
            get
            {
                return QuietWhenAttacked || QuietWhenRobbed || QuietConditions.Count > 0
                    || Nodes.SelectMany(n => n.AllActions()).Any(a => a.Kind == ActionKind.StopTalking);
            }
        }

        /// <summary>True when picking this reply makes the NPC stop talking to the player for good.</summary>
        public static bool StopsTalk(DialogueReply r) { return r.Actions.Any(a => a.Kind == ActionKind.StopTalking); }

        public static void SetStopsTalk(DialogueReply r, bool stop)
        {
            if (!stop) r.Actions.RemoveAll(a => a.Kind == ActionKind.StopTalking);
            else if (!StopsTalk(r)) r.Actions.Add(new DialogueAction { Kind = ActionKind.StopTalking });
        }

        /// <summary>The local variable that remembers it.</summary>
        public int QuietVar { get { return LocalVarCount() - (UsesFollower ? 3 : 1) - (UsesShop ? 1 : 0); } }

        public bool UsesGoBack { get { return AllReplies.Any(r => r.Target == DialogueReply.GoBack || (r.Check != CheckKind.None && r.FailTarget == DialogueReply.GoBack)); } }

        /// <summary>Moves a reply to another place in its node. Returns its new place.</summary>
        public static int MoveReply(DialogueNode node, int from, int to)
        {
            if (from < 0 || from >= node.Replies.Count) return from;
            to = System.Math.Max(0, System.Math.Min(node.Replies.Count - 1, to));
            if (to == from) return from;
            DialogueReply r = node.Replies[from];
            node.Replies.RemoveAt(from);
            node.Replies.Insert(to, r);
            return to;
        }
    }
}
