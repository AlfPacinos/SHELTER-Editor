using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The light around the next thing to click in a lesson, with a sign beside it. It goes on with every click of the step.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private TutorialStep guideStep;
        private List<GuideTarget> guideTargets = new List<GuideTarget>();
        private int guideAt;
        private GUIStyle guideSign;

        /// <summary>First thing in every pass of the screen.</summary>
        private void StartGuide()
        {
            guideOn = lesson != null && !introOpen && !tutorialOpen;
            if (!guideOn) { guideNow.Clear(); guideSeen.Clear(); guideUsed.Clear(); return; }
            MarkUsedPlaces();
            if (Event.current.type == EventType.Layout) TakeGuideSteps();
            if (Event.current.type != EventType.Repaint) return;
            guideOrigin = GUIUtility.GUIToScreenPoint(Vector2.zero);
            // Windows are drawn last of all, so the places of the picture before are used.
            List<GuideMark> old = guideSeen;
            guideSeen = guideNow;
            guideNow = old;
            guideNow.Clear();
        }

        private void TakeGuideSteps()
        {
            TutorialStep step = lesson.Step;
            if (step != guideStep)
            {
                guideStep = step;
                guideTargets = TutorialGuide.Of(step);
                guideAt = 0;
                guideUsed.Clear();
            }
            foreach (string used in guideUsed) GuideDid(used);
            guideUsed.Clear();
        }

        private void GuideDid(string used)
        {
            bool place = used[0] == '@', wheel = place && used.EndsWith(" wheel"), right = place && used.EndsWith(" right");
            bool key = place && used.EndsWith(" key");
            string name = place ? used.Split(' ')[0] : used;
            GuideTarget hit = guideTargets.FirstOrDefault(t => t.Group > guideAt && t.Fits(name)
                && (!place || wheel == t.Sign.Contains("wheel") && right == t.Sign.StartsWith("Right") && key == t.Sign.StartsWith("Press")));
            if (hit != null) guideAt = hit.Group;
        }

        /// <summary>The next target that is on the screen, or null.</summary>
        private GuideTarget NextTarget(out GuideMark mark)
        {
            mark = default;
            GuideMark lookAt = default;
            GuideTarget look = null;
            for (int round = 0; round < 2; round++)
            {
                foreach (GuideTarget t in guideTargets)
                {
                    // The step is not over although everything was clicked: once more, but without going to its screen again.
                    if (round == 0 ? t.Group <= guideAt : t.Name == "Show me") continue;
                    // The last one drawn lies on top: the Save of a window, and not the one in the bar under it.
                    var found = guideSeen.Where(m => t.Fits(m.Label)).Reverse().OrderBy(m => m.Scroll != 0).ThenBy(m => m.Rank).ToList();
                    if (found.Count == 0 || look != null && t.Sign == GuideTarget.Look) continue;
                    mark = found[0];
                    if (t.Sign != GuideTarget.Look || mark.Scroll != 0) return t;
                    look = t;
                    lookAt = mark;
                }
                if (look != null) break;
                if (lesson.Step == null || lesson.Step.Rule == StepRule.Read) break;
            }
            // A step to read ends with Next, but not before everything in it was clicked.
            bool read = lesson.Step != null && lesson.Step.Rule == StepRule.Read
                && !guideTargets.Any(t => t.Group > guideAt && t.Sign != GuideTarget.Look);
            if (look != null && !read) { mark = lookAt; return look; }
            string on = lesson.Step == null ? "Next lesson" : read ? "Next" : "";
            int at = guideSeen.FindLastIndex(m => m.Label == on);
            if (at < 0) return null;
            mark = guideSeen[at];
            return new GuideTarget { Name = on, Line = -1, Sign = "Click here to go on" };
        }

        /// <summary>The line of the step that the light belongs to, or -1.</summary>
        private int GuideLine() { GuideTarget t = guideOn ? NextTarget(out _) : null; return t == null ? -1 : t.Line; }

        private void DrawGuide()
        {
            if (!guideOn || Event.current.type != EventType.Repaint) return;
            GuideTarget t = NextTarget(out GuideMark mark);
            if (t == null) return;
            Rect at = new Rect(mark.Place.position - PanelCorner(), mark.Place.size);
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.realtimeSinceStartup * 5f);
            bool area = t.Name.StartsWith("@");
            if (mark.Scroll == 0)
            {
                float grow = area ? -2f : 2f + 2f * beat;
                Rect ring = new Rect(at.x - grow, at.y - grow, at.width + 2f * grow, at.height + 2f * grow);
                if (!area) DrawRect(ring, new Color(1f, 0.85f, 0.2f, 0.10f + 0.12f * beat));
                DrawFrame(ring, area ? 3f : 2.5f, new Color(1f, 0.85f, 0.2f, 0.65f + 0.35f * beat));
            }
            DrawGuideSign(at, mark.Scroll > 0 ? "Scroll down" : mark.Scroll < 0 ? "Scroll up" : t.Sign, mark.Scroll, area, beat);
        }

        private static void DrawFrame(Rect r, float thick, Color color)
        {
            DrawRect(new Rect(r.x, r.y, r.width, thick), color);
            DrawRect(new Rect(r.x, r.yMax - thick, r.width, thick), color);
            DrawRect(new Rect(r.x, r.y + thick, thick, r.height - 2f * thick), color);
            DrawRect(new Rect(r.xMax - thick, r.y + thick, thick, r.height - 2f * thick), color);
        }

        private void DrawGuideSign(Rect at, string words, int scroll, bool area, float beat)
        {
            if (guideSign == null)
            {
                guideSign = new GUIStyle(boldStyle) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
                guideSign.padding = guideSign.margin = new RectOffset();
                guideSign.normal.textColor = Color.black;
            }
            float w = guideSign.CalcSize(new GUIContent(words)).x + 18f, h = 24f, hop = 3f * beat;
            float x = Mathf.Clamp(at.center.x - w * 0.5f, 2f, Mathf.Max(2f, UiWidth - w - 2f));
            // Under the control when there is room, over it otherwise. On an area it stands inside, at the top.
            bool over = scroll > 0 || !area && scroll == 0 && at.yMax + h + 16f > UiHeight + stripHeight;
            float y = area ? at.y + 36f : over ? at.y - h - 10f - hop : at.yMax + 10f + hop;
            Rect sign = new Rect(x, y, w, h);
            Color yellow = new Color(1f, 0.85f, 0.2f, 1f);
            float tip = Mathf.Clamp(at.center.x, sign.x + 10f, sign.xMax - 10f);
            bool down = scroll > 0 || over && scroll == 0;
            if (!area)
                for (int i = 0; i < 7; i++) DrawRect(new Rect(tip - i, down ? sign.yMax + 6f - i : sign.y - 7f + i, 2f * i + 1f, 1f), yellow);
            DrawRect(new Rect(sign.x - 1f, sign.y - 1f, sign.width + 2f, sign.height + 2f), new Color(0f, 0f, 0f, 0.8f));
            DrawRect(sign, yellow);
            GUI.Label(sign, words, guideSign);
        }
    }
}
