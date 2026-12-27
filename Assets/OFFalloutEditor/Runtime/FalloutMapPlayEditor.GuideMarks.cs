using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Remembers where the labelled controls of the editor stand while a lesson runs, so that the tutorial can point at them.
    /// The two classes at the end take the place of Unity's own inside the editor: every button reports itself.
    /// </summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private struct GuideMark
        {
            public string Label;
            public int Rank;     // 0 a button, 1 a row with a field, 2 only a text
            public Rect Place;   // in the units of the whole window
            public int Scroll;   // 1 below what is seen, -1 above it
        }

        private static bool guideOn;
        private static List<GuideMark> guideNow = new List<GuideMark>(), guideSeen = new List<GuideMark>();
        private static readonly List<string> guideUsed = new List<string>();
        private static readonly Func<Rect> visiblePart = FindVisiblePart();

        /// <summary>Unity knows which part of a scroll view is seen, but keeps it to itself. Without it nothing is pointed out as hidden.</summary>
        private static Func<Rect> FindVisiblePart()
        {
            Type clip = typeof(UnityEngine.GUI).Assembly.GetType("UnityEngine.GUIClip");
            PropertyInfo p = clip == null ? null : clip.GetProperty("visibleRect", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo get = p == null ? null : p.GetGetMethod(true);
            return get == null ? null : (Func<Rect>)Delegate.CreateDelegate(typeof(Func<Rect>), get);
        }

        private static void Mark(string label, Rect at, int rank)
        {
            if (!guideOn || Event.current.type != EventType.Repaint || string.IsNullOrEmpty(label) || at.width < 2f) return;
            int scroll = 0;
            if (visiblePart != null)
            {
                Rect seen = visiblePart();
                if (at.center.y > seen.yMax) scroll = 1; else if (at.center.y < seen.yMin) scroll = -1;
                if (scroll != 0) at = new Rect(at.x, scroll > 0 ? seen.yMax - 4f : seen.yMin, at.width, 4f);
            }
            guideNow.Add(new GuideMark { Label = label, Rank = rank, Scroll = scroll, Place = new Rect(at.position + PanelCorner(), at.size) });
        }

        /// <summary>Where the panel that is being drawn begins. Unity gives its corner without the UI size, and only what is in it with it.</summary>
        private static Vector2 PanelCorner() { return GUIUtility.GUIToScreenPoint(Vector2.zero) - guideOrigin; }

        private static Vector2 guideOrigin;

        /// <summary>After a control was laid out.</summary>
        private static void MarkLast(string label, int rank)
        {
            if (guideOn && Event.current.type == EventType.Repaint) Mark(label, GUILayoutUtility.GetLastRect(), rank);
        }

        private static void MarkUsed(string label) { if (guideOn && !string.IsNullOrEmpty(label)) guideUsed.Add(label); }

        /// <summary>The map, the boxes of a dialogue or a list: a place without a label.</summary>
        private static void MarkArea(string name, Rect at) { Mark(name, at, 0); }

        /// <summary>A click or a turn of the wheel in such a place, seen before anything else takes it.</summary>
        private static void MarkUsedPlaces()
        {
            Event e = Event.current;
            bool key = e.type == EventType.KeyDown && e.keyCode != KeyCode.None && (e.keyCode < KeyCode.Numlock || e.keyCode > KeyCode.AltGr);
            if (key) guideUsed.Add(GuideTarget.Map + " key");
            if (e.type != EventType.MouseUp && e.type != EventType.ScrollWheel) return;
            foreach (GuideMark m in guideSeen)
                if (m.Label[0] == '@' && m.Label != GuideTarget.Pictures && m.Place.Contains(e.mousePosition))
                    guideUsed.Add(m.Label + (e.type == EventType.ScrollWheel ? " wheel" : e.button == 1 ? " right" : ""));
        }

        private static void MarkCells(GUIContent[] cells, int columns)
        {
            if (!guideOn || Event.current.type != EventType.Repaint) return;
            Rect r = GUILayoutUtility.GetLastRect();
            int rows = (cells.Length + columns - 1) / columns;
            for (int i = 0; i < cells.Length; i++)
                Mark(cells[i].text, new Rect(r.x + i % columns * r.width / columns, r.y + i / columns * r.height / rows, r.width / columns, r.height / rows), 0);
        }

        private class GUILayout : UnityEngine.GUILayout
        {
            private static bool Seen(string label, bool used) { MarkLast(label, 0); if (used) MarkUsed(label); return used; }
            private static bool Seen(string label, bool was, bool now) { Seen(label, was != now); return now; }

            public static new bool Button(string t, params GUILayoutOption[] o) { return Seen(t, UnityEngine.GUILayout.Button(t, o)); }
            public static new bool Button(GUIContent c, params GUILayoutOption[] o) { return Seen(c.text, UnityEngine.GUILayout.Button(c, o)); }
            public static new bool Button(string t, GUIStyle s, params GUILayoutOption[] o) { return Seen(t, UnityEngine.GUILayout.Button(t, s, o)); }
            public static new bool Button(GUIContent c, GUIStyle s, params GUILayoutOption[] o) { return Seen(c.text, UnityEngine.GUILayout.Button(c, s, o)); }
            public static new bool Toggle(bool v, string t, params GUILayoutOption[] o) { return Seen(t, v, UnityEngine.GUILayout.Toggle(v, t, o)); }
            public static new bool Toggle(bool v, GUIContent c, params GUILayoutOption[] o) { return Seen(c.text, v, UnityEngine.GUILayout.Toggle(v, c, o)); }
            public static new bool Toggle(bool v, GUIContent c, GUIStyle s, params GUILayoutOption[] o) { return Seen(c.text, v, UnityEngine.GUILayout.Toggle(v, c, s, o)); }

            public static new void Label(string t, params GUILayoutOption[] o) { UnityEngine.GUILayout.Label(t, o); MarkLast(t, 2); }
            public static new void Label(string t, GUIStyle s, params GUILayoutOption[] o) { UnityEngine.GUILayout.Label(t, s, o); MarkLast(t, 2); }
            public static new void Label(GUIContent c, params GUILayoutOption[] o) { UnityEngine.GUILayout.Label(c, o); MarkLast(c.text, 2); }
            public static new void Label(GUIContent c, GUIStyle s, params GUILayoutOption[] o) { UnityEngine.GUILayout.Label(c, s, o); MarkLast(c.text, 2); }

            private static int Cells(int was, int now, GUIContent[] c, int columns)
            {
                MarkCells(c, columns);
                if (now != was && now >= 0 && now < c.Length) MarkUsed(c[now].text);
                return now;
            }

            public static new int SelectionGrid(int v, GUIContent[] c, int columns, params GUILayoutOption[] o)
            {
                return Cells(v, UnityEngine.GUILayout.SelectionGrid(v, c, columns, o), c, columns);
            }

            public static new int SelectionGrid(int v, GUIContent[] c, int columns, GUIStyle s, params GUILayoutOption[] o)
            {
                return Cells(v, UnityEngine.GUILayout.SelectionGrid(v, c, columns, s, o), c, columns);
            }

            public static new int Toolbar(int v, GUIContent[] c, params GUILayoutOption[] o)
            {
                return Cells(v, UnityEngine.GUILayout.Toolbar(v, c, o), c, c.Length);
            }
        }

        private class GUI : UnityEngine.GUI
        {
            public static new bool Button(Rect r, GUIContent c)
            {
                Mark(c.text, r, 0);
                bool used = UnityEngine.GUI.Button(r, c);
                if (used) MarkUsed(c.text);
                return used;
            }
        }
    }
}
