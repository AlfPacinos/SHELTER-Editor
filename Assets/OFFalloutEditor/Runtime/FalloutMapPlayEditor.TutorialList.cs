using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The checklist of the running lesson at the top right, as a game shows its objectives.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const int ChecklistId = 73011;
        private const float ChecklistWidth = 262f, ChecklistRow = 21f, ChecklistHead = 28f;
        private bool checklistFolded;
        /// <summary>How far the user dragged it from its place.</summary>
        private Vector2 checklistMoved;
        private GUIStyle checklistStyle, checklistText;

        /// <summary>Where the free part of this screen ends at the right, and starts at the top. False: no room beside the lists of this screen.</summary>
        private bool ChecklistPlace(out Vector2 corner)
        {
            corner = Vector2.zero;
            if (helpOpen || modsOpen || projectsOpen || editorsOpen || modExportOpen || modCheckOpen || questEditorOpen || tilesetsOpen || protoEditorOpen
                || charactersOpen || headScreenOpen || fixboyOpen || usesOpen || linkPickOpen || caveModulesOpen || cacheOpen || f1WorldOpen || optionsOpen
                    || whatsNewOpen || stampFilesOpen || menuArtOpen || piecesOpen || sceneryOpen) return false;
            if (designerOpen) corner = new Vector2(graphArea.xMax, graphArea.y);
            else if (worldMapOpen) corner = new Vector2(UiWidth - Mathf.Clamp(UiWidth * 0.34f, 320f, 480f), TopBarHeight - 24f);
            else if (cavePlannerOpen || encounterOpen) corner = new Vector2(UiWidth - Mathf.Clamp(UiWidth * 0.28f, 280f, 420f), TopBarHeight - 24f);
            else corner = new Vector2(UiWidth, TopBarHeight + (showGameDetails ? 64f : 0f) + lastCanvasRect.y);
            return true;
        }

        private void DrawChecklist()
        {
            if (!ChecklistPlace(out Vector2 corner)) return;
            float high = ChecklistHead + (checklistFolded ? 0f : lesson.Lesson.Steps.Length * ChecklistRow + 6f);
            Rect home = new Rect(corner.x - ChecklistWidth - 12f, corner.y + 10f, ChecklistWidth, high);
            Rect at = new Rect(Mathf.Clamp(home.x + checklistMoved.x, 0f, UiWidth - ChecklistWidth), Mathf.Clamp(home.y + checklistMoved.y, 0f,
                Mathf.Max(0f, UiHeight - high)), ChecklistWidth, high);
            if (checklistStyle == null)
            {
                checklistStyle = new GUIStyle { padding = new RectOffset(0, 0, 0, 0) };
                checklistText = new GUIStyle(miniStyle) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
            }
            // A window gets the mouse before the map under it.
            Rect now = GUI.Window(ChecklistId, at, DrawChecklistWindow, GUIContent.none, checklistStyle);
            if (now.position != at.position) checklistMoved = now.position - home.position;
        }

        private void DrawChecklistWindow(int id)
        {
            if (lesson == null) return;
            Event e = Event.current;
            TutorialStep[] steps = lesson.Lesson.Steps;
            Rect all = new Rect(0, 0, ChecklistWidth, ChecklistHead + (checklistFolded ? 0f : steps.Length * ChecklistRow + 6f));
            DrawRect(all, ThemeAccent);
            DrawRect(new Rect(1, 1, all.width - 2, all.height - 2), ThemePanel);
            checklistText.normal.textColor = Ink(ThemeAccent);
            checklistText.fontStyle = FontStyle.Bold;
            GUI.Label(new Rect(9, 2, ChecklistWidth - 84, ChecklistHead - 4), lesson.Lesson.Title, checklistText);
            GUI.Label(new Rect(ChecklistWidth - 72, 2, 42, ChecklistHead - 4), lesson.DoneCount + "/" + steps.Length, checklistText);
            if (GUI.Button(new Rect(ChecklistWidth - 27, 4, 22, ChecklistHead - 8), Tip(checklistFolded ? "▶ " : "▼ ", "Fold list"))) { checklistFolded = !checklistFolded; PlayerPrefs.SetInt(PrefChecklistFolded, checklistFolded ? 1 : 0); PlayerPrefs.Save(); }
            if (!checklistFolded) for (int i = 0; i < steps.Length; i++) DrawCheckRow(i, new Rect(4, ChecklistHead + i * ChecklistRow,
                ChecklistWidth - 8, ChecklistRow));
            GUI.DragWindow(new Rect(0, 0, ChecklistWidth - 30, ChecklistHead));
            if (e.type == EventType.ScrollWheel) e.Use();
            KeepTip();
        }

        /// <summary>A box with a tick when it is done, a line through the box when it was skipped, and the step to do now lit up.</summary>
        private void DrawCheckRow(int i, Rect row)
        {
            bool now = i == lesson.At, done = lesson.IsDone(i), skipped = !done && i < lesson.At;
            if (now || row.Contains(Event.current.mousePosition)) DrawRect(row, new Color(1f, 1f, 1f, now ? 0.10f : 0.05f));
            Rect box = new Rect(row.x + 5, row.y + 5, 11, 11);
            Color line = now ? ThemeAccent : new Color(0.6f, 0.6f, 0.6f);
            DrawRect(box, done ? ThemeAccent : line);
            if (!done) DrawRect(new Rect(box.x + 1, box.y + 1, 9, 9), ThemePanel);
            if (skipped) DrawRect(new Rect(box.x + 3, box.y + 5, 5, 1), line);
            if (done) for (int k = 0; k < 7; k++) DrawRect(new Rect(box.x + 2 + k, box.y + (k < 3 ? 5 + k : 9 - k), 1.5f, 2f), ThemePanel);
            checklistText.fontStyle = now ? FontStyle.Bold : FontStyle.Normal;
            checklistText.normal.textColor = Ink(now ? ThemeAccent : done || skipped ? new Color(0.58f, 0.59f, 0.62f) : ThemeText);
            GUI.Label(new Rect(row.x + 23, row.y, row.width - 25, row.height), lesson.Lesson.Steps[i].Title, checklistText);
            if (GUI.Button(row, GUIContent.none, GUIStyle.none)) lesson.GoTo(i);
        }
    }
}
