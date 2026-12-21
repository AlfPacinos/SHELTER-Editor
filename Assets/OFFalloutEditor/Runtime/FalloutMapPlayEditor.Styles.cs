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
            miniStyle = new GUIStyle(GUI.skin.label) { fontSize = 11 };
            miniStyle.normal.textColor = ThemeDim;
            wrapStyle = new GUIStyle(GUI.skin.label) { wordWrap = true };
            boxStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(8, 8, 6, 6) };
            overlayStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold };
            overlayStyle.normal.textColor = new Color(0.96f, 0.96f, 0.96f);
            overlaySmallStyle = new GUIStyle(GUI.skin.label) { fontSize = 10 };
            overlaySmallStyle.normal.textColor = new Color(0.90f, 0.92f, 0.95f);
        }

        private static GUIContent Tip(string label, string key = null) { return UiTips.Tip(label, key); }

        private void Bold(string text) { GUILayout.Label(text, boldStyle); }
        /// <summary>Start of a section in a side tab: space above, the title in the accent colour and a thin line under it.</summary>
        private void Section(string text)
        {
            GUILayout.Space(10);
            GUILayout.Label(text, accentStyle ?? boldStyle);
            Rect line = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint) DrawRect(line, new Color(0.87f, 0.62f, 0.2f, 0.35f));
            GUILayout.Space(4);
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
            value = GUILayout.TextField(value ?? "", GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            return value;
        }

        private static int IntField(string label, int value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Tip(label), GUILayout.Width(fieldLabelWidth));
            string text = GUILayout.TextField(value.ToString(CultureInfo.InvariantCulture), GUILayout.MinWidth(50), GUILayout.ExpandWidth(true));
            int parsed;
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)) value = parsed;
            GUILayout.EndHorizontal();
            return value;
        }

        private static int IntSlider(string label, int value, int min, int max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Tip(label), GUILayout.Width(fieldLabelWidth));
            value = Mathf.RoundToInt(GUILayout.HorizontalSlider(value, min, max, GUILayout.ExpandWidth(true)));
            GUILayout.Label(value.ToString(CultureInfo.InvariantCulture), GUILayout.Width(44));
            GUILayout.EndHorizontal();
            return value;
        }

        private int Choice(string key, string label, int index, string[] options)
        {
            if (options == null || options.Length == 0) return index;
            index = Mathf.Clamp(index, 0, options.Length - 1);
            GUILayout.BeginHorizontal();
            GUILayout.Label(Tip(label), GUILayout.Width(fieldLabelWidth));
            if (GUILayout.Button(options[index], GUILayout.ExpandWidth(true)))
                openChoiceKey = openChoiceKey == key ? null : key;
            GUILayout.EndHorizontal();
            if (openChoiceKey == key)
            {
                GUILayout.BeginVertical(boxStyle);
                choiceScroll = GUILayout.BeginScrollView(choiceScroll, GUILayout.Height(Mathf.Min(220f, options.Length * 22f + 6f)));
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
