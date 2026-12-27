using System;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void CheckStory()
        {
            EnsureStoryData();
            var issues = new System.Collections.Generic.List<string>();
            if (graph != null)
            {
                foreach (string i in graph.Validate()) issues.Add("Dialogue: " + i);
                foreach (string w in graph.Warnings()) issues.Add("Dialogue warning: " + w);
            }
            foreach (string i in questBook.Validate(gameNames, protos)) issues.Add("Quest: " + i);
            // Only the open dialogue is read here, so quests that other dialogues move on are not called broken.
            foreach (string i in QuestCrossCheck.Check(questBook, graph != null ? new[] { graph } : null, protos, false)) issues.Add("Story: " + i);
            if (issues.Count == 0) ShowMessage("Story check", "No problems found.");
            else ShowMessage("Story check", string.Join("\n", issues.Take(40)));
        }

        /// <summary>Exports the dialogue and writes the quests in one step, after one shared check.</summary>
        private void ExportAllStory()
        {
            EnsureStoryData();
            var blocking = new System.Collections.Generic.List<string>();
            if (graph != null) blocking.AddRange(graph.Validate());
            var was = new System.Collections.Generic.HashSet<string>();
            if (gameFs != null) was.UnionWith(QuestBook.Load(gameFs).Validate(gameNames, protos));
            foreach (string i in questBook.Validate(gameNames, protos)) if (!was.Contains(i)) blocking.Add("Quest: " + i);
            if (blocking.Count > 0) { ShowMessage("Fix these first", string.Join("\n", blocking.Take(20))); return; }
            if (gameFs == null) { ShowMessage("Export all", "Load the game folder first."); return; }
            // A dialogue nobody has touched is not meant to go into the game.
            bool talk = graph != null && (graphDirty || graphPath.Length > 0 || graph.IsFromGame || graph.ScriptIndex >= 0);
            if (talk && StopsExport(ScriptLinesNow())) return;
            if (!SaveQuests(true)) return;
            if (talk) ExportGraph(false, "The quests are written already.");
            else if (graph != null) ShowMessage("Quests saved", "The quests are written into the game. The dialogue is new and unchanged, so it stays out.");
        }
    }
}
