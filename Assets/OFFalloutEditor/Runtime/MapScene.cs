using System;
using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>What an object shows instead of its own frame, and where in the world. Without a frame it is left out.</summary>
    public struct ScenePose
    {
        public FrmFrame Frame;
        public float Left, Top;
    }

    /// <summary>
    /// The sprites one full draw of the map put on screen, in drawing order. A small box of the same picture can be drawn
    /// again from it, with some critters in another pose, without sorting the map or looking up art.
    /// </summary>
    public sealed class MapScene
    {
        public struct Sprite
        {
            public FrmFrame Frame;
            /// <summary>Top left corner in the world; the middle of the hex for an object without art.</summary>
            public float Left, Top;
            public MapObject Object;
            public int TileId;
            public bool Roof;
            /// <summary>A living critter on its feet: it can play its standing animation.</summary>
            public bool Stands;
        }

        public readonly List<Sprite> Sprites = new List<Sprite>();
        public int Width, Height;
        public float Zoom = 1f, ViewCenterX, ViewCenterY;
        public uint[] Palette;

        /// <summary>The screen pixels a sprite can touch, clipped to the view. False when it touches none.</summary>
        public bool ScreenBox(FrmFrame frame, float left, float top, out int x0, out int y0, out int x1, out int y1)
        {
            x0 = (int)Math.Floor(ViewCenterX + (left - MapScenePainter.WorldCenterX) * Zoom);
            y0 = (int)Math.Floor(ViewCenterY + (top - MapScenePainter.WorldCenterY) * Zoom);
            x1 = Math.Min(Width, x0 + Math.Max(1, (int)Math.Ceiling(frame.Width * Zoom)));
            y1 = Math.Min(Height, y0 + Math.Max(1, (int)Math.Ceiling(frame.Height * Zoom)));
            x0 = Math.Max(0, x0);
            y0 = Math.Max(0, y0);
            return x0 < x1 && y0 < y1;
        }

        /// <summary>Draws the box of the last picture that starts at x, y. The pixels are the same as in the full picture.</summary>
        public void DrawBox(uint[] buffer, int x, int y, int width, int height, Dictionary<MapObject, ScenePose> poses)
        {
            var part = new MapScenePainter.Part { Buffer = buffer, X = x, Y = y, Width = width, Height = height, Zoom = Zoom, ViewCenterX = ViewCenterX, ViewCenterY = ViewCenterY, Palette = Palette };
            MapScenePainter.Paint(part, Sprites, poses);
        }
    }
}
