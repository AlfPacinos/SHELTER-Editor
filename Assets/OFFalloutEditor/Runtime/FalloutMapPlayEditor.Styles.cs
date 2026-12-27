using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void EnsureStyles()
        {
            if (boldStyle != null) return;
            boldStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            miniStyle = new GUIStyle(GUI.skin.label) { fontSize = 12 };
            miniStyle.normal.textColor = Ink(ThemeDim);
            wrapStyle = new GUIStyle(GUI.skin.label) { wordWrap = true };
            boxStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(8, 8, 6, 6) };
            overlayStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = false, clipping = TextClipping.Clip, fontStyle = FontStyle.Bold };
            overlayStyle.normal.textColor = Ink(new Color(0.96f, 0.96f, 0.96f));
            overlaySmallStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = false, clipping = TextClipping.Clip };
            overlaySmallStyle.normal.textColor = Ink(new Color(0.90f, 0.92f, 0.95f));
        }

        private static GUIContent Tip(string label, string key = null) { return UiTips.Tip(label, key); }

        private void Bold(string text) { GUILayout.Label(text, boldStyle); MarkLast(text, 2); }
        /// <summary>Start of a section in a side tab: space above, the title in the accent colour and a thin line under it.</summary>
        private void Section(string text)
        {
            GUILayout.Space(10);
            GUILayout.Label(text, accentStyle ?? boldStyle);
            MarkLast(text, 2);
            Rect line = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint) DrawRect(line, new Color(0.87f, 0.62f, 0.2f, 0.35f));
            GUILayout.Space(4);
        }
        private readonly HashSet<string> foldedSections = new HashSet<string>();

        /// <summary>Loads the folded sections saved in the last run.</summary>
        private void LoadFoldedSections()
        {
            foldedSections.Clear();
            string saved = PlayerPrefs.GetString(PrefFoldedSections, "");
            if (string.IsNullOrEmpty(saved)) return;
            foreach (string k in saved.Split('\n')) if (k.Length > 0) foldedSections.Add(k);
        }

        /// <summary>Saves the folded sections for the next run.</summary>
        private void SaveFoldedSections()
        {
            PlayerPrefs.SetString(PrefFoldedSections, string.Join("\n", foldedSections));
            PlayerPrefs.Save();
        }

        /// <summary>An accordion section of a side tab: click the title line to fold or open the part under it. True while open.</summary>
        private bool Section(string key, string title)
        {
            bool folded = foldedSections.Contains(key);
            GUILayout.Space(10);
            if (GUILayout.Button(Tip((folded ? "▶ " : "▼ ") + title, "Fold section"), foldStyle))
            {
                if (folded) foldedSections.Remove(key); else foldedSections.Add(key);
                SaveFoldedSections();
                GUIUtility.ExitGUI();
            }
            if (folded) return false;
            Rect line = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint) DrawRect(line, new Color(0.87f, 0.62f, 0.2f, 0.35f));
            GUILayout.Space(4);
            return true;
        }

        private readonly System.Collections.Generic.Dictionary<string, float> textBoxWidths = new System.Collections.Generic.Dictionary<string, float>();

        /// <summary>A text box that grows with its text. The key names the box; its width comes from the last time it was drawn.</summary>
        private string TextBox(string key, string text, float least)
        {
            if (!textBoxWidths.TryGetValue(key, out float width)) width = 300f;
            float height = GUI.skin.textArea.CalcHeight(new GUIContent(text ?? ""), width);
            string typed = GUILayout.TextArea(text ?? "", GUILayout.Height(Mathf.Max(least, height)));
            if (Event.current.type == EventType.Repaint) textBoxWidths[key] = GUILayoutUtility.GetLastRect().width;
            return typed;
        }

        /// <summary>A label as wide as its text, so it never wraps inside a bar.</summary>
        private static void OneLine(string text, GUIStyle style)
        {
            GUILayout.Label(text, style, GUILayout.Width(Mathf.Ceil(style.CalcSize(new GUIContent(text)).x) + 2f));
        }

        /// <summary>A line of text on a dark box over the map, as wide as the text needs.</summary>
        private static void MapLine(Rect area, float y, string text, GUIStyle style)
        {
            if (string.IsNullOrEmpty(text) || area.width < 76f) return;
            Rect box = new Rect(area.x + 8f, y, Mathf.Min(style.CalcSize(new GUIContent(text)).x + 14f, area.width - 16f), 23f);
            DrawRect(box, new Color(0, 0, 0, 0.62f));
            GUI.Label(new Rect(box.x + 6f, box.y + 1f, box.width - 8f, 21f), text, style);
        }

        private void Mini(string text) { GUILayout.Label(text, miniStyle); }
        private void Wrap(string text) { GUILayout.Label(text, wrapStyle); }
        private void Box(string text)
        {
            GUILayout.BeginVertical(boxStyle);
            GUILayout.Label(text, wrapStyle);
            GUILayout.EndVertical();
        }

        private static void DrawRect(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>Width of the label column of fields, set from the side panel width each frame.</summary>
        private static float fieldLabelWidth = 175f;

        private static string TextField(string label, string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Tip(label), GUILayout.Width(fieldLabelWidth));
            string typed = GUILayout.TextField(value ?? "", GUILayout.MinWidth(50), GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            MarkLast(label, 1);
            if (typed != (value ?? "")) MarkUsed(label);
            return typed;
        }

        private static int IntField(string label, int value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Tip(label), GUILayout.Width(fieldLabelWidth));
            string text = GUILayout.TextField(value.ToString(CultureInfo.InvariantCulture), GUILayout.MinWidth(50), GUILayout.ExpandWidth(true));
            int parsed;
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) && parsed != value) { value = parsed; MarkUsed(label); }
            GUILayout.EndHorizontal();
            MarkLast(label, 1);
            return value;
        }

        private static int IntSlider(string label, int value, int min, int max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Tip(label), GUILayout.Width(fieldLabelWidth));
            value = Mathf.RoundToInt(GUILayout.HorizontalSlider(value, min, max, GUILayout.ExpandWidth(true)));
            GUILayout.Label(value.ToString(CultureInfo.InvariantCulture), GUILayout.Width(48));
            GUILayout.EndHorizontal();
            MarkLast(label, 1);
            return value;
        }

        private int Choice(string key, string label, int index, string[] options)
        {
            if (options == null || options.Length == 0) return index;
            index = Mathf.Clamp(index, 0, options.Length - 1);
            GUILayout.BeginHorizontal();
            GUILayout.Label(Tip(label), GUILayout.Width(fieldLabelWidth));
            if (GUILayout.Button(options[index], GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true)))
            {
                openChoiceKey = openChoiceKey == key ? null : key;
                MarkUsed(label);
            }
            GUILayout.EndHorizontal();
            MarkLast(label, 1);
            if (openChoiceKey == key)
            {
                GUILayout.BeginVertical(boxStyle);
                choiceScroll = GUILayout.BeginScrollView(choiceScroll, GUILayout.Height(Mathf.Min(220f, options.Length * 24f + 6f)));
                int clicked = -1;
                for (int i = 0; i < options.Length; i++)
                {
                    if (GUILayout.Button((i == index ? "> " : "") + options[i])) clicked = i;
                }
                GUILayout.EndScrollView();
                GUILayout.EndVertical();
                if (clicked >= 0)
                {
                    index = clicked;
                    openChoiceKey = null;
                }
            }
            return index;
        }

        private int EnumChoice<T>(string key, string label, int current)
        {
            return Choice(key, label, current, Enum.GetNames(typeof(T)));
        }

        // ---------- File and folder picker ----------

    }
}
