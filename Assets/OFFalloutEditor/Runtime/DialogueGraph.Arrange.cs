using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Where the player gets caught: boxes whose replies never end the dialogue.</summary>
    public sealed partial class DialogueGraph
    {
        /// <summary>The boxes a box leads to: where its replies go, where a failed roll goes, and where its rules go.</summary>
        private static IEnumerable<int> NextNodes(DialogueNode n)
        {
            foreach (DialogueReply r in n.Replies)
            {
                if (r.Target >= 0) yield return r.Target;
                if (r.Check != CheckKind.None && r.FailTarget >= 0) yield return r.FailTarget;
            }
            foreach (DialogueStart s in n.Routes) if (s.Node >= 0) yield return s.Node;
        }

        /// <summary>A reply that ends the dialogue, on purpose or when its roll fails.</summary>
        public static bool EndsTalk(DialogueReply r)
        {
            return r.Target == -1 || r.Target == DialogueReply.GoBack
                || (r.Check != CheckKind.None && (r.FailTarget == -1 || r.FailTarget == DialogueReply.GoBack));
        }

        /// <summary>Boxes that lead nowhere: no path from them ends the dialogue, so the player only goes round in circles.</summary>
        public List<DialogueNode> TrappedNodes()
        {
            var exits = new HashSet<int>();
            foreach (DialogueNode n in Nodes)
                if (n.Replies.Count == 0 || n.Code.Length > 0 || n.Replies.Any(EndsTalk)) exits.Add(n.Id);
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (DialogueNode n in Nodes)
                    if (!exits.Contains(n.Id) && NextNodes(n).Any(exits.Contains)) { exits.Add(n.Id); grew = true; }
            }
            return Nodes.Where(n => !exits.Contains(n.Id) && !n.IsSilent && !n.LineOnly && n.Code.Length == 0 && n.Replies.Count > 0).ToList();
        }
    }
}
