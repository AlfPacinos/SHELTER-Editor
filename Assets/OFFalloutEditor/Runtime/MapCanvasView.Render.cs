using System;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class MapCanvasView
    {
        public void Redraw(Rect rect, FalloutMap map, int elevation, int hoverTile, MapObject selected, bool mapIsActive)
        {
            RedrawCalls++;
            // IMGUI Layout passes give a 1 x 1 dummy rect. Keep the real texture size, or clicks map to the wrong hex.
            // Skipped passes keep the redraw waiting, so a change made during a click is not lost.
            if (IsDummyRect(rect)) { dirty = true; return; }
            int w = Mathf.Clamp(Mathf.RoundToInt(rect.width * PixelScale), 64, 2560);
            int h = Mathf.Clamp(Mathf.RoundToInt(rect.height * PixelScale), 64, 1440);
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
            if (fitPending && map != null) ComputeBounds(map, elevation);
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

            RedrawsDone++;
            int tileSprites, objectSprites;
            MapScenePainter.Render(sceneBuffer, texW, texH, map, elevation, Art, Zoom, viewCenterX, viewCenterY, out tileSprites, out objectSprites, ShowRoofs, ShowWalls, ShowObjects, ShowCritters, scene);
            LastSpriteCount = tileSprites + objectSprites;
            idleSceneNew = true;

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
                Color32 grid = new Color32(150, 158, 172, (byte)Mathf.RoundToInt(Mathf.Clamp01(GridOpacity) * 255f));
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

            // Optional hex grid: the 32 x 16 hexes the game uses for movement and objects.
            if (ShowHexGrid && Zoom >= 0.3f && hasElevation)
            {
                Color32 hexColor = new Color32(120, 190, 150, (byte)Mathf.RoundToInt(Mathf.Clamp01(HexGridOpacity) * 255f));
                float[] vx = { 0f, 16f, 16f, 0f, -16f, -16f }, vy = { -8f, -4f, 4f, 8f, 4f, -4f };
                for (int hex = 0; hex < MapConstants.HexCount; hex++)
                {
                    MapScenePainter.HexCenter(hex, out float hxw, out float hyw);
                    float cx = viewCenterX + (hxw - WorldCenterX) * Zoom, cy = viewCenterY + (hyw - WorldCenterY) * Zoom;
                    if (cx < -20f || cy < -12f || cx > texW + 20f || cy > texH + 12f) continue;
                    for (int i = 0; i < 3; i++)
                        DrawLine(cx + vx[i] * Zoom, cy + vy[i] * Zoom, cx + vx[i + 1] * Zoom, cy + vy[i + 1] * Zoom, hexColor);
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
            int i = (texH - 1 - y) * texW + x;
            // The top byte of the picture keeps how much of the map shows through here, for the moving critters.
            ref uint under = ref sceneBuffer[y * texW + x];
            under = (under & 0xFFFFFFu) | (under >> 24) * (255u - color.a) / 255u << 24;
            // See-through colours (the grid) are mixed with what is already drawn.
            pixels[i] = color.a == 255 ? color : (Color32)Color.Lerp(pixels[i], color, color.a / 255f);
            if (color.a != 255) pixels[i].a = 255;
        }

        public void Dispose()
        {
            if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
            texture = null;
            pixels = null;
            sceneBuffer = null;
            DisposeHover();
            DisposeIdle();
        }
    }
}
