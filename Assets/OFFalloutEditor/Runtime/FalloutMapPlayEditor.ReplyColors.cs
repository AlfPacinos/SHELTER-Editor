using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Replies in the colours of the Empathy perk: in the graph, the reply list and Test / Simulate.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] MoodNames = { "Happier", "No change", "Angrier" };
        private readonly Dictionary<Reaction, GUIStyle> graphReplyStyles = new Dictionary<Reaction, GUIStyle>();
        private readonly Color[] moodColors = new Color[6];
        private GameFileSystem moodColorsFor;
        private bool moodColorsRead;

        private Color MoodColor(Reaction reaction, bool hover = false)
        {
            if (!moodColorsRead || moodColorsFor != gameFs)
            {
                moodColorsRead = true;
                moodColorsFor = gameFs;
                graphReplyStyles.Clear();
                byte[] pal = gameFs?.ReadFile("color.pal");
                for (int i = 0; i < 6; i++)
                {
                    int c = EmpathyColors.Readable(EmpathyColors.Of((Reaction)(i % 3), i >= 3, pal));
                    moodColors[i] = new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
                }
            }
            return moodColors[(int)reaction + (hover ? 3 : 0)];
        }

        /// <summary>Gives a style the colours of a reply, lighter under the mouse as in the game.</summary>
        private GUIStyle Mood(GUIStyle style, Reaction reaction)
        {
            style.normal.textColor = style.focused.textColor = Ink(MoodColor(reaction));
            style.hover.textColor = style.active.textColor = Ink(MoodColor(reaction, true));
            return style;
        }

        private GUIStyle GraphReplyStyle(Reaction reaction)
        {
            MoodColor(reaction);
            if (!graphReplyStyles.TryGetValue(reaction, out GUIStyle style)) graphReplyStyles[reaction] = style = Mood(new GUIStyle(miniStyle), reaction);
            return style;
        }

        /// <summary>What the colours mean, in the corner of the graph.</summary>
        private void DrawMoodLegend()
        {
            float x = 8f;
            for (int i = -1; i < 3; i++)
            {
                string text = i < 0 ? "NPC mood:" : MoodNames[i];
                GUIStyle style = i < 0 ? miniStyle : GraphReplyStyle((Reaction)i);
                float w = Mathf.Ceil(style.CalcSize(new GUIContent(text)).x) + 2f;
                GUI.Label(new Rect(x, 6f, w, 20f), text, style);
                x += w + 8f;
            }
        }

        /// <summary>Three buttons in their own colours; a bar marks the one that is set.</summary>
        private void DrawMoodPicker(DialogueReply r)
        {
            GUILayout.Label("NPC mood after this reply");
            GUILayout.BeginHorizontal();
            for (int i = 0; i < 3; i++)
            {
                if (GUILayout.Button(Tip(MoodNames[i], "Mood " + MoodNames[i]), Mood(new GUIStyle(GUI.skin.button), (Reaction)i), GUILayout.MinWidth(60f)) && (int)r.Reaction != i) { r.Reaction = (Reaction)i; graphDirty = true; }
                if ((int)r.Reaction == i) MoodBar(r.Reaction, true);
            }
            GUILayout.EndHorizontal();
            Mini("The player sees these colours only with the Empathy perk. On its own this only moves the talking head: for more, add a result or a condition.");
        }

        /// <summary>A bar in the reply's colour on the control drawn last: under it, or at its left edge.</summary>
        private void MoodBar(Reaction reaction, bool under)
        {
            if (Event.current.type != EventType.Repaint) return;
            Rect r = GUILayoutUtility.GetLastRect();
            DrawRect(under ? new Rect(r.x, r.yMax - 4f, r.width, 4f) : new Rect(r.x, r.y, 4f, r.height), MoodColor(reaction));
        }
    }
}
