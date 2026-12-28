using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>What lies round a basement or an upper floor, copied from the game's own: ground, edges, scroll blockers, lights.</summary>
    public sealed partial class BuildingLevels
    {
        private enum LevelGround { None, Rock, Black, Other }

        private const int ScrollBlocker = 0x0500000C, LightSource = 0x0200008D;
        /// <summary>How far the ground goes past the walls on the screen, as in the original basements.</summary>
        private const float GroundSide = 450f, GroundTop = 400f, GroundBottom = 340f;

        private LevelGround Wanted { get { return basement ? LevelGround.Rock : LevelGround.Black; } }

        private static readonly Dictionary<ProtoDatabase, Dictionary<string, int>> tileIds = new Dictionary<ProtoDatabase, Dictionary<string, int>>();

        /// <summary>The number of a floor tile by its art name; 0 when the game has none.</summary>
        private int TileId(string name)
        {
            if (!tileIds.TryGetValue(db, out Dictionary<string, int> ids))
            {
                tileIds.Clear();
                tileIds[db] = ids = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                string[] names = db.TileNames ?? new string[0];
                for (int i = 0; i < Math.Min(names.Length, MapConstants.ArtLimit); i++)
                {
                    string n = System.IO.Path.GetFileNameWithoutExtension((names[i] ?? "").Trim());
                    if (n.Length > 0 && !ids.ContainsKey(n)) ids[n] = i;
                }
            }
            return ids.TryGetValue(name, out int id) ? id : 0;
        }

        private bool IsRock(int floor) { return floor == TileId("cav4009") || floor == TileId("cav4010"); }
        private bool IsGround(int floor) { return basement ? IsRock(floor) : floor == TileId("bld2043"); }

        /// <summary>What a level is: free, a basement, an upper floor, or something else. The ground takes up most of its floor.</summary>
        private LevelGround GroundOf(int e)
        {
            if (!map.HasElevation(e)) return LevelGround.None;
            int used = 0, rock = 0, black = 0;
            foreach (uint v in map.Tiles[e])
            {
                int floor = (int)(v & 0x0FFF);
                if (floor <= MapConstants.NoTile) continue;
                used++;
                if (IsRock(floor)) rock++; else if (floor == TileId("bld2043")) black++;
            }
            if (used == 0) return map.Objects[e].Count == 0 ? LevelGround.None : LevelGround.Other;
            return rock * 2 > used ? LevelGround.Rock : black * 2 > used ? LevelGround.Black : LevelGround.Other;
        }

        private void Surround(BuildingTemplate style, int x0, int y0, int w, int h)
        {
            LayGround(x0, y0, w, h);
            // Adobe fronts stand one row further out, over the place of the covers.
            if (basement) RockEdge(x0, y0, w, h, style.Kit.Adobe ? 1 : 0); else if (!style.Kit.Adobe) BlackCovers(x0, y0, w, h);
            EdgeBlockers(x0, y0, w, h);
        }

        private void LayGround(int x0, int y0, int w, int h)
        {
            Vector2[] corners = new[] { (x0, y0), (x0 + w - 1, y0), (x0, y0 + h - 1), (x0 + w - 1, y0 + h - 1) }
                .Select(c => LinkBack.Center(BuildingGeometry.Tile(c.Item1, c.Item2))).ToArray();
            float left = corners.Min(c => c.x) - GroundSide, right = corners.Max(c => c.x) + GroundSide;
            float top = corners.Min(c => c.y) - GroundTop, bottom = corners.Max(c => c.y) + GroundBottom;
            int plain = TileId(basement ? "cav4009" : "bld2043"), other = basement ? TileId("cav4010") : plain;
            if (plain == 0) return;
            for (int s = 0; s < MapConstants.SquareCount; s++)
            {
                uint value = map.Tiles[Level][s];
                if ((value & 0x0FFF) > MapConstants.NoTile) continue;
                MapScenePainter.SquareTopLeft(s, out float x, out float y);
                if (x + 40f < left || x + 40f > right || y + 18f < top || y + 18f > bottom) continue;
                int column = MapConstants.SquareWidth - 1 - s % MapConstants.SquareWidth, row = s / MapConstants.SquareWidth;
                map.Tiles[Level][s] = (value & 0xFFFF0000u) | (uint)(other != 0 && column % 2 == 0 && row % 2 == 0 ? other : plain);
            }
        }

        private void Put(string name, int x, int y)
        {
            if (!BuildingGeometry.Inside(x, y) || !byArt.TryGetValue(name, out ProtoInfo proto)) return;
            map.Objects[Level].Add(MapObjectFactory.CreateFromProto(map, proto, BuildingGeometry.Tile(x, y), Level, 0, true));
        }

        private static readonly string[] RockSide = { "ca059", "ca060", "ca061", "ca062" }, RockNear = { "ca056", "ca058", "ca056", "ca054", "ca058" },
            RockFar = { "ca053", "ca055", "ca057", "ca053", "ca053", "ca055" };

        /// <summary>Loose rock along the outside of the left and the front wall, so that they do not end in a straight line.</summary>
        private void RockEdge(int x0, int y0, int w, int h, int further)
        {
            int front = y0 + h + further;
            for (int y = y0 + 2; y <= front; y++) Put(RockSide[(y - y0 - 2) % RockSide.Length], x0 - 1, y);
            Put("ca080", x0 - 1, front + 1);
            for (int i = 0; 2 * i < w - 1; i++)
            {
                Put(RockNear[i % RockNear.Length], x0 + 2 * i, front);
                Put(RockFar[i % RockFar.Length], x0 + 1 + 2 * i, front + 1);
            }
        }

        /// <summary>Black pieces over the outside of the left and the front wall: from above, an upper floor has no outside.</summary>
        private void BlackCovers(int x0, int y0, int w, int h)
        {
            int front = y0 + h;
            for (int y = y0 + 2; y <= front; y++) Put("black03", x0 - 1, y);
            Put("black04", x0 - 1, front + 1);
            for (int x = x0; x <= x0 + w - 1; x += 2) { Put("black02", x, front); if (x + 1 < x0 + w - 1) Put("black01", x + 1, front + 1); }
        }

        /// <summary>A ring where the view stops, close round the room.</summary>
        private void EdgeBlockers(int x0, int y0, int w, int h)
        {
            if (!db.TryGet(ScrollBlocker, out ProtoInfo proto)) return;
            for (int x = x0 - 5; x < x0 + w + 5; x++)
                for (int y = y0 - 5; y < y0 + h + 5; y++)
                {
                    if (!BuildingGeometry.Inside(x, y) || (x >= x0 - 3 && x < x0 + w + 3 && y >= y0 - 3 && y < y0 + h + 3)) continue;
                    map.Objects[Level].Add(MapObjectFactory.CreateFromProto(map, proto, BuildingGeometry.Tile(x, y), Level, 0, false));
                }
        }

        /// <summary>The brick floor of the original basements: a border, and worn tiles here and there.</summary>
        private void PaintCellar(int x0, int y0, int w, int h)
        {
            int left = x0 + 1, right = x0 + w - 3, top = y0 + 1, bottom = y0 + h - 2;
            for (int x = left; x <= right + 1; x += 2)
                for (int y = top; y <= bottom; y += 2)
                {
                    bool l = x == left, r = x + 2 > right + 1, t = y == top, b = y + 2 > bottom;
                    int spot = (x * 7 + y * 13 + x * y) % 11;
                    string name = t ? (l ? "brick07" : r ? "brick06" : "brick05") : b ? (l ? "brick02" : r ? "brick09" : "brick08") : l ? "brick03" : r ? "brick04"
                        : spot < 3 ? "brick15" : spot == 3 ? "brick14" : "brick01";
                    int id = TileId(name) != 0 ? TileId(name) : TileId("brick01");
                    int s = BuildingGeometry.SquareOf(x, y);
                    if (id != 0) map.Tiles[Level][s] = (map.Tiles[Level][s] & 0xFFFF0000u) | (uint)id;
                }
        }

        /// <summary>Invisible lights, as bright as the ones in the original basements: without them the room is dark at night.</summary>
        private void AddLights(int x0, int y0, int w, int h)
        {
            if (!db.TryGet(LightSource, out ProtoInfo proto)) return;
            int across = Math.Max(1, (w + 6) / 14), down = Math.Max(1, (h + 6) / 14);
            for (int i = 0; i < across; i++)
                for (int j = 0; j < down; j++)
                {
                    int x = x0 + w * (2 * i + 1) / (2 * across), y = y0 + h * (2 * j + 1) / (2 * down);
                    MapObject light = MapObjectFactory.CreateFromProto(map, proto, BuildingGeometry.Tile(x, y), Level, 0, false);
                    light.LightDistance = 8;
                    light.LightIntensity = 65536;
                    map.Objects[Level].Add(light);
                }
        }
    }
}
