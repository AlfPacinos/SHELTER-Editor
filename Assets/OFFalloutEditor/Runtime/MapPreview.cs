using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>A small picture of a whole map (floor, objects and roofs of one elevation), for browsing maps.</summary>
    public static class MapPreview
    {
        public static Texture2D Render(FalloutMap map, GameArt art, int width, int height)
        {
            if (map == null) return null;
            int e = map.HasElevation(map.EnteringElevation) ? map.EnteringElevation : map.PresentElevations().FirstOrDefaultSafe();
            if (!map.HasElevation(e)) return null;
            // Frame the squares that have a floor tile.
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int s = 0; s < MapConstants.SquareCount; s++)
            {
                uint v = map.Tiles[e][s];
                if ((v & 0x0FFF) <= 1 && ((v >> 16) & 0x0FFF) <= 1) continue;
                MapScenePainter.SquareTopLeft(s, out float x, out float y);
                minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y); maxX = Mathf.Max(maxX, x + 80f); maxY = Mathf.Max(maxY, y + 36f);
            }
            if (minX > maxX) { minX = MapScenePainter.WorldCenterX - 2000f; maxX = MapScenePainter.WorldCenterX + 2000f; minY = MapScenePainter.WorldCenterY - 1200f; maxY = MapScenePainter.WorldCenterY + 1200f; }
            return RenderArea(map, e, art, Rect.MinMaxRect(minX, minY, maxX, maxY), width, height);
        }

        /// <summary>A part of one elevation, given in world pixels, as large as it fits.</summary>
        public static Texture2D RenderArea(FalloutMap map, int e, GameArt art, Rect area, int width, int height)
        {
            if (map == null || !map.HasElevation(e) || width < 1 || height < 1) return null;
            float zoom = Mathf.Min(width / area.width, height / area.height);
            var buf = new uint[width * height];
            MapScenePainter.Render(buf, width, height, map, e, art, zoom,
                width / 2f - (area.center.x - MapScenePainter.WorldCenterX) * zoom,
                height / 2f - (area.center.y - MapScenePainter.WorldCenterY) * zoom, out _, out _);
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
            var px = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    uint v = buf[y * width + x];
                    px[(height - 1 - y) * width + x] = new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private static int FirstOrDefaultSafe(this System.Collections.Generic.IEnumerable<int> list)
        {
            foreach (int i in list) return i;
            return 0;
        }
    }
}
