using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>Every link of the index leads to a heading, the way GitHub names them, and every part of the feature list is in it.</summary>
        private static void TestReadmeIndex(string[] lines)
        {
            string Anchor(string head) { return Regex.Replace(head.ToLowerInvariant(), "[^\\w\\- ]", "").Replace(' ', '-'); }
            var heads = new HashSet<string>(lines.Where(l => l.StartsWith("##")).Select(l => Anchor(l.TrimStart('#', ' '))));
            var links = lines.SelectMany(l => Regex.Matches(l, "\\]\\(#([^)]+)\\)").Cast<Match>()).Select(m => m.Groups[1].Value).ToList();
            var dead = links.Where(l => !heads.Contains(l)).ToList();
            var parts = lines.SkipWhile(l => l != "## Features").Skip(1).TakeWhile(l => !l.StartsWith("## ")).Where(l => l.StartsWith("### "));
            var missing = parts.Select(l => Anchor(l.Substring(4))).Where(a => !links.Contains(a)).ToList();
            Check(links.Count > 15 && dead.Count == 0 && missing.Count == 0, "README index: " + links.Count + " links, all lead somewhere, and no part is missing "
                + string.Join(", ", dead.Concat(missing)));
        }

        /// <summary>The menus and tabs of the story editor.</summary>
        private static void TestStoryScreen()
        {
            using (var hand = new EditorHand(FalloutMap.CreateNew("S.MAP", FalloutGame.Fallout2), null, null))
            {
                List<string> Lines(string menu)
                {
                    var found = new List<string>();
                    foreach (object l in (IEnumerable)hand.Call("LinesOf", menu))
                    {
                        if (l.GetType().GetField("Do").GetValue(l) == null) continue;
                        var label = (GUIContent)l.GetType().GetField("Label").GetValue(l);
                        found.Add(label.text + (string.IsNullOrEmpty(label.tooltip) ? " NO TIP" : ""));
                    }
                    return found;
                }
                DialogueGraph graph = DialogueGraph.CreateGreeting("STORY");
                hand.Set("graph", graph);
                hand.Set("questBook", new QuestBook());
                hand.Set("designerOpen", true);
                string talk = string.Join(",", new[] { "File", "Edit", "View" }.SelectMany(Lines));
                hand.Set("designerOpen", false);
                hand.Set("questEditorOpen", true);
                string quests = string.Join(",", new[] { "File", "Edit", "View" }.SelectMany(Lines));
                hand.Set("questEditorOpen", false);
                bool map = Lines("File").Contains("Open Map...");
                Check(talk == "New,Greeting,Shop,Quest giver,Follower,Open...,From game...,Save,Save As...,Duplicate,Export to game,Export all,"
                    + "Undo,Redo,Add node,Delete node,Replace...,Arrange,Fit,Problems,Check story"
                    && quests == "Save to game folder,Export all,Reload,New quest,Delete quest,Find stages,Check story" && map,
                    "Story editor: the menus have every command with a tooltip, and the main screen keeps its own (" + talk + "; " + quests + ")");

                string Tab(int node) { hand.Set("selNode", node); hand.Call("FollowNode"); return hand.Get<string>("storyTab"); }
                string box = Tab(graph.Nodes[0].Id), none = Tab(-1);
                hand.Set("storyTab", "NPC");
                string kept = Tab(-1), again = Tab(graph.Nodes[1].Id);
                hand.Set("storyTab", "In the game");
                string stays = Tab(graph.Nodes[1].Id);
                Check(box == "Node" && none == "Dialogue" && kept == "NPC" && again == "Node" && stays == "In the game",
                    "Story editor: picking a box shows it, letting go shows the dialogue, and a tab you chose stays");
            }
        }
    }
}
