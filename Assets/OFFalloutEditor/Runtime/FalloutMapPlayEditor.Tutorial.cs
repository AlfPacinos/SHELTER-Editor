using System;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The tutorial: the list of lessons, and the strip at the bottom of every screen while one is running.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string PrefTutorial = "OFFalloutEditor.Play.TutorialDone";
        private bool tutorialOpen;
        private TutorialRun lesson;
        private float lessonLooked = -1f;
        private Vector2 lessonScroll;
        /// <summary>The height the strip takes from every screen.</summary>
        private static float stripHeight;

        private void OpenTutorial()
        {
            if (moduleEdit != null) { ShowMessage("Tutorial", "Close the cave module first."); return; }
            introOpen = helpOpen = false;
            tutorialOpen = true;
            lesson = null;
        }

        private void StartLesson(TutorialLesson l)
        {
            tutorialOpen = false;
            lesson = new TutorialRun(l);
            lessonLooked = -1f;
            CloseScreens();
            // What an earlier lesson left on would tick a step or hide what it needs.
            selectedObject = null;
            selLocation = -1;
            selSquare = (-1, -1);
            editTable = null;
            editGroup = null;
            encountersOpen = false;
            if (map != null && map.HasElevation(map.EnteringElevation)) activeElevation = map.EnteringElevation;
            sim = null;
            canvas.ShowRoofs = true;
            canvasDirty = true;
        }

        private void DrawTutorialMenu()
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { tutorialOpen = false; e.Use(); return; }
            string done = PlayerPrefs.GetString(PrefTutorial, "");
            TutorialLesson next = TutorialProgress.Next(done);
            GUILayout.BeginArea(new Rect(0, 0, UiWidth, TopBarHeight - 26f), panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("< Back"))) { tutorialOpen = false; OpenIntro(); GUIUtility.ExitGUI(); }
            GUILayout.FlexibleSpace();
            OneLine(TutorialLessons.All.Count(l => TutorialProgress.Has(done, l.Id)) + " of " + TutorialLessons.All.Length + " lessons done", accentStyle);
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();

            float top = TopBarHeight - 24f, w = Mathf.Min(900f, UiWidth);
            GUILayout.BeginArea(new Rect((UiWidth - w) * 0.5f, top, w, UiHeight - top));
            lessonScroll = GUILayout.BeginScrollView(lessonScroll, false, true, GUIStyle.none, theme.verticalScrollbar, panelStyle, GUILayout.ExpandHeight(true));
            GUILayout.BeginVertical(GUILayout.Width(w - 34f));
            Section("Tutorial");
            Wrap("Short lessons, best in this order. A strip at the bottom says what to do, and sees when you have done it. You work with the real editor, so what you make is yours to keep.");
            GUILayout.Space(6);
            int number = 0;
            foreach (TutorialLesson l in TutorialLessons.All)
            {
                bool had = TutorialProgress.Has(done, l.Id);
                number++;
                GUILayout.BeginVertical(boxStyle);
                GUILayout.BeginHorizontal();
                // A fixed width: a column as wide as its text wraps the last word away.
                GUILayout.BeginVertical(GUILayout.Width(w - 34f - 110f - 40f));
                OneLine(number + ". " + l.Title + (had ? "   (done)" : ""), had ? boldStyle : accentStyle);
                Mini(l.About + " " + l.Steps.Length + " steps.");
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(Tip(had ? "Do it again" : "Start", "Start lesson"), l == next ? accentStyleButton : GUI.skin.button, GUILayout.Width(110), GUILayout.Height(30))) { StartLesson(l); GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
            }
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            KeepTip(); GUILayout.EndArea();
        }

        private void LookForLesson()
        {
            lessonLooked = Time.realtimeSinceStartup;
            WatchForLesson();
            if (lesson.Update(LessonNumber) && lesson.Ended) FinishLesson();
        }

        private void FinishLesson()
        {
            PlayerPrefs.SetString(PrefTutorial, TutorialProgress.With(PlayerPrefs.GetString(PrefTutorial, ""), lesson.Lesson.Id));
            PlayerPrefs.Save();
        }
    }
}
