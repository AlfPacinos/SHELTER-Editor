using System;
using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>
    /// Renders a map elevation into a plain ARGB buffer using real Fallout FRM art when it is available.
    /// </summary>
    public static class MapScenePainter
    {
        public const float WorldCenterX = 4000f;
        public const float WorldCenterY = 575f;

        private struct DrawnObject
        {
            public MapObject Object;
            public FrmFrame Frame;
            public float CenterX;
            public float CenterY;
            public float Depth;
        }

        public static void SquareTopLeft(int squareIndex, out float x, out float y)
        {
            int squareX = 99 - (squareIndex % 100);
            int squareY = squareIndex / 100;
            x = 48f * squareX + 32f * squareY;
            y = -12f * squareX + 24f * squareY;
        }

        public static void HexCenter(int tile, out float x, out float y)
        {
            int hexX = 199 - (tile % 200);
            int hexY = tile / 200;
            int halfX = hexX >> 1;
            float anchorX = 48f * halfX + 32f * (hexX & 1) + 16f * hexY;
            float anchorY = -12f * halfX + 12f * hexY;
            x = anchorX + 16f;
            y = anchorY + 8f;
        }

        public static void Render(uint[] buffer, int width, int height, FalloutMap map, int elevation, GameArt art, float zoom, float viewCenterX, float viewCenterY, out int tileSpriteCount, out int objectSpriteCount, bool showRoofs = true, bool showWalls = true, bool showObjects = true, bool showCritters = true)
        {
            tileSpriteCount = 0;
            objectSpriteCount = 0;
            if (buffer == null || width <= 0 || height <= 0) return;

            uint background = 0xFF16181Cu;
            for (int i = 0; i < buffer.Length; i++) buffer[i] = background;
            if (map == null || !map.HasElevation(elevation)) return;

            uint[] tiles = map.Tiles[elevation];
            if (tiles == null) return;

            bool hasArt = art != null && art.Ready;
            uint[] palette = hasArt ? art.PaletteArgb : null;

            // Floors first, in map storage order. This matches the engine's back-to-front floor pass.
            for (int i = 0; i < tiles.Length && i < MapConstants.SquareCount; i++)
            {
                uint value = tiles[i];
                int floorId = (int)(value & 0x0FFF);
                if (floorId == 0 || floorId == MapConstants.NoTile) continue;
                if ((value & 0x1000u) != 0) continue;

                SquareTopLeft(i, out float worldX, out float worldY);
                FrmFrame frame = hasArt ? art.GetTileFrame(floorId) : null;
                if (frame != null)
                {
                    BlitFrame(buffer, width, height, frame, zoom, viewCenterX, viewCenterY, worldX, worldY, palette);
                    tileSpriteCount++;
                }
                else
                {
                    DrawFallbackTile(buffer, width, height, zoom, viewCenterX, viewCenterY, worldX, worldY, floorId, false);
                }
            }

            // Collect visible objects and sort them by screen depth.
            var drawn = new List<DrawnObject>();
            foreach (MapObject obj in map.Objects[elevation])
            {
                if (obj != null && (obj.ObjectType == ObjectType.Wall ? !showWalls : obj.ObjectType == ObjectType.Critter ? !showCritters : !showObjects)) continue;
                if (obj == null) continue;
                if ((obj.Flags & 0x01) != 0) continue;
                if ((obj.Flags & 0x04) != 0) continue;
                if (obj.Tile < 0 || obj.Tile >= MapConstants.HexCount) continue;

                HexCenter(obj.Tile, out float centerX, out float centerY);
                FrmFrame frame = hasArt ? art.GetObjectFrame(obj.Fid, obj.Rotation, obj.Frame) : null;
                drawn.Add(new DrawnObject { Object = obj, Frame = frame, CenterX = centerX, CenterY = centerY, Depth = centerY });
            }
            drawn.Sort((a, b) => a.Depth.CompareTo(b.Depth));

            foreach (DrawnObject item in drawn)
            {
                MapObject obj = item.Object;
                if (item.Frame != null)
                {
                    FrmFrame frame = item.Frame;
                    float left = item.CenterX + frame.ArtOffsetX + frame.OffsetX + obj.X - frame.Width * 0.5f;
                    float top = item.CenterY + frame.ArtOffsetY + frame.OffsetY + obj.Y - frame.Height + 1f;
                    BlitFrame(buffer, width, height, frame, zoom, viewCenterX, viewCenterY, left, top, palette);
                    objectSpriteCount++;
                }
                else
                {
                    DrawFallbackObject(buffer, width, height, zoom, viewCenterX, viewCenterY, item.CenterX, item.CenterY, obj);
                }
            }

            // Roofs come last, 96 pixels above the floor square, over the objects as in the game.
            if (!showRoofs) return;
            for (int i = 0; i < tiles.Length && i < MapConstants.SquareCount; i++)
            {
                uint value = tiles[i];
                int roofId = (int)((value >> 16) & 0x0FFF);
                if (roofId == 0 || roofId == 1 || roofId == MapConstants.NoTile) continue;
                if (((value >> 16) & 0x1000u) != 0) continue;

                SquareTopLeft(i, out float worldX, out float worldY);
                float roofY = worldY - 96f;
                FrmFrame frame = hasArt ? art.GetTileFrame(roofId) : null;
                if (frame != null)
                {
                    BlitFrame(buffer, width, height, frame, zoom, viewCenterX, viewCenterY, worldX, roofY, palette);
                    tileSpriteCount++;
                }
                else
                {
                    DrawFallbackTile(buffer, width, height, zoom, viewCenterX, viewCenterY, worldX, roofY, roofId, true);
                }
            }
        }

        private static void BlitFrame(uint[] buffer, int width, int height, FrmFrame frame, float zoom, float viewCenterX, float viewCenterY, float worldLeft, float worldTop, uint[] palette)
        {
            if (frame == null || frame.Pixels == null) return;
            float screenLeft = viewCenterX + (worldLeft - WorldCenterX) * zoom;
            float screenTop = viewCenterY + (worldTop - WorldCenterY) * zoom;
            int dstX0 = (int)Math.Floor(screenLeft);
            int dstY0 = (int)Math.Floor(screenTop);
            int dstWidth = Math.Max(1, (int)Math.Ceiling(frame.Width * zoom));
            int dstHeight = Math.Max(1, (int)Math.Ceiling(frame.Height * zoom));

            for (int dy = 0; dy < dstHeight; dy++)
            {
                int screenY = dstY0 + dy;
                if (screenY < 0 || screenY >= height) continue;
                int srcY = (int)Math.Floor(((screenY + 0.5f) - screenTop) / zoom);
                if (srcY < 0 || srcY >= frame.Height) continue;
                int srcRow = srcY * frame.Width;
                int dstRow = screenY * width;

                for (int dx = 0; dx < dstWidth; dx++)
                {
                    int screenX = dstX0 + dx;
                    if (screenX < 0 || screenX >= width) continue;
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

        private static void DrawFallbackTile(uint[] buffer, int width, int height, float zoom, float viewCenterX, float viewCenterY, float worldX, float worldY, int id, bool roof)
        {
            // A simple parallelogram keeps the old synthetic look when art is missing.
            float[] px = new float[] { 46f, 1f, 33f, 78f };
            float[] py = new float[] { 0f, 12f, 35f, 24f };
            float screenLeft = viewCenterX + (worldX - WorldCenterX) * zoom;
            float screenTop = viewCenterY + (worldY - WorldCenterY) * zoom;
            int x0 = (int)Math.Floor(screenLeft);
            int y0 = (int)Math.Floor(screenTop);
            int x1 = x0 + (int)Math.Ceiling(80f * zoom);
            int y1 = y0 + (int)Math.Ceiling(36f * zoom);
            x0 = Math.Max(0, x0); y0 = Math.Max(0, y0);
            x1 = Math.Min(width - 1, x1); y1 = Math.Min(height - 1, y1);
            uint color = roof ? 0xFF404854u : 0xFF505868u;
            // Vary color by id so different tiles remain distinguishable.
            int hue = (id * 37) % 360;
            color = HsvToArgb(hue, roof ? 0.25f : 0.30f, roof ? 0.42f : 0.52f);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float lx = (x + 0.5f - screenLeft) / zoom;
                    float ly = (y + 0.5f - screenTop) / zoom;
                    if (PointInPoly(lx, ly, px, py)) buffer[y * width + x] = color;
                }
            }
        }

        private static void DrawFallbackObject(uint[] buffer, int width, int height, float zoom, float viewCenterX, float viewCenterY, float worldX, float worldY, MapObject obj)
        {
            int screenX = (int)Math.Round(viewCenterX + (worldX - WorldCenterX) * zoom);
            int screenY = (int)Math.Round(viewCenterY + (worldY - WorldCenterY) * zoom);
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
            int radius = Math.Max(2, (int)Math.Round(4f * Math.Max(0.75f, Math.Min(1.8f, zoom))));
            int r2 = radius * radius;
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (dx * dx + dy * dy > r2) continue;
                    int x = screenX + dx;
                    int y = screenY + dy;
                    if (x < 0 || y < 0 || x >= width || y >= height) continue;
                    buffer[y * width + x] = color;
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