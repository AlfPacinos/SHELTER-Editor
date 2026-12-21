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
            // Clear the band cells, then copy the mapped template cells.
            var band = new HashSet<int>();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (InBand(x, y, w, h)) band.Add(BuildingGeometry.Tile(x0 + x, y0 + y));
            ClearCells(map, elevation, band, db);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!InBand(x, y, w, h) || !Cells.TryGetValue(Source(x, y, w, h), out List<TemplatePiece> pieces)) continue;
                    result.Objects += Place(map, elevation, db, pieces, BuildingGeometry.Tile(x0 + x, y0 + y));
                }
            result.Squares = PaintSquares(map, elevation, x0, y0, w, h);
            result.Done = true;
            result.Message = "Built a " + w + " x " + h + " hex " + Label + " house: " + result.Objects + " wall pieces, floor and roof on " + result.Squares + " squares.";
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
            return n.Contains("window") || n.Contains("wall lamp") || n.Contains("picture");
        }

        public static bool IsWindowDecor(ProtoDatabase db, int pid) { return IsWallDecor(db, pid) && db.TryGet(pid, out ProtoInfo p) && (p.Name ?? "").ToLowerInvariant().Contains("window"); }

        /// <summary>Invisible "Blocking Hex" scenery.</summary>
        public static bool IsBlocker(ProtoDatabase db, int pid)
        {
            if (PidUtil.TypeOf(pid) != (int)ObjectType.Scenery || !db.TryGet(pid, out ProtoInfo p)) return false;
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
                obj.Flags = piece.Flags;
                map.Objects[elevation].Add(obj);
                placed++;
            }
            return placed;
        }

        /// <summary>Copies floor (inside squares) and roof from the template squares, stretched the same way.</summary>
        private int PaintSquares(FalloutMap map, int elevation, int x0, int y0, int w, int h)
        {
            int painted = 0;
            var done = new HashSet<int>();
            for (int y = -2; y < h + 2; y += 1)
                for (int x = -2; x < w + 2; x += 1)
                {
                    int hx = x0 + x, hy = y0 + y;
                    if (!BuildingGeometry.Inside(hx, hy) || (hx & 1) != 0 || (hy & 1) != 0) continue;
                    int sq = BuildingGeometry.SquareOf(hx, hy);
                    if (!done.Add(sq)) continue;
                    int tx = MapAxis(Math.Max(0, Math.Min(w - 1, x)), w, W, MidX, 2) + (x < 0 ? x : x >= w ? x - (w - 1) : 0);
                    int ty = MapAxis(Math.Max(0, Math.Min(h - 1, y)), h, H, MidY, 2) + (y < 0 ? y : y >= h ? y - (h - 1) : 0);
                    int tsq = BuildingGeometry.SquareOf(X0 + tx, Y0 + ty);
                    if (!Squares.TryGetValue(tsq, out uint value)) continue;
                    uint current = map.Tiles[elevation][sq];
                    uint floor = InsideSquares.Contains(tsq) ? value & 0xFFFFu : current & 0xFFFFu;
                    uint roof = ((value >> 16) & 0x0FFF) > 1 ? value & 0xFFFF0000u : current & 0xFFFF0000u;
                    map.Tiles[elevation][sq] = roof | floor;
                    painted++;
                }
            return painted;
        }
    }
}
