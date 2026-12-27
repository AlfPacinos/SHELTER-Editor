using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Fields of the quest inspector that need care while something is typed: stage numbers and the quests to do first.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        /// <summary>The named stage whose number was changed last. It keeps its box in the chart, whatever number it has.</summary>
        private QuestStage stageInHand;
        /// <summary>The quest whose Failed number is being changed: its box stays, also while the number is that of Shown or Done.</summary>
        private Quest failedInHand;
        private string prereqText = "";
        private Quest prereqFor;

        /// <summary>The open dialogue and the one that starts the quest: they show which stages are used.</summary>
        private List<DialogueGraph> StageGraphs(Quest q)
        {
            return new[] { graph, LoadStarterDialogue(q) }.Where(g => g != null).Distinct().ToList();
        }

        /// <summary>The number of a stage. The chart is sorted by number, so the selected box is looked up again after a change.</summary>
        private void StageField(Quest q, string label, int value, Action<int> set)
        {
            int typed = IntField(label, value);
            if (typed == value) return;
            List<StageInfo> before = QuestStages(q, StageGraphs(q));
            bool any = selStage >= 0 && selStage < before.Count;
            StageInfo was = any ? before[selStage] : default;
            set(typed);
            questsDirty = true;
            if (!any) return;
            failedInHand = was.IsPipBoy && was.Name == "Failed" ? q : null;
            stageInHand = was.NamedIndex >= 0 && was.NamedIndex < q.Stages.Count ? q.Stages[was.NamedIndex] : null;
            selStage = QuestStages(q, StageGraphs(q)).FindIndex(s => s.IsPipBoy == was.IsPipBoy
                && (was.IsPipBoy ? s.Name == was.Name : was.NamedIndex >= 0 ? s.NamedIndex == was.NamedIndex : s.Value == was.Value));
        }

        public static List<int> ParseVars(string text)
        {
            return (text ?? "").Split(',').Select(p => int.TryParse(p.Trim(), out int v) ? v : -1).Where(v => v >= 0).Distinct().ToList();
        }

        /// <summary>The text stays as it is typed: a comma at the end must not vanish before the next number comes.</summary>
        private void DrawPrerequisites(Quest q)
        {
            if (prereqFor != q || !ParseVars(prereqText).SequenceEqual(q.Prerequisites))
            {
                prereqFor = q;
                prereqText = string.Join(", ", q.Prerequisites);
            }
            string typed = TextField("Quest vars (comma separated)", prereqText);
            if (typed == prereqText) return;
            prereqText = typed;
            List<int> now = ParseVars(typed);
            if (now.SequenceEqual(q.Prerequisites)) return;
            q.Prerequisites = now;
            questsDirty = true;
        }

        /// <summary>Quests have no Undo, so a template asks before it takes the place of what is there.</summary>
        private void AskUseTemplate(QuestTemplate t, Quest q)
        {
            ShowConfirm("Use the template \"" + t.Name + "\"?", "The text, stages, goals and rewards of this quest are replaced. This cannot be undone.", () =>
            {
                t.ApplyTo(q);
                questsDirty = true;
                selStage = -1;
                stageInHand = null;
            });
        }
    }
}
