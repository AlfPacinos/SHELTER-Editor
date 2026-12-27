using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The strip at the bottom of every screen while a lesson runs: what the step is for, and every click of it in order.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const float StripHead = 36f, StripNumber = 24f;
        private const string StepEnds = "The tutorial goes on by itself when you have done it.", StepRead = "Click Next at the right when you have done this.";
        private GUIStyle howStyle, whyStyle;
        private string howColour = "FFFFFF";
        private Vector2 howScroll;
        private TutorialStep howOf;
        private bool mouseDownNow;
        private TutorialStep typedStep;
        private int typedNumber;
        private float typedAt;

        private float HowWidth { get { return UiWidth - 44f; } }

        /// <summary>What the lines of a step need. It changes only between two pictures, and never under a mouse button that is held.</summary>
        private float StripBody()
        {
            if (howStyle == null) return 60f;
            return Mathf.Min(HowHeight() + 8f, Mathf.Max(60f, Screen.height / uiScale * 0.42f));
        }

        private float HowHeight()
        {
            TutorialStep step = lesson.Step;
            if (step == null) return whyStyle.CalcHeight(new GUIContent(EndWords()), HowWidth);
            return whyStyle.CalcHeight(new GUIContent(WhyOf(step)), HowWidth) + 3f
                + step.How.Sum(h => howStyle.CalcHeight(new GUIContent(TutorialStep.Rich(h, howColour)), HowWidth - StripNumber));
        }

        private static string WhyOf(TutorialStep step) { return step.Why + " " + (step.Rule == StepRule.Read ? StepRead : StepEnds); }

        private TutorialLesson LessonAfter() { return TutorialLessons.All.SkipWhile(l => l != lesson.Lesson).Skip(1).FirstOrDefault(); }

        private string EndWords()
        {
            TutorialLesson after = LessonAfter();
            return "Well done. " + (after == null ? "That was the last lesson. F1 has a page about everything else." : "Next comes: " + after.Title + ". " + after.About);
        }

        /// <summary>Before each layout: every screen gets the room above the strip.</summary>
        private void MakeRoomForStrip()
        {
            EventType raw = Event.current.rawType;
            if (raw == EventType.MouseDown) mouseDownNow = true;
            else if (raw == EventType.MouseUp || raw == EventType.MouseMove) mouseDownNow = false;
            if (Event.current.type != EventType.Layout) return;
            bool on = lesson != null && !introOpen && !tutorialOpen;
            // A screen that changes its size in the middle of a drag would paint where the mouse is not.
            if (!on) stripHeight = 0f;
            else if (stripHeight <= 0f || !mouseDownNow) stripHeight = StripHead + StripBody();
        }

        /// <summary>The first letter of a text must not end its step: the step waits until the typing has stopped for a while.</summary>
        private bool StillTyping()
        {
            TutorialStep s = lesson.Step;
            if (s == null || s.Key != "words" && s.Key != "scriptname") return false;
            int now = LessonNumber(s.Key);
            if (s != typedStep) { typedStep = s; typedNumber = now; typedAt = -10f; }
            else if (now != typedNumber) { typedNumber = now; typedAt = Time.realtimeSinceStartup; }
            return Time.realtimeSinceStartup - typedAt < 2.5f;
        }

        private void DrawLessonStrip()
        {
            if (stripHeight <= 0f || lesson == null) return;
            bool busy = modalTitle != null || pickerMode != PickerMode.None;
            // Not in every picture: it counts the whole map. And never between the two passes of one picture.
            if (Event.current.type == EventType.Layout && !busy && !mouseDownNow && Time.realtimeSinceStartup - lessonLooked > 0.3f && !StillTyping()) LookForLesson();
            if (howStyle == null)
            {
                howStyle = new GUIStyle(wrapStyle) { richText = true, padding = new RectOffset(0, 0, 1, 1), margin = new RectOffset() };
                whyStyle = new GUIStyle(howStyle);
                whyStyle.normal.textColor = Ink(ThemeDim);
                howColour = ColorUtility.ToHtmlStringRGB(Ink(ThemeAccent));
            }
            Rect area = new Rect(0, UiHeight, UiWidth, stripHeight);
            DrawRect(area, ThemeAccent);
            DrawRect(new Rect(area.x, area.y + 2f, area.width, area.height - 2f), ThemePanel);
            DrawStripHead(new Rect(area.x + 10f, area.y + 6f, area.width - 20f, StripHead - 6f), busy);
            // A window of the editor covers its screen, but not these lines: they also say what to do in the window.
            if (lesson != null) DrawStripLines(new Rect(area.x + 14f, area.y + StripHead, area.width - 20f, area.height - StripHead - 2f));
            if (!busy && lesson != null) DrawChecklist();
        }

        private void DrawStripHead(Rect area, bool busy)
        {
            TutorialStep step = lesson.Step;
            TutorialLesson after = LessonAfter();
            GUI.enabled = !busy;
            GUILayout.BeginArea(area);
            GUILayout.BeginHorizontal();
            OneLine(step == null ? lesson.Lesson.Title + ": done" : lesson.Lesson.Title + "  " + (lesson.At + 1) + "/" + lesson.Lesson.Steps.Length + ": " + step.Title, accentStyle);
            GUILayout.FlexibleSpace();
            if (step != null && step.Show.Length > 0 && GUILayout.Button(Tip("Show me"), accentStyleButton, GUILayout.Width(86))) { ShowLessonStep(step.Show); GUIUtility.ExitGUI(); }
            if (step == null && after != null && GUILayout.Button(Tip("Next lesson"), accentStyleButton, GUILayout.Width(100))) { StartLesson(after); GUIUtility.ExitGUI(); }
            GUI.enabled = !busy && lesson.At > 0;
            if (GUILayout.Button(Tip("Step back"), GUILayout.Width(80))) { lesson.Back(); GUIUtility.ExitGUI(); }
            GUI.enabled = !busy;
            if (step != null && GUILayout.Button(Tip(step.Rule == StepRule.Read ? "Next" : "Skip", "Next step"), step.Rule == StepRule.Read ? accentStyleButton : GUI.skin.button, GUILayout.Width(60)))
            {
                lesson.Next();
                if (lesson.Ended) FinishLesson();
                GUIUtility.ExitGUI();
            }
            if (GUILayout.Button(Tip("More about it"), GUILayout.Width(106))) { OpenHelp(lesson.Lesson.Help); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Lessons"), GUILayout.Width(70))) { OpenTutorial(); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Stop", "Stop lesson"), GUILayout.Width(50))) { lesson = null; GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            KeepTip(); GUILayout.EndArea();
            GUI.enabled = true;
        }

        private void DrawStripLines(Rect area)
        {
            TutorialStep step = lesson.Step;
            if (step != howOf) { howOf = step; howScroll = Vector2.zero; }
            float y = 0f, high = HowHeight(), w = HowWidth;
            // On a small screen the lines scroll instead of taking the whole map.
            howScroll = GUI.BeginScrollView(area, howScroll, new Rect(0, 0, w, high), false, high > area.height + 1f);
            void Line(string text, GUIStyle style, float x)
            {
                float h = style.CalcHeight(new GUIContent(text), w - x);
                GUI.Label(new Rect(x, y, w - x, h), text, style);
                y += h;
            }
            if (step == null) Line(EndWords(), whyStyle, 0f);
            else
            {
                Line(WhyOf(step), whyStyle, 0f);
                y += 3f;
                int lit = GuideLine();
                for (int i = 0; i < step.How.Length; i++)
                {
                    if (i == lit && Event.current.type == EventType.Repaint)
                        DrawRect(new Rect(0, y, w, howStyle.CalcHeight(new GUIContent(TutorialStep.Rich(step.How[i], howColour)), w - StripNumber)), new Color(1f, 0.85f, 0.2f, 0.13f));
                    GUI.Label(new Rect(0, y, StripNumber, 22f), "<b>" + (i + 1) + ".</b>", howStyle);
                    Line(TutorialStep.Rich(step.How[i], howColour), howStyle, StripNumber);
                }
            }
            GUI.EndScrollView();
        }
    }
}
