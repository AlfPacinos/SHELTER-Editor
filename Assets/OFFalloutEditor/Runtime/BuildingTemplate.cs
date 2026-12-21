using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>One wall, door or blocking hex object of a template cell.</summary>
    public struct TemplatePiece
    {
        public int Pid, Rotation, Flags;
        public bool IsDoor;
    }

    /// <summary>A door or window cut from an original house: the cells around it on one edge, frame included.</summary>
    public sealed class EdgeStamp
    {
        public int Edge;          // 0 top, 1 bottom, 2 left, 3 right
        public int Parity;        // parity of the absolute hex of the centre, along the edge
        public int Radius;
        /// <summary>The smallest width that still holds the whole opening.</summary>
        public int MinRadius;
        public string Family = "";
        public bool IsDoor;
        /// <summary>Only the opening, without the wall around it.</summary>
        public bool Core;
        /// <summary>A window made of wall pieces, found by piece counts rather than by name.</summary>
        public bool IsFeature;
        public string Source = "";
        /// <summary>Key: (offset along the edge from the centre, depth from the outer side).</summary>
        public readonly Dictionary<(int, int), List<TemplatePiece>> Cells = new Dictionary<(int, int), List<TemplatePiece>>();
    }

    /// <summary>
    /// A real house from an original map. Its walls lie in two-hex bands along the four edges of a box.
    /// Stretching keeps the corners as they are and chains wall columns that stand side by side in the original,
    /// so corners, zig-zag walls, blocking hexes, floor and roof all match the original.
    /// </summary>
    public sealed partial class BuildingTemplate
    {
        public const int Band = 2;
        public const int Corner = 4;
        public const int MinSize = 2 * Corner;

        public string Family = "";
        public string Label = "";
        public string SourceMap = "";
        public int SampleFid = -1;
        /// <summary>Wall pieces you can see; invisible blocking walls are left out of column signatures.</summary>
        public readonly HashSet<int> VisiblePids = new HashSet<int>();
        public int X0, Y0, W, H, Elevation;
        public int Uses;
        /// <summary>Wall columns taken by doors and windows in the original.</summary>
        public int Doorish;
        /// <summary>Per edge (top, bottom, left, right): the pieces of each band column; null for doors and windows.</summary>
        public readonly string[][] Sig = new string[4][];
        public int MidX, MidY;
        public readonly Dictionary<(int, int), List<TemplatePiece>> Cells = new Dictionary<(int, int), List<TemplatePiece>>();
        /// <summary>Squares of the original, by absolute square index, and which of them are inside.</summary>
        public readonly Dictionary<int, uint> Squares = new Dictionary<int, uint>();
        public readonly HashSet<int> InsideSquares = new HashSet<int>();
        public readonly List<EdgeStamp> Doors = new List<EdgeStamp>();
        public readonly List<EdgeStamp> Windows = new List<EdgeStamp>();

        public const int StepX = 2, StepY = 2;

        /// <summary>Wall sprites line up only on hexes of the same parity as in the original.</summary>
        public static int ParityKey(int edge, int along) { return along & 1; }

        public static bool InBand(int x, int y, int w, int h) { return x < Band || y < Band || x >= w - Band || y >= h - Band; }

        /// <summary>Maps a coordinate of a stretched size n to the template size t: ends copied, middle repeated.</summary>
        public static int MapAxis(int v, int n, int t, int mid, int period)
        {
            if (v < Corner) return v;
            if (v >= n - Corner) return t - (n - v);
            return mid + (v - Corner) % period;
        }

        /// <summary>Template cell for a band cell of a stretched building of size w x h.</summary>
        public (int, int) Source(int x, int y, int w, int h)
        {
            if (IsTent) return (x, y);
            if (y < Band) return (EdgePath(0, w)[x], y);
            if (y >= h - Band) return (EdgePath(1, w)[x], H - (h - y));
            if (x < Band) return (x, EdgePath(2, h)[y]);
            return (W - (w - x), EdgePath(3, h)[y]);
        }

        /// <summary>Snaps a dragged box so hex parity and the wall patterns match the template.</summary>
        public void Snap(int ax, int ay, int bx, int by, out int x0, out int y0, out int w, out int h)
        {
            x0 = Math.Min(ax, bx); y0 = Math.Min(ay, by);
            w = IsTent ? W : Fit(Math.Abs(bx - ax) + 1, W, StepX, MinW);
            h = IsTent ? H : Fit(Math.Abs(by - ay) + 1, H, StepY, MinH);
            if (((x0 - X0) & 1) != 0) x0--;
            if (((y0 - Y0) & 1) != 0) y0--;
            x0 = Math.Max(0, Math.Min(x0, MapConstants.HexWidth - w));
            y0 = Math.Max(0, Math.Min(y0, MapConstants.HexHeight - h));
            // Fix the parity again without leaving the map: step back when stepping on would.
            if (((x0 - X0) & 1) != 0) x0 += x0 + w < MapConstants.HexWidth ? 1 : -1;
            if (((y0 - Y0) & 1) != 0) y0 += y0 + h < MapConstants.HexHeight ? 1 : -1;
        }

        /// <summary>The nearest size to n that is t plus a whole number of pattern steps, and at least MinSize.</summary>
        private static int Fit(int n, int t, int step, int min)
        {
            int k = (int)Math.Round((n - t) / (double)step);
            int size = t + k * step;
            while (size < min) size += step;
            return size;
        }

        /// <summary>The wall hexes a building of this template would use, for the drag preview.</summary>
        public List<int> Outline(int ax, int ay, int bx, int by)
        {
            Snap(ax, ay, bx, by, out int x0, out int y0, out int w, out int h);
            var hexes = new List<int>();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (InBand(x, y, w, h) && Cells.ContainsKey(Source(x, y, w, h)) && BuildingGeometry.Inside(x0 + x, y0 + y))
                        hexes.Add(BuildingGeometry.Tile(x0 + x, y0 + y));
            return hexes;
        }
    }
}
