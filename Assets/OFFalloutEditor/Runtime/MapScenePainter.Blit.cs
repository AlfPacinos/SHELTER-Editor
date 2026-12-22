using System;
using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Puts the sprites of a scene into a buffer that holds the whole view or a box of it.</summary>
    public static partial class MapScenePainter
    {
        /// <summary>A buffer that starts at X, Y of the view. Sprites are placed in the view, so a box gets the pixels of the full picture.</summary>
        internal struct Part
        {
            public uint[] Buffer;
            public int X, Y, Width, Height;
            public float Zoom, ViewCenterX, ViewCenterY;
            public uint[] Palette;
        }

        private const uint Background = 0xFF16181Cu;

        internal static void Paint(Part part, List<MapScene.Sprite> sprites, Dictionary<MapObject, ScenePose> poses)
        {
            int size = part.Width * part.Height;
            for (int i = 0; i < size; i++) part.Buffer[i] = Background;
            bool posed = poses != null && poses.Count > 0;
            for (int i = 0; i < sprites.Count; i++)
            {
                MapScene.Sprite s = sprites[i];
                if (posed && s.Stands && poses.TryGetValue(s.Object, out ScenePose pose))
                {
                    if (pose.Frame != null) BlitFrame(part, pose.Frame, pose.Left, pose.Top);
                }
                else if (s.Frame != null) BlitFrame(part, s.Frame, s.Left, s.Top);
                else if (s.Object != null) DrawFallbackObject(part, s.Left, s.Top, s.Object);
                else DrawFallbackTile(part, s.Left, s.Top, s.TileId, s.Roof);
            }
        }

        private static void BlitFrame(Part part, FrmFrame frame, float worldLeft, float worldTop)
        {
            float zoom = part.Zoom;
            float screenLeft = part.ViewCenterX + (worldLeft - WorldCenterX) * zoom;
            float screenTop = part.ViewCenterY + (worldTop - WorldCenterY) * zoom;
            int x0 = (int)Math.Floor(screenLeft), y0 = (int)Math.Floor(screenTop);
            int x1 = Math.Min(part.X + part.Width, (int)Math.Ceiling(screenLeft + Math.Max(1f, frame.Width * zoom)));
            int y1 = Math.Min(part.Y + part.Height, (int)Math.Ceiling(screenTop + Math.Max(1f, frame.Height * zoom)));
            x0 = Math.Max(part.X, x0);
            y0 = Math.Max(part.Y, y0);
            if (x0 >= x1 || y0 >= y1 || frame.Pixels == null) return;
            uint[] buffer = part.Buffer, palette = part.Palette;

            for (int screenY = y0; screenY < y1; screenY++)
            {
                int srcY = (int)Math.Floor(((screenY + 0.5f) - screenTop) / zoom);
                if (srcY < 0 || srcY >= frame.Height) continue;
                int srcRow = srcY * frame.Width;
                int dstRow = (screenY - part.Y) * part.Width - part.X;

                for (int screenX = x0; screenX < x1; screenX++)
                {
                    int srcX = (int)Math.Floor(((screenX + 0.5f) - screenLeft) / zoom);
                    if (srcX < 0 || srcX >= frame.Width) continue;
                    byte index = frame.Pixels[srcRow + srcX];
                    if (index == 0) continue;
                    uint color = (palette != null && index < palette.Length) ? palette[index] : 0;
                    if (color == 0) continue;
                    buffer[dstRow + screenX] = color;
                }
            }
        }

        private static void DrawFallbackTile(Part part, float worldX, float worldY, int id, bool roof)
        {
            // A simple parallelogram keeps the old synthetic look when art is missing.
            float[] px = new float[] { 46f, 1f, 33f, 78f };
            float[] py = new float[] { 0f, 12f, 35f, 24f };
            float screenLeft = part.ViewCenterX + (worldX - WorldCenterX) * part.Zoom;
            float screenTop = part.ViewCenterY + (worldY - WorldCenterY) * part.Zoom;
            int x0 = (int)Math.Floor(screenLeft);
            int y0 = (int)Math.Floor(screenTop);
            int x1 = x0 + (int)Math.Ceiling(80f * part.Zoom);
            int y1 = y0 + (int)Math.Ceiling(36f * part.Zoom);
            x0 = Math.Max(part.X, x0); y0 = Math.Max(part.Y, y0);
            x1 = Math.Min(part.X + part.Width - 1, x1); y1 = Math.Min(part.Y + part.Height - 1, y1);
            uint color = roof ? 0xFF404854u : 0xFF505868u;
            // Vary color by id so different tiles remain distinguishable.
            int hue = (id * 37) % 360;
            color = HsvToArgb(hue, roof ? 0.25f : 0.30f, roof ? 0.42f : 0.52f);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float lx = (x + 0.5f - screenLeft) / part.Zoom;
                    float ly = (y + 0.5f - screenTop) / part.Zoom;
                    if (PointInPoly(lx, ly, px, py)) part.Buffer[(y - part.Y) * part.Width + x - part.X] = color;
                }
            }
        }

        private static void DrawFallbackObject(Part part, float worldX, float worldY, MapObject obj)
        {
            int screenX = (int)Math.Round(part.ViewCenterX + (worldX - WorldCenterX) * part.Zoom);
            int screenY = (int)Math.Round(part.ViewCenterY + (worldY - WorldCenterY) * part.Zoom);
            uint color;
            switch (obj.ObjectType)
            {
                case ObjectType.Critter: color = 0xFFFFD03Eu; break;
                case ObjectType.Scenery: color = 0xFF4EBEF5u; break;
                case ObjectType.Item: color = 0xFF66E076u; break;
                case ObjectType.Wall: color = 0xFFBCC0CCu; break;
                case ObjectType.Misc: color = 0xFFE674E1u; break;
                default: color = 0xFFF08C46u; break;
            }
            int radius = Math.Max(2, (int)Math.Round(4f * Math.Max(0.75f, Math.Min(1.8f, part.Zoom))));
            int r2 = radius * radius;
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (dx * dx + dy * dy > r2) continue;
                    int x = screenX + dx;
                    int y = screenY + dy;
                    if (x < part.X || y < part.Y || x >= part.X + part.Width || y >= part.Y + part.Height) continue;
                    part.Buffer[(y - part.Y) * part.Width + x - part.X] = color;
                }
            }
        }

        private static bool PointInPoly(float x, float y, float[] polyX, float[] polyY)
        {
            bool inside = false;
            int j = polyX.Length - 1;
            for (int i = 0; i < polyX.Length; i++)
            {
                bool cond = ((polyY[i] > y) != (polyY[j] > y)) &&
                    (x < (polyX[j] - polyX[i]) * (y - polyY[i]) / (polyY[j] - polyY[i]) + polyX[i]);
                if (cond) inside = !inside;
                j = i;
            }
            return inside;
        }

        private static uint HsvToArgb(int hue, float saturation, float value)
        {
            float h = hue / 60f;
            int i = (int)Math.Floor(h);
            float f = h - i;
            float p = value * (1f - saturation);
            float q = value * (1f - saturation * f);
            float t = value * (1f - saturation * (1f - f));
            float r, g, b;
            switch (i % 6)
            {
                case 0: r = value; g = t; b = p; break;
                case 1: r = q; g = value; b = p; break;
                case 2: r = p; g = value; b = t; break;
                case 3: r = p; g = q; b = value; break;
                case 4: r = t; g = p; b = value; break;
                default: r = value; g = p; b = q; break;
            }
            return 0xFF000000u | ((uint)(r * 255f) << 16) | ((uint)(g * 255f) << 8) | (uint)(b * 255f);
        }
    }
}
