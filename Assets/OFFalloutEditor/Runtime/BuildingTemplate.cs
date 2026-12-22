using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>One wall, door or blocking hex object of a building cell.</summary>
    public struct TemplatePiece
    {
        public int Pid, Rotation, Flags;
        public bool IsDoor;
        /// <summary>For Flags: use what the prototype says.</summary>
        public const int ProtoFlags = -1;
    }

    /// <summary>A door or window of an original building, cut whole: from its first hex along the wall to its last.</summary>
    public sealed class WallOpening
    {
        public int Side;
        /// <summary>Whether the first hex is odd or even. Sprites in a row only line up on the same kind of hex; -1 in a column, where any hex fits.</summary>
        public int Parity;
        public int Length;
        public bool IsDoor;
        public int Count;
        public string Source = "";
        /// <summary>A window beside the door was left out, so any wall may follow on that end.</summary>
        internal bool CutStart, CutEnd;
        /// <summary>The plain wall pieces seen before and after it in the game; 0 is any piece.</summary>
        public readonly HashSet<(int, int)> Ends = new HashSet<(int, int)>();
        /// <summary>Key: (hexes from the start along the wall, rows or columns away from the wall line).</summary>
        public readonly Dictionary<(int, int), List<TemplatePiece>> Cells = new Dictionary<(int, int), List<TemplatePiece>>();
    }

    /// <summary>
    /// A building style: the sprites of its kit, the doors and windows cut from the game's maps, and the floor and roof of a real
    /// house of that style. A tent is a style too, copied whole at its one size.
    /// </summary>
    public sealed partial class BuildingTemplate
    {
        /// <summary>How many hexes from a corner keep the floor and roof of the original corner.</summary>
        public const int Corner = 4;
        public const int MinSize = 9;

        public BuildingKit Kit;
        /// <summary>The walls between rooms, when they differ from the outer walls; see <see cref="Inner"/>.</summary>
        internal BuildingTemplate Rooms;
        /// <summary>The style that draws the walls between rooms.</summary>
        public BuildingTemplate Inner { get { return Rooms ?? this; } }
        public string Family = "";
        public string Label = "";
        public string SourceMap = "";
        /// <summary>The original house, from wall line to wall line. Both lines stand on odd hexes.</summary>
        public int X0 = 91, Y0 = 91, W = 17, H = 15, Elevation;
        public int Uses;
        /// <summary>Pieces of a tent.</summary>
        public readonly Dictionary<(int, int), List<TemplatePiece>> Cells = new Dictionary<(int, int), List<TemplatePiece>>();
        /// <summary>Roof squares of the original house, by square index.</summary>
        public readonly Dictionary<int, uint> Roof = new Dictionary<int, uint>();
        /// <summary>Floor tiles, repeated over 2 x 2 squares.</summary>
        public readonly uint[] Floor = { MapConstants.NoTile, MapConstants.NoTile, MapConstants.NoTile, MapConstants.NoTile };
        public readonly List<WallOpening> Doors = new List<WallOpening>();
        public readonly List<WallOpening> Windows = new List<WallOpening>();

        /// <summary>Maps a coordinate of a stretched size n to the original size t: ends copied, middle repeated.</summary>
        public static int MapAxis(int v, int n, int t, int mid, int period)
        {
            if (v < Corner) return v;
            if (v >= n - Corner) return t - (n - v);
            return mid + (v - Corner) % period;
        }

        /// <summary>Snaps a dragged box: walls stand on odd hexes, so the size is odd too.</summary>
        public void Snap(int ax, int ay, int bx, int by, out int x0, out int y0, out int w, out int h)
        {
            x0 = Math.Min(ax, bx); y0 = Math.Min(ay, by);
            w = IsTent ? W : Math.Max(MinSize, Math.Abs(bx - ax) + 1);
            h = IsTent ? H : Math.Max(MinSize, Math.Abs(by - ay) + 1);
            if (!IsTent) { w |= 1; h |= 1; }
            w = Math.Min(w, MapConstants.HexWidth - 3); h = Math.Min(h, MapConstants.HexHeight - 3);
            if (((x0 - X0) & 1) != 0) x0--;
            if (((y0 - Y0) & 1) != 0) y0--;
            // Stay on the map, with a free row in front for pieces that stand one row out.
            while (x0 + w > MapConstants.HexWidth - 1) x0 -= 2;
            while (y0 + h > MapConstants.HexHeight - 1) y0 -= 2;
            while (x0 < 0) x0 += 2;
            while (y0 < 0) y0 += 2;
        }

        /// <summary>Every wall piece of a house of this size, by hex from its back left corner. "" is an invisible blocking wall.</summary>
        public Dictionary<(int, int), string> Layout(int x0, int y0, int w, int h)
        {
            var cells = new Dictionary<(int, int), string>();
            BuildingKit k = Kit;
            for (int x = 1; x < w - 1; x++)
            {
                cells[(x, 0)] = k.WallAt(BuildingKit.Back, x0 + x, x0);
                bool narrow = ((x0 + x) & 1) == 0;
                // Adobe: narrow pieces stand one row out, and the rounded corner covers the last wide one.
                if (k.Adobe && narrow) { cells[(x, h - 1)] = ""; cells[(x, h)] = k.WallAt(BuildingKit.Front, x0 + x, x0); }
                else cells[(x, h - 1)] = k.WallAt(BuildingKit.Front, x0 + x, x0);
            }
            for (int y = 1; y < h - 1; y++)
            {
                cells[(0, y)] = y < k.LeftStart ? "" : k.WallAt(BuildingKit.Left, y, k.LeftStart);
                cells[(w - 1, y)] = y < k.RightStart ? "" : k.WallAt(BuildingKit.Right, y, k.RightStart);
            }
            if (k.FrontFirst != null) cells[(1, h - 1)] = k.FrontFirst;
            cells[(0, 0)] = k.Corners[0]; cells[(w - 1, 0)] = k.Corners[1];
            cells[(0, h - 1)] = k.Corners[2]; cells[(w - 1, h - 1)] = k.Corners[3];
            if (k.Adobe)
            {
                cells[(0, 0)] = ""; cells[(0, 1)] = k.Corners[0];
                cells[(w - 2, 0)] = "";
                cells[(w - 1, h - 2)] = ""; cells[(w - 1, h - 1)] = "";
                cells[(w - 3, h - 1)] = ""; cells[(w - 2, h)] = k.Corners[3];
            }
            return cells;
        }

        /// <summary>The wall hexes a building of this style would use, for the drag preview.</summary>
        public List<int> Outline(int ax, int ay, int bx, int by)
        {
            Snap(ax, ay, bx, by, out int x0, out int y0, out int w, out int h);
            IEnumerable<(int, int)> cells = IsTent ? Cells.Keys : (IEnumerable<(int, int)>)Layout(x0, y0, w, h).Keys;
            return cells.Where(c => BuildingGeometry.Inside(x0 + c.Item1, y0 + c.Item2)).Select(c => BuildingGeometry.Tile(x0 + c.Item1, y0 + c.Item2)).ToList();
        }
    }
}
