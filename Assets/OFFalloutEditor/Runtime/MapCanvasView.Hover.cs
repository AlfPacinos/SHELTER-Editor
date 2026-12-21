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
            EnsureHoverTexture();
            GUI.DrawTexture(new Rect(c.x - half.x, c.y - half.y, half.x * 2f, half.y * 2f), hoverTexture, ScaleMode.StretchToFill, true);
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
        }
    }
}
