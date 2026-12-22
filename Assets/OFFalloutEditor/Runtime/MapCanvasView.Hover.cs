using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Hover outline drawn as a GUI overlay, so moving the mouse never re-renders the map.</summary>
    public sealed partial class MapCanvasView
    {
        private const int HoverTexW = 96, HoverTexH = 60;
        private Texture2D hoverTexture;

        /// <summary>GUI position and half size of a hex outline, based on the last Redraw.</summary>
        public bool HexToGui(Rect rect, int tile, out Vector2 center, out Vector2 halfSize)
        {
            center = halfSize = Vector2.zero;
            if (texture == null || tile < 0 || tile >= MapConstants.HexCount || IsDummyRect(rect)) return false;
            MapScenePainter.HexCenter(tile, out float worldX, out float worldY);
            float sx = rect.width / texW, sy = rect.height / texH;
            center = new Vector2(rect.x + (viewCenterX + (worldX - WorldCenterX) * Zoom) * sx,
                                 rect.y + (viewCenterY + (worldY - WorldCenterY) * Zoom) * sy);
            halfSize = new Vector2(Mathf.Max(6f, 16f * Zoom * 1.08f) * sx, Mathf.Max(4f, 10f * Zoom * 1.08f) * sy);
            return rect.Contains(center);
        }

        /// <summary>Draws the hover outline on top of the canvas texture. Call after GUI.DrawTexture, in Repaint.</summary>
        public void DrawHoverOverlay(Rect rect, int tile)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            Vector2 c, half;
            if (!HexToGui(rect, tile, out c, out half)) return;
            // The game's own hex cursor (art\intrface\msef000.frm), centred on the hex; a drawn outline without game art.
            if (GameHexCursor(out FrmFrame frame, out Texture2D tex))
            {
                MapScenePainter.HexCenter(tile, out float wx, out float wy);
                Vector2 a = WorldToGui(rect, wx - frame.Width * 0.5f, wy - frame.Height * 0.5f), b = WorldToGui(rect, wx + frame.Width * 0.5f, wy + frame.Height * 0.5f);
                GUI.BeginClip(rect);
                GUI.DrawTexture(new Rect(a.x - rect.x, a.y - rect.y, b.x - a.x, b.y - a.y), tex, ScaleMode.StretchToFill, true);
                GUI.EndClip();
                return;
            }
            EnsureHoverTexture();
            GUI.DrawTexture(new Rect(c.x - half.x, c.y - half.y, half.x * 2f, half.y * 2f), hoverTexture, ScaleMode.StretchToFill, true);
        }

        private GameArt hexCursorArt;
        private FrmFrame hexCursorFrame;
        private Texture2D hexCursorTexture;

        private bool GameHexCursor(out FrmFrame frame, out Texture2D tex)
        {
            if (Art != hexCursorArt)
            {
                if (hexCursorTexture != null) Object.DestroyImmediate(hexCursorTexture);
                hexCursorArt = Art;
                hexCursorFrame = Art?.GetFrame("art/intrface/msef000.frm", 0, 0);
                hexCursorTexture = hexCursorFrame != null && Art.PaletteArgb != null ? SpriteThumbnails.FromFrame(hexCursorFrame, Art.PaletteArgb) : null;
                if (hexCursorTexture != null) hexCursorTexture.filterMode = FilterMode.Point;
            }
            frame = hexCursorFrame;
            tex = hexCursorTexture;
            return frame != null && tex != null;
        }

        /// <summary>GUI position of a world point, based on the last Redraw.</summary>
        public Vector2 WorldToGui(Rect rect, float worldX, float worldY)
        {
            float sx = rect.width / Mathf.Max(1, texW), sy = rect.height / Mathf.Max(1, texH);
            return new Vector2(rect.x + (viewCenterX + (worldX - WorldCenterX) * Zoom) * sx,
                               rect.y + (viewCenterY + (worldY - WorldCenterY) * Zoom) * sy);
        }

        /// <summary>Draws a see-through sprite where an object would stand on a hex. Call in Repaint.</summary>
        public void DrawGhost(Rect rect, int tile, FrmFrame frame, Texture2D sprite, Color tint)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            if (texture == null || frame == null || sprite == null || tile < 0 || tile >= MapConstants.HexCount || IsDummyRect(rect)) return;
            MapScenePainter.HexCenter(tile, out float cx, out float cy);
            float left = cx + frame.ArtOffsetX + frame.OffsetX - frame.Width * 0.5f;
            float top = cy + frame.ArtOffsetY + frame.OffsetY - frame.Height + 1f;
            Vector2 a = WorldToGui(rect, left, top), b = WorldToGui(rect, left + frame.Width, top + frame.Height);
            GUI.BeginClip(rect);
            Color old = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(new Rect(a.x - rect.x, a.y - rect.y, b.x - a.x, b.y - a.y), sprite, ScaleMode.StretchToFill, true);
            GUI.color = old;
            GUI.EndClip();
        }

        /// <summary>Draws hex outlines in a color, for example the blocking hexes a wall will add.</summary>
        public void DrawHexMarks(Rect rect, IEnumerable<int> tiles, Color tint)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint || tiles == null) return;
            EnsureHoverTexture();
            Color old = GUI.color;
            GUI.color = tint;
            foreach (int tile in tiles)
            {
                if (!HexToGui(rect, tile, out Vector2 c, out Vector2 half)) continue;
                GUI.DrawTexture(new Rect(c.x - half.x, c.y - half.y, half.x * 2f, half.y * 2f), hoverTexture, ScaleMode.StretchToFill, true);
            }
            GUI.color = old;
        }

        /// <summary>Writes 1, 2, 3... on the hexes, in their order.</summary>
        public void DrawHexNumbers(Rect rect, IList<int> tiles, GUIStyle style)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            for (int i = 0; i < tiles.Count; i++)
                if (HexToGui(rect, tiles[i], out Vector2 c, out _)) GUI.Label(new Rect(c.x - 6f, c.y - 10f, 30f, 20f), (i + 1).ToString(), style);
        }

        private void EnsureHoverTexture()
        {
            if (hoverTexture != null) return;
            hoverTexture = new Texture2D(HoverTexW, HoverTexH, TextureFormat.RGBA32, false);
            hoverTexture.hideFlags = HideFlags.HideAndDontSave;
            hoverTexture.filterMode = FilterMode.Bilinear;
            hoverTexture.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[HoverTexW * HoverTexH];
            float hw = HoverTexW * 0.5f - 2f, hh = HoverTexH * 0.5f - 2f;
            for (int y = 0; y < HoverTexH; y++)
            {
                for (int x = 0; x < HoverTexW; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - HoverTexW * 0.5f) / hw;
                    float dy = Mathf.Abs(y + 0.5f - HoverTexH * 0.5f) / hh;
                    float edge = Mathf.Abs(dx + dy - 1f) * Mathf.Min(hw, hh);
                    byte alpha = (byte)(Mathf.Clamp01(1.6f - edge) * 255f);
                    px[y * HoverTexW + x] = new Color32(245, 245, 245, alpha);
                }
            }
            hoverTexture.SetPixels32(px);
            hoverTexture.Apply(false, true);
        }

        private void DisposeHover()
        {
            if (hoverTexture != null) Object.DestroyImmediate(hoverTexture);
            hoverTexture = null;
            if (hexCursorTexture != null) Object.DestroyImmediate(hexCursorTexture);
            hexCursorTexture = null;
            hexCursorArt = null;
        }
    }
}
