using System;
using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>
    /// Renders a map elevation into a plain ARGB buffer using real Fallout FRM art when it is available.
    /// </summary>
    public static partial class MapScenePainter
    {
        public const float WorldCenterX = 4000f;
        public const float WorldCenterY = 575f;

        /// <summary>
        /// The objects of an elevation in the order the game draws them: flat ones first, then the rest, both by hex number.
        /// Objects on one hex keep the order of the map file, so a window stays in front of the wall it hangs on.
        /// </summary>
        public static List<MapObject> DrawOrder(IList<MapObject> objects)
        {
            var keys = new List<long>(objects.Count);
            for (int i = 0; i < objects.Count; i++)
            {
                MapObject o = objects[i];
                if (o == null || (o.Flags & 0x01) != 0 || o.Tile < 0 || o.Tile >= MapConstants.HexCount) continue;
                keys.Add(((o.Flags & 0x08) != 0 ? 0L : 1L << 60) | (long)o.Tile << 32 | (uint)i);
            }
            keys.Sort();
            var order = new List<MapObject>(keys.Count);
            foreach (long key in keys) order.Add(objects[(int)(key & 0xFFFFFFFFL)]);
            return order;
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

        /// <summary>The largest sprite of the game is well under this many pixels, so art further out is not looked up.</summary>
        private const float Margin = 1024f;

        /// <summary>
        /// Draws the elevation into the buffer. A scene keeps what was drawn, so that a box of the picture can be drawn again
        /// with critters in another pose (MapScene.DrawBox).
        /// </summary>
        public static void Render(uint[] buffer, int width, int height, FalloutMap map, int elevation, GameArt art, float zoom, float viewCenterX, float viewCenterY, out int tileSpriteCount, out int objectSpriteCount, bool showRoofs = true, bool showWalls = true, bool showObjects = true, bool showCritters = true, MapScene scene = null)
        {
            tileSpriteCount = 0;
            objectSpriteCount = 0;
            scene = scene ?? new MapScene();
            scene.Sprites.Clear();
            if (buffer == null || width <= 0 || height <= 0) return;
            scene.Width = width; scene.Height = height;
            scene.Zoom = zoom; scene.ViewCenterX = viewCenterX; scene.ViewCenterY = viewCenterY;
            bool hasArt = art != null && art.Ready;
            scene.Palette = hasArt ? art.PaletteArgb : null;

            uint[] tiles = map != null && map.HasElevation(elevation) ? map.Tiles[elevation] : null;
            if (tiles != null)
            {
                // Floors first, in map storage order. This matches the engine's back-to-front floor pass.
                AddTiles(scene, tiles, art, false);
                tileSpriteCount = scene.Sprites.Count;
                AddObjects(scene, map.Objects[elevation], art, showWalls, showObjects, showCritters);
                objectSpriteCount = scene.Sprites.Count - tileSpriteCount;
                // Roofs come last, 96 pixels above the floor square, over the objects as in the game.
                if (showRoofs) AddTiles(scene, tiles, art, true);
                tileSpriteCount = scene.Sprites.Count - objectSpriteCount;
            }
            scene.DrawBox(buffer, 0, 0, width, height, null);
        }

        private static void AddTiles(MapScene scene, uint[] tiles, GameArt art, bool roof)
        {
            for (int i = 0; i < tiles.Length && i < MapConstants.SquareCount; i++)
            {
                uint value = roof ? tiles[i] >> 16 : tiles[i];
                int id = (int)(value & 0x0FFF);
                if (id == 0 || id == MapConstants.NoTile || (roof && id == 1) || (value & 0x1000u) != 0) continue;
                SquareTopLeft(i, out float x, out float y);
                if (roof) y -= 96f;
                if (FarOut(scene, x, y)) continue;
                FrmFrame frame = scene.Palette != null ? art.GetTileFrame(id) : null;
                if (frame != null && !scene.ScreenBox(frame, x, y, out _, out _, out _, out _)) continue;
                scene.Sprites.Add(new MapScene.Sprite { Frame = frame, Left = x, Top = y, TileId = id, Roof = roof });
            }
        }

        private static void AddObjects(MapScene scene, IList<MapObject> objects, GameArt art, bool showWalls, bool showObjects, bool showCritters)
        {
            foreach (MapObject obj in DrawOrder(objects))
            {
                if (obj.ObjectType == ObjectType.Wall ? !showWalls : obj.ObjectType == ObjectType.Critter ? !showCritters : !showObjects) continue;
                if ((obj.Flags & 0x04) != 0) continue;

                HexCenter(obj.Tile, out float x, out float y);
                if (FarOut(scene, x + obj.X, y + obj.Y)) continue;
                FrmFrame frame = scene.Palette != null ? art.GetObjectFrame(obj.Fid, obj.Rotation, obj.Frame) : null;
                if (frame != null)
                {
                    FramePlace(obj, frame, frame.OffsetX, frame.OffsetY, out x, out y);
                    if (!scene.ScreenBox(frame, x, y, out _, out _, out _, out _)) continue;
                }
                scene.Sprites.Add(new MapScene.Sprite { Frame = frame, Left = x, Top = y, Object = obj, Stands = frame != null && IdleCritters.Stands(obj) });
            }
        }

        /// <summary>Top left corner in the world of a frame that has moved by moveX, moveY. Objects at rest and playing ones share this rule.</summary>
        public static void FramePlace(MapObject obj, FrmFrame frame, float moveX, float moveY, out float left, out float top)
        {
            HexCenter(obj.Tile, out float centerX, out float centerY);
            left = centerX + frame.ArtOffsetX + moveX + obj.X - frame.Width * 0.5f;
            top = centerY + frame.ArtOffsetY + moveY + obj.Y - frame.Height + 1f;
        }

        private static bool FarOut(MapScene scene, float worldX, float worldY)
        {
            float x = scene.ViewCenterX + (worldX - WorldCenterX) * scene.Zoom, y = scene.ViewCenterY + (worldY - WorldCenterY) * scene.Zoom, margin = Margin * scene.Zoom;
            return x < -margin || y < -margin || x > scene.Width + margin || y > scene.Height + margin;
        }
    }
}
