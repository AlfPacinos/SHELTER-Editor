using System;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Draws a map elevation into a texture. Real Fallout FRM art is used when GameArt is available;
    /// otherwise the canvas falls back to stable colored shapes.
    /// </summary>
    public sealed partial class MapCanvasView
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

        private static bool IsDummyRect(Rect rect)
        {
            return rect.width < 32f || rect.height < 32f;
        }

        private void EnsureRect(Rect rect)
        {
            if (IsDummyRect(rect)) return;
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

    }
}
