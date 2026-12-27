using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Dark skin for the Play mode editor, with one amber accent for the selected tab, tool and entry.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly Color ThemeBg = new Color32(22, 23, 26, 255);
        private static readonly Color ThemePanel = new Color32(32, 34, 38, 255);
        private static readonly Color ThemeRaised = new Color32(47, 50, 56, 255);
        private static readonly Color ThemeHover = new Color32(60, 64, 72, 255);
        private static readonly Color ThemeEdge = new Color32(15, 16, 18, 255);
        private static readonly Color ThemeAccent = new Color32(222, 158, 52, 255);
        private static readonly Color ThemeText = new Color32(222, 224, 228, 255);
        private static readonly Color ThemeDim = new Color32(196, 200, 208, 255);

        private GUISkin theme;
        private GUIStyle accentStyle, panelStyle, tabStyle, accentStyleButton, miniWrap, foldStyle, pipBoyStyle;
        private readonly List<Texture2D> themeTextures = new List<Texture2D>();

        /// <summary>Unity darkens IMGUI text colours in linear colour space; this makes them show as written.</summary>
        private static Color Ink(Color c) { return QualitySettings.activeColorSpace == ColorSpace.Linear ? c.gamma : c; }

        /// <summary>A small framed texture: fill with a one-pixel edge, for 9-slice backgrounds.</summary>
        private Texture2D Frame(Color fill, Color edge)
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                    tex.SetPixel(x, y, x == 0 || y == 0 || x == 3 || y == 3 ? edge : fill);
            tex.Apply();
            themeTextures.Add(tex);
            return tex;
        }

        private void SetStates(GUIStyle s, Texture2D normal, Texture2D hover, Texture2D active, Texture2D on, Color text, Color onText)
        {
            s.normal.background = normal; s.hover.background = hover; s.active.background = active; s.focused.background = hover;
            s.onNormal.background = on; s.onHover.background = on; s.onActive.background = on; s.onFocused.background = on;
            s.normal.textColor = s.hover.textColor = s.active.textColor = s.focused.textColor = Ink(text);
            s.onNormal.textColor = s.onHover.textColor = s.onActive.textColor = s.onFocused.textColor = Ink(onText);
            s.border = new RectOffset(1, 1, 1, 1);
        }

        private void EnsureTheme()
        {
            if (theme != null) return;
            theme = Instantiate(GUI.skin);
            theme.hideFlags = HideFlags.HideAndDontSave;
            Texture2D raised = Frame(ThemeRaised, ThemeEdge), hover = Frame(ThemeHover, ThemeEdge), accent = Frame(ThemeAccent, ThemeEdge);
            Texture2D pressed = Frame(new Color(ThemeAccent.r * 0.7f, ThemeAccent.g * 0.7f, ThemeAccent.b * 0.7f), ThemeEdge);
            Texture2D panel = Frame(ThemePanel, ThemeEdge), field = Frame(ThemeBg, ThemeEdge), fieldFocus = Frame(ThemeBg, ThemeAccent);

            SetStates(theme.button, raised, hover, pressed, accent, ThemeText, ThemeBg);
            theme.button.fontSize = 13;
            theme.button.padding = new RectOffset(8, 8, 4, 4);
            theme.button.margin = new RectOffset(2, 2, 2, 2);
            SetStates(theme.box, panel, panel, panel, panel, ThemeText, ThemeText);
            SetStates(theme.textField, field, field, field, field, ThemeText, ThemeText);
            theme.textField.focused.background = fieldFocus;
            theme.textField.padding = new RectOffset(5, 5, 3, 3);
            theme.textArea.normal.background = field; theme.textArea.focused.background = fieldFocus;
            theme.textArea.normal.textColor = theme.textArea.focused.textColor = Ink(ThemeText);
            theme.textArea.hover.background = field;
            theme.textArea.border = theme.textField.border = new RectOffset(1, 1, 1, 1);
            theme.textArea.padding = new RectOffset(5, 5, 4, 4);
            theme.label.normal.textColor = Ink(ThemeText);
            theme.label.fontSize = theme.textField.fontSize = theme.textArea.fontSize = theme.toggle.fontSize = theme.box.fontSize = 13;
            foreach (GUIStyle s in new[] { theme.toggle })
                s.normal.textColor = s.hover.textColor = s.active.textColor = s.onNormal.textColor = s.onHover.textColor = s.onActive.textColor = Ink(ThemeText);
            // Plain flat scrollbars: a 1-pixel border so the small textures stretch cleanly.
            Texture2D track = Frame(ThemeBg, ThemeBg), thumb = Frame(ThemeHover, ThemeBg), thumbHot = Frame(ThemeAccent, ThemeBg);
            foreach (GUIStyle s in new[] { theme.verticalScrollbar, theme.horizontalScrollbar })
            {
                s.normal.background = track;
                s.border = new RectOffset(1, 1, 1, 1);
                s.padding = new RectOffset(0, 0, 0, 0);
            }
            foreach (GUIStyle s in new[] { theme.verticalScrollbarThumb, theme.horizontalScrollbarThumb })
            {
                s.normal.background = thumb;
                s.hover.background = s.active.background = thumbHot;
                s.border = new RectOffset(1, 1, 1, 1);
                s.padding = new RectOffset(0, 0, 0, 0);
                s.overflow = new RectOffset(0, 0, 0, 0);
            }
            theme.verticalScrollbar.fixedWidth = theme.verticalScrollbarThumb.fixedWidth = 10f;
            theme.horizontalScrollbar.fixedHeight = theme.horizontalScrollbarThumb.fixedHeight = 10f;
            theme.horizontalSlider.border = new RectOffset(1, 1, 1, 1);
            theme.horizontalSliderThumb.border = new RectOffset(1, 1, 1, 1);
            theme.horizontalSlider.normal.background = Frame(ThemeBg, ThemeEdge);
            theme.horizontalSliderThumb.normal.background = accent;
            theme.horizontalSliderThumb.hover.background = accent;
            theme.horizontalSliderThumb.active.background = accent;
            theme.settings.cursorColor = ThemeAccent;
            theme.settings.selectionColor = new Color(ThemeAccent.r, ThemeAccent.g, ThemeAccent.b, 0.35f);

            accentStyle = new GUIStyle(theme.label) { fontStyle = FontStyle.Bold };
            accentStyle.normal.textColor = Ink(ThemeAccent);
            panelStyle = new GUIStyle(theme.box) { padding = new RectOffset(8, 8, 6, 6), margin = new RectOffset(0, 0, 0, 0) };
            tabStyle = new GUIStyle(theme.button) { fontSize = 12, padding = new RectOffset(4, 4, 4, 4) };
            accentStyleButton = new GUIStyle(theme.button);
            SetStates(accentStyleButton, accent, accent, pressed, accent, ThemeBg, ThemeBg);
            miniWrap = new GUIStyle(theme.label) { fontSize = 12, wordWrap = true, clipping = TextClipping.Clip };
            miniWrap.normal.textColor = Ink(ThemeDim);
            foldStyle = new GUIStyle(theme.button) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
            foldStyle.normal.textColor = foldStyle.hover.textColor = foldStyle.active.textColor = Ink(ThemeAccent);
            pipBoyStyle = new GUIStyle(panelStyle) { padding = new RectOffset(12, 12, 10, 10) };
            pipBoyStyle.normal.background = Frame(new Color32(9, 22, 13, 255), new Color32(52, 128, 72, 255));
        }

        /// <summary>Fills the screen with the background colour, so no camera colour shows between panels.</summary>
        private void DrawBackground()
        {
            if (Event.current.type == EventType.Repaint) DrawRect(new Rect(0, 0, UiWidth, UiHeight), ThemeBg);
        }

        /// <summary>A thin vertical divider between toolbar groups.</summary>
        private void Divider()
        {
            Rect r = GUILayoutUtility.GetRect(9f, 22f, GUILayout.Width(9f));
            if (Event.current.type == EventType.Repaint) DrawRect(new Rect(r.x + 4f, r.y + 3f, 1f, r.height - 6f), ThemeHover);
        }

        private void DisposeTheme()
        {
            foreach (Texture2D t in themeTextures) if (t != null) DestroyImmediate(t);
            themeTextures.Clear();
            if (theme != null) DestroyImmediate(theme);
            foreach (Texture2D t in housePreviews.Values) if (t != null) DestroyImmediate(t);
            housePreviews.Clear();
        }
    }
}
