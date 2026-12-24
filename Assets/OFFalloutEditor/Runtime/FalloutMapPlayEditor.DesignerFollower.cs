using System;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The follower part of the dialogue designer: making an NPC one, and where its talk opens then.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] DistanceNames = { "Close (3 hexes)", "Some way behind (6 hexes)", "Far behind (9 hexes)" };
        private static readonly int[] Distances = { DialogueGraph.Near, DialogueGraph.Middle, DialogueGraph.Far };

        private void DrawFollowerSettings()
        {
            GUILayout.Space(8);
            Bold("Follower");
            if (!graph.CanJoin)
            {
                Mini("Let the player ask this NPC to come along. It follows, waits, keeps a distance and leaves, all from the dialogue.");
                DialogueNode from = FollowerStart();
                if (from == null) { Mini("First make a node with a line."); return; }
                if (GUILayout.Button(Tip("Make this NPC a follower"))) { MakeFollower(from); GUIUtility.ExitGUI(); }
                return;
            }
            Mini("The NPC joins with the result \"Becomes your follower\". From then on its dialogue opens somewhere else:");
            graph.FollowNode = FollowerNode("While it follows you", graph.FollowNode, "follownode");
            graph.WaitNode = FollowerNode("While it waits for you", graph.WaitNode, "waitnode");
            if (!graph.AllActions().Any(a => a.Kind == ActionKind.FollowerLeaves)) Mini("Nothing makes this NPC leave. Add the result \"Follower leaves you\" to a reply.");
            if (graph.IsFromGame) Mini("While it follows, what its script does all the time (walking about, going home, attacking) rests.");
            DrawFightSetup();
        }

        /// <summary>The node that asks: the first one of the talk, or for a game dialogue the first that can take a reply.</summary>
        private DialogueNode FollowerStart()
        {
            DialogueNode first = graph.IsFromGame || graph.Starts.Count == 0 ? null : graph.Find(graph.Starts[0].Node);
            return first != null && first.Code.Length == 0 ? first : graph.Nodes.Find(n => n.Code.Length == 0 && n.Replies.Count > 0);
        }

        private void MakeFollower(DialogueNode from)
        {
            graph.MakeFollower(from);
            graphDirty = true;
            selNode = from.Id;
            selReply = -1;
            statusMessage = "Added \"Come with me.\" to " + from.Title + ", and five nodes for the follower's talk. Change the words to fit the NPC.";
        }

        private int FollowerNode(string label, int node, string key)
        {
            GUILayout.Label(label);
            string[] names = new[] { "[The usual dialogue]" }.Concat(graph.Nodes.Select(n => n.Title)).ToArray();
            int at = graph.Nodes.FindIndex(n => n.Id == node) + 1, to = Pick(key, at, names, 0);
            if (to == at || to < 0 || to >= names.Length) return node;
            graphDirty = true;
            return to == 0 ? -1 : graph.Nodes[to - 1].Id;
        }

        private void DrawDistance(DialogueAction a, string k)
        {
            int at = Array.IndexOf(Distances, a.Value), to = Pick(k + "distance", at, DistanceNames, 0);
            if (to != at && to >= 0) { a.Value = Distances[to]; graphDirty = true; }
        }

    }
}
