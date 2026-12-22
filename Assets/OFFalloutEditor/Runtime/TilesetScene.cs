using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>A small map that shows what a tileset draws, and the part of it to look at.</summary>
    public sealed class TilesetScene
    {
        public readonly FalloutMap Map;
        private float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;

        public TilesetScene()
        {
            Map = FalloutMap.CreateNew("PREVIEW.MAP", FalloutGame.Fallout2);
            for (int i = 0; i < MapConstants.SquareCount; i++) Map.Tiles[0][i] = ((uint)MapConstants.NoTile << 16) | (uint)MapConstants.NoTile;
        }

        /// <summary>Makes sure a hex is in view, with room for a wall that stands on it.</summary>
        public void See(int tile, float above = 110f)
        {
            MapScenePainter.HexCenter(tile, out float x, out float y);
            minX = Mathf.Min(minX, x - 40f); maxX = Mathf.Max(maxX, x + 40f);
            minY = Mathf.Min(minY, y - above); maxY = Mathf.Max(maxY, y + 20f);
        }

        private void SeeBox(int x0, int y0, int x1, int y1, float above)
        {
            foreach (int x in new[] { x0, x1 }) foreach (int y in new[] { y0, y1 }) See(BuildingGeometry.Tile(x, y), above);
        }

        /// <summary>A house of the style, with a door and a window tried on every wall.</summary>
        public static TilesetScene House(BuildingTemplate style, ProtoDatabase db, bool openings)
        {
            var s = new TilesetScene();
            BuildingEdit r = style.Stamp(s.Map, 0, db, style.X0, style.Y0, style.X0 + (openings ? Math.Max(style.W, 23) : style.W) - 1, style.Y0 + (openings ? Math.Max(style.H, 21) : style.H) - 1);
            s.SeeBox(r.X0, r.Y0, r.X0 + r.W - 1, r.Y0 + r.H - 1, 110f);
            if (!openings) return s;
            var only = new[] { style };
            foreach (int y in new[] { r.Y0, r.Y0 + r.H - 1 })
            {
                BuildingTemplates.AddOpening(s.Map, 0, db, only, BuildingGeometry.Tile(r.X0 + r.W - 8, y), true);
                BuildingTemplates.AddOpening(s.Map, 0, db, only, BuildingGeometry.Tile(r.X0 + 7, y), false);
            }
            foreach (int x in new[] { r.X0, r.X0 + r.W - 1 })
            {
                BuildingTemplates.AddOpening(s.Map, 0, db, only, BuildingGeometry.Tile(x, r.Y0 + r.H - 7), true);
                BuildingTemplates.AddOpening(s.Map, 0, db, only, BuildingGeometry.Tile(x, r.Y0 + 6), false);
            }
            return s;
        }

        public static TilesetScene Floor(FloorPattern p)
        {
            var s = new TilesetScene();
            int w = Math.Max(8, p.W * 2), h = Math.Max(8, p.H * 2);
            int x0 = (50 - w / 2) / p.W * p.W, y0 = (50 - h / 2) / p.H * p.H;
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++) s.Map.SetTileArtId(0, y * 100 + x, false, p.At(y * 100 + x), 0, true);
            s.SeeBox(x0 * 2, y0 * 2, (x0 + w) * 2 - 1, (y0 + h) * 2 - 1, 20f);
            return s;
        }

        /// <summary>Two roads that cross.</summary>
        public static TilesetScene Road(StreetStyles.Profile[] road)
        {
            var s = new TilesetScene();
            var streets = new StreetStyles(null, null);
            string kind = streets.AddOwn(road);
            int half = Math.Max(road[0].Span, road[1].Span) / 2 + 6;
            var random = new System.Random(1);
            streets.Draw(s.Map, 0, kind, 50 * 100 + 50 - half, 50 * 100 + 50 + half, random);
            streets.Draw(s.Map, 0, kind, (50 - half) * 100 + 50, (50 + half) * 100 + 50, random);
            s.SeeBox((50 - half) * 2, (50 - half) * 2, (50 + half) * 2 + 1, (50 + half) * 2 + 1, 20f);
            return s;
        }

        /// <summary>The original cave with the sprites of the style.</summary>
        public static TilesetScene Cave(CaveBrush.Style style)
        {
            var s = new TilesetScene();
            int source = style.Samples[0].Source;
            foreach (CaveBrush.SquareSample q in style.Samples.Where(q => q.Source == source))
            {
                s.Map.SetTileArtId(0, q.Square, false, q.Floor, 0, true);
                foreach (MapObject o in q.Objects) { MapObject c = o.Clone(); c.Elevation = 0; s.Map.Objects[0].Add(c); }
                if ((q.Key & 256) == 0) s.See(CaveBrush.HexesOfSquare(q.Square).First(), 60f);
            }
            return s;
        }

        /// <summary>Draws the scene. Zoom 1 fits it in the picture; the move is in picture pixels.</summary>
        public Texture2D Render(GameArt art, int width, int height, float zoom, Vector2 move, bool roofs)
        {
            if (maxX < minX) See(BuildingGeometry.Tile(100, 100));
            float scale = Mathf.Min(width / (maxX - minX), height / (maxY - minY)) * zoom;
            var buffer = new uint[width * height];
            MapScenePainter.Render(buffer, width, height, Map, 0, art, scale, width / 2f + move.x - ((minX + maxX) / 2f - MapScenePainter.WorldCenterX) * scale,
                height / 2f + move.y - ((minY + maxY) / 2f - MapScenePainter.WorldCenterY) * scale, out _, out _, roofs);
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    uint v = buffer[y * width + x];
                    px[(height - 1 - y) * width + x] = new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, (byte)((v & 0xFFFFFF) == 0 && v >> 24 == 0 ? 0 : 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
