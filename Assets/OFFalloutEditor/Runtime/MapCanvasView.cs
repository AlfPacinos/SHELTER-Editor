using System;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Draws a map elevation into a texture. Real Fallout FRM art is used when GameArt is available;
    /// otherwise the canvas falls back to stable colored shapes.
    /// </summary>
    public sealed class MapCanvasView
    {
        public const float WorldCenterX = MapScenePainter.WorldCenterX;
        public const float WorldCenterY = MapScenePainter.WorldCenterY;

        public float Zoom = 1f;
        public Vector2 Pan;
        public bool ShowHex = true;
        public bool ShowGrid = true;

        public GameArt Art;

        private Texture2D texture;
        private Color32[] pixels;
        private uint[] sceneBuffer;
        private int texW, texH;
        private bool dirty = true;
        private bool fitPending = true;
        private float viewCenterX, viewCenterY;
        private int lastVpW, lastVpH;
        private float boundsMinX = 0f, boundsMaxX = 8000f, boundsMinY = -1400f, boundsMaxY = 2600f;

        public int LastSpriteCount { get; private set; }

        public Texture2D Texture { get { return texture; } }
        public bool NeedsRedraw { get { return dirty || fitPending || texture == null; } }

        public void RequestFit()
        {
            fitPending = true;
            dirty = true;
        }

        private void EnsureViewport(int w, int h)
        {
            if (w == lastVpW && h == lastVpH && texW > 0) return;
            lastVpW = w;
            lastVpH = h;
            if (fitPending && w >= 32 && h >= 32) FitInternal(w, h);
        }

        private void FitInternal(int w, int h)
        {
            float contentW = Mathf.Max(1f, boundsMaxX - boundsMinX + 100f);
            float contentH = Mathf.Max(1f, boundsMaxY - boundsMinY + 100f);
            Zoom = Mathf.Clamp(Mathf.Min((w - 28f) / contentW, (h - 28f) / contentH), 0.01f, 3f);
            Pan = Vector2.zero;
            fitPending = false;
            dirty = true;
        }

        public void ComputeBounds(FalloutMap map)
        {
            if (map == null) return;
            bool has = false;
            float minX = 0, maxX = 0, minY = 0, maxY = 0;
            for (int e = 0; e < 3; e++)
            {
                if (!map.HasElevation(e)) continue;
                uint[] tiles = map.Tiles[e];
                if (tiles != null)
                {
                    for (int i = 0; i < tiles.Length && i < MapConstants.SquareCount; i++)
                    {
                        uint v = tiles[i];
                        int floorId = (int)(v & 0x0FFF);
                        int roofId = (int)((v >> 16) & 0x0FFF);
                        if (floorId != 0 && floorId != MapConstants.NoTile)
                        {
                            MapScenePainter.SquareTopLeft(i, out float x, out float y);
                            if (!has) { minX = maxX = x; minY = maxY = y; has = true; }
                            else { if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y; }
                        }
                        if (roofId != 0 && roofId != 1 && roofId != MapConstants.NoTile)
                        {
                            MapScenePainter.SquareTopLeft(i, out float x, out float y);
                            float ry = y - 96f;
                            if (!has) { minX = maxX = x; minY = maxY = ry; has = true; }
                            else { if (x < minX) minX = x; if (x > maxX) maxX = x; if (ry < minY) minY = ry; if (ry > maxY) maxY = ry; }
                        }
                    }
                }
                if (map.Objects != null && e < map.Objects.Length && map.Objects[e] != null)
                {
                    foreach (MapObject obj in map.Objects[e])
                    {
                        if (obj == null || obj.Tile < 0 || obj.Tile >= MapConstants.HexCount) continue;
                        MapScenePainter.HexCenter(obj.Tile, out float cx, out float cy);
                        if (!has) { minX = maxX = cx; minY = maxY = cy; has = true; }
                        else { if (cx < minX) minX = cx; if (cx > maxX) maxX = cx; if (cy < minY) minY = cy; if (cy > maxY) maxY = cy; }
                    }
                }
            }
            if (map.EnteringTile >= 0 && map.EnteringTile < MapConstants.HexCount)
            {
                MapScenePainter.HexCenter(map.EnteringTile, out float ex, out float ey);
                if (!has) { minX = maxX = ex; minY = maxY = ey; has = true; }
                else { if (ex < minX) minX = ex; if (ex > maxX) maxX = ex; if (ey < minY) minY = ey; if (ey > maxY) maxY = ey; }
            }
            if (has)
            {
                boundsMinX = minX;
                boundsMaxX = maxX;
                boundsMinY = minY;
                boundsMaxY = maxY;
            }
        }

        private void EnsureRect(Rect rect)
        {
            EnsureViewport(Mathf.Clamp(Mathf.RoundToInt(rect.width), 64, 1800), Mathf.Clamp(Mathf.RoundToInt(rect.height), 64, 1200));
        }

        public void ZoomAt(Rect rect, Vector2 guiMouse, float newZoom)
        {
            EnsureRect(rect);
            float sx = texW / Mathf.Max(1f, rect.width);
            float sy = texH / Mathf.Max(1f, rect.height);
            float px = (guiMouse.x - rect.x) * sx;
            float py = (guiMouse.y - rect.y) * sy;
            float wx = (px - (texW * 0.5f + Pan.x)) / Zoom + WorldCenterX;
            float wy = (py - (texH * 0.5f + Pan.y)) / Zoom + WorldCenterY;
            Zoom = Mathf.Clamp(newZoom, 0.01f, 4f);
            float ncx = px - (wx - WorldCenterX) * Zoom;
            float ncy = py - (wy - WorldCenterY) * Zoom;
            Pan = new Vector2(ncx - texW * 0.5f, ncy - texH * 0.5f);
            dirty = true;
        }

        public void PanByGui(Rect rect, Vector2 deltaGui)
        {
            EnsureRect(rect);
            Pan += new Vector2(deltaGui.x * texW / Mathf.Max(1f, rect.width), deltaGui.y * texH / Mathf.Max(1f, rect.height));
            dirty = true;
        }

        public bool ScreenToSquare(Rect rect, Vector2 guiPoint, out int x, out int y)
        {
            Vector2 world = GuiToWorld(rect, guiPoint);
            float lx = world.x;
            float ly = world.y - 12f;
            float sqX = (24f * lx - 32f * ly) / 1536f;
            float sqY = (12f * lx + 48f * ly) / 1536f;
            int engineX = Mathf.FloorToInt(sqX);
            int engineY = Mathf.FloorToInt(sqY);
            if (engineX < 0 || engineX > 99 || engineY < 0 || engineY > 99) { x = 0; y = 0; return false; }
            x = 99 - engineX;
            y = engineY;
            return true;
        }

        public bool ScreenToHex(Rect rect, Vector2 guiPoint, out int tile, out int hx, out int hy)
        {
            Vector2 world = GuiToWorld(rect, guiPoint);
            int bestTile = -1;
            float bestDistance = float.MaxValue;
            int bestHx = -1, bestHy = -1;
            for (int candidateHy = 0; candidateHy < MapConstants.HexHeight; candidateHy++)
            {
                for (int candidateHx = 0; candidateHx < MapConstants.HexWidth; candidateHx++)
                {
                    MapScenePainter.HexCenter(candidateHy * MapConstants.HexWidth + (MapConstants.HexWidth - 1 - candidateHx), out float cx, out float cy);
                    float dx = world.x - cx;
                    float dy = world.y - cy;
                    float distance = dx * dx + dy * dy;
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        bestHx = candidateHx;
                        bestHy = candidateHy;
                        bestTile = candidateHy * MapConstants.HexWidth + (MapConstants.HexWidth - 1 - candidateHx);
                    }
                }
            }
            float threshold = Mathf.Max(50f, 28f / Mathf.Max(0.01f, Zoom));
            if (bestDistance > threshold * threshold) { tile = -1; hx = -1; hy = -1; return false; }
            tile = bestTile;
            hx = bestHx;
            hy = bestHy;
            return true;
        }

        private Vector2 GuiToWorld(Rect rect, Vector2 guiPoint)
        {
            EnsureRect(rect);
            float px = (guiPoint.x - rect.x) * texW / Mathf.Max(1f, rect.width);
            float py = (guiPoint.y - rect.y) * texH / Mathf.Max(1f, rect.height);
            float wx = (px - (texW * 0.5f + Pan.x)) / Zoom + WorldCenterX;
            float wy = (py - (texH * 0.5f + Pan.y)) / Zoom + WorldCenterY;
            return new Vector2(wx, wy);
        }

        public void Redraw(Rect rect, FalloutMap map, int elevation, int hoverTile, MapObject selected, bool mapIsActive)
        {
            int w = Mathf.Clamp(Mathf.RoundToInt(rect.width), 64, 1800);
            int h = Mathf.Clamp(Mathf.RoundToInt(rect.height), 64, 1200);
            if (texture == null || texW != w || texH != h)
            {
                texW = w;
                texH = h;
                if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
                texture = new Texture2D(texW, texH, TextureFormat.RGBA32, false);
                texture.hideFlags = HideFlags.HideAndDontSave;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Bilinear;
                pixels = new Color32[texW * texH];
                sceneBuffer = new uint[texW * texH];
            }
            if (fitPending && map != null) ComputeBounds(map);
            EnsureViewport(texW, texH);
            if (fitPending)
            {
                if (texW < 32 || texH < 32)
                {
                    Color32 blank = new Color32(22, 24, 28, 255);
                    for (int i = 0; i < pixels.Length; i++) pixels[i] = blank;
                    Apply();
                    dirty = true;
                    return;
                }
                FitInternal(texW, texH);
            }

            viewCenterX = texW * 0.5f + Pan.x;
            viewCenterY = texH * 0.5f + Pan.y;

            int tileSprites, objectSprites;
            MapScenePainter.Render(sceneBuffer, texW, texH, map, elevation, Art, Zoom, viewCenterX, viewCenterY, out tileSprites, out objectSprites);
            LastSpriteCount = tileSprites + objectSprites;

            for (int y = 0; y < texH; y++)
            {
                int srcRow = y * texW;
                int dstRow = (texH - 1 - y) * texW;
                for (int x = 0; x < texW; x++)
                {
                    uint value = sceneBuffer[srcRow + x];
                    pixels[dstRow + x] = new Color32((byte)((value >> 16) & 0xFF), (byte)((value >> 8) & 0xFF), (byte)(value & 0xFF), 255);
                }
            }

            bool hasElevation = map != null && map.HasElevation(elevation);

            // Optional hex center dots.
            if (ShowHex && Zoom >= 1.0f && hasElevation)
            {
                Color32 dot = new Color32(120, 126, 138, 255);
                for (int hexY = 0; hexY < MapConstants.HexHeight; hexY += 1)
                {
                    for (int hexX = 0; hexX < MapConstants.HexWidth; hexX += 1)
                    {
                        if (((hexX + hexY) & 1) != 0) continue;
                        int tile = hexY * MapConstants.HexWidth + (MapConstants.HexWidth - 1 - hexX);
                        MapScenePainter.HexCenter(tile, out float worldX, out float worldY);
                        int px = Mathf.RoundToInt(viewCenterX + (worldX - WorldCenterX) * Zoom);
                        int py = Mathf.RoundToInt(viewCenterY + (worldY - WorldCenterY) * Zoom);
                        if (px >= 1 && py >= 1 && px < texW - 1 && py < texH - 1) SetPixel(px, py, dot);
                    }
                }
            }

            // Optional tile grid.
            if (ShowGrid && Zoom >= 0.25f && hasElevation)
            {
                Color32 grid = new Color32(63, 68, 78, 255);
                for (int squareIndex = 0; squareIndex < MapConstants.SquareCount; squareIndex++)
                {
                    MapScenePainter.SquareTopLeft(squareIndex, out float worldX, out float worldY);
                    float screenX = viewCenterX + (worldX - WorldCenterX) * Zoom;
                    float screenY = viewCenterY + (worldY - WorldCenterY) * Zoom;
                    if (screenX + 82f * Zoom < 0f || screenX > texW || screenY + 38f * Zoom < 0f || screenY > texH) continue;
                    // Logical tile corners relative to the square's top-left origin.
                    float[] localX = new float[] { 46f, 1f, 33f, 78f };
                    float[] localY = new float[] { 0f, 12f, 35f, 24f };
                    Vector2[] corners = new Vector2[4];
                    for (int i = 0; i < 4; i++)
                    {
                        corners[i] = new Vector2(screenX + localX[i] * Zoom, screenY + localY[i] * Zoom);
                    }
                    DrawLine(corners[0].x, corners[0].y, corners[1].x, corners[1].y, grid);
                    DrawLine(corners[1].x, corners[1].y, corners[2].x, corners[2].y, grid);
                    DrawLine(corners[2].x, corners[2].y, corners[3].x, corners[3].y, grid);
                    DrawLine(corners[3].x, corners[3].y, corners[0].x, corners[0].y, grid);
                }
            }

            // Hovered hex.
            if (mapIsActive && hoverTile >= 0 && hoverTile < MapConstants.HexCount)
            {
                Color32 hc = new Color32(245, 245, 245, 255);
                DrawHexOutline(hoverTile, hc, 1.08f);
            }

            // Entrance marker.
            if (map != null && map.EnteringTile >= 0 && map.EnteringTile < MapConstants.HexCount && map.EnteringElevation == elevation)
            {
                DrawEntranceMarker(map.EnteringTile);
            }

            // Selected object.
            if (selected != null && selected.Elevation == elevation && selected.Tile >= 0)
            {
                DrawHexOutline(selected.Tile, new Color32(255, 235, 120, 255), 1.25f);
            }

            Apply();
        }

        private void Apply()
        {
            if (texture == null) return;
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            dirty = false;
        }

        private void DrawHexOutline(int tile, Color32 color, float scale)
        {
            MapScenePainter.HexCenter(tile, out float worldX, out float worldY);
            float cx = viewCenterX + (worldX - WorldCenterX) * Zoom;
            float cy = viewCenterY + (worldY - WorldCenterY) * Zoom;
            float hw = Mathf.Max(6f, 16f * Zoom * scale);
            float hh = Mathf.Max(4f, 10f * Zoom * scale);
            DrawLine(cx, cy - hh, cx - hw, cy, color);
            DrawLine(cx - hw, cy, cx, cy + hh, color);
            DrawLine(cx, cy + hh, cx + hw, cy, color);
            DrawLine(cx + hw, cy, cx, cy - hh, color);
        }

        private void DrawEntranceMarker(int tile)
        {
            MapScenePainter.HexCenter(tile, out float worldX, out float worldY);
            float cx = viewCenterX + (worldX - WorldCenterX) * Zoom;
            float cy = viewCenterY + (worldY - WorldCenterY) * Zoom;
            float hw = Mathf.Max(6f, 15f * Zoom);
            float hh = Mathf.Max(4f, 9f * Zoom);
            Color32 dark = new Color32(8, 25, 16, 255);
            Color32 green = new Color32(60, 230, 120, 255);
            DrawLine(cx, cy - hh, cx - hw, cy, dark);
            DrawLine(cx, cy - hh, cx + hw, cy, dark);
            DrawLine(cx - hw, cy, cx, cy + hh, dark);
            DrawLine(cx + hw, cy, cx, cy + hh, dark);
            DrawLine(cx, cy - hh, cx + hw, cy, green);
            DrawLine(cx + hw, cy, cx, cy + hh, green);
            int radius = Mathf.Max(2, Mathf.RoundToInt(3f * Mathf.Clamp(Zoom, 0.8f, 2f)));
            DrawDisc(Mathf.RoundToInt(cx), Mathf.RoundToInt(cy), radius, green);
        }

        private void DrawLine(float x0, float y0, float x1, float y1, Color32 color)
        {
            int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)));
            if (steps <= 0) return;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                SetPixel(Mathf.RoundToInt(x0 + (x1 - x0) * t), Mathf.RoundToInt(y0 + (y1 - y0) * t), color);
            }
        }

        private void DrawDisc(int cx, int cy, int radius, Color32 color)
        {
            int r2 = radius * radius;
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (dx * dx + dy * dy <= r2) SetPixel(cx + dx, cy + dy, color);
                }
            }
        }

        private void SetPixel(int x, int y, Color32 color)
        {
            if (x < 0 || y < 0 || x >= texW || y >= texH) return;
            pixels[(texH - 1 - y) * texW + x] = color;
        }

        public void Dispose()
        {
            if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
            texture = null;
            pixels = null;
            sceneBuffer = null;
        }
    }
}