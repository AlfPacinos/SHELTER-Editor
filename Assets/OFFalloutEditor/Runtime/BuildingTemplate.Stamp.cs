using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Result of a building edit, for the status line and the tests.</summary>
    public sealed class BuildingEdit
    {
        public bool Done;
        public int Objects, Squares;
        public int X0, Y0, W, H;
        public string Message = "";
    }

    public sealed partial class BuildingTemplate
    {
        /// <summary>Draws the house stretched to the dragged box: walls, blocking walls, floor and roof.</summary>
        public BuildingEdit Stamp(FalloutMap map, int elevation, ProtoDatabase db, int ax, int ay, int bx, int by)
        {
            if (IsTent) return StampTent(map, elevation, db, ax, ay, bx, by);
            var result = new BuildingEdit();
            Snap(ax, ay, bx, by, out int x0, out int y0, out int w, out int h);
            result.X0 = x0; result.Y0 = y0; result.W = w; result.H = h;
            map.EnsureElevation(elevation);
            Dictionary<(int, int), string> cells = Layout(x0, y0, w, h);
            ClearCells(map, elevation, new HashSet<int>(cells.Keys.Select(c => BuildingGeometry.Tile(x0 + c.Item1, y0 + c.Item2))), db);
            foreach (var c in cells) result.Objects += PlaceWall(map, elevation, db, c.Value, BuildingGeometry.Tile(x0 + c.Key.Item1, y0 + c.Key.Item2));
            result.Squares = PaintSquares(map, elevation, x0, y0, w, h);
            result.Done = true;
            result.Message = "Built a " + w + " x " + h + " hex building (" + Label + "): " + result.Objects + " wall pieces, floor" + (Roof.Count > 0 ? " and roof" : "") + " on " + result.Squares + " squares."
                + (Roof.Count > 0 ? "" : Kit.IsOwn ? " This style has no roof." : " Buildings of this style have no roof in the game.");
            return result;
        }

        /// <summary>Draws only the walls and the floor between them, for a basement or an upper floor.</summary>
        internal BuildingEdit StampRoom(FalloutMap map, int elevation, ProtoDatabase db, int x0, int y0, int w, int h)
        {
            var result = new BuildingEdit { X0 = x0, Y0 = y0, W = w, H = h };
            foreach (var c in Layout(x0, y0, w, h)) result.Objects += PlaceWall(map, elevation, db, c.Value, BuildingGeometry.Tile(x0 + c.Key.Item1, y0 + c.Key.Item2));
            for (int x = (x0 + 1) & ~1; x < x0 + w; x += 2)
                for (int y = (y0 + 1) & ~1; y < y0 + h; y += 2)
                {
                    uint floor = FloorAt(x, y);
                    if (floor <= MapConstants.NoTile) continue;
                    int s = BuildingGeometry.SquareOf(x, y);
                    map.Tiles[elevation][s] = (map.Tiles[elevation][s] & 0xFFFF0000u) | floor;
                    result.Squares++;
                }
            return result;
        }

        /// <summary>Removes walls, doors and blocking hexes on the hexes.</summary>
        public static void ClearCells(FalloutMap map, int elevation, ICollection<int> tiles, ProtoDatabase db)
        {
            foreach (MapObject o in map.Objects[elevation].Where(o => o != null && tiles.Contains(o.Tile)
                && (o.ObjectType == ObjectType.Wall || o.ObjectType == ObjectType.Scenery)).ToList())
            {
                if (o.ObjectType == ObjectType.Scenery && !IsDoor(db, o.Pid) && !IsBlocker(db, o.Pid) && !IsWallDecor(db, o.Pid)) continue;
                map.RemoveObject(o);
            }
        }

        public static bool IsDoor(ProtoDatabase db, int pid) { return PidUtil.TypeOf(pid) == (int)ObjectType.Scenery && db.TryGet(pid, out ProtoInfo p) && p.Subtype == 0; }

        /// <summary>Scenery that is part of a wall: windows, wall lamps, pictures.</summary>
        public static bool IsWallDecor(ProtoDatabase db, int pid)
        {
            if (PidUtil.TypeOf(pid) != (int)ObjectType.Scenery || !db.TryGet(pid, out ProtoInfo p)) return false;
            string n = (p.Name ?? "").ToLowerInvariant();
            if (BuildingGlass.IsPane(db, pid)) return true;
            return n.Contains("window") || n.Contains("wall lamp") || n.Contains("picture");
        }

        public static bool IsWindowDecor(ProtoDatabase db, int pid) { return IsWallDecor(db, pid) && db.TryGet(pid, out ProtoInfo p) && (p.Name ?? "").ToLowerInvariant().Contains("window"); }

        private const int BlockerFid = 0x02000015;
        private static readonly int[] BlockerPids = { 0x02000043, 0x02000080, 0x02000158 };

        /// <summary>Invisible "Blocking Hex" scenery. The game's own are known by number, so a new name does not hide them.</summary>
        public static bool IsBlocker(ProtoDatabase db, int pid)
        {
            if (PidUtil.TypeOf(pid) != (int)ObjectType.Scenery || !db.TryGet(pid, out ProtoInfo p)) return false;
            if (p.Fid == BlockerFid && Array.IndexOf(BlockerPids, pid) >= 0) return true;
            string n = (p.Name ?? "").ToLowerInvariant();
            return n.Contains("block") && n.Contains("hex");
        }

        public static int Place(FalloutMap map, int elevation, ProtoDatabase db, List<TemplatePiece> pieces, int tile)
        {
            int placed = 0;
            foreach (TemplatePiece piece in pieces)
            {
                if (!db.TryGet(piece.Pid, out ProtoInfo proto)) continue;
                MapObject obj = MapObjectFactory.CreateFromProto(map, proto, tile, elevation, piece.Rotation, true);
                if (piece.Flags != TemplatePiece.ProtoFlags) obj.Flags = piece.Flags;
                map.Objects[elevation].Add(obj);
                placed++;
            }
            return placed;
        }

        /// <summary>The game's invisible wall, for hexes no wall sprite stands on.</summary>
        public const int HiddenWallPid = 0x0300026D;
        internal const int HiddenWallFlags = 8;
        public static bool IsHiddenWall(int pid) { return pid == HiddenWallPid || pid == HiddenWallPid + 1; }
        /// <summary>How far a roof may reach past the walls, in hexes.</summary>
        internal const int RoofMargin = 4;

        /// <summary>Puts one wall sprite of the style on a hex; an empty name is an invisible blocking wall.</summary>
        public int PlaceWall(FalloutMap map, int elevation, ProtoDatabase db, string name, int tile)
        {
            if (name.IndexOf('+') > 0) return name.Split('+').Sum(n => PlaceWall(map, elevation, db, n, tile));
            bool hidden = name.Length == 0;
            ProtoInfo proto;
            if (hidden ? !db.TryGet(HiddenWallPid, out proto) : !Kit.Protos.TryGetValue(name, out proto)) return 0;
            MapObject obj = MapObjectFactory.CreateFromProto(map, proto, tile, elevation, 0, true);
            if (hidden) obj.Flags = HiddenWallFlags;
            map.Objects[elevation].Add(obj);
            return hidden ? 0 : 1;
        }

        public uint FloorAt(int hx, int hy) { return Floor[((hx >> 1) & 1) + 2 * ((hy >> 1) & 1)]; }

        /// <summary>
        /// The roof tile for a hex x of w along a row and y of h along a column, stretched from the original house; 0 is no roof.
        /// "beyond" is how far past the walls the hex lies.
        /// </summary>
        public uint RoofFor(int x, int w, int beyondX, int y, int h, int beyondY)
        {
            // Walls stand on odd hexes, so the middle between the corners holds (size - 9) / 2 whole squares. All of them repeat.
            int tx = X0 + MapAxis(x, w, W, Corner, Math.Max(2, W - 2 * Corner - 1)) + beyondX, ty = Y0 + MapAxis(y, h, H, Corner, Math.Max(2, H - 2 * Corner - 1)) + beyondY;
            return BuildingGeometry.Inside(tx, ty) && Roof.TryGetValue(BuildingGeometry.SquareOf(tx, ty), out uint tile) ? tile : 0;
        }

        /// <summary>Lays the floor between the walls, and the roof of the style stretched to the new size. The eaves can give way to the roof next door.</summary>
        internal int PaintSquares(FalloutMap map, int elevation, int x0, int y0, int w, int h, System.Func<int, int, bool> otherRoom = null)
        {
            bool besideOthers = otherRoom != null;
            int painted = 0;
            for (int y = -RoofMargin; y < h + RoofMargin; y++)
                for (int x = -RoofMargin; x < w + RoofMargin; x++)
                {
                    int hx = x0 + x, hy = y0 + y;
                    if (!BuildingGeometry.Inside(hx, hy) || (hx & 1) != 0 || (hy & 1) != 0) continue;
                    int sq = BuildingGeometry.SquareOf(hx, hy);
                    uint value = map.Tiles[elevation][sq];
                    uint floor = FloorAt(hx, hy);
                    // The back wall stands on the far half of its square. The room's floor runs on under it, or a strip of ground shows.
                    // At the left end it would stick out past the corner, and the left wall hides that place.
                    bool under = y == -1 && x > 2 && (otherRoom == null || !otherRoom(hx, hy));
                    bool inside = x >= 0 && (y >= 0 || under) && x < w && y < h && floor > MapConstants.NoTile;
                    if (inside) value = (value & 0xFFFF0000u) | floor;
                    int cx = Math.Max(0, Math.Min(w - 1, x)), cy = Math.Max(0, Math.Min(h - 1, y));
                    uint roof = RoofFor(cx, w, x - cx, cy, h, y - cy);
                    bool roofed = roof != 0 && !(besideOthers && (cx != x || cy != y) && ((value >> 16) & 0x0FFF) > MapConstants.NoTile);
                    if (roofed) value = (value & 0xFFFFu) | (roof << 16);
                    if (!inside && !roofed) continue;
                    map.Tiles[elevation][sq] = value;
                    painted++;
                }
            return painted;
        }
    }
}
