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
        /// <summary>Screen pixels for one unit of the interface: the map picture has the full resolution of the screen.</summary>
        public float PixelScale = 1f;
        public Vector2 Pan;
        public bool ShowHex = true;
        public bool ShowGrid = true;
        /// <summary>How strongly the tile grid is drawn, 0 (hidden) to 1.</summary>
        public float GridOpacity = 0.1f;
        /// <summary>The same for the hex grid.</summary>
        public float HexGridOpacity = 0.1f;
        public bool ShowRoofs = true;
        public bool ShowWalls = true;
        /// <summary>Items, scenery and other objects that are not walls or critters.</summary>
        public bool ShowObjects = true;
        public bool ShowCritters = true;
        public bool ShowHexGrid = true;
        /// <summary>Redraw calls and finished redraws, for the GUI test.</summary>
        public int RedrawCalls, RedrawsDone;
        public bool ShowScrollBlockers, ShowWallBlockers, ShowLights, ShowExitGrids;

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

        public float BoundsMinX { get { return boundsMinX; } }
        public float BoundsMaxX { get { return boundsMaxX; } }
        public float BoundsMinY { get { return boundsMinY; } }
        public float BoundsMaxY { get { return boundsMaxY; } }

        public Texture2D Texture { get { return texture; } }
        public bool NeedsRedraw { get { return dirty || fitPending || texture == null; } }

        public void PanToCenter(float wx, float wy, Rect canvasRect)
        {
            EnsureRect(canvasRect);
            Pan = new Vector2(texW * 0.5f - (wx - WorldCenterX) * Zoom, texH * 0.5f - (wy - WorldCenterY) * Zoom);
            dirty = true;
        }

        public Vector2 GuiToWorld(Rect canvasRect, float gx, float gy)
        {
            EnsureRect(canvasRect);
            float px = (gx - canvasRect.x) * texW / Mathf.Max(1f, canvasRect.width);
            float py = (gy - canvasRect.y) * texH / Mathf.Max(1f, canvasRect.height);
            float wx = (px - (texW * 0.5f + Pan.x)) / Zoom + WorldCenterX;
            float wy = (py - (texH * 0.5f + Pan.y)) / Zoom + WorldCenterY;
            return new Vector2(wx, wy);
        }

        /// <summary>Puts a hex in the middle of the view at the current zoom.</summary>
        public void CenterOnHex(int tile)
        {
            MapScenePainter.HexCenter(tile, out float x, out float y);
            Zoom = Mathf.Max(Zoom, 0.5f);
            Pan = new Vector2(-(x - WorldCenterX) * Zoom, -(y - WorldCenterY) * Zoom);
            fitPending = false;
            dirty = true;
        }

        /// <summary>The next event draws the map again.</summary>
        public void Touch() { dirty = true; }

        /// <summary>The zoom and place set now stay, also when a fit was asked for before.</summary>
        public void KeepView()
        {
            fitPending = false;
            dirty = true;
        }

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
            // Center the content, not the middle of the 200 x 200 world.
            float midX = (boundsMinX + boundsMaxX) * 0.5f, midY = (boundsMinY + boundsMaxY) * 0.5f;
            Pan = new Vector2(-(midX - WorldCenterX) * Zoom, -(midY - WorldCenterY) * Zoom);
            fitPending = false;
            dirty = true;
        }

        public void ComputeBounds(FalloutMap map, int elevation = -1)
        {
            if (map == null) return;
            bool has = false;
            float minX = 0, maxX = 0, minY = 0, maxY = 0;
            void Add(float x, float y)
            {
                if (!has) { minX = maxX = x; minY = maxY = y; has = true; return; }
                minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
            }
            for (int e = 0; e < 3; e++)
            {
                // Fit shows the elevation on screen; the others would only make the map look small.
                if (!map.HasElevation(e) || (elevation >= 0 && e != elevation)) continue;
                uint[] tiles = map.Tiles[e];
                for (int i = 0; tiles != null && i < tiles.Length && i < MapConstants.SquareCount; i++)
                {
                    int floorId = (int)(tiles[i] & 0x0FFF), roofId = (int)((tiles[i] >> 16) & 0x0FFF);
                    bool floor = floorId != 0 && floorId != MapConstants.NoTile, roof = roofId != 0 && roofId != 1 && roofId != MapConstants.NoTile;
                    if (!floor && !roof) continue;
                    MapScenePainter.SquareTopLeft(i, out float x, out float y);
                    // Squares are drawn 80 x 36 from their top-left corner; roofs 96 pixels higher.
                    if (floor) { Add(x, y); Add(x + 80f, y + 36f); }
                    if (roof) { Add(x, y - 96f); Add(x + 80f, y - 60f); }
                }
                foreach (MapObject obj in map.Objects[e])
                {
                    if (obj == null || obj.Tile < 0 || obj.Tile >= MapConstants.HexCount) continue;
                    // Hidden objects and Misc markers (scroll blockers, exit grids) are not part of the picture.
                    if ((obj.Flags & 0x01) != 0 || obj.ObjectType == ObjectType.Misc) continue;
                    MapScenePainter.HexCenter(obj.Tile, out float cx, out float cy);
                    Add(cx, cy);
                }
            }
            if (map.EnteringTile >= 0 && map.EnteringTile < MapConstants.HexCount && (elevation < 0 || map.EnteringElevation == elevation || !has))
            {
                MapScenePainter.HexCenter(map.EnteringTile, out float ex, out float ey);
                Add(ex, ey);
            }
            if (!has) return;
            boundsMinX = minX; boundsMaxX = maxX; boundsMinY = minY; boundsMaxY = maxY;
        }

        private static bool IsDummyRect(Rect rect)
        {
            return rect.width < 32f || rect.height < 32f;
        }

        private void EnsureRect(Rect rect)
        {
            if (IsDummyRect(rect)) return;
            EnsureViewport(Mathf.Clamp(Mathf.RoundToInt(rect.width * PixelScale), 64, 2560), Mathf.Clamp(Mathf.RoundToInt(rect.height * PixelScale), 64, 1440));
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
            int bestTile = HexMath.WorldToHex(world.x, world.y, out float bestDistance);
            int bestHy = bestTile < 0 ? -1 : bestTile / MapConstants.HexWidth;
            int bestHx = bestTile < 0 ? -1 : MapConstants.HexWidth - 1 - bestTile % MapConstants.HexWidth;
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
