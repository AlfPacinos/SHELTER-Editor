using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The history list: the undo and redo steps of the open map by name, with one click to go back or forward several steps.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const int HistoryWindowId = 73015;
        private bool historyOpen;
        private Vector2 historyScroll;

        private void DrawHistoryWindow(Rect area)
        {
            if (!historyOpen) return;
            if (moduleEdit != null) { historyOpen = false; return; }
            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { historyOpen = false; e.Use(); return; }
            var at = new Rect(area.x + 46f, area.y + lastCanvasRect.y + 8f, 310f, Mathf.Min(360f, lastCanvasRect.height - 16f));
            GUI.Window(HistoryWindowId, at, DrawHistoryBody, GUIContent.none, GUIStyle.none);
        }

        private void DrawHistoryBody(int id)
        {
            float high = Mathf.Min(360f, lastCanvasRect.height - 16f);
            DrawRect(new Rect(0, 0, 310f, high), ThemeAccent);
            DrawRect(new Rect(1, 1, 308f, high - 2f), ThemePanel);
            GUILayout.BeginArea(new Rect(8f, 6f, 294f, high - 12f));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Steps"), snapshotsShown ? GUI.skin.button : accentStyleButton)) { snapshotsShown = false; GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Snapshots"), snapshotsShown ? accentStyleButton : GUI.skin.button)) { snapshotsShown = true; GUIUtility.ExitGUI(); }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("Close", "History close"), GUILayout.Width(56f))) { historyOpen = false; GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            historyScroll = GUILayout.BeginScrollView(historyScroll);
            if (snapshotsShown) DrawSnapshots(); else DrawHistorySteps();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
            if (Event.current.type == EventType.ScrollWheel) Event.current.Use();
        }

        private void DrawHistorySteps()
        {
            List<string> undo = history.UndoLabels, redo = history.RedoLabels;
            if (undo.Count == 0 && redo.Count == 0) Mini("No steps yet. Make a change on the map.");
            for (int i = undo.Count - 1; i >= 0; i--)
            {
                string label = undo[i];
                if (GUILayout.Button(Tip("Back " + (undo.Count - i) + ": " + label, "History step")))
                {
                    historyOpen = false;
                    for (int n = undo.Count - i; n > 0; n--) UndoEdit(false);
                    GUIUtility.ExitGUI();
                }
            }
            if (redo.Count > 0)
            {
                GUILayout.Label("Undone", miniStyle);
                for (int i = 0; i < redo.Count; i++)
                {
                    string label = redo[i];
                    if (GUILayout.Button(Tip("Forward " + (i + 1) + ": " + label, "History redo")))
                    {
                        historyOpen = false;
                        for (int n = 0; n <= i; n++) UndoEdit(true);
                        GUIUtility.ExitGUI();
                    }
                }
            }
        }
    }
}
