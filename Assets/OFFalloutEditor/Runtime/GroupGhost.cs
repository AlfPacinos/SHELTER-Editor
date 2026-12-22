using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>A see-through picture of a copied group, drawn over the map where it would land.</summary>
    public sealed class GroupGhost
    {
        private const float MostPixels = 2048f;
        private const uint Nothing = 0xFF16181Cu;
        private Texture2D picture;
        private float left, top, right, bottom;

        public Texture2D Picture { get { return picture; } }

        public static GroupGhost Of(GroupClip clip, GameArt art, bool roofs)
        {
            var ghost = new GroupGhost { left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue };
            FalloutMap map = FalloutMap.CreateNew("GHOST.MAP", clip.Version == 19 ? FalloutGame.Fallout1 : FalloutGame.Fallout2);
            foreach (var p in clip.Pieces.Floor) { map.SetTileArtId(0, p.Key, false, (int)(p.Value & 0xFFF), 0, false); ghost.Hold(p.Key, 0f); }
            if (roofs) foreach (var p in clip.Pieces.Roof) { map.SetTileArtId(0, p.Key, true, (int)(p.Value & 0xFFF), 0, false); ghost.Hold(p.Key, -96f); }
            foreach (MapObject o in clip.Objects)
            {
                map.Objects[0].Add(o);
                if ((o.Flags & 5) != 0) continue;
                MapScenePainter.HexCenter(o.Tile, out float x, out float y);
                ghost.Hold(x - 16f, y - 8f, 32f, 16f);
                FrmFrame frame = art == null ? null : art.GetObjectFrame(o.Fid, o.Rotation, o.Frame);
                if (frame == null) continue;
                MapScenePainter.FramePlace(o, frame, frame.OffsetX, frame.OffsetY, out x, out y);
                ghost.Hold(x, y, frame.Width, frame.Height);
            }
            if (ghost.left > ghost.right) return null;
            float zoom = Mathf.Min(1f, MostPixels / Mathf.Max(ghost.right - ghost.left, ghost.bottom - ghost.top));
            int w = Mathf.Max(1, Mathf.CeilToInt((ghost.right - ghost.left) * zoom)), h = Mathf.Max(1, Mathf.CeilToInt((ghost.bottom - ghost.top) * zoom));
            var buffer = new uint[w * h];
            MapScenePainter.Render(buffer, w, h, map, 0, art, zoom, (MapScenePainter.WorldCenterX - ghost.left) * zoom, (MapScenePainter.WorldCenterY - ghost.top) * zoom, out _, out _);
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    uint v = buffer[y * w + x];
                    pixels[(h - 1 - y) * w + x] = v == Nothing ? new Color32(0, 0, 0, 0) : new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
                }
            ghost.right = ghost.left + w / zoom;
            ghost.bottom = ghost.top + h / zoom;
            ghost.picture = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            ghost.picture.SetPixels32(pixels);
            ghost.picture.Apply(false, false);
            return ghost;
        }

        private void Hold(int square, float lift)
        {
            MapScenePainter.SquareTopLeft(square, out float x, out float y);
            Hold(x, y + lift, 80f, 36f);
        }

        private void Hold(float x, float y, float w, float h)
        {
            left = Mathf.Min(left, x); top = Mathf.Min(top, y); right = Mathf.Max(right, x + w); bottom = Mathf.Max(bottom, y + h);
        }

        public void Draw(MapCanvasView canvas, Rect rect, Vector2Int by)
        {
            if (picture == null) return;
            Vector2 a = canvas.WorldToGui(rect, left + by.x, top + by.y), b = canvas.WorldToGui(rect, right + by.x, bottom + by.y);
            GUI.BeginClip(rect);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.6f);
            GUI.DrawTexture(new Rect(a.x - rect.x, a.y - rect.y, b.x - a.x, b.y - a.y), picture, ScaleMode.StretchToFill, true);
            GUI.color = old;
            GUI.EndClip();
        }

        public void Dispose() { if (picture != null) Object.DestroyImmediate(picture); picture = null; }
    }
}
