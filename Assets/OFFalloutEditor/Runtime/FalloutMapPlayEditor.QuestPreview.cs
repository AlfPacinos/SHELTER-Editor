using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Pip-Boy preview in the quest inspector: the place, text and journal as the quest list shows them.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private GUIStyle pbSmallStyle, pbPlaceStyle, pbTextStyle, pbDoneStyle;

        private void EnsurePbPreviewStyles()
        {
            if (pbTextStyle != null) return;
            Color lit = Ink(new Color32(112, 255, 146, 255)), dim = Ink(new Color32(76, 172, 102, 255));
            pbSmallStyle = new GUIStyle(miniStyle) { fontSize = 11 };
            pbSmallStyle.normal.textColor = dim;
            pbPlaceStyle = new GUIStyle(boldStyle) { fontSize = 12, wordWrap = true };
            pbPlaceStyle.normal.textColor = lit;
            pbTextStyle = new GUIStyle(miniStyle) { fontSize = 13, wordWrap = true, padding = new RectOffset(12, 0, 0, 0) };
            pbTextStyle.normal.textColor = lit;
            pbDoneStyle = new GUIStyle(pbTextStyle);
            pbDoneStyle.normal.textColor = dim;
        }

        private void DrawQuestPreview(Quest q)
        {
            EnsurePbPreviewStyles();
            GUILayout.Space(8);
            Bold("Pip-Boy preview");
            GUILayout.BeginVertical(pipBoyStyle);
            GUILayout.Label("PIP-BOY 2000  >  QUESTS", pbSmallStyle);
            string place = questBook.Places.TryGetValue(q.Location, out string p) ? p.Trim() : "(no place)";
            GUILayout.Label(place.ToUpperInvariant(), pbPlaceStyle);
            List<QuestJournalEntry> entries = QuestInsights.JournalEntries(q);
            foreach (QuestJournalEntry e in entries)
            {
                GUILayout.Space(2);
                GUILayout.Label(e.Head, pbSmallStyle);
                bool dim = e.Head.StartsWith("Done") || e.Head.StartsWith("Failed");
                GUILayout.Label(e.Text, dim ? pbDoneStyle : pbTextStyle);
            }
            GUILayout.EndVertical();
            Mini("The game itself shows the place and the Pip-Boy text, and crosses the text out when the quest is done. Stages, goals and the failed mark are your own notes.");
        }
    }
}
