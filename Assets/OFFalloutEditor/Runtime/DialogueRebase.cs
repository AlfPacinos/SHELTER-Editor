using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Puts the user's changed nodes into a newer version of the same dialogue. Nodes are known by the name they have in the script.</summary>
    public static class DialogueRebase
    {
        public static DialogueGraph Apply(DialogueGraph mine, DialogueGraph was, DialogueGraph now, List<string> notes)
        {
            DialogueGraph g = DialogueGraph.FromJson(now.ToJson());
            List<string> changed = DialogueExport.Changed(mine, was, true, out List<string> gone);
            Dictionary<string, string> before = DialogueExport.NodeTexts(was, true), after = DialogueExport.NodeTexts(now, true);
            bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
            DialogueNode InNew(string procedure) { return procedure.Length == 0 ? null : g.Nodes.Find(n => Same(n.Procedure, procedure)); }

            // Every node gets its place first, because they lead to each other.
            var place = new Dictionary<int, int>();
            var take = new List<DialogueNode>();
            foreach (DialogueNode n in mine.Nodes)
            {
                bool isChanged = changed.Contains(DialogueExport.NodeName(mine, n), StringComparer.OrdinalIgnoreCase);
                DialogueNode there = InNew(n.Procedure);
                if (isChanged) take.Add(n);
                if (there == null && isChanged)
                {
                    there = g.AddNode(n.X, n.Y);
                    if (n.Procedure.Length > 0) notes.Add(n.Title + " is no longer in the script. Your version is there as a new node, but nothing in the new script leads to it.");
                }
                if (there != null) place[n.Id] = there.Id;
            }
            foreach (DialogueNode n in take)
            {
                DialogueNode there = g.Find(place[n.Id]), copy = JsonUtility.FromJson<DialogueNode>(JsonUtility.ToJson(n));
                string name = n.Procedure;
                if (there.Procedure.Length > 0 && before.TryGetValue(name, out string old) && after.TryGetValue(name, out string newer) && old != newer) notes.Add(n.Title + " was changed in the new version too. Yours is used; look at whether something of theirs is missing.");
                copy.Id = there.Id;
                copy.Procedure = there.Procedure;
                int Lead(int id)
                {
                    if (id < 0) return id;
                    if (place.TryGetValue(id, out int to)) return to;
                    notes.Add(n.Title + ": it led to a node that is no longer there. Now the dialogue ends at that point.");
                    return -1;
                }
                foreach (DialogueStart s in copy.Routes) s.Node = Lead(s.Node);
                foreach (DialogueReply r in copy.Replies) { r.Target = Lead(r.Target); r.FailTarget = Lead(r.FailTarget); }
                copy.Routes.RemoveAll(s => s.Node == -1);
                g.Nodes[g.Nodes.IndexOf(there)] = copy;
            }
            foreach (string p in gone) if (InNew(p) is DialogueNode n) g.RemoveNode(n.Id);
            if (mine.Head != was.Head) g.Head = mine.Head;
            if (mine.Background != was.Background) g.Background = mine.Background;
            int Now(int id) { return place.TryGetValue(id, out int to) ? to : -1; }
            g.FollowNode = Now(mine.FollowNode);
            g.WaitNode = Now(mine.WaitNode);
            g.QuietText = mine.QuietText;
            g.QuietWhenAttacked = mine.QuietWhenAttacked;
            g.QuietWhenRobbed = mine.QuietWhenRobbed;
            g.QuietConditions = mine.QuietConditions.Select(c => c.Copy()).ToList();
            return g;
        }
    }
}
