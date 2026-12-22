using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The entrance list of the cave planner: every real cave mouth, with a picture of it.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private int caveMouthIndex, mouthPreviewFrame = -1;
        private Vector2 caveMouthScroll;
        private readonly Dictionary<CaveMouth, Texture2D> mouthPreviews = new Dictionary<CaveMouth, Texture2D>();
        private static readonly string[] OpensTowards = { "left", "right", "down", "up" };

        private CaveMouth SelectedMouth()
        {
            if (caveBrushData == null || caveBrushData.Mouths.Count == 0) return null;
            return caveBrushData.Mouths[Mathf.Clamp(caveMouthIndex, 0, caveBrushData.Mouths.Count - 1)];
        }

        private void DrawMouthList()
        {
            Section("Entrance");
            if (caveBrushData.Mouths.Count == 0) { Wrap("No cave mouths were found in the game maps."); return; }
            const float w = 120f, h = 90f;
            int perRow = Mathf.Max(1, Mathf.FloorToInt((Mathf.Clamp(UiWidth * 0.28f, 280f, 420f) - 40f) / (w + 6f)));
            caveMouthScroll = GUILayout.BeginScrollView(caveMouthScroll, GUILayout.Height(Mathf.Min(3 * (h + 40f), UiHeight * 0.38f)));
            for (int i = 0; i < caveBrushData.Mouths.Count; i += perRow)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < Mathf.Min(caveBrushData.Mouths.Count, i + perRow); j++)
                {
                    CaveMouth m = caveBrushData.Mouths[j];
                    GUILayout.BeginVertical(GUILayout.Width(w));
                    Rect r = GUILayoutUtility.GetRect(w, h, GUILayout.Width(w), GUILayout.Height(h));
                    if (Event.current.type == EventType.Repaint)
                    {
                        DrawRect(r, j == caveMouthIndex ? ThemeAccent : new Color(0.05f, 0.05f, 0.06f));
                        Texture2D tex = MouthPreview(m);
                        if (tex != null) GUI.DrawTexture(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), tex, ScaleMode.ScaleToFit);
                        GUI.Label(r, Tip("", "Entrance picture"), GUIStyle.none);
                    }
                    if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition))
                    {
                        caveMouthIndex = j;
                        cavePaint = CavePlan.Exit;
                        Event.current.Use();
                    }
                    GUILayout.Label(m.Label, miniStyle);
                    GUILayout.Label(m.Way != null ? "Any side" : "Cave goes " + OpensTowards[m.Dir], miniStyle);
                    GUILayout.EndVertical();
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
        }

        /// <summary>A picture of the mouth as it looks in the game.</summary>
        private Texture2D MouthPreview(CaveMouth m)
        {
            if (mouthPreviews.TryGetValue(m, out Texture2D cached)) return cached;
            // One picture a frame, so that opening the planner does not hang.
            if (mouthPreviewFrame == Time.frameCount) return null;
            mouthPreviewFrame = Time.frameCount;
            Texture2D tex = null;
            if (canvas.Art != null)
            {
                var scratch = FalloutMap.CreateNew("MOUTH.MAP", FalloutGame.Fallout2);
                for (int i = 0; i < MapConstants.SquareCount; i++) scratch.Tiles[0][i] = ((uint)MapConstants.NoTile << 16) | (uint)MapConstants.NoTile;
                foreach (var s in m.Squares)
                {
                    int x = 50 + s.dx, y = 50 + s.dy;
                    if (x < 0 || y < 0 || x >= 100 || y >= 100) continue;
                    scratch.Tiles[0][y * 100 + x] = ((uint)MapConstants.NoTile << 16) | (uint)s.floor;
                    foreach (MapObject o in s.objects) CaveGenerator.Place(scratch, 0, o, o.Tile, x, y);
                }
                tex = MapPreview.Render(scratch, canvas.Art, 240, 180);
            }
            mouthPreviews[m] = tex;
            return tex;
        }

        private void ClearMouthPreviews()
        {
            foreach (Texture2D t in mouthPreviews.Values) if (t != null) Destroy(t);
            mouthPreviews.Clear();
        }
    }
}
