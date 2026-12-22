using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Moves on the map, as steps on the screen. Hex numbers shift with the column, but on screen every hex has the same
    /// neighbours, so a group keeps its shape wherever it goes.
    /// </summary>
    public static class HexShift
    {
        /// <summary>The step from one hex to another.</summary>
        public static Vector2Int Between(int from, int to)
        {
            MapScenePainter.HexCenter(from, out float ax, out float ay);
            MapScenePainter.HexCenter(to, out float bx, out float by);
            return new Vector2Int(Mathf.RoundToInt(bx - ax), Mathf.RoundToInt(by - ay));
        }

        /// <summary>The step of whole squares: columns to the right, rows down.</summary>
        public static Vector2Int OfSquares(int columns, int rows) { return new Vector2Int(48 * columns + 32 * rows, -12 * columns + 24 * rows); }

        /// <summary>True when the step is whole squares, so walls and tiles keep their place on the grid.</summary>
        public static bool Whole(Vector2Int by, out int columns, out int rows)
        {
            int c = 24 * by.x - 32 * by.y, r = 12 * by.x + 48 * by.y;
            columns = c / 1536;
            rows = r / 1536;
            return c % 1536 == 0 && r % 1536 == 0;
        }

        /// <summary>The hex after the step, or -1 off the map.</summary>
        public static int Hex(int tile, Vector2Int by)
        {
            if (tile < 0 || by == Vector2Int.zero) return tile;
            if (Whole(by, out int columns, out int rows))
            {
                int hx = BuildingGeometry.Hx(tile) + 2 * columns, hy = BuildingGeometry.Hy(tile) + 2 * rows;
                return BuildingGeometry.Inside(hx, hy) ? BuildingGeometry.Tile(hx, hy) : -1;
            }
            MapScenePainter.HexCenter(tile, out float x, out float y);
            int hex = HexMath.WorldToHex(x + by.x, y + by.y, out float off);
            return off < 1f ? hex : -1;
        }

        /// <summary>The square after a step of whole squares, or -1 off the map.</summary>
        public static int Square(int square, int columns, int rows)
        {
            int x = square % 100 - columns, y = square / 100 + rows;
            return x < 0 || y < 0 || x > 99 || y > 99 ? -1 : y * 100 + x;
        }

        public static int SquareOf(int tile) { return BuildingGeometry.SquareOf(BuildingGeometry.Hx(tile), BuildingGeometry.Hy(tile)); }

        /// <summary>The hex after one turn of 60 degrees to the right around another hex, or -1 off the map.</summary>
        public static int Turn(int tile, int around)
        {
            Vector2Int v = Between(around, tile);
            // Steps to the right (32, 0) and to the lower right (16, 12). A turn makes the first the second.
            int r = v.y / 12, q = (v.x - 16 * r) / 32;
            return Hex(around, new Vector2Int(-32 * r + 16 * (q + r), 12 * (q + r)));
        }

        /// <summary>The next hex row up (-1) or down (1). It goes left and right in turn, so the way stays straight.</summary>
        public static Vector2Int Row(Vector2Int now, int down)
        {
            int row = Mathf.RoundToInt(now.y / 12f);
            return new Vector2Int(16 * (((row + down) & 1) - (row & 1)), 12 * down);
        }
    }
}
